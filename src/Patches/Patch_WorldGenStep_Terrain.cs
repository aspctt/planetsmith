// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (C) 2026 aspctt

//// Dependencies

using System;
using HarmonyLib;
using RimWorld.Planet;
using Verse;
using Planetsmith.Compatibility;
using Planetsmith.Generation;

namespace Planetsmith.Patches;

/// <summary>
/// After vanilla builds the surface terrain, hand the layer to Planetsmith so it
/// can re-derive climate and biomes. Runs only on the root surface layer and
/// only when the overhaul is enabled; any failure is logged and vanilla's
/// already-generated result is left untouched.
///
/// Deliberately first among the postfixes on this method. Other mods hook the same
/// point to derive data from the finished tiles, most notably Geological Landforms,
/// which walks the map comparing neighbouring biomes to work out where one gives way
/// to another. Anything like that has to see Planetsmith's biomes rather than
/// vanilla's, or it caches conclusions this pass is about to invalidate.
/// </summary>
[HarmonyPatch(typeof(WorldGenStep_Terrain), nameof(WorldGenStep_Terrain.GenerateFresh))]
public static class Patch_WorldGenStep_Terrain
{
	//// Event Wiring
	
	[HarmonyPostfix]
	[HarmonyPriority(Priority.First)]
	public static void OnTerrainGenerated(PlanetLayer layer)
	{
		// Sanity check
		PlanetsmithSettings? settings = PlanetsmithMod.Settings;
		if (settings == null || !settings.isClimateOverhaulEnabled)
		{
			return;
		}
		if (layer == null || !layer.IsRootSurface)
		{
			return;
		}
		
		// Stand aside for mods that own this planet
		if (ModCompatibility.IsAlienWorldsCustomPlanetActive())
		{
			Log.Message("[Planetsmith] An AlienWorlds planet type is active; deferring climate overhaul to it.");
			return;
		}
		if (ModCompatibility.IsWorldbuilderTerrainPresetActive())
		{
			Log.Message("[Planetsmith] A Worldbuilder preset with saved terrain is loading; leaving the planet as stored.");
			return;
		}
		
		// Rebuild the climate and biomes
		try
		{
			PlanetsmithGeneration.RunPostTerrain(layer);
		}
		catch (Exception exception)
		{
			Log.Error($"[Planetsmith] World generation override failed; keeping vanilla result. {exception}");
		}
	}
}
