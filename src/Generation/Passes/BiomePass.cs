// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (C) 2026 aspctt

//// Dependencies

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading.Tasks;
using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using Verse;
using Planetsmith.Compatibility;

namespace Planetsmith.Generation.Passes;

/// <summary>
/// Re-selects every tile's biome against the freshly computed climate. It runs
/// each biome's own worker in a competitive best-score selection (the shape
/// vanilla uses), driven by Planetsmith's temperature and rainfall, and then layers
/// Planetsmith's own adjustments on top of that base score. The first adjustment is
/// a frost gate: a frost-intolerant biome (learned from its worker via
/// <see cref="BiomeProfiler"/>) is penalised where the winter minimum falls below
/// its cold tolerance, so a warm annual mean with a lethal winter no longer reads
/// as tropical. Water biomes fall out naturally because their workers key off
/// elevation.
/// </summary>
public sealed class BiomePass : IGenerationPass
{
	//// Types
	
	/// <summary>
	/// Another mod's per-biome adjustment, already looked up so the tile loop can just
	/// do the arithmetic.
	/// </summary>
	private readonly struct ExternalTuning
	{
		public readonly float Offset;
		public readonly float Multiplier;
		public readonly bool HasEffect;
		
		public ExternalTuning(float offset, float multiplier)
		{
			Offset = offset;
			Multiplier = multiplier;
			HasEffect = offset != 0f || multiplier != 1f;
		}
	}
	
	/// <summary>
	/// A biome that may be placed on this planet, with everything its score depends on
	/// besides the tile. Selection asks every biome about every tile, which on a large
	/// planet is millions of questions, and looking any of this up inside that is a cost
	/// worth paying once per biome instead.
	/// </summary>
	private sealed class Candidate
	{
		public readonly BiomeDef Biome;
		public readonly BiomeWorker Worker;
		public readonly BiomeSettings? Settings;
		public readonly ExternalTuning External;
		public readonly float ColdTolerance;
		public readonly float WetLimit;
		public readonly bool IsWater;
		
		/// <summary>What the planet type has already added to the worker's score.</summary>
		public readonly float TypeOffset;
		
		/// <summary>
		/// Its score on every tile, worked out ahead of the selection on another thread, or
		/// null for a worker that is only asked as each tile comes up.
		/// </summary>
		public float[]? Scores;
		
		public Candidate(BiomeDef biome, BiomeSettings? settings, ExternalTuning external, AlienPlanet? planet)
		{
			Biome = biome;
			Worker = biome.Worker;
			Settings = settings;
			External = external;
			ColdTolerance = BiomeProfiler.ColdTolerance(biome, planet);
			WetLimit = BiomeProfiler.WetLimit(biome, planet);
			IsWater = BiomeProfiler.IsWaterBiome(biome, planet);
			TypeOffset = planet?.ScoreOffset(biome) ?? 0f;
		}
	}
	
	//// Constants
	
	// A biome that cannot score below this temperature is treated as frost-intolerant.
	private const float FROST_SENSITIVE_THRESHOLD = 5f;
	
	// Score lost per degree the winter minimum sits below a biome's cold tolerance.
	private const float FROST_PENALTY_PER_DEGREE = 2.5f;
	
	// A biome that only accepts rainfall up to this is treated as belonging to dry
	// country. Set above the semi-arid scrub band (which tolerates up to 2000mm), or
	// scrub escapes the gate and takes over every warm region, since its score rises
	// with temperature faster than forest's does.
	private const float DRY_BIOME_RAINFALL_LIMIT = 1600f;
	
	// Effective moisture above which land is no longer meaningfully water limited.
	private const float HUMID_ARIDITY_INDEX = 0.65f;
	
	// Score lost per unit of effective moisture beyond that, for dry-country biomes.
	private const float ARIDITY_PENALTY_PER_UNIT = 25f;
	
	// A biome that accepts more rain than dry country but still stops short, up to this
	// on the probe's steps, is treated as sub-humid: savanna and grassland. Those give way
	// only on the wettest band they accept, from their probed limit up, which is where
	// forest takes over. Odyssey's grasslands, which stop at 2500mm and read as 2000 on
	// the probe, otherwise took most of the equator, soaked ground included. Treating
	// them as dry country overshot, and so did a penalty from an effective moisture of
	// 1.0: both took 1500 to 2000mm tropics from them that rainforest cannot use, and
	// temperate forest got it instead. Rainfall rather than moisture also keeps the
	// heat from shielding the hottest soaked ground.
	private const float SUBHUMID_BIOME_RAINFALL_LIMIT = 2000f;
	
