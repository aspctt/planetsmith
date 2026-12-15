// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (C) 2026 aspctt

//// Dependencies

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using RimWorld;
using RimWorld.Planet;
using Verse;
using Planetsmith.Generation;

namespace Planetsmith.TestRunner;

/// <summary>
/// Generates every world in the test job, writes their statistics and closes the game.
/// It runs when the game is started with -planetsmithtest, after loading finishes, and
/// does nothing otherwise.
///
/// The job and results live in a PlanetsmithTest folder inside the save data folder.
/// The test script points -savedatafolder at a folder of its own, so a test run never
/// touches the player's config, mod list or saves, and passing a path through the
/// command line is avoided: the game splits arguments on '=' and would cut a path that
/// has one.
/// </summary>
[StaticConstructorOnStartup]
public static class TestRun
{
	//// Types
	
	/// <summary>
	/// One world of the job, generated in two long events: opening the creation page on
	/// the main thread, then generating on a worker thread as the page itself does.
	/// </summary>
	private sealed class WorldStep
	{
		private readonly TestWorld testWorld;
		private readonly int repeat;
		private Page_CreateWorldParams? page;
		
		public WorldStep(TestWorld testWorld, int repeat)
		{
			this.testWorld = testWorld;
			this.repeat = repeat;
		}
		
		/// <summary>
		/// Starts a blank game and runs the world creation page's PreOpen, the way the game
		/// does before a player sets up a world. Mods hook that page to get ready for
		/// generation: Planetsmith resets its pending parameters there, and Worldbuilder
		/// creates its generation data there. Skipping it left Worldbuilder to create that
		/// data in the middle of the terrain step, where picking its random seed name drew
		/// from the game's random numbers and moved every continent of the first world
		/// generated in a run. Window.PreOpen sizes the window from the screen, which
		/// Unity only allows on the main thread, hence a step of its own.
		/// </summary>
		public void OpenCreationPage()
		{
			StartBlankGame();
			page = new Page_CreateWorldParams();
			page.PreOpen();
			ApplyPreset(testWorld.preset);
			AddonCheck.MarkPending();
			PlanetTypeChoice.Choose(testWorld.planetType);
			AxialTiltChoice.Choose(testWorld.realisticAxialTilt);
			PlanetSizeChoice.Choose(testWorld.planetSize);
		}
		
		public void Generate()
		{
			GenerateWorld(testWorld, repeat, page ?? throw new InvalidOperationException("The creation page was not opened before generating."));
		}
	}
	
	//// Constants
	
	private const string COMMAND_LINE_FLAG = "planetsmithtest";
	private const string FOLDER_NAME = "PlanetsmithTest";
	private const string JOB_FILE = "job.xml";
	private const string RESULTS_FILE = "results.json";
	
	// Written once the results are final. Quitting has taken over three minutes after a
	// finished run, inside Unity with nothing in the log, so the test script closes the
	// game itself once it sees this.
	private const string DONE_FILE = "done";
	
	//// References and State
	
	private static readonly TestResults results = new();
	
	//// Private Functions
	
	private static string FolderPath => Path.Combine(GenFilePaths.SaveDataFolderPath, FOLDER_NAME);
	
	private static void WriteResults()
	{
		File.WriteAllText(Path.Combine(FolderPath, RESULTS_FILE), results.ToJson());
	}
	
	/// <summary>
	/// Starts a fresh game with nothing in it, the way the game's own quick test does
	/// (Root_Play.SetupForQuickTestPlay) up to the point it generates a world. World
	/// generation reads the scenario and the storyteller, so they have to exist, and a new
	/// game for every world keeps one from leaking into the next.
	/// </summary>
	internal static void StartBlankGame()
	{
		Current.ProgramState = ProgramState.Entry;
		Game.ClearCaches();
		Current.Game = new Game();
		Current.Game.InitData = new GameInitData();
		Current.Game.Scenario = ScenarioDefOf.Crashlanded.scenario;
		Find.Scenario.PreConfigure();
		Current.Game.storyteller = new Storyteller(StorytellerDefOf.Cassandra, DifficultyDefOf.Rough);
		Find.GameInitData.ResetWorldRelatedMapInitData();
	}
	
