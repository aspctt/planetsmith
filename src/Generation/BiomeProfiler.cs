// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (C) 2026 aspctt

//// Dependencies

using System.Collections.Concurrent;
using System.Collections.Generic;
using RimWorld;
using RimWorld.Planet;
using Verse;
using Planetsmith.Compatibility;

namespace Planetsmith.Generation;

/// <summary>
/// Learns a biome's climate niche by probing its own worker, so Planetsmith can
/// reason about biomes it has no hardcoded knowledge of, including modded ones.
/// Currently derives the cold tolerance: the lowest temperature at which the
/// biome scores positively for any rainfall. Frost-intolerant biomes (tropical
/// and friends) have a high cold tolerance, which the biome pass gates against
/// the winter minimum rather than the annual mean.
///
/// Results are cached per biome for one world. Workers are deterministic in the
/// temperature/rainfall inputs we vary, so one probe is enough there, but it has to stand
/// on a tile, and a biome that only grows in patches answers by whether that tile lies in
/// one. What it said on the last world says nothing about the next.
///
/// Alien Worlds answers for the workers while one of its planet types is in force: it refuses
/// the biomes the type bans and adds the type's own offset to the rest. Each question takes
/// the planet so that both can be told apart from what the worker itself thinks.
/// </summary>
public static class BiomeProfiler
{
	//// Types
	
	/// <summary>The dry land a probe stands a biome on, as a height in metres and how hilly it is.</summary>
	private readonly struct ProbeGround
	{
		public readonly float Elevation;
		public readonly Hilliness Hilliness;
		
		public ProbeGround(float elevation, Hilliness hilliness)
		{
			Elevation = elevation;
			Hilliness = hilliness;
		}
	}
	
	//// Constants
	
	/// <summary>Sentinel for biomes that never score positive in the probe (e.g. water biomes on a land tile).</summary>
	public const float NO_COLD_TOLERANCE = -999f;
	
	/// <summary>Returned for biomes with no upper limit on rainfall.</summary>
	public const float NO_WET_LIMIT = float.MaxValue;
	
	/// <summary>Workers reject ground they cannot use with a large negative score.</summary>
	private const float REJECTED_SCORE = -50f;
	
	// The dry land every probe tries first, as a height in metres and how hilly it is. The
	// ground has to be something: left unset it is neither flat nor hilly, and biomes that only
	// grow on flat land, such as Alpha Biomes' tar pits, turned it down in every climate and
	// were taken for sea.
	private const float PROBE_ELEVATION = 100f;
	private const Hilliness PROBE_HILLINESS = Hilliness.Flat;
	
	// The other heights a probe tries, in metres, up to the tallest land the game makes. Some
	// biomes only grow in a band of height: Gulden Biome's forest refuses anything outside 500
	// to 800 metres by default, so it turned down the first ground in every climate, was taken
	// for sea and went missing from the biome menu. Its own settings move the band freely, and
	// steps of 100 missed bands such as 600 to 700, which it keeps open at both ends. A band
	// with no step inside it at all is too thin to show on a planet anyway.
	private const float PROBE_HIGHEST_ELEVATION = 5000f;
	private const float PROBE_ELEVATION_STEP = 50f;
	
	/// <summary>
	/// Every ground a probe may try, the usual one first. Then each height on flat land, then
	/// the same heights on each hillier kind of ground, since the game's own glacial plain and
	/// grassland already care how hilly a tile is.
	/// </summary>
	private static readonly ProbeGround[] PROBE_GROUNDS = ListProbeGrounds();
	
	// The climates the niche probes sweep, in degrees and millimetres of rain a year.
	private const float PROBE_COLDEST = -60f;
	private const float PROBE_HOTTEST = 50f;
	private const float PROBE_TEMPERATURE_STEP = 5f;
	private const float PROBE_WETTEST = 6000f;
	private const float PROBE_RAINFALL_STEP = 500f;
	
