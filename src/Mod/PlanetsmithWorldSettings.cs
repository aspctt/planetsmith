// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (C) 2026 aspctt

//// Dependencies

using System;
using System.Collections.Generic;
using Verse;
using Planetsmith.Addons;

namespace Planetsmith;

/// <summary>
/// The generation parameters belonging to one particular planet, as opposed to the
/// mod-wide preferences that seed them. These travel with the world: they are chosen
/// on the world creation page, used while generating, and saved into the game.
/// </summary>
public class PlanetsmithWorldSettings : IExposable
{
	//// Constants
	
	// The node the addons' settings go in, each in one of its own by the addon's id.
	private const string ADDONS_NODE = "addons";
	
	//// References and State
	
	public bool isSeaLevelControlEnabled;
	public float targetLandFraction;
	public float axialTilt;
	
	/// <summary>Dials on the climate model for this planet.</summary>
	public ClimateTuning tuning = new();
	
	/// <summary>
	/// Per-biome adjustments, keyed by defName. Only biomes the player has actually
	/// touched are stored; everything absent behaves as its worker intends.
	/// </summary>
	private Dictionary<string, BiomeSettings> biomes = new();
	
	// What the addons set for this planet, by their ids.
	private readonly Dictionary<string, AddonWorldSettings> addons = new();
	
	/// <summary>
	/// Whether a raised score offset only helps a biome on ground its own worker accepts.
	/// Off by default, so an offset can lift a biome onto ground the worker refuses
	/// outright, which is how every offset has always worked and what makes a single
	/// biome planet possible.
	/// </summary>
	public bool shouldLimitOffsetsToSuitableGround;
	
	/// <summary>True once the player has moved any biome away from how its worker scores it.</summary>
	public bool HasAdjustedBiomes
	{
		get
		{
			foreach (BiomeSettings settings in biomes.Values)
			{
				if (!settings.IsDefault)
				{
					return true;
				}
			}
			return false;
		}
	}
	
	//// Private Functions
	
	/// <summary>
	/// Saves or loads what the addons set. One that is missing from the file keeps its defaults, and
	/// what is there for an addon that is gone is passed over, so presets and saves load either way.
	/// </summary>
	private void ExposeAddons()
	{
		// Sanity check
		if (PlanetsmithAddons.All.Count == 0 || !Scribe.EnterNode(ADDONS_NODE))
		{
			return;
		}
		
		foreach (PlanetsmithAddon addon in PlanetsmithAddons.All)
		{
			if (!Scribe.EnterNode(addon.Id))
			{
				continue;
			}
			
			// An addon that fails here costs the player its own settings, rather than the planet's
			try
			{
				ForAddon(addon).ExposeData();
			}
			catch (Exception exception)
			{
				Log.Error($"[Planetsmith] The settings of {addon.Id} could not be saved or loaded: {exception}");
			}
			finally
			{
				Scribe.ExitNode();
			}
		}
		Scribe.ExitNode();
	}
	
	//// Public API
	
	public PlanetsmithWorldSettings()
	{
		// Start from the mod-wide defaults, the addons from theirs
		CopyFrom(PlanetsmithMod.Settings);
		foreach (PlanetsmithAddon addon in PlanetsmithAddons.All)
		{
			addons[addon.Id] = addon.CreateSettings();
		}
	}
	
	public void CopyFrom(PlanetsmithSettings? defaults)
	{
		// Fall back to the built-in defaults before the mod has loaded its own
		if (defaults == null)
		{
			isSeaLevelControlEnabled = false;
			targetLandFraction = PlanetsmithSettings.DEFAULT_TARGET_LAND_FRACTION;
			axialTilt = PlanetsmithSettings.DEFAULT_AXIAL_TILT;
			return;
		}
		
		// Copy the mod-wide defaults
		isSeaLevelControlEnabled = defaults.isSeaLevelControlEnabled;
		targetLandFraction = defaults.targetLandFraction;
		axialTilt = defaults.axialTilt;
	}
	
