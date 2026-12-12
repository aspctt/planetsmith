// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (C) 2026 aspctt

//// Dependencies

using HarmonyLib;
using RimWorld.Planet;
using Verse;
using Planetsmith.UI;

namespace Planetsmith.Patches;

/// <summary>
/// Adds Planetsmith's lines to the Terrain tab, right after the game's own temperature and
/// rainfall, which is what they explain.
/// </summary>
[HarmonyPatch(typeof(WITab_Terrain), "ListTemperatureDetails")]
public static class Patch_WITab_Terrain_ListTemperatureDetails
{
	//// Event Wiring
	
	[HarmonyPostfix]
	public static void OnTemperatureDetailsListed(Listing_Standard listing, PlanetTile tile, Tile ws)
	{
		TileClimateReadout.Draw(listing, tile, ws);
	}
}
