// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (C) 2026 aspctt

//// Dependencies

using System.Collections.Generic;
using RimWorld.Planet;
using Verse;
using Planetsmith.Generation;
using Planetsmith.Overlay;

namespace Planetsmith.UI;

/// <summary>
/// Planetsmith's own lines in the game's Terrain tab: what it worked out about the selected
/// tile that the game does not show, so a player can see why the tile got its biome without
/// going through the map modes one by one. The winter low and summer high are left out
/// because the game's own temperature line already has both.
///
/// Like the map modes, the climate zone and the waterlogging work on any world, and the
/// rest need the climate fields Planetsmith keeps in the save.
/// </summary>
public static class TileClimateReadout
{
	//// Types
	
	/// <summary>A line of the readout and the explanation shown when the mouse is on it.</summary>
	private readonly struct Line
	{
		public readonly string Label;
		public readonly string Value;
		public readonly string Tooltip;
		
		public Line(string label, string value, string tooltip)
		{
			Label = label;
			Value = value;
			Tooltip = tooltip;
		}
	}
	
	//// Constants
	
	// Effects smaller than this share are left out rather than listed as nothing.
	private const float MINIMUM_SHARE = 0.01f;
	
	//// References and State
	
	// The lines of the tile last shown. The tab is drawn several times a frame, and working
	// the climate zone out means sampling the game's year.
	private static readonly List<Line> lines = new();
	private static Tile? shownTile;
	
	//// Private Functions
	
	private static void AddLine(string key, string value)
	{
		lines.Add(new Line(key.Translate(), value, (key + "Tip").Translate()));
	}
	
	/// <summary>A tile's value in one of the climate fields, or 0 when the world has none.</summary>
	private static float FieldAt(float[]? field, int tileId)
	{
		return field != null && tileId >= 0 && tileId < field.Length ? field[tileId] : 0f;
	}
	
	private static void AddFieldLines(PlanetLayer layer, int tileId)
	{
		// Describe the water the ground gets to keep, and where it came from
		AddLine("Planetsmith_TileAridity", ClimateText.Aridity(FieldAt(PlanetsmithClimateCache.AridityIndex, tileId)));
		AddLine("Planetsmith_TileContinentality", ClimateText.Continentality(FieldAt(PlanetsmithClimateCache.Continentality, tileId)));
		AddLine("Planetsmith_TileWind", WindMapMode.Describe(layer, tileId));
		
		// Name whatever else shaped the tile
		float monsoon = FieldAt(PlanetsmithClimateCache.MonsoonStrength, tileId);
		if (monsoon >= MINIMUM_SHARE)
		{
			AddLine("Planetsmith_TileMonsoon", ClimateText.Monsoon(monsoon));
		}
		float rainShadow = FieldAt(PlanetsmithClimateCache.RainShadow, tileId);
		if (rainShadow >= MINIMUM_SHARE)
		{
			AddLine("Planetsmith_TileRainShadow", ClimateText.Percent(rainShadow));
		}
		float coastalAnomaly = FieldAt(PlanetsmithClimateCache.CoastalAnomaly, tileId);
		if (coastalAnomaly != 0f)
		{
			// The readout only says which of the two it is; how strong is the map mode's job.
			AddLine("Planetsmith_TileCoast", ClimateText.CoastalAnomaly(coastalAnomaly > 0f ? 1f : -1f));
		}
	}
	
	private static void Rebuild(PlanetTile planetTile, Tile tile)
	{
		// Describe any world's tile
		lines.Clear();
		KoppenMapMode.MeasurePlanet(planetTile.Layer);
		AddLine("Planetsmith_TileClimateZone", KoppenMapMode.LabelOf(KoppenMapMode.ClassOf(planetTile.tileId, tile)));
		if (tile.swampiness >= MINIMUM_SHARE)
		{
			AddLine("Planetsmith_TileSwampiness", ClimateText.Percent(tile.swampiness));
		}
		
		// Add what Planetsmith kept from generating it
		if (PlanetsmithClimateCache.IsValid)
		{
			AddFieldLines(planetTile.Layer, planetTile.tileId);
		}
	}
	
	//// Public API
	
	public static void Draw(Listing_Standard listing, PlanetTile planetTile, Tile tile)
	{
		// Sanity check
		if (tile.WaterCovered || !planetTile.Valid || !planetTile.Layer.IsRootSurface)
		{
			return;
		}
		
		// Describe the tile once, when it is selected
		if (shownTile != tile)
		{
			Rebuild(planetTile, tile);
			shownTile = tile;
		}
		
		// Draw the lines the way the game draws its own
		foreach (Line line in lines)
		{
			listing.LabelDouble(line.Label, line.Value, line.Tooltip);
		}
	}
}
