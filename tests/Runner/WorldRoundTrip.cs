// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (C) 2026 aspctt

//// Dependencies

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Xml;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;
using Planetsmith.Generation;

namespace Planetsmith.TestRunner;

/// <summary>
/// Saves a generated world and loads it back, then checks what came back against what
/// was generated.
///
/// Only the world goes through the round trip, not a whole game. Loading a game needs
/// the play scene (Game.LoadGame reaches for the camera driver), while the world is
/// saved and loaded by the same calls inside it: World.ExposeData, then the cross
/// references, FinalizeInit and FinalizeLoading, in the order Game.LoadGame uses. Every
/// world component's ExposeData runs, Planetsmith's included, which is what matters.
/// </summary>
public static class WorldRoundTrip
{
	//// Types
	
	/// <summary>The generated tiles' values, kept to compare against once the world is gone.</summary>
	private sealed class TileSnapshot
	{
		public readonly float[] Elevation;
		public readonly int[] Hilliness;
		public readonly float[] Temperature;
		public readonly float[] Rainfall;
		public readonly float[] Swampiness;
		public readonly BiomeDef?[] Biome;
		public readonly bool[] HasRiver;
		
		public TileSnapshot(List<Tile> tiles)
		{
			int count = tiles.Count;
			Elevation = new float[count];
			Hilliness = new int[count];
			Temperature = new float[count];
			Rainfall = new float[count];
			Swampiness = new float[count];
			Biome = new BiomeDef?[count];
			HasRiver = new bool[count];
			for (int tileId = 0; tileId < count; tileId++)
			{
				Tile tile = tiles[tileId];
				Elevation[tileId] = tile.elevation;
				Hilliness[tileId] = (int)tile.hilliness;
				Temperature[tileId] = tile.temperature;
				Rainfall[tileId] = tile.rainfall;
				Swampiness[tileId] = tile.swampiness;
				Biome[tileId] = tile.PrimaryBiome;
				HasRiver[tileId] = WorldMeasurement.HasRiver(tile);
			}
		}
	}
	
	//// Constants
	
	private const string SAVE_FILE = "roundtrip.xml";
	private const string OLD_SAVE_FILE = "roundtrip-old.xml";
	private const string UNMARKED_SAVE_FILE = "roundtrip-unmarked.xml";
	private const string TRACKLESS_SAVE_FILE = "roundtrip-trackless.xml";
	private const string UNCLAIMED_SAVE_FILE = "roundtrip-unclaimed.xml";
	
	// The nodes Planetsmith saves its climate fields, its seasons marks and its storm track
	// under, taken out to make saves from older versions.
	private const string CLIMATE_NODE = "climateFields";
	private const string SEASONS_NODE = "planetsmithSeasons";
	private const string UNCLAIMED_SEASONS_NODE = "planetsmithSeasonsWhenUnclaimed";
	
	// The node the width of the tiles is saved under, which nothing up to 2.2.0 wrote. Only
	// planets of another size than the game's have it at all.
	private const string TILE_WIDTH_NODE = "tileWidth";
	
	// The node what addons set is saved under, which nothing up to 2.2.1 wrote.
	private const string ADDONS_NODE = "addons";
	
	// What a save from 1.3.0 does not have: the storm track, the second seasons mark and the
	// width of the tiles. The game adds "Deflate" to the name of data it could make smaller by
	// compressing, so the track can be under either name.
	private static readonly string[] TRACKLESS_NODES =
	{
		UNCLAIMED_SEASONS_NODE,
		TILE_WIDTH_NODE,
		"stormTrackNorth",
		"stormTrackNorthDeflate",
		"stormTrackSouth",
		"stormTrackSouthDeflate",
	};
	
	// How far a tile's seasonal swing may come back from where it was generated. It is
	// half the gap between two climate fields stored as 16-bit floats, which round a
	// temperature below 64 degrees by at most 1/64 of a degree each.
	private const float SEASON_TOLERANCE = 0.05f;
	
	// How far a route cost may lie from the one worked out afresh, which is not at all, as
	// both come from the same loaded world.
	private const float ROUTE_COST_TOLERANCE = 0.0001f;
	
	// How far a climate field's value may come back from where it was generated.
	// Planetsmith stores them as 16-bit floats, which keep 11 significant bits, so a value
	// moves by at most one part in 2048 of itself. The floor covers values so close to 0
	// that the format stores them with fewer bits.
	private const float CLIMATE_RELATIVE_TOLERANCE = 0.001f;
	private const float CLIMATE_ABSOLUTE_TOLERANCE = 0.000001f;
	
