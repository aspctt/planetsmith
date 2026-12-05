// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (C) 2026 aspctt

//// Dependencies

using System.Collections.Generic;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;
using Planetsmith.Generation;
using Planetsmith.Generation.Passes;

namespace Planetsmith.Overlay;

/// <summary>
/// The Köppen climate map mode. Each tile's months are worked out the way the game works
/// them out during play, so the classes describe the seasons a colony will actually
/// live through, whichever mod decides how strong those seasons are. On worlds that
/// follow Planetsmith's seasons that is Planetsmith's own swing; on older worlds, or
/// with Realistic Axial Tilt, it is not, and reading Planetsmith's winter and summer
/// fields directly would describe a different year from the one being played.
///
/// Works on any world. The monsoon, the only seasonal rain there is, comes from the
/// climate fields Planetsmith keeps, so a world without them is classed as if no
/// monsoon blew.
/// </summary>
public static class KoppenMapMode
{
	//// Constants
	
	// A tile needs at least this much seasonal swing (deg C) for the shape of the seasons
	// to be measured on it. Any less and rounding would swamp the shape.
	private const float MINIMUM_REFERENCE_SWING = 1f;
	
	// One colour per class, in the order KoppenClass lists them, following the scheme
	// most Köppen maps use: blues for tropical, reds and oranges for dry, greens for
	// temperate, purples and teals for continental and greys for polar.
	private static readonly Color32[] COLORS =
	{
		new(0, 0, 255, 255),
		new(0, 120, 255, 255),
		new(70, 170, 250, 255),
		new(255, 0, 0, 255),
		new(255, 150, 150, 255),
		new(245, 165, 0, 255),
		new(255, 220, 100, 255),
		new(200, 255, 80, 255),
		new(100, 255, 80, 255),
		new(50, 200, 0, 255),
		new(150, 255, 150, 255),
		new(100, 200, 100, 255),
		new(50, 150, 50, 255),
		new(0, 255, 255, 255),
		new(55, 200, 255, 255),
		new(0, 125, 125, 255),
		new(0, 70, 95, 255),
		new(170, 175, 255, 255),
		new(90, 120, 220, 255),
		new(75, 80, 180, 255),
		new(50, 0, 135, 255),
		new(178, 178, 178, 255),
		new(102, 102, 102, 255),
	};
	
	//// References and State
	
	// The game's seasonal offset in each month, per degree of a tile's swing.
	private static readonly float[] seasonShape = new float[KoppenClimate.MONTHS];
	
	// Reused for every tile, since the overlay colours hundreds of thousands of them.
	private static readonly float[] monthTemperatures = new float[KoppenClimate.MONTHS];
	
	// Which classes the planet last coloured has, for the legend.
	private static readonly bool[] isPresent = new bool[COLORS.Length];
	private static readonly List<KoppenClass> presentClasses = new();
	private static bool isPresentListStale;
	
	private static float monsoonScale;
	
	//// Private Functions
	
	/// <summary>
	/// Measures the shape of the game's year. A month's mean is the tile's annual mean
	/// plus a seasonal offset that has the same shape everywhere and is scaled by the
	/// tile's swing, which is the one thing mods such as Realistic Axial Tilt change. So
	/// the shape is read once, from the game's own monthly averages on a tile with real
	/// seasons, and every tile's months follow from its own mean and swing. Asking the
	/// game for every tile's twelve months directly would take over a thousand samples a
	/// tile.
	/// </summary>
	private static void MeasureSeasonShape(PlanetLayer layer)
	{
		// Start flat, which is right for a planet with no seasons anywhere
		for (int month = 0; month < KoppenClimate.MONTHS; month++)
		{
			seasonShape[month] = 0f;
		}
		
		// Read the shape off the first tile with seasons worth measuring
		List<Tile> tiles = layer.Tiles;
		foreach (Tile tile in tiles)
		{
			float swing = GenTemperature.SeasonalShiftAmplitudeAt(tile.tile);
			if (Mathf.Abs(swing) < MINIMUM_REFERENCE_SWING)
			{
				continue;
			}
			for (int month = 0; month < KoppenClimate.MONTHS; month++)
			{
				seasonShape[month] = (GenTemperature.AverageTemperatureAtTileForTwelfth(tile.tile, (Twelfth)month) - tile.temperature) / swing;
			}
			return;
		}
	}
	
	/// <summary>The rain a tile's monsoon brings, or nothing when the world has no climate fields.</summary>
	private static float MonsoonRainfallAt(int tileIndex)
	{
		float[]? strength = PlanetsmithClimateCache.MonsoonStrength;
		if (!PlanetsmithClimateCache.IsValid || strength == null || tileIndex < 0 || tileIndex >= strength.Length)
		{
			return 0f;
		}
		// The same sum MonsoonPass adds. It is written out there rather than shared, since
		// moving it into a method changed how the game's runtime rounds it and with that
		// the exact rainfall of every monsoon tile.
		return MonsoonPass.MONSOON_RAINFALL * strength[tileIndex] * monsoonScale;
	}
	
	//// Public API
	
	/// <summary>Gets ready to colour a planet, and forgets the classes of the last one.</summary>
	public static void BeginBuild(PlanetLayer layer)
	{
		MeasureSeasonShape(layer);
		monsoonScale = PlanetsmithWorldParameters.Active.tuning.monsoonStrength;
		for (int index = 0; index < isPresent.Length; index++)
		{
			isPresent[index] = false;
		}
		isPresentListStale = true;
	}
	
	/// <summary>
	/// A land tile's climate class, once BeginBuild has measured the planet's seasons.
	/// Also read by the test runner, which reports how much land each class covers.
	/// </summary>
	public static KoppenClass ClassOf(int tileIndex, Tile tile)
	{
		// Work out the tile's months
		float swing = GenTemperature.SeasonalShiftAmplitudeAt(tile.tile);
		for (int month = 0; month < KoppenClimate.MONTHS; month++)
		{
			monthTemperatures[month] = tile.temperature + swing * seasonShape[month];
		}
		
		// Classify it, and note the class for the legend
		KoppenClass koppenClass = KoppenClimate.Classify(KoppenClimate.Summarize(monthTemperatures, tile.rainfall, MonsoonRainfallAt(tileIndex)));
		if (!isPresent[(int)koppenClass])
		{
			isPresent[(int)koppenClass] = true;
			isPresentListStale = true;
		}
		return koppenClass;
	}
	
	/// <summary>A land tile's colour. Water has no climate class and is left to the caller.</summary>
	public static Color32 ColorFor(int tileIndex, Tile tile)
	{
		return COLORS[(int)ClassOf(tileIndex, tile)];
	}
	
	/// <summary>The classes on the planet last coloured, tropical first and polar last.</summary>
	public static List<KoppenClass> PresentClasses()
	{
		// Sanity check
		if (!isPresentListStale)
		{
			return presentClasses;
		}
		
		// Rebuild the list in the order the classes are declared
		presentClasses.Clear();
		for (int index = 0; index < isPresent.Length; index++)
		{
			if (isPresent[index])
			{
				presentClasses.Add((KoppenClass)index);
			}
		}
		isPresentListStale = false;
		return presentClasses;
	}
	
	public static Color ColorOf(KoppenClass koppenClass)
	{
		return COLORS[(int)koppenClass];
	}
	
	/// <summary>The class's code and its name, as the legend shows them.</summary>
	public static string LabelOf(KoppenClass koppenClass)
	{
		return "Planetsmith_KoppenClassLabel".Translate(koppenClass.ToString(), ("Planetsmith_Koppen" + koppenClass).Translate());
	}
}
