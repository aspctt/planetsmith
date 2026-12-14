// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (C) 2026 aspctt

//// Dependencies

using System.Collections.Generic;
using RimWorld.Planet;
using UnityEngine;
using Verse;
using Planetsmith.Addons;
using Planetsmith.Generation;

namespace Planetsmith.Overlay;

/// <summary>
/// Which map mode the planet is shown in, the colours each one uses and the legend that
/// explains them. Switching mode marks the climate draw layer dirty so it regenerates on
/// the next frame.
/// </summary>
public static class PlanetsmithOverlay
{
	//// Constants
	
	// The sea, in the modes that only describe land. The draw layer gives every tile the
	// same opacity whatever colour it is handed, so nothing here can let the planet show
	// through. A dark sheet over the water reads as sea and keeps the coastline sharp
	// against the land's colours.
	private static readonly Color32 SEA = new(0, 0, 0, 255);
	
	// A tile the current mode has no value for. Only reached when a mode's data is
	// missing, which the map mode menu already greys out, or for a mode not listed here.
	private static readonly Color32 NO_DATA = new(0, 0, 0, 255);
	
	// Cold -> hot, in degrees Celsius.
	private static readonly ColorScale TEMPERATURE_SCALE = new(
		ClimateText.Temperature,
		new ColorScale.Stop(-50f, new Color(0.10f, 0.10f, 0.55f)),
		new ColorScale.Stop(-20f, new Color(0.00f, 0.55f, 0.90f)),
		new ColorScale.Stop(0f, new Color(0.20f, 0.80f, 0.65f)),
		new ColorScale.Stop(15f, new Color(0.45f, 0.85f, 0.25f)),
		new ColorScale.Stop(30f, new Color(0.95f, 0.85f, 0.10f)),
		new ColorScale.Stop(45f, new Color(0.90f, 0.20f, 0.10f))
	);
	
	// Arid -> wet, in mm/year.
	private static readonly ColorScale RAINFALL_SCALE = new(
		ClimateText.Rainfall,
		new ColorScale.Stop(0f, new Color(0.85f, 0.75f, 0.45f)),
		new ColorScale.Stop(400f, new Color(0.90f, 0.80f, 0.30f)),
		new ColorScale.Stop(1000f, new Color(0.55f, 0.80f, 0.30f)),
		new ColorScale.Stop(2000f, new Color(0.10f, 0.60f, 0.30f)),
		new ColorScale.Stop(3500f, new Color(0.10f, 0.50f, 0.70f)),
		new ColorScale.Stop(5000f, new Color(0.10f, 0.20f, 0.80f))
	);
	
	// Dry -> waterlogged, swampiness 0..1.
	private static readonly ColorScale SWAMPINESS_SCALE = new(
		ClimateText.Percent,
		new ColorScale.Stop(0f, new Color(0.80f, 0.72f, 0.50f)),
		new ColorScale.Stop(0.5f, new Color(0.55f, 0.65f, 0.35f)),
		new ColorScale.Stop(0.75f, new Color(0.25f, 0.50f, 0.35f)),
		new ColorScale.Stop(1f, new Color(0.10f, 0.35f, 0.40f))
	);
	
	// Cold upwelling (-1) -> none (0) -> mild maritime (+1). Grey marks tiles the
	// ocean-current pass left alone, so the affected coasts stand out on their own.
	private static readonly ColorScale COASTAL_ANOMALY_SCALE = new(
		ClimateText.CoastalAnomaly,
		new ColorScale.Stop(-1f, new Color(0.75f, 0.25f, 0.15f)),
		new ColorScale.Stop(-0.05f, new Color(0.90f, 0.70f, 0.55f)),
		new ColorScale.Stop(0f, new Color(0.28f, 0.28f, 0.30f)),
		new ColorScale.Stop(0.05f, new Color(0.55f, 0.85f, 0.75f)),
		new ColorScale.Stop(1f, new Color(0.10f, 0.45f, 0.85f))
	);
	