	// The water probe sweeps more coarsely, since a water biome refuses all of it.
	private const float WATER_PROBE_TEMPERATURE_STEP = 10f;
	private const float WATER_PROBE_WETTEST = 4000f;
	private const float WATER_PROBE_RAINFALL_STEP = 1000f;
	
	//// References and State
	
	private static Dictionary<BiomeDef, float> coldToleranceCache = new();
	private static Dictionary<BiomeDef, float> wetLimitCache = new();
	
	// The ground each biome first took dry land on, or null for one that refused it all, which
	// is a water biome. Safe to add to from two threads, unlike the others. Worldbuilder
	// generates its preview on a thread of its own while the creation page stays open, and
	// opening the biome menu there asks the same question.
	private static ConcurrentDictionary<BiomeDef, ProbeGround?> landGroundCache = new();
	
	//// Private Functions
	
	private static ProbeGround[] ListProbeGrounds()
	{
		List<ProbeGround> grounds = new() { new ProbeGround(PROBE_ELEVATION, PROBE_HILLINESS) };
		for (Hilliness hilliness = Hilliness.Flat; hilliness <= Hilliness.Impassable; hilliness++)
		{
			for (float elevation = PROBE_ELEVATION_STEP; elevation <= PROBE_HIGHEST_ELEVATION; elevation += PROBE_ELEVATION_STEP)
			{
				if (elevation != PROBE_ELEVATION || hilliness != PROBE_HILLINESS)
				{
					grounds.Add(new ProbeGround(elevation, hilliness));
				}
			}
		}
		return grounds.ToArray();
	}
	
	/// <summary>
	/// A biome's worker, or null where it has none to give. Asking a def with no worker
	/// class for its worker does not hand back nothing, it looks the missing class up
	/// in a dictionary and throws on the null key. Biomes like that do exist: templates
	/// and placeholders other mods never meant to generate. Selection never meets them
	/// because it checks whether a biome generates at all first, so anything that
	/// probes the whole database has to be the careful one.
	/// </summary>
	private static BiomeWorker? WorkerOrNull(BiomeDef biome)
	{
		// Sanity check
		if (biome.workerClass == null)
		{
			return null;
		}
		
		// Ask for the worker
		try
		{
			return biome.Worker;
		}
		catch
		{
			return null;
		}
	}
	
	/// <summary>
	/// A real tile reference to probe with. Some workers, including those other mods
	/// configure through XML, build their context from the tile's id and would throw
	/// on an invalid one, which would cost us the profile and litter the log.
	/// </summary>
	private static PlanetTile ProbeTile()
	{
		// Reaching for the grid throws outright when there is no world at all, rather
		// than handing back nothing, and no world is exactly the situation the biome list
		// is built in. Whether one happens to be lying around depends on which other mods
		// are installed, so this cannot be assumed either way.
		try
		{
			PlanetLayer? surface = Find.WorldGrid?.Surface;
			return surface != null && surface.Tiles.Count > 0 ? new PlanetTile(0, surface) : PlanetTile.Invalid;
		}
		catch
		{
			return PlanetTile.Invalid;
		}
	}
	
