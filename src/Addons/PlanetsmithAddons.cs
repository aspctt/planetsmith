// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (C) 2026 aspctt

//// Dependencies

using System;
using System.Collections.Generic;
using System.Xml;

namespace Planetsmith.Addons;

/// <summary>The addons that are installed, in the order they were loaded.</summary>
public static class PlanetsmithAddons
{
	//// References and State
	
	private static readonly List<PlanetsmithAddon> all = new();
	
	public static IReadOnlyList<PlanetsmithAddon> All => all;
	
	//// Public API
	
	/// <summary>
	/// Makes an addon known to Planetsmith. Call it once while the game starts, from the
	/// constructor of the mod's Mod class, before any planet has settings.
	/// </summary>
	public static void Register(PlanetsmithAddon addon)
	{
		// Sanity checks
		// Found while saving, a bad name would cost the player the save. A node's name may hold
		// no colon and start with no digit, which rules out a few package ids.
		XmlConvert.VerifyNCName(addon.Id);
		foreach (PlanetsmithAddon other in all)
		{
			if (other.Id == addon.Id)
			{
				throw new ArgumentException($"An addon with the id {addon.Id} is registered already.", nameof(addon));
			}
		}
		
		all.Add(addon);
	}
}