	// Score a sub-humid biome loses on the wettest band it accepts. Covers the lead
	// grassland's steep warmth bonus gives it over rainforest even on the hottest ground.
	private const float SUBHUMID_WET_EDGE_PENALTY = 15f;
	
	// Worldbuilder stores a biome's frequency in tenths, so ten is a biome left alone.
	private const float WORLDBUILDER_FREQUENCY_SCALE = 10f;
	
	// Score Worldbuilder gives a biome whose frequency is zero and has no offset.
	private const float WORLDBUILDER_BANISHED_SCORE = -999f;
	
	// Score of a biome whose worker failed on a tile, which keeps it out of the running.
	private const float FAILED_SCORE = float.NaN;
	
	// Mixed into each biome's hash so its failure is reported once.
	private const int WORKER_ERROR_KEY_SALT = 0x570B10;
	
	//// Private Functions
	
	private static ExternalTuning[]? BuildExternalTuning(List<BiomeDef> biomes, AlienPlanet? planet)
	{
		// Sanity check
		if (!ModCompatibility.TryGetWorldbuilderBiomeTuning(out Dictionary<string, int>? offsets, out Dictionary<string, int>? commonalities))
		{
			return null;
		}
		
		// Look up each biome's adjustment once
		ExternalTuning[] tuning = new ExternalTuning[biomes.Count];
		int adjusted = 0;
		for (int index = 0; index < biomes.Count; index++)
		{
			// Skip what selection itself skips, in the same order. This walks the whole
			// biome database rather than the candidates for one tile, so it meets defs
			// selection never does.
			BiomeDef biome = biomes[index];
			if (!biome.implemented || !biome.generatesNaturally)
			{
				continue;
			}
			
			// Sea, lake and their modded cousins are left out of Planetsmith's own list
			// deliberately: they have no dry-land alternative to fall back on, so turning
			// one off could only produce a planet that fails to draw. The other mod's list
			// does include them, so its settings for them are ignored here rather than
			// carried through a door we closed on purpose.
			if (BiomeProfiler.IsWaterBiome(biome, planet))
			{
				tuning[index] = new ExternalTuning(0f, 1f);
				continue;
			}
			
			// Read its offset and frequency
			// Read with a default rather than through their own accessor, which fills the
			// entry in as a side effect; their settings are theirs to write.
			float offset = 0f;
			if (offsets != null && offsets.TryGetValue(biome.defName, out int storedOffset))
			{
				offset = storedOffset;
			}
			float multiplier = 1f;
			if (commonalities != null && commonalities.TryGetValue(biome.defName, out int storedFrequency))
			{
				multiplier = storedFrequency / WORLDBUILDER_FREQUENCY_SCALE;
			}
			tuning[index] = new ExternalTuning(offset, multiplier);
			if (tuning[index].HasEffect)
			{
				adjusted++;
			}
		}
		
		// Hand it over only when something is adjusted
		if (adjusted == 0)
		{
			return null;
		}
		
		// Say so
		// Worth saying out loud. A handover that failed to bind would look exactly like
		// one that worked, and the symptom would be a menu that silently does nothing,
		// which is the very thing this is here to stop.
		Log.Message($"[Planetsmith] Carrying Worldbuilder's own settings for {adjusted} biome(s) into biome selection.");
		return tuning;
	}
	
	/// <summary>
	/// Applies Worldbuilder's adjustment exactly as it would have been applied to
	/// vanilla's own selection, including its convention that a frequency of zero
	/// banishes the biome outright unless an offset was set to argue otherwise.
	/// </summary>
	private static float ApplyExternalTuning(float score, ExternalTuning tuning)
	{
		score += tuning.Offset;
		if (tuning.Multiplier == 0f)
		{
			return tuning.Offset != 0f ? tuning.Offset : WORLDBUILDER_BANISHED_SCORE;
		}
		return score >= 0f ? score * tuning.Multiplier : score / tuning.Multiplier;
	}
	
