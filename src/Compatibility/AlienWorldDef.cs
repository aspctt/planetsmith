// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (C) 2026 aspctt

//// Dependencies

using System.Collections.Generic;
using Verse;
using Planetsmith.Compatibility;

// In the mod's top namespace, unlike its neighbours in this folder, because its full name is
// what other mods write in their XML.
namespace Planetsmith;

/// <summary>
/// Opts an Alien Worlds planet type in to Planetsmith. Other mods write one of these in XML,
/// with the planet type's defName as its own, and Planetsmith then builds that planet
/// instead of standing aside. The planet type's own mod can carry it, and so can any other.
///
/// A def of its own rather than an extension on the planet type, because of what happens
/// when the installed Planetsmith is too old to have the class. The game drops a whole def
/// when anything inside it names a class it cannot find, so an extension would take the
/// planet type down with it. This way only the opt-in is lost.
///
/// Never rename or remove this class or its fields: other mods name them, and their files
/// cannot ask for a version of Planetsmith. New fields are fine.
/// </summary>
public class AlienWorldDef : Def
{
	//// References and State
	
	/// <summary>
	/// Dials for this planet type, combined with the player's own. Written the way a
	/// Planetsmith preset file writes them, so a block can be copied from one.
	/// </summary>
	public ClimateTuning tuning = new();
	
	//// Event Wiring
	
	public override IEnumerable<string> ConfigErrors()
	{
		foreach (string error in base.ConfigErrors())
		{
			yield return error;
		}
		
		// Catch a misspelt planet type, which would otherwise do nothing and say nothing
		if (AlienWorlds.IsLoaded && !AlienWorlds.HasPlanetType(defName))
		{
			yield return $"no Alien Worlds planet type is named '{defName}', so this opts nothing in to Planetsmith";
		}
		if (defName == AlienPlanet.ORDINARY_PLANET)
		{
			yield return $"'{defName}' is the ordinary planet, which Planetsmith builds anyway, so this does nothing";
		}
		if (tuning.HasNegativeDial)
		{
			yield return "only temperatureOffset can go below zero in <tuning>";
		}
	}
}