	/// <summary>Settings for a biome, creating a default entry the first time it is asked for.</summary>
	public BiomeSettings ForBiome(string defName)
	{
		// Reuse the existing entry
		// .NET 10's TryGetValue marks its out value as maybe null when it returns false, so
		// the entry is only taken from inside the branch where it was found.
		if (biomes.TryGetValue(defName, out BiomeSettings? existing))
		{
			return existing;
		}

		// Create a default one
		BiomeSettings created = new();
		biomes[defName] = created;
		return created;
	}
	
	/// <summary>Settings for a biome, or null when it has never been adjusted.</summary>
	public BiomeSettings? ForBiomeOrNull(string defName)
	{
		return biomes.TryGetValue(defName, out BiomeSettings? settings) ? settings : null;
	}
	
	public void ResetAllBiomes()
	{
		biomes.Clear();
		shouldLimitOffsetsToSuitableGround = false;
	}
	
	/// <summary>What an addon sets for this planet, which is of the class its own CreateSettings returns.</summary>
	public AddonWorldSettings ForAddon(PlanetsmithAddon addon)
	{
		if (addons.TryGetValue(addon.Id, out AddonWorldSettings? existing))
		{
			return existing;
		}
		
		// Only reached by an addon that registered after these settings were made
		AddonWorldSettings created = addon.CreateSettings();
		addons[addon.Id] = created;
		return created;
	}
	
	public PlanetsmithWorldSettings Clone()
	{
		// Copy the planet's own values
		PlanetsmithWorldSettings clone = new()
		{
			isSeaLevelControlEnabled = isSeaLevelControlEnabled,
			targetLandFraction = targetLandFraction,
			axialTilt = axialTilt,
			tuning = tuning.Clone(),
			shouldLimitOffsetsToSuitableGround = shouldLimitOffsetsToSuitableGround,
		};
		
		// Copy each biome's adjustments
		foreach (KeyValuePair<string, BiomeSettings> pair in biomes)
		{
			clone.biomes[pair.Key] = pair.Value.Clone();
		}
		
		// Copy what the addons set
		foreach (KeyValuePair<string, AddonWorldSettings> pair in addons)
		{
			clone.addons[pair.Key] = pair.Value.Clone();
		}
		return clone;
	}
	
	//// Event Wiring
	
	public void ExposeData()
	{
		// Save or load the planet's own values
		// The sea level label keeps the field's old name, so planets and presets saved
		// before the rename still load.
		Scribe_Values.Look(ref isSeaLevelControlEnabled, "enableSeaLevelControl", defaultValue: false);
		Scribe_Values.Look(ref targetLandFraction, "targetLandFraction", PlanetsmithSettings.DEFAULT_TARGET_LAND_FRACTION);
		Scribe_Values.Look(ref axialTilt, "axialTilt", PlanetsmithSettings.DEFAULT_AXIAL_TILT);
		
		// Save or load the climate tuning, filling it in for saves that have none
		Scribe_Deep.Look(ref tuning, "tuning");
		if (Scribe.mode == LoadSaveMode.PostLoadInit && tuning == null)
		{
			tuning = new ClimateTuning();
		}
		
		// Save or load the biome adjustments, filling them in for saves that have none
		Scribe_Collections.Look(ref biomes, "biomes", LookMode.Value, LookMode.Deep);
		if (Scribe.mode == LoadSaveMode.PostLoadInit && biomes == null)
		{
			biomes = new Dictionary<string, BiomeSettings>();
		}
		
		// Save or load the offset limit
		// Older planets and presets have no entry, and read as the limit being off, which is
		// how they were made.
		Scribe_Values.Look(ref shouldLimitOffsetsToSuitableGround, "limitOffsetsToSuitableGround", defaultValue: false);
		
		ExposeAddons();
	}
}
