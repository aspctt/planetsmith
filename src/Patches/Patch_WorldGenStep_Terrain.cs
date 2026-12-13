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
	//// Private Functions
	
	/// <summary>Whether the overhaul is switched on and this is the layer it works on.</summary>
	private static bool IsWantedOn(PlanetLayer? layer)
	{
		return PlanetsmithMod.Settings is { isClimateOverhaulEnabled: true } && layer is { IsRootSurface: true };
	}
	
	/// <summary>Why this planet belongs to another mod, or null when it is Planetsmith's to build.</summary>
	private static string? ReasonToStandAside(AlienPlanet? planet)
	{
		if (planet is { IsAlien: true, OptIn: null })
		{
			return $"The Alien Worlds planet type '{planet.Name}' is not opted in to Planetsmith; leaving the planet to it.";
		}
		if (ModCompatibility.IsWorldbuilderTerrainPresetActive())
		{
			return "A Worldbuilder preset with saved terrain is loading; leaving the planet as stored.";
		}
		return null;
	}
	
	//// Event Wiring
	
	/// <summary>
	/// Readies the biomes for a new world, before vanilla asks them about its tiles. Also
	/// takes down the planet type Alien Worlds has in force, for the postfix to work from: a
	/// preview is made while the creation page stays open, so the player can pick another
	/// type before this one is done.
	/// </summary>
	[HarmonyPrefix]
	[HarmonyPriority(Priority.First)]
	public static void OnTerrainStarting(PlanetLayer layer, out AlienPlanet? __state)
	{
		// Sanity check
		// A planet that is not Planetsmith's keeps whatever the game makes of it.
		__state = null;
		if (!IsWantedOn(layer))
		{
			return;
		}
		__state = AlienWorlds.ReadActivePlanet();
		if (ReasonToStandAside(__state) != null)
		{
			return;
		}
		
		try
		{
			PlanetsmithGeneration.ForgetLastWorld();
		}
		catch (Exception exception)
		{
			Log.Error($"[Planetsmith] Could not ready the biomes for a new world, so some may not follow its seed. {exception}");
		}
	}
	
	[HarmonyPostfix]
	[HarmonyPriority(Priority.First)]
	public static void OnTerrainGenerated(PlanetLayer layer, AlienPlanet? __state)
	{
		// Sanity check
		if (!IsWantedOn(layer))
		{
			return;
		}
		
		// Stand aside for mods that own this planet
		string? reason = ReasonToStandAside(__state);
		if (reason != null)
		{
			Log.Message($"[Planetsmith] {reason}");
			return;
		}
		
		// Rebuild the climate and biomes
		try
		{
			PlanetsmithGeneration.RunPostTerrain(layer, __state);
		}
		catch (Exception exception)
		{
			Log.Error($"[Planetsmith] World generation override failed; keeping vanilla result. {exception}");
		}
	}
}