	/// <summary>The biomes that may be placed on the layer, in the order the game lists them.</summary>
	private static List<Candidate> GatherCandidates(GenerationContext context, PlanetsmithWorldSettings world)
	{
		List<BiomeDef> biomes = DefDatabase<BiomeDef>.AllDefsListForReading;
		AlienPlanet? planet = context.Planet;
		ExternalTuning[]? external = BuildExternalTuning(biomes, planet);
		List<Candidate> candidates = new(biomes.Count);
		for (int index = 0; index < biomes.Count; index++)
		{
			// Skip biomes that never generate, and any without a worker to ask
			BiomeDef biome = biomes[index];
			if (!biome.implemented || !biome.generatesNaturally || biome.workerClass == null)
			{
				continue;
			}
			
			// Skip those the planet type bans
			// Alien Worlds only marks them down by a lot, and a lot can still be raised: a
			// biome Worldbuilder has switched off comes back with nothing but its offset.
			if (planet != null && !planet.Allows(biome))
			{
				continue;
			}
			
			// Skip those the player has banished, or that belong on another layer
			BiomeSettings? settings = world.ForBiomeOrNull(biome.defName);
			if (settings != null && !settings.isEnabled)
			{
				continue;
			}
			if (biome.Worker == null || !biome.Worker.CanPlaceOnLayer(biome, context.Layer))
			{
				continue;
			}
			candidates.Add(new Candidate(biome, settings, external?[index] ?? new ExternalTuning(0f, 1f), planet));
		}
		return candidates;
	}
	
	/// <summary>
	/// Whether a worker is the game's own and no mod has patched it. Only those may be asked
	/// from another thread: the game calls every worker from one, so a mod's code has never
	/// had to stand anything else.
	/// </summary>
	private static bool IsUnmoddedGameWorker(BiomeWorker worker)
	{
		// Sanity check
		Type type = worker.GetType();
		if (!GameBiomeWorkers.Includes(type))
		{
			return false;
		}
		
		// Look for patches on its scoring
		HarmonyLib.Patches? patches = Harmony.GetPatchInfo(AccessTools.Method(type, nameof(BiomeWorker.GetScore)));
		return patches == null || patches.Owners.Count == 0;
	}
	
	/// <summary>
	/// Scores the game's own biomes on every tile ahead of the selection, each worker class
	/// on a thread of its own. The work is shared out by class rather than by tile because
	/// workers keep buffers and noise between calls, some of them shared by the whole class:
	/// Scarlands collects neighbours in one static list. This way no worker is ever asked
	/// two things at once.
	/// </summary>
	private static void ScoreGameBiomes(List<Candidate> candidates, GenerationContext context, PlanetsmithWorldSettings world)
	{
		// Group the biomes by worker class
		Dictionary<Type, List<Candidate>> workerGroups = new();
		foreach (Candidate candidate in candidates)
		{
			if (!IsUnmoddedGameWorker(candidate.Worker))
			{
				continue;
			}
			Type type = candidate.Worker.GetType();
			if (!workerGroups.TryGetValue(type, out List<Candidate>? group))
			{
				group = new List<Candidate>();
				workerGroups[type] = group;
			}
			group.Add(candidate);
		}
		
		// Score each group
		void ScoreGroup(List<Candidate> group)
		{
			List<Tile> tiles = context.Layer.Tiles;
			foreach (Candidate candidate in group)
			{
				float[] scores = new float[tiles.Count];
				for (int tileId = 0; tileId < scores.Length; tileId++)
				{
					scores[tileId] = Score(candidate, tiles[tileId], context.WinterMinimumTemperature[tileId], context.AridityIndex[tileId], world);
				}
				candidate.Scores = scores;
			}
		}
		
		// Handed out one at a time, since a few classes take far longer than the rest and
		// would hold up any others given to the same thread.
		Parallel.ForEach(Partitioner.Create(workerGroups.Values, EnumerablePartitionerOptions.NoBuffering), ScoreGroup);
	}
	
	/// <summary>How well a biome suits a tile once the climate and everyone's settings have had their say.</summary>
	private static float Score(Candidate candidate, Tile tile, float winterMinimum, float aridityIndex, PlanetsmithWorldSettings world)
	{
		try
		{
			float workerScore = candidate.Worker.GetScore(candidate.Biome, tile, tile.tile);
			float score = workerScore;
			// Straight after the worker, which is where the mod that owns these settings puts
			// them, so the two agree about what a score means before anything else touches it.
			if (candidate.External.HasEffect)
			{
				score = ApplyExternalTuning(score, candidate.External);
			}
			score = ApplyFrostGate(candidate, score, winterMinimum);
			score = ApplyAridityGate(candidate, score, aridityIndex, tile.rainfall);
			return ApplyPlayerTuning(score, candidate.Settings, workerScore > candidate.TypeOffset || !world.shouldLimitOffsetsToSuitableGround);
		}
		catch (Exception exception)
		{
			Log.ErrorOnce($"[Planetsmith] Biome worker '{candidate.Biome.defName}' failed during selection: {exception.Message}", candidate.Biome.shortHash ^ WORKER_ERROR_KEY_SALT);
			return FAILED_SCORE;
		}
	}
	