	/// <summary>
	/// The first ground on which the worker shows it takes dry land, or null when it turns all
	/// of it down whatever its climate, height and hilliness. A sea or lake biome gives one and
	/// the same refusal everywhere, where a land biome on a planet type far outside what suits
	/// it can come out as low but still warms to some climates over others: Arctic World moves
	/// the ice sheet's scores so far down that it once read as sea.
	/// </summary>
	private static ProbeGround? ProbeLandGround(BiomeDef biome, AlienPlanet? planet)
	{
		// Sanity check
		BiomeWorker? worker = WorkerOrNull(biome);
		if (worker == null)
		{
			return PROBE_GROUNDS[0];
		}
		
		// Offer dry land everywhere and see whether anything is refused outright
		// A sea or lake biome turns all of it down flat, and crucially does so on its very
		// first check, before consulting the wider world. That matters because this runs
		// from the world creation page, where no world exists yet and any worker reaching
		// for one would throw. A land biome usually says so on the first ground, so the
		// whole sweep is only made for water and for biomes that are fussy about ground.
		SurfaceTile probe = new();
		PlanetTile probeTile = ProbeTile();
		float typeOffset = planet?.ScoreOffset(biome) ?? 0f;
		float? refusal = null;
		foreach (ProbeGround ground in PROBE_GROUNDS)
		{
			probe.elevation = ground.Elevation;
			probe.hilliness = ground.Hilliness;
			for (float temperature = PROBE_COLDEST; temperature <= PROBE_HOTTEST; temperature += WATER_PROBE_TEMPERATURE_STEP)
			{
				for (float rainfall = 0f; rainfall <= WATER_PROBE_WETTEST; rainfall += WATER_PROBE_RAINFALL_STEP)
				{
					probe.temperature = temperature;
					probe.rainfall = rainfall;
					try
					{
						float score = worker.GetScore(biome, probe, probeTile) - typeOffset;
						if (score > REJECTED_SCORE || score != (refusal ?? score))
						{
							return ground; // it weighs dry land up, so it is a land biome
						}
						refusal = score;
					}
					catch
					{
						// Reaching for a world we do not have marks it as caring about land.
						// Treat it as land and leave it configurable. The niche probes meet the
						// same failure on this ground and give up on it.
						return ground;
					}
				}
			}
		}
		return null;
	}
	
	/// <summary>
	/// The ground a biome first took dry land on, or null for a water biome. The niche probes
	/// stand it there too. Every one of the game's own land biomes takes the usual ground, so
	/// their profiles are the same as before the other grounds were added, and only a biome
	/// that refuses it outright in every climate is profiled where it grows. Left on the usual
	/// ground, Gulden Biome's forest scored nowhere and went unprofiled.
	/// </summary>
	private static ProbeGround? LandGroundOrNull(BiomeDef biome, AlienPlanet? planet)
	{
		// Reuse an earlier probe
		if (landGroundCache.TryGetValue(biome, out ProbeGround? cached))
		{
			return cached;
		}
		
		// Go by the biome's own word when the planet type bans it
		// Its worker is never reached then, and every ban looks like the sea's refusal. Not
		// remembered either, since the player may go on to pick a planet that allows it.
		if (planet != null && !planet.Allows(biome))
		{
			return biome.isWaterBiome ? null : PROBE_GROUNDS[0];
		}
		
		// Probe the worker and remember the answer
		ProbeGround? landGround = ProbeLandGround(biome, planet);
		landGroundCache[biome] = landGround;
		return landGround;
	}
	
	private static float ProbeWetLimit(BiomeDef biome, AlienPlanet? planet)
	{
		// Sanity check
		BiomeWorker? worker = WorkerOrNull(biome);
		if (worker == null)
		{
			return NO_WET_LIMIT;
		}
		
		// Find the wettest rainfall any temperature still scores positively at
		PlanetTile probeTile = ProbeTile();
		float typeOffset = planet?.ScoreOffset(biome) ?? 0f;
		ProbeGround ground = LandGroundOrNull(biome, planet) ?? PROBE_GROUNDS[0];
		Tile probe = new() { elevation = ground.Elevation, hilliness = ground.Hilliness };
		float wettest = -1f;
		for (float rainfall = 0f; rainfall <= PROBE_WETTEST; rainfall += PROBE_RAINFALL_STEP)
		{
			for (float temperature = PROBE_COLDEST; temperature <= PROBE_HOTTEST; temperature += PROBE_TEMPERATURE_STEP)
			{
				probe.temperature = temperature;
				probe.rainfall = rainfall;
				float score;
				try
				{
					score = worker.GetScore(biome, probe, probeTile) - typeOffset;
				}
				catch
				{
					return NO_WET_LIMIT;
				}
				if (score > 0f)
				{
					wettest = rainfall;
					break;
				}
			}
		}
		return wettest < 0f ? NO_WET_LIMIT : wettest;
	}
	