	// Effective moisture, on the standard aridity bands: hyper-arid, arid, semi-arid,
	// dry sub-humid, then humid.
	private static readonly ColorScale ARIDITY_SCALE = new(
		ClimateText.Aridity,
		new ColorScale.Stop(0f, new Color(0.75f, 0.35f, 0.20f)),
		new ColorScale.Stop(0.2f, new Color(0.90f, 0.75f, 0.35f)),
		new ColorScale.Stop(0.5f, new Color(0.80f, 0.85f, 0.35f)),
		new ColorScale.Stop(0.65f, new Color(0.45f, 0.80f, 0.35f)),
		new ColorScale.Stop(1.5f, new Color(0.15f, 0.55f, 0.35f)),
		new ColorScale.Stop(3f, new Color(0.10f, 0.35f, 0.65f))
	);
	
	// No monsoon (grey) through to a drenching one. Grey marks tiles the seasonal
	// rains never reach, so the monsoon belt stands out on its own.
	private static readonly ColorScale MONSOON_SCALE = new(
		ClimateText.Monsoon,
		new ColorScale.Stop(0f, new Color(0.28f, 0.28f, 0.30f)),
		new ColorScale.Stop(0.05f, new Color(0.70f, 0.75f, 0.45f)),
		new ColorScale.Stop(0.4f, new Color(0.35f, 0.70f, 0.45f)),
		new ColorScale.Stop(0.7f, new Color(0.15f, 0.55f, 0.70f)),
		new ColorScale.Stop(1f, new Color(0.35f, 0.20f, 0.75f))
	);
	
	// Ridges (dry, pale) through to the valleys whole watersheds drain along.
	private static readonly ColorScale DRAINAGE_SCALE = new(
		ClimateText.Drainage,
		new ColorScale.Stop(0f, new Color(0.82f, 0.78f, 0.62f)),
		new ColorScale.Stop(0.35f, new Color(0.55f, 0.72f, 0.45f)),
		new ColorScale.Stop(0.6f, new Color(0.25f, 0.60f, 0.60f)),
		new ColorScale.Stop(0.8f, new Color(0.12f, 0.40f, 0.80f)),
		new ColorScale.Stop(1f, new Color(0.05f, 0.15f, 0.55f))
	);
	
	// Air that arrived with all its water (grey) through to air wrung out crossing the
	// peaks. Grey marks tiles no mountain upwind has taken anything from, so a range's
	// reach downwind stands out on its own rather than blending into the dry country
	// it happens to sit in.
	private static readonly ColorScale RAIN_SHADOW_SCALE = new(
		ClimateText.Percent,
		new ColorScale.Stop(0f, new Color(0.28f, 0.28f, 0.30f)),
		new ColorScale.Stop(0.05f, new Color(0.55f, 0.70f, 0.50f)),
		new ColorScale.Stop(0.35f, new Color(0.85f, 0.80f, 0.40f)),
		new ColorScale.Stop(0.65f, new Color(0.85f, 0.55f, 0.25f)),
		new ColorScale.Stop(1f, new Color(0.65f, 0.20f, 0.15f))
	);
	
	// Maritime -> continental, continentality 0..1.
	private static readonly ColorScale CONTINENTALITY_SCALE = new(
		ClimateText.Continentality,
		new ColorScale.Stop(0f, new Color(0.20f, 0.60f, 0.75f)),
		new ColorScale.Stop(0.5f, new Color(0.85f, 0.80f, 0.50f)),
		new ColorScale.Stop(1f, new Color(0.70f, 0.35f, 0.20f))
	);
	
	//// References and State
	
	public static OverlayMode Mode { get; private set; } = OverlayMode.None;
	
	/// <summary>The addon's map mode on show, or null in any of Planetsmith's own.</summary>
	public static AddonMapMode? AddonMode { get; private set; }
	
	// The legend for the mode and temperature unit it was last asked for in, until the
	// planet is coloured again.
	private static readonly List<LegendRow> legend = new();
	private static TemperatureDisplayMode legendUnit;
	private static bool isLegendStale = true;
	
	//// Private Functions
	
