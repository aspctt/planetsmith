// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (C) 2026 aspctt

//// Dependencies

using HarmonyLib;
using RimWorld;

namespace Planetsmith.Patches;

/// <summary>
/// When the creation page opens afresh, start from the mod-wide defaults so a new planet is not
/// silently shaped by whatever the previous one used. Going back to it from the landing site
/// page opens the same page again, and the game keeps its own settings there, so these stay too.
/// </summary>
[HarmonyPatch(typeof(Page_CreateWorldParams), nameof(Page_CreateWorldParams.PreOpen))]
public static class Patch_Page_CreateWorldParams_PreOpen
{
	//// Event Wiring
	
	/// <summary>Notes whether the page had been set up before, which its own PreOpen is about to change.</summary>
	[HarmonyPrefix]
	public static void OnPreOpening(bool ___initialized, out bool __state)
	{
		__state = ___initialized;
	}
	
	[HarmonyPostfix]
	public static void OnPreOpen(bool __state)
	{
		// Sanity check
		if (__state)
		{
			return;
		}
		
		PlanetsmithWorldParameters.ResetToDefaults();
	}
}