	/// <summary>
	/// Makes a Planetsmith preset the planet being set up, as loading it in the preset
	/// dialog does. The test script copies tests/presets into the folder Planetsmith
	/// keeps presets in, so this reads them through Planetsmith's own preset code.
	/// </summary>
	private static void ApplyPreset(string name)
	{
		// Sanity check
		if (name.NullOrEmpty())
		{
			return;
		}
		
		PlanetsmithWorldSettings? loaded = PlanetsmithPresets.Load(name);
		if (loaded == null)
		{
			throw new InvalidDataException($"No Planetsmith preset named '{name}' could be read from {PlanetsmithPresets.FolderPath}.");
		}
		PlanetsmithWorldParameters.Pending = loaded;
	}
	
	/// <summary>Copies how long Planetsmith's passes took on the world just generated.</summary>
	private static void RecordPassTimings(WorldReport report)
	{
		foreach (KeyValuePair<string, long> timing in PlanetsmithGeneration.LastPassTimings)
		{
			// A pass taking over 24 days would not fit, which is no concern
			int milliseconds = (int)timing.Value;
			report.passes.Add(new PassTiming { pass = timing.Key, milliseconds = milliseconds });
			report.planetsmithMilliseconds += milliseconds;
		}
	}
	
	/// <summary>
	/// The factions the creation page would hand over, with the job's changes to them. Left to
	/// itself the generator comes up with a list of its own in another order, and the order
	/// decides which random numbers go into which faction's name, ideology and towns, so a test
	/// world would have none of the settlements a player gets from the same seed.
	/// </summary>
	private static List<FactionDef> FactionsFor(TestWorld testWorld, Page_CreateWorldParams page)
	{
		// Read the page's list, which it keeps to itself
		FieldInfo? field = typeof(Page_CreateWorldParams).GetField("factions", BindingFlags.Instance | BindingFlags.NonPublic);
		if (field?.GetValue(page) is not List<FactionDef> pageFactions)
		{
			throw new MissingFieldException(nameof(Page_CreateWorldParams), "factions");
		}
		
		// Take out those ahead of the world's time
		List<FactionDef> factions = new(pageFactions);
		TechLevelChoice.Choose(testWorld.techLevel, factions);
		
		// Take out what the job leaves out
		foreach (string defName in testWorld.withoutFactions)
		{
			bool IsLeftOut(FactionDef faction) => faction.defName == defName;
			if (factions.RemoveAll(IsLeftOut) == 0)
			{
				throw new InvalidDataException($"The job for '{testWorld.name}' leaves out the faction '{defName}', which is not on the creation page's list.");
			}
		}
		
		// Add what it brings along
		foreach (string defName in testWorld.withFactions)
		{
			factions.Add(DefDatabase<FactionDef>.GetNamedSilentFail(defName) ?? throw new InvalidDataException($"The job for '{testWorld.name}' adds the faction '{defName}', which no mod in its list has."));
		}
		return factions;
	}
	
	private static void GenerateWorld(TestWorld testWorld, int repeat, Page_CreateWorldParams page)
	{
		// Take over what the page decides by itself
		List<FactionDef> factions = FactionsFor(testWorld, page);
		
		// Generate the world, timing it
		Stopwatch timer = Stopwatch.StartNew();
		World world = WorldGenerator.GenerateWorld(testWorld.coverage, testWorld.seed, testWorld.rainfall, testWorld.temperature, testWorld.population, testWorld.landmarkDensity, factions, page.pollution);
		Current.Game.World = world;
		timer.Stop();
		PlanetSizeChoice.Verify(world, testWorld.planetSize);
		
		// Measure it
		WorldReport report = new()
		{
			name = testWorld.name,
			seed = testWorld.seed,
			coverage = testWorld.coverage,
			rainfall = testWorld.rainfall.ToString(),
			temperature = testWorld.temperature.ToString(),
			preset = testWorld.preset,
			planetSize = testWorld.planetSize,
			planetType = testWorld.planetType,
			alienWorldsName = PlanetTypeChoice.ActiveName,
			shouldStandAside = testWorld.shouldStandAside,
			seasons = testWorld.seasons.ToString(),
			sameClimateAs = testWorld.sameClimateAs,
			similarClimateTo = testWorld.similarClimateTo,
			similarityMargin = testWorld.similarityMargin,
			repeat = repeat,
			seconds = (float)timer.Elapsed.TotalSeconds,
		};
		
		// The climate fields are emptied as each world starts and filled only by Planetsmith,
		// while the timings stay behind from the last world it did build
		report.isPlanetsmithWorld = PlanetsmithClimateCache.IsValid;
		if (report.isPlanetsmithWorld)
		{
			RecordPassTimings(report);
		}
		AddonCheck.CheckWorld("on the world made");
		WorldMeasurement.Measure(world, report);
		WorldMeasured?.Invoke(world, report);
		if (testWorld.saveAndLoad)
		{
			WorldRoundTrip.Check(world, report, FolderPath, testWorld.seasons);
		}
		ErrorWatcher.TakeInto(report);
		results.worlds.Add(report);
		Log.Message($"[Planetsmith Test] Generated '{testWorld.name}' ({repeat}/{testWorld.repeats}) in {report.seconds:F1}s, tiles {report.tileFingerprint}.");
		
		// Write after every world, so a crash later on still leaves what was finished
		WriteResults();
	}
	