	// How far a value may come back from where it was generated. The game rounds tile
	// data as it saves it (SurfaceLayer.TilesToRawData): elevation to whole metres with
	// land raised to at least 1, temperature to tenths of a degree, rainfall to whole
	// millimetres and swampiness to 255 steps. Each tolerance is that rounding plus a
	// sliver, so only a change beyond what the format itself does counts.
	private const float ELEVATION_TOLERANCE = 1.001f;
	private const float TEMPERATURE_TOLERANCE = 0.051f;
	private const float RAINFALL_TOLERANCE = 0.501f;
	private const float SWAMPINESS_TOLERANCE = 0.501f / 255f;
	
	//// Private Functions
	
	private static void Save(World world, string path)
	{
		try
		{
			// Write a header like a real save's, so loading reads the same version info
			Scribe.saver.InitSaving(path, "world");
			ScribeMetaHeaderUtility.WriteMetaHeader();
			world.ExposeData();
			Scribe.saver.FinalizeSaving();
		}
		catch
		{
			// Leaving the scribe mid-save would break every later save and load
			Scribe.ForceStop();
			throw;
		}
	}
	
	private static World Load(string path)
	{
		// Load into a fresh game, so nothing of the generated world is left to lean on
		TestRun.StartBlankGame();
		
		// The game is in this state while it reads a save, and some loading code checks it
		Current.ProgramState = ProgramState.MapInitializing;
		try
		{
			Scribe.loader.InitLoading(path);
			ScribeMetaHeaderUtility.LoadGameDataHeader(ScribeMetaHeaderUtility.ScribeHeaderMode.Map, false);
			
			// Read the world, in Game.LoadGame's order
			// The world is handed to the game before it reads itself, as there, because
			// loading code finds it through Find.World.
			World world = new();
			Current.Game.World = world;
			world.ExposeData();
			Scribe.loader.crossRefs.RegisterForCrossRefResolve(world);
			world.FinalizeInit(true);
			Scribe.loader.FinalizeLoading();
			return world;
		}
		catch
		{
			Scribe.ForceStop();
			throw;
		}
		finally
		{
			Current.ProgramState = ProgramState.Entry;
		}
	}
	
	/// <summary>Counts the tiles that came back further off than the save's rounding allows.</summary>
	private static void CompareTiles(TileSnapshot before, List<Tile> after, RoundTripReport report)
	{
		// Sanity check
		if (after.Count != before.Elevation.Length)
		{
			throw new InvalidDataException($"The loaded world has {after.Count} tiles, the generated one had {before.Elevation.Length}.");
		}
		
		report.tilesChecked = after.Count;
		for (int tileId = 0; tileId < after.Count; tileId++)
		{
			Tile tile = after[tileId];
			int changes = 0;
			if (Mathf.Abs(tile.elevation - before.Elevation[tileId]) > ELEVATION_TOLERANCE)
			{
				report.elevation++;
				changes++;
			}
			if ((int)tile.hilliness != before.Hilliness[tileId])
			{
				report.hilliness++;
				changes++;
			}
			if (Mathf.Abs(tile.temperature - before.Temperature[tileId]) > TEMPERATURE_TOLERANCE)
			{
				report.temperature++;
				changes++;
			}
			if (Mathf.Abs(tile.rainfall - before.Rainfall[tileId]) > RAINFALL_TOLERANCE)
			{
				report.rainfall++;
				changes++;
			}
			if (Mathf.Abs(tile.swampiness - before.Swampiness[tileId]) > SWAMPINESS_TOLERANCE)
			{
				report.swampiness++;
				changes++;
			}
			if (tile.PrimaryBiome != before.Biome[tileId])
			{
				report.biome++;
				changes++;
			}
			if (WorldMeasurement.HasRiver(tile) != before.HasRiver[tileId])
			{
				report.rivers++;
				changes++;
			}
			if (changes > 0)
			{
				report.tilesChanged++;
			}
		}
	}
	
	/// <summary>Planetsmith's climate fields as they stand, in a fixed order.</summary>
	private static float[]?[] ClimateFields()
	{
		return new[]
		{
			PlanetsmithClimateCache.Continentality,
			PlanetsmithClimateCache.WinterMinimumTemperature,
			PlanetsmithClimateCache.SummerMaximumTemperature,
			PlanetsmithClimateCache.CoastalAnomaly,
			PlanetsmithClimateCache.AridityIndex,
			PlanetsmithClimateCache.MonsoonStrength,
			PlanetsmithClimateCache.FlowAccumulation,
			PlanetsmithClimateCache.RainShadow,
			PlanetsmithClimateCache.StormTrack.North,
			PlanetsmithClimateCache.StormTrack.South,
		};
	}
	
