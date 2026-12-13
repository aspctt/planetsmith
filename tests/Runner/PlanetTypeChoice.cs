// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (C) 2026 aspctt

//// Dependencies

using System;
using System.Collections.Generic;
using System.Reflection;
using RimWorld;
using Verse;
using Planetsmith.Compatibility;

namespace Planetsmith.TestRunner;

/// <summary>
/// Picks the Alien Worlds planet type a world is made as, the way a player does: in the
/// framework's mod settings, or, with Worldbuilder installed, by choosing the preset that
/// stands for it.
/// </summary>
public static class PlanetTypeChoice
{
	//// Constants
	
	private const string ORDINARY_PLANET = "Default";
	
	//// References and State
	
	private static readonly PropertyInfo? worldbuilderPreset = PropertyOf("Worldbuilder.World_ExposeData_Patch", "WorldPresetName");
	private static readonly PropertyInfo? worldbuilderLoadedPreset = PropertyOf("Worldbuilder.WorldPresetManager", "CurrentlyLoadedPreset");
	private static readonly PropertyInfo? alienWorldsType = PropertyOf("AlienWorlds.PlanetTypeManager", "Current");
	
	// What Alien Worlds puts in front of every biome worker: it returns false for a biome the
	// planet type in force bans, and true for one the worker should go on to score.
	private static readonly MethodInfo? biomeScorePrefix = GenTypes.GetTypeInAnyAssembly("AlienWorlds.PlanetTypeManager")?.GetMethod("GetBiomeScorePrefix", BindingFlags.Public | BindingFlags.Static);
	
	/// <summary>
	/// What Alien Worlds calls the planet in force, or nothing without it. Recorded because
	/// the name alone once decided whether Planetsmith stood aside, and it is the same
	/// "Unknown" for every Worldbuilder preset that is not a planet type.
	/// </summary>
	public static string ActiveName => alienWorldsType?.GetValue(null) as string ?? "";
	
	//// Private Functions
	
	private static PropertyInfo? PropertyOf(string className, string property)
	{
		return GenTypes.GetTypeInAnyAssembly(className)?.GetProperty(property, BindingFlags.Public | BindingFlags.Static);
	}
	
	//// Public API
	
	/// <summary>
	/// Makes a planet type or Worldbuilder preset the one the next world is made as. Empty
	/// picks the ordinary planet. Throws when there is none of that name: both mods take any
	/// name and quietly make an ordinary planet of one they do not know, which would pass
	/// every check while testing nothing.
	/// </summary>
	public static void Choose(string name)
	{
		// Pick the preset, where Worldbuilder has the say
		// The framework looks at the preset again as the world starts generating.
		if (worldbuilderPreset != null)
		{
			worldbuilderPreset.SetValue(null, name.NullOrEmpty() ? null : name);
			if (!name.NullOrEmpty() && worldbuilderLoadedPreset?.GetValue(null) == null)
			{
				throw new InvalidOperationException($"Worldbuilder has no preset named '{name}'.");
			}
			return;
		}
		
		// Pick the planet type, where Alien Worlds is on its own
		if (!name.NullOrEmpty() && !AlienWorlds.HasPlanetType(name))
		{
			throw new InvalidOperationException($"No Alien Worlds planet type is named '{name}' in this job's mod list.");
		}
		alienWorldsType?.SetValue(null, name.NullOrEmpty() ? ORDINARY_PLANET : name);
	}
	
	/// <summary>
	/// The biomes the planet type in force bans, as Alien Worlds itself has it. Asked there
	/// rather than of Planetsmith, whose own reading of the type's lists is what this is here
	/// to check.
	/// </summary>
	public static HashSet<BiomeDef> FindBannedBiomes()
	{
		// Sanity check
		HashSet<BiomeDef> banned = new();
		if (!AlienWorlds.IsLoaded)
		{
			return banned;
		}
		if (biomeScorePrefix == null)
		{
			throw new InvalidOperationException("Alien Worlds no longer has GetBiomeScorePrefix, so there is no telling which biomes a planet type bans.");
		}
		
		foreach (BiomeDef biome in DefDatabase<BiomeDef>.AllDefsListForReading)
		{
			// The first argument takes the score it gives a banned biome, which is of no use here
			if (biomeScorePrefix.Invoke(null, new object[] { 0f, biome }) is false)
			{
				banned.Add(biome);
			}
		}
		return banned;
	}
}