	private static float ProbeColdTolerance(BiomeDef biome, AlienPlanet? planet)
	{
		// Sanity check
		BiomeWorker? worker = WorkerOrNull(biome);
		if (worker == null)
		{
			return NO_COLD_TOLERANCE;
		}
		
		// Find the coldest temperature any rainfall scores positively at
		// A bare land tile: WaterCovered is false, and we sweep temperature and rainfall
		// directly, from cold to warm, returning the first temperature that scores
		// positively for some rainfall.
		PlanetTile probeTile = ProbeTile();
		float typeOffset = planet?.ScoreOffset(biome) ?? 0f;
		ProbeGround ground = LandGroundOrNull(biome, planet) ?? PROBE_GROUNDS[0];
		Tile probe = new() { elevation = ground.Elevation, hilliness = ground.Hilliness };
		for (float temperature = PROBE_COLDEST; temperature <= PROBE_HOTTEST; temperature += PROBE_TEMPERATURE_STEP)
		{
			for (float rainfall = 0f; rainfall <= PROBE_WETTEST; rainfall += PROBE_RAINFALL_STEP)
			{
				probe.temperature = temperature;
				probe.rainfall = rainfall;
				float score;
				try
				{
					score = worker.GetScore(biome, probe, probeTile) - typeOffset;
				}
				catch
				{
					// Worker relies on real tile geometry we can't synthesise; give up on
					// profiling it and let it use its unmodified vanilla score.
					return NO_COLD_TOLERANCE;
				}
				if (score > 0f)
				{
					return temperature;
				}
			}
		}
		return NO_COLD_TOLERANCE;
	}
	
	//// Public API
	
	/// <summary>Forgets every answer, so the next world's biomes are probed on that world.</summary>
	public static void Forget()
	{
		// New dictionaries rather than emptied ones, since a menu may be reading the old
		coldToleranceCache = new Dictionary<BiomeDef, float>();
		wetLimitCache = new Dictionary<BiomeDef, float>();
		landGroundCache = new ConcurrentDictionary<BiomeDef, ProbeGround?>();
	}
	
	/// <summary>
	/// Whether a biome belongs to open water rather than dry land. Worked out by offering the
	/// worker dry land in every climate, at every height and hilliness: a biome that turns all
	/// of it down with one fixed score belongs in the sea or a lake. Asking the worker keeps this true for biomes added
	/// by other mods, which a list of names never could.
	/// </summary>
	public static bool IsWaterBiome(BiomeDef biome, AlienPlanet? planet)
	{
		return LandGroundOrNull(biome, planet) == null;
	}
	
	/// <summary>The lowest temperature at which a biome scores positively for any rainfall.</summary>
	public static float ColdTolerance(BiomeDef biome, AlienPlanet? planet)
	{
		// Reuse an earlier probe
		if (coldToleranceCache.TryGetValue(biome, out float cached))
		{
			return cached;
		}
		
		// Probe the worker and remember the answer
		float coldTolerance = ProbeColdTolerance(biome, planet);
		coldToleranceCache[biome] = coldTolerance;
		return coldTolerance;
	}
	
	/// <summary>
	/// The wettest conditions a biome will still accept, in mm of rainfall. A low
	/// value marks a biome that only belongs in dry country, which is what lets the
	/// aridity gate tell a desert from a forest without naming either.
	/// </summary>
	public static float WetLimit(BiomeDef biome, AlienPlanet? planet)
	{
		// Reuse an earlier probe
		if (wetLimitCache.TryGetValue(biome, out float cached))
		{
			return cached;
		}
		
		// Probe the worker and remember the answer
		float wetLimit = ProbeWetLimit(biome, planet);
		wetLimitCache[biome] = wetLimit;
		return wetLimit;
	}
}
