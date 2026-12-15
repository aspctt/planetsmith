// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (C) 2026 aspctt

//// Dependencies

using System;
using System.Collections.Generic;
using System.Reflection;
using RimWorld;
using Verse;

namespace Planetsmith.TestRunner;

/// <summary>
/// Sets how far technology has come on the next world where World Tech Level is there to limit
/// it, as its slider on the world creation page does.
/// </summary>
public static class TechLevelChoice
{
	//// Constants
	
	/// <summary>What the slider starts at, which limits nothing.</summary>
	public const TechLevel DEFAULT_LEVEL = TechLevel.Archotech;
	
	//// References and State
	
	private static readonly PropertyInfo? currentLevel = GenTypes.GetTypeInAnyAssembly("WorldTechLevel.WorldTechLevel")?.GetProperty("Current", BindingFlags.Public | BindingFlags.Static);
	
	// What the mod does once its slider was moved: it takes the factions ahead of their time off
	// the page's list, and the pollution with them.
	private static readonly MethodInfo? applyChanges = GenTypes.GetTypeInAnyAssembly("WorldTechLevel.Patches.Patch_Page_CreateWorldParams")?.GetMethod("ApplyChanges", BindingFlags.NonPublic | BindingFlags.Static);
	
	//// Public API
	
	/// <summary>
	/// Makes a tech level the next world's, and takes the factions above it off the list. Throws when
	/// a job asks for one and there is no slider to set, which would otherwise test an ordinary
	/// world and pass.
	/// </summary>
	public static void Choose(TechLevel level, List<FactionDef> factions)
	{
		// Sanity checks
		if (level == DEFAULT_LEVEL)
		{
			return;
		}
		if (currentLevel == null || applyChanges == null)
		{
			throw new InvalidOperationException($"The tech level {level} needs World Tech Level, and its slider was not found in this job's mod list.");
		}
		
		currentLevel.SetValue(null, level);
		applyChanges.Invoke(null, new object[] { factions, 0f });
	}
}
