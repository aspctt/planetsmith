// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (C) 2026 aspctt

//// Dependencies

using HarmonyLib;
using RimWorld.Planet;
using Verse;
using Planetsmith.Generation;

namespace Planetsmith.Patches;

/// <summary>
/// Hands the game Planetsmith's seasonal swing on worlds that follow it. Every seasonal
/// temperature the game works out, from a map's weather to a caravan's route and the
/// growing season shown on the world map, goes through this one method, so this is the
/// only place the seasons need changing.
///
/// A postfix that replaces the result rather than a prefix that skips the method, so
/// other mods patching the same method still run. Worldbuilder is one: its own postfix
/// is set to run first, so this one comes after it and has the final say. Its tilt slider
/// never reaches play in its current version, which leaves its result the game's own
/// seasons, so nothing it means to do is lost.
/// </summary>
[HarmonyPatch(typeof(GenTemperature), nameof(GenTemperature.SeasonalShiftAmplitudeAt))]
public static class Patch_GenTemperature_SeasonalShiftAmplitudeAt
{
	//// Event Wiring
	
	[HarmonyPostfix]
	public static void OnSeasonalShiftAmplitude(PlanetTile tile, ref float __result)
	{
		if (PlanetsmithSeasons.TryGetSwing(tile, out float swing))
		{
			__result = swing;
		}
	}
}