	/// <summary>Counts the climate values that came back further off than their storage allows.</summary>
	private static void CompareClimate(float[]?[] before, float tileWidthBefore, RoundTripReport report)
	{
		// Sanity check
		// The distances among the fields cannot be read without the tiles they were counted in.
		report.climateRestored = PlanetsmithClimateCache.IsValid && PlanetsmithClimateCache.TileScale.Width == tileWidthBefore;
		if (!report.climateRestored)
		{
			return;
		}
		
		float[]?[] after = ClimateFields();
		for (int field = 0; field < before.Length; field++)
		{
			float[]? generated = before[field];
			float[]? loaded = after[field];
			if (generated == null || loaded == null || generated.Length != loaded.Length)
			{
				report.climateRestored = false;
				return;
			}
			
			for (int tileId = 0; tileId < generated.Length; tileId++)
			{
				float tolerance = Mathf.Abs(generated[tileId]) * CLIMATE_RELATIVE_TOLERANCE + CLIMATE_ABSOLUTE_TOLERANCE;
				if (Mathf.Abs(loaded[tileId] - generated[tileId]) > tolerance)
				{
					report.climateValuesChanged++;
				}
			}
		}
	}
	
	/// <summary>The seasonal swing the game gives every surface tile, as it stands.</summary>
	private static float[] SeasonalSwings(List<Tile> tiles)
	{
		float[] swings = new float[tiles.Count];
		for (int tileId = 0; tileId < tiles.Count; tileId++)
		{
			swings[tileId] = GenTemperature.SeasonalShiftAmplitudeAt(tiles[tileId].tile);
		}
		return swings;
	}
	
	/// <summary>Counts the tiles whose seasonal swing came back further off than its storage allows.</summary>
	private static void CompareSeasons(bool wasFollowingPlanetsmith, float[] before, List<Tile> after, RoundTripReport report)
	{
		report.seasonsRestored = PlanetsmithSeasons.IsActive == wasFollowingPlanetsmith;
		float[] loaded = SeasonalSwings(after);
		for (int tileId = 0; tileId < loaded.Length; tileId++)
		{
			if (Mathf.Abs(loaded[tileId] - before[tileId]) > SEASON_TOLERANCE)
			{
				report.seasonSwingsChanged++;
			}
		}
	}
	
	/// <summary>Counts the land tiles whose route costs would come out otherwise if the game worked them out now.</summary>
	private static void CheckRouteCosts(List<Tile> tiles, RoundTripReport report)
	{
		// Remember the costs loading left behind
		WorldPathGrid pathGrid = Find.WorldPathGrid;
		float[] loaded = new float[tiles.Count];
		for (int tileId = 0; tileId < tiles.Count; tileId++)
		{
			loaded[tileId] = pathGrid.PerceivedMovementDifficultyAt(tiles[tileId].tile);
		}
		
		// Work them out again and compare
		pathGrid.RecalculateAllLayersPathCosts();
		for (int tileId = 0; tileId < tiles.Count; tileId++)
		{
			float cost = pathGrid.PerceivedMovementDifficultyAt(tiles[tileId].tile);
			if (!tiles[tileId].WaterCovered && Mathf.Abs(cost - loaded[tileId]) > ROUTE_COST_TOLERANCE)
			{
				report.routeCostsOutdated++;
			}
		}
	}
	
	/// <summary>Writes a copy of a save with the named nodes taken out, as a save from a version that did not write them.</summary>
	private static void WriteSaveWithout(string path, string strippedPath, params string[] nodeNames)
	{
		XmlDocument document = new();
		document.Load(path);
		foreach (string nodeName in nodeNames)
		{
			// Removing a node changes the live list, so they are collected first
			List<XmlNode> found = new();
			foreach (XmlNode node in document.GetElementsByTagName(nodeName))
			{
				found.Add(node);
			}
			foreach (XmlNode node in found)
			{
				node.ParentNode?.RemoveChild(node);
			}
		}
		document.Save(strippedPath);
	}
	
	//// Public API
	
	/// <summary>
	/// Raised with a world that was saved whole and loaded back, and the report of the world it
	/// was saved from. The game holds the loaded world at that point, and goes on to load the
	/// same save as older versions would have written it afterwards.
	/// </summary>
	public static event Action<World, WorldReport>? WorldReloaded;
	
