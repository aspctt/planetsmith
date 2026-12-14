// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (C) 2026 aspctt

//// Dependencies

using System.IO;
using Verse;
using Planetsmith.Addons;

namespace Planetsmith.TestRunner;

/// <summary>
/// Checks that what an addon sets for a planet goes wherever the planet's own settings go: onto
/// a fresh creation page, into presets, and into the world and its save. The addon here does
/// nothing but carry a mark, another one for every world.
/// </summary>
public static class AddonCheck
{
	//// Types
	
	private sealed class MarkedSettings : AddonWorldSettings
	{
		public int mark;
		
		public override AddonWorldSettings Clone() => new MarkedSettings { mark = mark };
		
		public override void ExposeData()
		{
			Scribe_Values.Look(ref mark, "mark", NO_MARK);
		}
	}
	
	private sealed class MarkingAddon : PlanetsmithAddon
	{
		public override string Id => "planetsmith.testaddon";
		
		public override string ButtonLabel => "Test addon";
		
		public override AddonWorldSettings CreateSettings() => new MarkedSettings();
		
		public override void OpenSettings() { }
	}
	
	//// Constants
	
	private const int NO_MARK = 0;
	private const int PRESET_MARK = 7;
	private const string PRESET_NAME = "addon-check";
	
	//// References and State
	
	private static readonly MarkingAddon addon = new();
	private static int worldMark = NO_MARK;
	
	//// Private Functions
	
	private static MarkedSettings MarkedIn(PlanetsmithWorldSettings settings) => (MarkedSettings)settings.ForAddon(addon);
	
	private static void Expect(int mark, PlanetsmithWorldSettings? settings, string where)
	{
		if (settings == null || MarkedIn(settings).mark != mark)
		{
			throw new InvalidDataException($"An addon's settings did not come out right {where}: {(settings == null ? "there are none" : MarkedIn(settings).mark.ToString())} instead of {mark}.");
		}
	}
	
	//// Public API
	
	public static void Register()
	{
		PlanetsmithAddons.Register(addon);
	}
	
	/// <summary>Saves the addon's settings in a preset and reads them back.</summary>
	public static void CheckPreset()
	{
		PlanetsmithWorldSettings settings = new();
		MarkedIn(settings).mark = PRESET_MARK;
		PlanetsmithPresets.Save(PRESET_NAME, settings);
		Expect(PRESET_MARK, PlanetsmithPresets.Load(PRESET_NAME), "in a preset");
		PlanetsmithPresets.Delete(PRESET_NAME);
	}
	
	/// <summary>
	/// Marks the planet being set up. Nothing may be left of the mark of the world before, and none
	/// of the tests' presets knows this addon, so its settings have to be fresh ones here.
	/// </summary>
	public static void MarkPending()
	{
		Expect(NO_MARK, PlanetsmithWorldParameters.Pending, "on a fresh creation page");
		worldMark++;
		MarkedIn(PlanetsmithWorldParameters.Pending).mark = worldMark;
	}
	
	/// <summary>Checks the mark of the world at hand, made or loaded.</summary>
	public static void CheckWorld(string where)
	{
		Expect(worldMark, PlanetsmithWorldParameters.Active, where);
	}
	
	/// <summary>Checks a world loaded from a save that never heard of the addon, which has to get fresh settings.</summary>
	public static void CheckWorldWithoutSettings(string where)
	{
		Expect(NO_MARK, PlanetsmithWorldParameters.Active, where);
	}
}