	/// <summary>The best-scoring biome for a tile, or null when none can be placed there.</summary>
	private static Candidate? SelectBiome(List<Candidate> candidates, int tileId, GenerationContext context, PlanetsmithWorldSettings world, out float bestScore)
	{
		Candidate? best = null;
		bestScore = 0f;
		Tile tile = context.Layer.Tiles[tileId];
		bool isDryAlienLand = context.Planet is { IsAlien: true } && !tile.WaterCovered;
		foreach (Candidate candidate in candidates)
		{
			// Keep the sea off the land of a planet type
			// The sea turns dry land down with a fixed score, and a type can move its land
			// biomes below that in climates its author never expected. Arctic World's ice
			// sheet is there once the planet is set to Hot, and without another biome to take
			// the land, sea ice would win all of it. Sea ice is named because the game does not
			// flag it as water.
			if (isDryAlienLand && (candidate.Biome.isWaterBiome || candidate.Biome == BiomeDefOf.SeaIce))
			{
				continue;
			}
			
			// Keep land off the water
			// The sea scores exactly 0, so any land biome another mod lets score above that would
			// win the tile. An inland lake would then be left with the land biome vanilla gave it
			// before there was a lake, and open sea with one that has no business on it: Alpha
			// Biomes' propane lakes never ask about water and took the polar sea of cold planets.
			if (tile.WaterCovered && !candidate.IsWater && !candidate.Biome.isWaterBiome)
			{
				continue;
			}
			
			float score = candidate.Scores?[tileId] ?? Score(candidate, tile, context.WinterMinimumTemperature[tileId], context.AridityIndex[tileId], world);
			if (float.IsNaN(score))
			{
				continue;
			}
			if (best == null || score > bestScore)
			{
				best = candidate;
				bestScore = score;
			}
		}
		return best;
	}
	
	/// <summary>Holds frost-intolerant biomes back from ground whose winters fall below what they can take.</summary>
	private static float ApplyFrostGate(Candidate candidate, float score, float winterMinimum)
	{
		// Sanity check
		if (score <= 0f)
		{
			return score;
		}
		
		// Let through biomes the winter cannot hurt
		if (candidate.ColdTolerance <= FROST_SENSITIVE_THRESHOLD)
		{
			return score; // biome tolerates cold; the winter minimum is irrelevant
		}
		if (winterMinimum >= candidate.ColdTolerance)
		{
			return score; // winters stay above what the biome needs
		}
		
		// Penalise each degree of frost below its tolerance
		return score - FROST_PENALTY_PER_DEGREE * (candidate.ColdTolerance - winterMinimum);
	}
	
	/// <summary>
	/// Holds dry-country biomes back from ground that is not really water starved.
	/// Vanilla decides deserts on rainfall alone, so a chilly place with little rain
	/// looks like a desert to it, when in truth almost nothing evaporates there and
	/// the ground stays damp. Comparing effective moisture instead keeps deserts in
	/// country that is genuinely parched. Sub-humid biomes such as grassland are only
	/// held back from the wettest band of rain they accept.
	/// </summary>
	private static float ApplyAridityGate(Candidate candidate, float score, float aridityIndex, float rainfall)
	{
		// Sanity check
		if (score <= 0f)
		{
			return score;
		}
		
		// Let through dry ground, and biomes that do not need it
		if (aridityIndex <= HUMID_ARIDITY_INDEX)
		{
			return score; // genuinely dry ground; the biome is welcome to it
		}
		if (candidate.WetLimit > SUBHUMID_BIOME_RAINFALL_LIMIT)
		{
			return score; // takes any amount of rain
		}
		
		// Hold sub-humid biomes back from the wet end of their range
		if (candidate.WetLimit > DRY_BIOME_RAINFALL_LIMIT)
		{
			return rainfall >= candidate.WetLimit ? score - SUBHUMID_WET_EDGE_PENALTY : score;
		}
		
		// Penalise dry-country biomes for how far past humid the ground is
		return score - ARIDITY_PENALTY_PER_UNIT * (aridityIndex - HUMID_ARIDITY_INDEX);
	}
	