	/// <summary>
	/// Saves the world, loads it into a fresh game and reports what changed. The game
	/// holds the loaded world afterwards, not the one passed in. The job says who owns the
	/// seasons, since asking Planetsmith would only check it against itself.
	/// </summary>
	public static void Check(World generated, WorldReport worldReport, string folderPath, SeasonOwner seasons)
	{
		// Remember the world as generated
		// The climate fields are held by reference: loading puts new arrays in the cache
		// rather than writing into these.
		RoundTripReport report = new() { isChecked = true };
		worldReport.roundTrip = report;
		TileSnapshot before = new(generated.grid.Surface.Tiles);
		float[]?[] climateBefore = ClimateFields();
		float tileWidthBefore = PlanetsmithClimateCache.TileScale.Width;
		bool wasFollowingPlanetsmith = PlanetsmithSeasons.IsActive;
		float[] swingsBefore = SeasonalSwings(generated.grid.Surface.Tiles);
		
		// Save and load it, timing both
		Stopwatch timer = Stopwatch.StartNew();
		string path = Path.Combine(folderPath, SAVE_FILE);
		Save(generated, path);
		World loaded = Load(path);
		timer.Stop();
		report.seconds = (float)timer.Elapsed.TotalSeconds;
		
		// Compare what came back
		CompareTiles(before, loaded.grid.Surface.Tiles, report);
		CompareClimate(climateBefore, tileWidthBefore, report);
		CompareSeasons(wasFollowingPlanetsmith, swingsBefore, loaded.grid.Surface.Tiles, report);
		CheckRouteCosts(loaded.grid.Surface.Tiles, report);
		AddonCheck.CheckWorld("in a save");
		WorldReloaded?.Invoke(loaded, worldReport);
		
		// Load it again as a save from 1.2.2 or older
		// Players keep loading those, so they have to load without errors, leave the map
		// modes that need the fields unavailable rather than showing stale data, and keep
		// the seasons the colony was settled with.
		string oldPath = Path.Combine(folderPath, OLD_SAVE_FILE);
		WriteSaveWithout(path, oldPath, CLIMATE_NODE, SEASONS_NODE, UNCLAIMED_SEASONS_NODE, ADDONS_NODE);
		Load(oldPath);
		AddonCheck.CheckWorldWithoutSettings("in a save from before the addon");
		report.oldSaveChecked = true;
		report.oldSaveHasNoClimate = !PlanetsmithClimateCache.IsValid;
		report.oldSaveSeasonsFollowPlanetsmith = PlanetsmithSeasons.IsActive;
		
		// Load it again with the climate fields but no seasons mark
		// Saves from between the two have everything the seasons are built from, so only the
		// missing mark keeps their year as it was.
		string unmarkedPath = Path.Combine(folderPath, UNMARKED_SAVE_FILE);
		WriteSaveWithout(path, unmarkedPath, SEASONS_NODE, UNCLAIMED_SEASONS_NODE);
		Load(unmarkedPath);
		report.unmarkedSaveChecked = true;
		report.unmarkedSaveHasClimate = PlanetsmithClimateCache.IsValid;
		report.unmarkedSaveSeasonsFollowPlanetsmith = PlanetsmithSeasons.IsActive;
		
		// Work out which seasons a world from 2.1.0 or older was played with
		// Where two other mods leave the seasons to each other, those versions left them to the
		// game. Everywhere else nothing may change.
		bool wasFollowingInOlderVersions = wasFollowingPlanetsmith && seasons == SeasonOwner.Planetsmith;
		
		// Load it again without the storm track, as a save from 1.3.0
		// Its belts ran straight, so the wind map mode has to show them that way. The whole
		// save is loaded first, which puts this world's bent ones back in the cache, so a
		// track left over from the last world would show. Its distances were counted in its own
		// tiles, so it has to come back with ordinary ones whatever its size.
		string tracklessPath = Path.Combine(folderPath, TRACKLESS_SAVE_FILE);
		WriteSaveWithout(path, tracklessPath, TRACKLESS_NODES);
		Load(path);
		Load(tracklessPath);
		report.tracklessSaveChecked = true;
		report.tracklessSaveHasClimate = PlanetsmithClimateCache.IsValid && PlanetsmithClimateCache.TileScale.Width == TileScale.NORMAL.Width && PlanetsmithSeasons.IsActive == wasFollowingInOlderVersions;
		report.tracklessSaveHasStraightBelts = PlanetsmithClimateCache.StormTrack == StormTrack.STRAIGHT;
		
		// Load it again with only the second seasons mark taken out, as a save from 2.1.0
		string unclaimedPath = Path.Combine(folderPath, UNCLAIMED_SAVE_FILE);
		WriteSaveWithout(path, unclaimedPath, UNCLAIMED_SEASONS_NODE);
		Load(unclaimedPath);
		report.unclaimedSaveChecked = true;
		report.unclaimedSaveKeepsItsSeasons = PlanetsmithClimateCache.IsValid && PlanetsmithSeasons.IsActive == wasFollowingInOlderVersions;
	}
}
