// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (C) 2026 aspctt

//// Dependencies

using System;
using System.Collections.Generic;
using System.Diagnostics;
using RimWorld.Planet;
using Verse;
using Planetsmith.Compatibility;
using Planetsmith.Generation.Passes;

namespace Planetsmith.Generation;

/// <summary>
/// Entry point for Planetsmith's world-generation work. Invoked after vanilla's
/// terrain step has populated the surface layer; runs the ordered pass pipeline
/// to override climate and biome assignment with Planetsmith's own model. A
/// failing pass is logged and skipped, leaving vanilla's result in place.
/// </summary>
public static class PlanetsmithGeneration
{
	//// Constants
	
	private static readonly IGenerationPass[] PASSES =
	{
		new SeaLevelPass(),
		// The storm track bends over the finished coastline, and the climate follows it.
		new StormTrackPass(),
		new ClimatePass(),
		new OrographyPass(),
		new MoistureAdvectionPass(),
		new ContinentalityPass(),
		new OceanCurrentPass(),
		// Seasonality precedes the monsoon, which needs its summer-to-winter swing,
		// and aridity comes after both so it weighs the final rainfall.
		new SeasonalityPass(),
		new MonsoonPass(),
		new RainfallTotalPass(),
		new AridityPass(),
		// Drainage needs the final rainfall, and swampiness needs the drainage.
		new DrainagePass(),
		new BasinLakePass(),
		new SwampinessPass(),
		new BiomePass(),
	};
	
	//// References and State
	
	private static List<KeyValuePair<string, long>> lastPassTimings = new();
	
	/// <summary>
	/// How many milliseconds each pass took on the last world generated, in the order they
	/// ran. Kept for the test harness, which compares them between builds; a failed pass is
	/// left out.
	/// </summary>
	public static IReadOnlyList<KeyValuePair<string, long>> LastPassTimings => lastPassTimings;
	
	//// Public API
	
	/// <summary>
	/// Clears what the biomes still carry from the last world. Has to run before vanilla's
	/// terrain step, which asks the same workers: where no biome suits a tile, vanilla's own
	/// choice is the one that stays.
	/// </summary>
	public static void ForgetLastWorld()
	{
		BiomeProfiler.Forget();
		GameBiomeWorkers.Renew();
	}
	
	/// <summary>
	/// Runs every pass over the finished surface, then reports and keeps the climate it made.
	/// Takes the planet type Alien Worlds has in force, or null without one.
	/// </summary>
	public static void RunPostTerrain(PlanetLayer layer, AlienPlanet? planet)
	{
		// Say which planet this is
		// Reports are only comparable between runs of the same seed and settings, and
		// nothing else in the log records them.
		WorldInfo info = Find.World.info;
		Log.Message($"[Planetsmith] Generating seed '{info.seedString}' at {info.planetCoverage:P0} coverage, {info.overallRainfall} rainfall, {info.overallTemperature} temperature.");
		
		// Say whose planet it is
		if (planet is { OptIn: not null })
		{
			Log.Message($"[Planetsmith] Alien Worlds planet type '{planet.Name}' is opted in by {planet.OptIn.modContentPack?.Name ?? "a patch"}. Kept from it: {planet.DescribeKeptClimate()}.");
		}
		
		// Say where the tilt came from
		GenerationContext context = new(layer, planet);
		if (context.IsTiltHandledExternally)
		{
			// Worth saying out loud: a handover that quietly failed to happen would look
			// exactly like one that worked, right up until the biomes came out describing a
			// different planet from the one being played.
			Log.Message($"[Planetsmith] Axial tilt of {context.AxialTilt:F1}° taken from Realistic Axial Tilt, along with what it does to each latitude's temperature.");
		}
		
		// Run the passes, timing each
		Stopwatch timer = new();
		List<string> timings = new(PASSES.Length);
		List<KeyValuePair<string, long>> passTimings = new(PASSES.Length);
		long total = 0L;
		foreach (IGenerationPass pass in PASSES)
		{
			try
			{
				timer.Restart();
				pass.Run(context);
				timer.Stop();
				total += timer.ElapsedMilliseconds;
				timings.Add($"{pass.Name} {timer.ElapsedMilliseconds}ms");
				passTimings.Add(new KeyValuePair<string, long>(pass.Name, timer.ElapsedMilliseconds));
			}
			catch (Exception exception)
			{
				timer.Stop();
				Log.Error($"[Planetsmith] Generation pass '{pass.Name}' failed: {exception}");
			}
		}
		
		// Report the time taken
		// World generation already takes a while, so it is worth being able to see at a
		// glance whether Planetsmith is a meaningful part of the wait.
		Log.Message($"[Planetsmith] Generated {context.TileCount} tiles in {total}ms ({string.Join(", ", timings)}).");
		lastPassTimings = passTimings;
		
		// Report the climate and keep it for the overlays
		ClimateReport.LogSummary(context);
		ClimateReport.LogBiomes(context);
		BiomeShares.RecordGenerated(layer);
		PlanetsmithClimateCache.Store(context);
		
		// Play the seasons the biomes were chosen for
		// Marked only here, so a world Planetsmith left alone, or one an older version made,
		// keeps the game's own seasons.
		PlanetsmithSeasons.MarkGenerated();
	}
}
