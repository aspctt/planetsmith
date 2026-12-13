// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (C) 2026 aspctt

//// Dependencies

using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using RimWorld;
using RimWorld.Planet;
using Verse;

namespace Planetsmith.Compatibility;

/// <summary>
/// What an Alien Worlds planet type says about its planet: which climate it brings, which
/// biomes it allows and how it moves their scores. Read in one go as a world starts, so a
/// player picking another type while a preview is still being made cannot change the rules
/// halfway through.
/// </summary>
public sealed class AlienPlanet
{
	//// Constants
	
	/// <summary>
	/// The framework's own name for the game's ordinary planet. It is a planet type like any
	/// other as far as biomes go, since mods ban biomes on it.
	/// </summary>
	public const string ORDINARY_PLANET = "Default";
	
	// Mixed into a missing field's hash so each is reported once.
	private const int MISSING_FIELD_KEY_SALT = 0x5701A5;
	
	//// References and State
	
	// Empty means every biome is allowed.
	private readonly HashSet<string> allowedBiomes = new();
	private readonly HashSet<string> bannedBiomes = new();
	private readonly Dictionary<string, float> scoreOffsets = new();
	
	public readonly string Name;
	
	/// <summary>The def that opts this planet in to Planetsmith, or null when none does.</summary>
	public readonly AlienWorldDef? OptIn;
	
	/// <summary>
	/// How far the planet type swings temperatures either way of the mean, by the game's
	/// normalized distance from the equator, or null when it leaves the seasons alone.
	/// </summary>
	public readonly SimpleCurve? SeasonalSwing;
	
	/// <summary>
	/// Whether the planet type sets temperatures of its own. They are on the tiles by the time
	/// Planetsmith runs, along with anything the type does to them in code, so they are kept
	/// from there rather than worked out again from the type's curve.
	/// </summary>
	public readonly bool HasOwnTemperature;
	
	/// <summary>Whether the planet type sets rainfall of its own, which is on the tiles as well.</summary>
	public readonly bool HasOwnRainfall;
	
	/// <summary>
	/// Whether the planet type has a curve of its own in place of the game's one for the world's
	/// rainfall setting, so that the setting itself no longer makes the planet wetter or drier.
	/// </summary>
	public readonly bool ReplacesRainfallSetting;
	
	/// <summary>Whether any sea or lake biome is allowed. Water made without one would be left with a land biome.</summary>
	public readonly bool CanHaveWater;
	
	/// <summary>Whether this is a planet type of its own rather than the game's ordinary planet.</summary>
	public bool IsAlien => Name != ORDINARY_PLANET;
	
	//// Private Functions
	
	/// <summary>One of the planet type's fields, or null when it is not set or no longer exists.</summary>
	private static object? ReadField(object owner, string name)
	{
		// Say when the framework has changed shape
		// Reading nothing would look just like a planet type that sets nothing, and its climate
		// would be lost without a word.
		FieldInfo? field = owner.GetType().GetField(name, BindingFlags.Public | BindingFlags.Instance);
		if (field == null)
		{
			Log.WarningOnce($"[Planetsmith] Alien Worlds no longer has '{name}' where Planetsmith looks for it, so planet types that set it may not come out as their author meant.", GenText.StableStringHash(name) ^ MISSING_FIELD_KEY_SALT);
		}
		return field?.GetValue(owner);
	}
	
	private static void ReadNames(object planetType, string field, HashSet<string> names)
	{
		if (ReadField(planetType, field) is IEnumerable<string> listed)
		{
			names.UnionWith(listed);
		}
	}
	
	private void ReadScoreOffsets(object planetType)
	{
		// Sanity check
		if (ReadField(planetType, "biomeConfigs") is not IDictionary configs)
		{
			return;
		}
		
		foreach (DictionaryEntry entry in configs)
		{
			if (entry.Key is string biome && entry.Value != null && ReadField(entry.Value, "scoreOffset") is float offset && offset != 0f)
			{
				scoreOffsets[biome] = offset;
			}
		}
	}
	
	/// <summary>Whether the planet type sets a curve the world's rainfall setting would otherwise decide.</summary>
	private static bool ReadReplacesRainfallSetting(object planetType)
	{
		// Look at the curve for every setting first
		if (ReadField(planetType, "defaultRainfallCurve") != null)
		{
			return true;
		}
		
		// Then for one that goes with this world's
		// The rest are for other settings, and leave this world with the game's own rain. There
		// is no world to ask when the biome menu reads the planet, and no rain to keep either.
		WorldInfo? world = Find.World?.info;
		return world != null && ReadField(planetType, "rainfallCurves") is IDictionary curves && curves.Contains(world.overallRainfall);
	}
	
	/// <summary>
	/// Whether a biome is one for water that the planet type allows. The flag alone misses sea
	/// ice, and nothing tells an author who forgot it, so the sea and lake the type itself
	/// names count as well: the framework puts those in the game's own two places.
	/// </summary>
	private bool IsAllowedWater(BiomeDef biome)
	{
		return (biome.isWaterBiome || biome == BiomeDefOf.Ocean || biome == BiomeDefOf.Lake || biome == BiomeDefOf.SeaIce) && Allows(biome);
	}
	
	//// Public API
	
	public AlienPlanet(Def planetType)
	{
		// Read which biomes it allows
		Name = planetType.defName;
		ReadNames(planetType, "biomes", allowedBiomes);
		ReadNames(planetType, "biomeBlacklist", bannedBiomes);
		ReadScoreOffsets(planetType);
		CanHaveWater = DefDatabase<BiomeDef>.AllDefsListForReading.Exists(IsAllowedWater);
		
		// Leave the ordinary planet's climate to Planetsmith
		if (!IsAlien)
		{
			return;
		}
		
		// Read the climate it brings
		OptIn = DefDatabase<AlienWorldDef>.GetNamedSilentFail(Name);
		SeasonalSwing = ReadField(planetType, "seasonalTempVariationCurve") as SimpleCurve;
		HasOwnTemperature = ReadField(planetType, "avgTempByLatitudeCurve") != null;
		ReplacesRainfallSetting = ReadReplacesRainfallSetting(planetType);
		HasOwnRainfall = ReplacesRainfallSetting || ReadField(planetType, "latitudeRainfallCurve") != null;
	}
	
	/// <summary>Whether a biome may appear on this planet at all.</summary>
	public bool Allows(BiomeDef biome)
	{
		return !bannedBiomes.Contains(biome.defName) && (allowedBiomes.Count == 0 || allowedBiomes.Contains(biome.defName));
	}
	
	/// <summary>What the planet type adds to every score the biome's worker gives.</summary>
	public float ScoreOffset(BiomeDef biome)
	{
		return scoreOffsets.TryGetValue(biome.defName, out float offset) ? offset : 0f;
	}
	
	/// <summary>What Planetsmith keeps of the planet type's climate, for the log.</summary>
	public string DescribeKeptClimate()
	{
		List<string> kept = new();
		if (HasOwnTemperature)
		{
			kept.Add("temperatures");
		}
		if (SeasonalSwing != null)
		{
			kept.Add("seasons");
		}
		if (HasOwnRainfall)
		{
			kept.Add("rainfall");
		}
		return kept.Count > 0 ? string.Join(", ", kept) : "no climate of its own";
	}
}