	/// <summary>Reads the job and queues a step for every world in it, on the main thread.</summary>
	private static void Start()
	{
		// Record what the results came from
		results.gameVersion = VersionControl.CurrentVersionStringWithRev;
		foreach (ModMetaData mod in ModsConfig.ActiveModsInLoadOrder)
		{
			results.mods.Add(mod.PackageIdPlayerFacing);
		}
		
		// Read the job
		// The loader logs an error for a tag it does not know and carries on without it, which
		// would quietly drop whatever that tag was there to check. The watcher runs from here
		// on, so the error counts against the first world and fails the run.
		ErrorWatcher.Start();
		string jobPath = Path.Combine(FolderPath, JOB_FILE);
		TestJob job = DirectXmlLoader.ItemFromXmlFile<TestJob>(jobPath, false);
		if (job.worlds.Count == 0)
		{
			throw new InvalidDataException($"{jobPath} lists no worlds.");
		}
		AddonCheck.CheckPreset();
		
		// Queue every world, each as many times as asked
		// Long events run in the order they were queued, after this one finishes.
		foreach (TestWorld testWorld in job.worlds)
		{
			int repeats = Math.Max(1, testWorld.repeats);
			for (int repeat = 1; repeat <= repeats; repeat++)
			{
				WorldStep step = new(testWorld, repeat);
				LongEventHandler.QueueLongEvent(step.OpenCreationPage, "GeneratingWorld", false, OnRunFailed);
				LongEventHandler.QueueLongEvent(step.Generate, "GeneratingWorld", true, OnRunFailed);
			}
		}
		LongEventHandler.QueueLongEvent(Finish, "GeneratingWorld", false, OnRunFailed);
	}
	
	private static void Finish()
	{
		// The game is left in place: setting it to null made a sound queued during
		// generation throw when it later looked for the tick manager.
		ErrorWatcher.Stop();
		results.isComplete = true;
		WriteResults();
		File.WriteAllText(Path.Combine(FolderPath, DONE_FILE), "");
		LongEventHandler.ExecuteWhenFinished(Root.Shutdown);
	}
	
	/// <summary>
	/// Records why the run stopped and closes the game anyway. Left open, a failed run
	/// would sit at the main menu until the test script gives up on it.
	/// </summary>
	private static void OnRunFailed(Exception exception)
	{
		ErrorWatcher.Stop();
		Log.Error($"[Planetsmith Test] Run failed: {exception}");
		results.failure = exception.ToString();
		
		// Drop the worlds still queued, so the game closes rather than carrying on
		LongEventHandler.ClearQueuedEvents();
		try
		{
			WriteResults();
		}
		catch (Exception writeException)
		{
			Log.Error($"[Planetsmith Test] Could not write the results: {writeException}");
		}
		LongEventHandler.ExecuteWhenFinished(Root.Shutdown);
	}
	
	//// Public API
	
	/// <summary>
	/// Raised with every finished world and its report, once the report holds what Planetsmith
	/// measures itself. The tests of mods built on Planetsmith add their own sections here.
	/// </summary>
	public static event Action<World, WorldReport>? WorldMeasured;
	
	//// Event Wiring
	
	static TestRun()
	{
		// Sanity check
		if (!GenCommandLine.CommandLineArgPassed(COMMAND_LINE_FLAG))
		{
			return;
		}
		
		// Queue the run behind whatever loading is still waiting
		// Static constructors run near the end of loading, while mods such as Faster Game
		// Loading may still have work queued. Long events run in order, so this one starts
		// only once everything before it has finished. It reads the job there rather than
		// here, so a broken job file is reported as a failed run instead of breaking this
		// class for good.
		AddonCheck.Register();
		Log.Message($"[Planetsmith Test] Test run requested, reading {Path.Combine(FolderPath, JOB_FILE)}.");
		LongEventHandler.QueueLongEvent(Start, "GeneratingWorld", false, OnRunFailed);
	}
}