	/// <summary>The colour scale a mode shades with, or null for one with colours of its own kind.</summary>
	private static ColorScale? ScaleOf(OverlayMode mode)
	{
		return mode switch
		{
			OverlayMode.Temperature or OverlayMode.WinterTemperature => TEMPERATURE_SCALE,
			OverlayMode.Rainfall => RAINFALL_SCALE,
			OverlayMode.Swampiness => SWAMPINESS_SCALE,
			OverlayMode.Continentality => CONTINENTALITY_SCALE,
			OverlayMode.OceanCurrents => COASTAL_ANOMALY_SCALE,
			OverlayMode.Aridity => ARIDITY_SCALE,
			OverlayMode.Monsoon => MONSOON_SCALE,
			OverlayMode.Drainage => DRAINAGE_SCALE,
			OverlayMode.RainShadow => RAIN_SHADOW_SCALE,
			_ => null,
		};
	}
	
	/// <summary>A tile's colour from one of the fields only kept for the last generated world.</summary>
	private static Color32 CachedColor(ColorScale scale, float[]? field, int tileIndex)
	{
		if (!PlanetsmithClimateCache.IsValid || field == null || tileIndex < 0 || tileIndex >= field.Length)
		{
			return NO_DATA;
		}
		return scale.ColorAt(field[tileIndex]);
	}
	
	private static void Show(OverlayMode mode, AddonMapMode? addonMode)
	{
		Mode = mode;
		AddonMode = addonMode;
		isLegendStale = true;
		World world = Find.World;
		PlanetLayer? surface = Find.WorldGrid?.Surface;
		if (world?.renderer != null && surface != null)
		{
			world.renderer.SetDirty<WorldDrawLayer_PlanetsmithClimate>(surface);
		}
	}
	
	//// Public API
	
	/// <summary>Shows the planet in one of Planetsmith's own modes.</summary>
	public static void SetMode(OverlayMode mode)
	{
		Show(mode, null);
	}
	
	/// <summary>Shows the planet in a mode of an addon's.</summary>
	public static void SetMode(AddonMapMode mode)
	{
		Show(OverlayMode.Addon, mode);
	}
	
	/// <summary>Player-facing name for a map mode.</summary>
	public static string Label(OverlayMode mode)
	{
		switch (mode)
		{
			case OverlayMode.Temperature: return "Planetsmith_MapModeTemperature".Translate();
			case OverlayMode.Rainfall: return "Planetsmith_MapModeRainfall".Translate();
			case OverlayMode.Swampiness: return "Planetsmith_MapModeSwampiness".Translate();
			case OverlayMode.Continentality: return "Planetsmith_MapModeContinentality".Translate();
			case OverlayMode.WinterTemperature: return "Planetsmith_MapModeWinterTemperature".Translate();
			case OverlayMode.OceanCurrents: return "Planetsmith_MapModeOceanCurrents".Translate();
			case OverlayMode.Aridity: return "Planetsmith_MapModeAridity".Translate();
			case OverlayMode.Monsoon: return "Planetsmith_MapModeMonsoon".Translate();
			case OverlayMode.Drainage: return "Planetsmith_MapModeDrainage".Translate();
			case OverlayMode.RainShadow: return "Planetsmith_MapModeRainShadow".Translate();
			case OverlayMode.Koppen: return "Planetsmith_MapModeKoppen".Translate();
			case OverlayMode.Biomes: return "Planetsmith_MapModeBiomes".Translate();
			case OverlayMode.Wind: return "Planetsmith_MapModeWind".Translate();
			case OverlayMode.Addon when AddonMode != null: return AddonMode.Label;
			default: return "Planetsmith_MapModeOff".Translate();
		}
	}
	
	/// <summary>Whether a mode shows a layer worked out only while generating, which saves from 1.2.2 or older lack.</summary>
	public static bool IsBuiltDuringGeneration(OverlayMode mode)
	{
		return mode is OverlayMode.Continentality or OverlayMode.WinterTemperature or OverlayMode.OceanCurrents or OverlayMode.Aridity or OverlayMode.Monsoon or OverlayMode.Drainage or OverlayMode.RainShadow or OverlayMode.Wind;
	}
	
	/// <summary>Gets the current mode ready to colour a planet, before its tiles are asked for.</summary>
	public static void BeginBuild(PlanetLayer layer)
	{
		switch (Mode)
		{
			case OverlayMode.Koppen:
				KoppenMapMode.BeginBuild(layer);
				break;
			case OverlayMode.Biomes:
				BiomeMapMode.BeginBuild(layer);
				break;
			case OverlayMode.Addon:
				AddonMode?.BeginBuild(layer);
				break;
		}
	}
	
