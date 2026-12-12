// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (C) 2026 aspctt

//// Dependencies

using System.Collections.Generic;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Planetsmith.Generation;
using Verse;

namespace Planetsmith.Overlay;

/// <summary>
/// The biome map mode: the biomes the planet already shows, in flat colours bright enough
/// to tell apart at a glance. The game draws its biomes in natural ground colours, so
/// tundra, boreal forest and bog all run together from orbit.
///
/// The game's own biomes keep the same colour on every planet. Biomes from other mods are
/// each given whichever spare colour stands out most from the ones already on the planet,
/// the most common first, so the colours that cover the most ground clash the least.
/// </summary>
public static class BiomeMapMode
{
	//// Constants
	
	// Colours of the game's own biomes, by def name. Warm for dry ground, green for forest,
	// blue and white for the cold, purple for wetlands and loud reds for the odd ones out.
	private static readonly Dictionary<string, Color32> GAME_BIOME_COLORS = new()
	{
		["IceSheet"] = new Color32(245, 250, 255, 255),
		["GlacialPlain"] = new Color32(150, 220, 255, 255),
		["Tundra"] = new Color32(90, 170, 225, 255),
		["BorealForest"] = new Color32(0, 120, 135, 255),
		["ColdBog"] = new Color32(95, 80, 200, 255),
		["TemperateForest"] = new Color32(60, 190, 70, 255),
		["TemperateSwamp"] = new Color32(150, 90, 220, 255),
		["TropicalRainforest"] = new Color32(0, 105, 30, 255),
		["TropicalSwamp"] = new Color32(100, 20, 130, 255),
		["Grasslands"] = new Color32(185, 240, 60, 255),
		["AridShrubland"] = new Color32(190, 160, 50, 255),
		["Desert"] = new Color32(255, 215, 95, 255),
		["ExtremeDesert"] = new Color32(255, 140, 30, 255),
		["Scarlands"] = new Color32(130, 70, 45, 255),
		["LavaField"] = new Color32(225, 30, 30, 255),
		["Glowforest"] = new Color32(255, 70, 200, 255),
	};
	
	// The spare colours biomes from other mods are given: hues all the way round the wheel,
	// each bright, pale and dark.
	private const int SPARE_HUES = 18;
	private static readonly Vector2[] SPARE_TONES =
	{
		new(0.95f, 1f),
		new(0.45f, 1f),
		new(0.9f, 0.55f),
	};
	
	//// References and State
	
	private static readonly Dictionary<BiomeDef, Color32> colors = new();
	private static BiomeShares? shares;
	
	//// Private Functions
	
	/// <summary>
	/// How far apart two colours look, as a squared distance. Green counts for most and blue
	/// for least, close to how the eye weighs them.
	/// </summary>
	private static float ColorDistance(Color32 first, Color32 second)
	{
		float red = first.r - second.r;
		float green = first.g - second.g;
		float blue = first.b - second.b;
		return 3f * red * red + 4f * green * green + 2f * blue * blue;
	}
	
	/// <summary>How far a colour stands from the nearest one already on the planet.</summary>
	private static float DistanceFromUsed(Color32 color)
	{
		float nearest = float.MaxValue;
		foreach (Color32 used in colors.Values)
		{
			nearest = Mathf.Min(nearest, ColorDistance(color, used));
		}
		return nearest;
	}
	
	/// <summary>The spare colour that stands out most from those already on the planet.</summary>
	private static Color32 PickSpareColor()
	{
		Color32 best = default;
		float bestDistance = -1f;
		for (int hue = 0; hue < SPARE_HUES; hue++)
		{
			foreach (Vector2 tone in SPARE_TONES)
			{
				// A share of whole steps round the wheel, so one side becomes a float to keep
				// the division from rounding down to nothing.
				Color32 color = Color.HSVToRGB((float)hue / SPARE_HUES, tone.x, tone.y);
				float distance = DistanceFromUsed(color);
				if (distance > bestDistance)
				{
					best = color;
					bestDistance = distance;
				}
			}
		}
		return best;
	}
	
	//// Public API
	
	/// <summary>Gives every biome on the planet its colour.</summary>
	public static void BeginBuild(PlanetLayer layer)
	{
		// Colour the game's own biomes first, so no other is given one of theirs
		shares = BiomeShares.Measure(layer);
		colors.Clear();
		foreach (BiomeShares.Entry entry in shares.Ranked)
		{
			if (GAME_BIOME_COLORS.TryGetValue(entry.Biome.defName, out Color32 color))
			{
				colors[entry.Biome] = color;
			}
		}
		
		// Give the rest what stands out
		foreach (BiomeShares.Entry entry in shares.Ranked)
		{
			if (!colors.ContainsKey(entry.Biome))
			{
				colors[entry.Biome] = PickSpareColor();
			}
		}
	}
	
	/// <summary>A land tile's colour. Water is left to the caller.</summary>
	public static Color32 ColorFor(Tile tile)
	{
		return colors.GetValueOrDefault(tile.PrimaryBiome);
	}
	
	/// <summary>Adds a legend row per biome on the land, the most common first, with its share of it.</summary>
	public static void AddLegendRows(List<LegendRow> rows)
	{
		// Sanity check
		if (shares == null)
		{
			return;
		}
		foreach (BiomeShares.Entry entry in shares.Ranked)
		{
			rows.Add(new LegendRow(colors[entry.Biome], "Planetsmith_BiomeAndShare".Translate(entry.Biome.LabelCap, ClimateText.Share(shares.ShareOf(entry.Biome)))));
		}
	}
}
