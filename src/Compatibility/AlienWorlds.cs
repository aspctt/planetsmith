// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (C) 2026 aspctt

//// Dependencies

using System;
using System.Reflection;
using Verse;

namespace Planetsmith.Compatibility;

/// <summary>
/// Finds the planet type Alien Worlds has in force, by reflection only, so nothing here
/// needs that mod to be installed. What the type says about its planet is read into an
/// <see cref="AlienPlanet"/>.
/// </summary>
public static class AlienWorlds
{
	//// Constants
	
	private const BindingFlags ANY_STATIC = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static;
	
	// Hold each failed probe to one warning a session.
	private const int WARNING_KEY = 0x5701A1;
	private const int UNBOUND_WARNING_KEY = 0x5701A6;
	
	//// References and State
	
	private static readonly Type? planetTypeClass = GenTypes.GetTypeInAnyAssembly("AlienWorlds.PlanetTypeDef");
	private static readonly Type? managerClass = GenTypes.GetTypeInAnyAssembly("AlienWorlds.PlanetTypeManager");
	private static readonly FieldInfo? activeTypeField = managerClass?.GetField("activePlanetType", ANY_STATIC);
	private static readonly PropertyInfo? currentNameProperty = managerClass?.GetProperty("Current", ANY_STATIC);
	
	public static bool IsLoaded => planetTypeClass != null && managerClass != null;
	
	//// Private Functions
	
	private static Def? FindPlanetType(string name)
	{
		// Asked of the framework's own class even for a planet type with a class of its own,
		// since the game lists a def under every def class it derives from
		return planetTypeClass == null ? null : GenDefDatabase.GetDefSilentFail(planetTypeClass, name);
	}
	
	/// <summary>The def of the planet type in force, or null when there is none.</summary>
	private static Def? ReadActiveType()
	{
		// Say when the framework keeps its type somewhere else now
		// Finding none would read as an ordinary planet, and every planet type would be built
		// over without a word.
		if (activeTypeField == null && currentNameProperty == null)
		{
			Log.WarningOnce("[Planetsmith] Alien Worlds no longer says which planet type is in force where Planetsmith looks for it, so Planetsmith builds every planet as an ordinary one.", UNBOUND_WARNING_KEY);
			return null;
		}
		
		// Take the type the framework has applied
		// Its public name for the type is only the second choice. With Worldbuilder it reads
		// "Unknown" for every preset that is not a planet type, players' own included, and it
		// can name a type that was chosen but is not in force yet.
		if (activeTypeField != null)
		{
			return activeTypeField.GetValue(null) as Def;
		}
		return currentNameProperty?.GetValue(null) is string name ? FindPlanetType(name) : null;
	}
	
	//// Public API
	
	/// <summary>Whether a planet type of this name is installed.</summary>
	public static bool HasPlanetType(string name)
	{
		return FindPlanetType(name) != null;
	}
	
	/// <summary>
	/// The planet in force, or null without Alien Worlds or while it has none. Read anew each
	/// time, since the player can pick another until the world is made.
	/// </summary>
	public static AlienPlanet? ReadActivePlanet()
	{
		// Sanity check
		if (!IsLoaded)
		{
			return null;
		}
		
		try
		{
			Def? planetType = ReadActiveType();
			return planetType == null ? null : new AlienPlanet(planetType);
		}
		catch (Exception exception)
		{
			Log.WarningOnce($"[Planetsmith] Alien Worlds compatibility probe failed: {exception.Message}", WARNING_KEY);
			return null;
		}
	}
}