	/// <summary>
	/// Notes that the planet has its colours. Some legends only list what the planet turned
	/// out to have, so the one worked out before this says nothing yet.
	/// </summary>
	public static void EndBuild()
	{
		isLegendStale = true;
	}
	
	/// <summary>What the current mode's colours stand for, top to bottom, or nothing to explain.</summary>
	public static List<LegendRow> Legend()
	{
		// Reuse it while it still holds
		// Drawn several times a frame, and every row is translated text. The player can
		// change the temperature unit at any time, so it is checked rather than waited for.
		if (!isLegendStale && legendUnit == Prefs.TemperatureMode)
		{
			return legend;
		}
		legend.Clear();
		legendUnit = Prefs.TemperatureMode;
		isLegendStale = false;
		
		// List the mode's colours
		switch (Mode)
		{
			case OverlayMode.Koppen:
				KoppenMapMode.AddLegendRows(legend);
				break;
			case OverlayMode.Biomes:
				BiomeMapMode.AddLegendRows(legend);
				break;
			case OverlayMode.Wind:
				WindMapMode.AddLegendRows(legend);
				break;
			case OverlayMode.Addon:
				AddonMode?.AddLegendRows(legend);
				break;
			default:
				ScaleOf(Mode)?.AddLegendRows(legend);
				break;
		}
		return legend;
	}
	
	public static Color32 ColorFor(PlanetLayer layer, int tileIndex, Tile tile)
	{
		switch (Mode)
		{
			case OverlayMode.Temperature:
				return TEMPERATURE_SCALE.ColorAt(tile.temperature);
			case OverlayMode.Rainfall:
				return RAINFALL_SCALE.ColorAt(tile.rainfall);
			case OverlayMode.Swampiness:
				return SWAMPINESS_SCALE.ColorAt(tile.swampiness);
			case OverlayMode.Continentality:
				return CachedColor(CONTINENTALITY_SCALE, PlanetsmithClimateCache.Continentality, tileIndex);
			case OverlayMode.WinterTemperature:
				return CachedColor(TEMPERATURE_SCALE, PlanetsmithClimateCache.WinterMinimumTemperature, tileIndex);
			case OverlayMode.OceanCurrents:
				return CachedColor(COASTAL_ANOMALY_SCALE, PlanetsmithClimateCache.CoastalAnomaly, tileIndex);
			case OverlayMode.Aridity:
				return CachedColor(ARIDITY_SCALE, PlanetsmithClimateCache.AridityIndex, tileIndex);
			case OverlayMode.Monsoon:
				return CachedColor(MONSOON_SCALE, PlanetsmithClimateCache.MonsoonStrength, tileIndex);
			case OverlayMode.RainShadow:
				// The sea is where air refills rather than anywhere a shadow falls, so it is
				// drawn as plain sea: the shadows then read against a coastline, which is what
				// tells you whether one has any room left to fade in.
				return tile.WaterCovered ? SEA : CachedColor(RAIN_SHADOW_SCALE, PlanetsmithClimateCache.RainShadow, tileIndex);
			case OverlayMode.Drainage:
				// Water carries no runoff of its own, and shading it would make the sea look
				// like the driest ground there is. Drawn as plain sea, so the drainage
				// networks read against a real coastline.
				return tile.WaterCovered ? SEA : CachedColor(DRAINAGE_SCALE, PlanetsmithClimateCache.FlowAccumulation, tileIndex);
			case OverlayMode.Koppen:
				// Climate classes describe land, so the sea is left out like the modes above.
				return tile.WaterCovered ? SEA : KoppenMapMode.ColorFor(tileIndex, tile);
			case OverlayMode.Biomes:
				// The shares in its legend are of the land, so the sea is left out here too.
				return tile.WaterCovered ? SEA : BiomeMapMode.ColorFor(tile);
			case OverlayMode.Wind:
				return WindMapMode.ColorFor(layer, tileIndex, tile);
			case OverlayMode.Addon:
				return AddonMode?.ColorFor(tileIndex, tile) ?? SEA;
			default:
				return NO_DATA;
		}
	}
}