	/// <summary>
	/// Applies the player's own adjustments last, on top of everything the climate
	/// decided. The offset shifts a biome across the line in places it would narrowly
	/// win or lose; the commonality multiplier then stretches or shrinks the ground it
	/// takes, and is applied only to a winning score so that scaling a biome up cannot
	/// drag a negative score further down.
	///
	/// When the player switches the limit on, a raised offset is held back on ground the
	/// biome's own worker refused. A worker refuses with a score of zero or less, and
	/// lifting that over the line puts a biome where it could never grow: raised
	/// Scarlands spread far past the ruins their worker keeps them to, and a raised
	/// desert takes the rainforests. A lowered offset always applies.
	/// </summary>
	private static float ApplyPlayerTuning(float score, BiomeSettings? tuning, bool canRaiseScore)
	{
		// Sanity check
		if (tuning == null)
		{
			return score;
		}
		
		// Shift, then scale a winning score
		if (tuning.scoreOffset < 0f || canRaiseScore)
		{
			score += tuning.scoreOffset;
		}
		if (score > 0f)
		{
			score *= tuning.commonality;
		}
		return score;
	}
	
	/// <summary>
	/// Whether a dry tile still has no land biome of its own. Vanilla chose every biome
	/// before the sea level pass moved the shoreline, so ground that pass lifted out of the
	/// sea still carries the sea or lake vanilla gave it, and that is no fallback for land.
	/// </summary>
	private static bool IsMissingLandBiome(Tile tile, AlienPlanet? planet)
	{
		BiomeDef? biome = tile.PrimaryBiome;
		return biome == null || BiomeProfiler.IsWaterBiome(biome, planet);
	}
	
	private static bool IsUnscored(Candidate candidate)
	{
		return candidate.Scores == null;
	}
	
	/// <summary>Gives a tile its best biome, unless the one vanilla chose suits it better.</summary>
	private static void AssignBiome(Tile tile, Candidate? best, float bestScore, bool hasPlayerChosen, AlienPlanet? planet)
	{
		// Sanity check
		if (best == null)
		{
			return;
		}
		
		// Give water a water biome
		// Anything under water must end up with a water biome, which is all that was scored
		// for it, and that has to be settled before the rule below. Open sea scores zero
		// rather than positive, so leaving it to that rule would let a tile the rising sea
		// has just drowned keep whatever it was when it was still dry land. A forest sitting
		// on the sea floor is bad enough on its own, but it also hides the coastline from the
		// game, which finds river mouths by looking for ocean, and so quietly costs the world
		// its rivers.
		if (tile.WaterCovered)
		{
			tile.PrimaryBiome = best.Biome;
			return;
		}
		
		// Give land the biome that suits it
		// On dry land, a positive score means some biome genuinely suits the ground and
		// takes it. Otherwise every candidate was merely tolerating the tile, and
		// vanilla's own choice is left standing as the better of two poor fits.
		//
		// Unless the player has said what they want. Their settings only ever reach our
		// own selection, so handing the tile back to vanilla hands it to a choice made
		// before they touched anything, and made against a climate we have since
		// overwritten. A biome turned all the way down would sit there unmoved on
		// exactly the ground its owner was trying to clear it from, which reads as the
		// setting being broken, and fairly so.
		//
		// Or unless vanilla never saw the tile as land. With the sea lowered, vanilla's
		// choice for the exposed sea floor is the sea itself, and leaving it standing
		// put patches of ocean inland wherever nothing scored above zero: 0.4% of the
		// land on seed gray at 80% land, and 2% of it at 40 to 50 degrees.
		if (bestScore > 0f || hasPlayerChosen || IsMissingLandBiome(tile, planet))
		{
			tile.PrimaryBiome = best.Biome;
		}
	}
	
	//// Public API
	
	public string Name => "Biome";
	
	public void Run(GenerationContext context)
	{
		// Work out which biomes are water up front
		// The profiler remembers its answers, and what it remembers can be read from several
		// threads but not added to.
		foreach (BiomeDef biome in DefDatabase<BiomeDef>.AllDefsListForReading)
		{
			BiomeProfiler.IsWaterBiome(biome, context.Planet);
		}
		
		// Gather and score what can be placed
		PlanetsmithWorldSettings world = PlanetsmithWorldParameters.Active;
		bool hasPlayerChosen = world.HasAdjustedBiomes;
		List<Candidate> candidates = GatherCandidates(context, world);
		ScoreGameBiomes(candidates, context, world);
		List<Tile> tiles = context.Layer.Tiles;
		
		void AssignBiomes(int start, int end)
		{
			for (int tileId = start; tileId < end; tileId++)
			{
				AssignBiome(tiles[tileId], SelectBiome(candidates, tileId, context, world, out float bestScore), bestScore, hasPlayerChosen, context.Planet);
			}
		}
		
		// Pick each tile's best
		// A biome still to be scored belongs to another mod, so its worker is asked here, one
		// tile after another.
		if (candidates.Exists(IsUnscored))
		{
			AssignBiomes(0, tiles.Count);
			return;
		}
		TileWork.ForEachRange(tiles.Count, AssignBiomes);
	}
}
