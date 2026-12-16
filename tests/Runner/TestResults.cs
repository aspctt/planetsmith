// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (C) 2026 aspctt

//// Dependencies

using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Planetsmith.TestRunner;

//// Types

/// <summary>Everything one test run produced.</summary>
public class TestResults
{
	public string gameVersion = "";
	public List<string> mods = new();
	
	// Set only once every world has been written. A results file without it came from a
	// run that crashed or was killed partway.
	public bool isComplete;
	public string failure = "";
	public List<WorldReport> worlds = new();
	
	/// <summary>
	/// Writes the results as JSON, which the test script reads with ConvertFrom-Json.
	/// Written by hand because Unity's JsonUtility cannot see the game's mod assemblies,
	/// and the game ships no other JSON library.
	/// </summary>
	public string ToJson()
	{
		JsonWriter writer = new();
		writer.BeginObject();
		writer.Property("gameVersion", gameVersion);
		writer.Property("mods", mods);
		writer.Property("isComplete", isComplete);
		writer.Property("failure", failure);
		writer.BeginArray("worlds");
		foreach (WorldReport world in worlds)
		{
			world.Write(writer);
		}
		writer.EndArray();
		writer.EndObject();
		return writer.ToString();
	}
}

/// <summary>
/// A part of a world's report that another mod's tests add, for what Planetsmith itself does
/// not measure. It is written as an object of its own under its name.
/// </summary>
public interface IReportSection
{
	string Name { get; }
	void Write(JsonWriter writer);
}

/// <summary>Statistics for one generated world.</summary>
public class WorldReport
{
	public string name = "";
	public string seed = "";
	public float coverage;
	public string rainfall = "";
	public string temperature = "";
	public string preset = "";
	public int planetSize;
	public string planetType = "";
	
	// What Alien Worlds called the planet while it was generated, empty without that mod. Only
	// tells anything with Worldbuilder: without it, this is the name the runner asked for.
	public string alienWorldsName = "";
	
	// Whether Planetsmith built the planet, and whether the job wanted it left alone.
	public bool isPlanetsmithWorld;
	public bool shouldStandAside;
	
	// Whose seasons the job wanted on it, and the worlds it wanted the same climate as and a
	// similar one to.
	public string seasons = "";
	public string sameClimateAs = "";
	public string similarClimateTo = "";
	public float similarityMargin;
	
	// Which of the job's repeats this is, counted from 1.
	public int repeat;
	public float seconds;
	
	// How long Planetsmith's own passes took, in total and one by one. They are a small
	// part of the whole generation, so they show a slower pass far more clearly.
	public int planetsmithMilliseconds;
	public List<PassTiming> passes = new();
	
	// Hashes of every tile's final data and of Planetsmith's generation-only climate
	// fields. Equal hashes mean the worlds are identical, so they settle determinism and
	// show at a glance whether a change touched a world at all.
	public string tileFingerprint = "";
	public string climateFingerprint = "";
	
	// A hash of every surface tile's seasonal swing as the game reports it during play.
	// The tiles do not hold it, so a change to the seasons alone would otherwise leave
	// both fingerprints above untouched and pass as identical.
	public string seasonFingerprint = "";
	
	// Whether the game plays Planetsmith's seasons on this world, and the surface tiles
	// where it does not although Planetsmith expects it to.
	public bool seasonsFollowPlanetsmith;
	public int seasonMismatches;
	
	public int tiles;
	public int landTiles;
	public float meanTemperature;
	public float meanRainfall;
	
	// Degrees the land's temperature swings either way of its mean through the year, as
	// the game will play it.
	public float meanSeasonalSwing;
	public float riverShare;
	
	// Bodies of water the game calls lakes, and the tiles they cover.
	public int lakes;
	public int lakeTiles;
	public List<BiomeShare> biomes = new();
	
	// How much land each Köppen climate class covers, as Planetsmith's map mode classes
	// it. Listed like the biomes, with the class code in place of a biome's name.
	public List<BiomeShare> koppen = new();
	public List<BandReport> bands = new();
	
	// Tiles whose biome disagrees with whether they are under water, judged by the game's
	// own water biome flag plus sea ice rather than Planetsmith's probe, so a mistake in
	// the probe cannot hide one. Either kind breaks the map: a sea biome on land is drawn
	// as ocean in the middle of a continent, and a land biome under water hides the coast.
	public int landWithWaterBiome;
	public int waterWithLandBiome;
	
	// Dry tiles holding a biome Planetsmith's probe takes for water. The probe decides what
	// the biome menu lists, and a land biome it takes for sea goes missing there, as Gulden
	// Biome's forest did. Anything that grows on dry land cannot be water.
	public int landWithProbedWaterBiome;
	
	// Tiles holding a biome the planet type in force does not allow, going by Alien Worlds'
	// own answer rather than Planetsmith's reading of its lists.
	public int bannedBiomeTiles;
	
	public RoundTripReport roundTrip = new();
	
	// Errors logged while this world was generated, saved or loaded, by any mod.
	public int errorCount;
	public List<string> errors = new();
	
	// Whatever other mods' tests measured on this world, filled in by the events of TestRun and
	// WorldRoundTrip.
	public List<IReportSection> sections = new();
	
	public void Write(JsonWriter writer)
	{
		writer.BeginObject();
		writer.Property("name", name);
		writer.Property("seed", seed);
		writer.Property("coverage", coverage);
		writer.Property("rainfall", rainfall);
		writer.Property("temperature", temperature);
		writer.Property("preset", preset);
		writer.Property("planetSize", planetSize);
		writer.Property("planetType", planetType);
		writer.Property("alienWorldsName", alienWorldsName);
		writer.Property("isPlanetsmithWorld", isPlanetsmithWorld);
		writer.Property("shouldStandAside", shouldStandAside);
		writer.Property("seasons", seasons);
		writer.Property("sameClimateAs", sameClimateAs);
		writer.Property("similarClimateTo", similarClimateTo);
		writer.Property("similarityMargin", similarityMargin);
		writer.Property("repeat", repeat);
		writer.Property("seconds", seconds);
		writer.Property("planetsmithMilliseconds", planetsmithMilliseconds);
		writer.BeginArray("passes");
		foreach (PassTiming pass in passes)
		{
			writer.BeginObject();
			writer.Property("pass", pass.pass);
			writer.Property("milliseconds", pass.milliseconds);
			writer.EndObject();
		}
		writer.EndArray();
		writer.Property("tileFingerprint", tileFingerprint);
		writer.Property("climateFingerprint", climateFingerprint);
		writer.Property("seasonFingerprint", seasonFingerprint);
		writer.Property("seasonsFollowPlanetsmith", seasonsFollowPlanetsmith);
		writer.Property("seasonMismatches", seasonMismatches);
		writer.Property("tiles", tiles);
		writer.Property("landTiles", landTiles);
		writer.Property("meanTemperature", meanTemperature);
		writer.Property("meanRainfall", meanRainfall);
		writer.Property("meanSeasonalSwing", meanSeasonalSwing);
		writer.Property("riverShare", riverShare);
		writer.Property("lakes", lakes);
		writer.Property("lakeTiles", lakeTiles);
		BiomeShare.WriteAll(writer, "biomes", biomes);
		BiomeShare.WriteAll(writer, "koppen", koppen);
		writer.BeginArray("bands");
		foreach (BandReport band in bands)
		{
			band.Write(writer);
		}
		writer.EndArray();
		writer.Property("landWithWaterBiome", landWithWaterBiome);
		writer.Property("waterWithLandBiome", waterWithLandBiome);
		writer.Property("landWithProbedWaterBiome", landWithProbedWaterBiome);
		writer.Property("bannedBiomeTiles", bannedBiomeTiles);
		roundTrip.Write(writer);
		writer.Property("errorCount", errorCount);
		writer.Property("errors", errors);
		foreach (IReportSection section in sections)
		{
			writer.BeginObject(section.Name);
			section.Write(writer);
			writer.EndObject();
		}
		writer.EndObject();
	}
}

/// <summary>
/// What survived saving a world and loading it back. Always written, with isChecked
/// false for worlds the job did not ask to check, so the test script can read it
/// without testing whether it exists.
/// </summary>
public class RoundTripReport
{
	public bool isChecked;
	public float seconds;
	public int tilesChecked;
	
	// Tiles where any value came back further off than the save's own rounding allows,
	// then how many tiles each value was off on.
	public int tilesChanged;
	public int elevation;
	public int hilliness;
	public int temperature;
	public int rainfall;
	public int swampiness;
	public int biome;
	public int rivers;
	
	// Whether Planetsmith's climate fields came back with the world, along with the width of
	// the tiles their distances are counted in, and how many values came back further off than
	// their 16-bit storage allows.
	public bool climateRestored;
	public int climateValuesChanged;
	
	// Whether the world still follows Planetsmith's seasons after loading if it did when
	// generated, and how many tiles' seasonal swing came back further off than the 16-bit
	// storage of the fields it is built from allows.
	public bool seasonsRestored;
	public int seasonSwingsChanged;
	
	// Land tiles the loaded game plans caravan routes over with other costs than it would work
	// out from the world as it now stands. It works them out once while loading and keeps
	// them until the next day, so seasons that start after that are left out of them.
	public int routeCostsOutdated;
	
	// The same save with the climate fields and the seasons mark taken out, as one made
	// with 1.2.2 or older: it has to load cleanly, leave the fields empty and keep the
	// game's own seasons.
	public bool oldSaveChecked;
	public bool oldSaveHasNoClimate;
	public bool oldSaveSeasonsFollowPlanetsmith;
	
	// The same save with only the seasons mark taken out, as one made between the climate
	// fields being stored and the seasons following them. It has the fields, and still has
	// to keep the game's seasons, since a colony under way must not have its year changed.
	public bool unmarkedSaveChecked;
	public bool unmarkedSaveHasClimate;
	public bool unmarkedSaveSeasonsFollowPlanetsmith;
	
	// The same save with the storm track, the second seasons mark and the width of the tiles
	// taken out, as one made with 1.3.0. It keeps its climate fields and the seasons it was
	// played with, its belts of wind run straight and its distances count in its own tiles.
	public bool tracklessSaveChecked;
	public bool tracklessSaveHasClimate;
	public bool tracklessSaveHasStraightBelts;
	
	// The same save with only the second seasons mark taken out, as one made with 2.1.0 or
	// older. Where two other mods leave the seasons to each other it has to keep the game's,
	// and anywhere else whichever it had.
	public bool unclaimedSaveChecked;
	public bool unclaimedSaveKeepsItsSeasons;
	
	public void Write(JsonWriter writer)
	{
		writer.BeginObject("roundTrip");
		writer.Property("isChecked", isChecked);
		writer.Property("seconds", seconds);
		writer.Property("tilesChecked", tilesChecked);
		writer.Property("tilesChanged", tilesChanged);
		writer.Property("elevation", elevation);
		writer.Property("hilliness", hilliness);
		writer.Property("temperature", temperature);
		writer.Property("rainfall", rainfall);
		writer.Property("swampiness", swampiness);
		writer.Property("biome", biome);
		writer.Property("rivers", rivers);
		writer.Property("climateRestored", climateRestored);
		writer.Property("climateValuesChanged", climateValuesChanged);
		writer.Property("seasonsRestored", seasonsRestored);
		writer.Property("seasonSwingsChanged", seasonSwingsChanged);
		writer.Property("routeCostsOutdated", routeCostsOutdated);
		writer.Property("oldSaveChecked", oldSaveChecked);
		writer.Property("oldSaveHasNoClimate", oldSaveHasNoClimate);
		writer.Property("oldSaveSeasonsFollowPlanetsmith", oldSaveSeasonsFollowPlanetsmith);
		writer.Property("unmarkedSaveChecked", unmarkedSaveChecked);
		writer.Property("unmarkedSaveHasClimate", unmarkedSaveHasClimate);
		writer.Property("unmarkedSaveSeasonsFollowPlanetsmith", unmarkedSaveSeasonsFollowPlanetsmith);
		writer.Property("tracklessSaveChecked", tracklessSaveChecked);
		writer.Property("tracklessSaveHasClimate", tracklessSaveHasClimate);
		writer.Property("tracklessSaveHasStraightBelts", tracklessSaveHasStraightBelts);
		writer.Property("unclaimedSaveChecked", unclaimedSaveChecked);
		writer.Property("unclaimedSaveKeepsItsSeasons", unclaimedSaveKeepsItsSeasons);
		writer.EndObject();
	}
}

/// <summary>The land in one band of latitude, north and south together.</summary>
public class BandReport
{
	public string band = "";
	public int landTiles;
	public float meanRainfall;
	public float meanTemperature;
	public float meanSeasonalSwing;
	public float aridShare;
	public float soakedShare;
	public float waterloggedShare;
	public List<BiomeShare> biomes = new();
	public List<BiomeShare> koppen = new();
	
	public void Write(JsonWriter writer)
	{
		writer.BeginObject();
		writer.Property("band", band);
		writer.Property("landTiles", landTiles);
		writer.Property("meanRainfall", meanRainfall);
		writer.Property("meanTemperature", meanTemperature);
		writer.Property("meanSeasonalSwing", meanSeasonalSwing);
		writer.Property("aridShare", aridShare);
		writer.Property("soakedShare", soakedShare);
		writer.Property("waterloggedShare", waterloggedShare);
		BiomeShare.WriteAll(writer, "biomes", biomes);
		BiomeShare.WriteAll(writer, "koppen", koppen);
		writer.EndObject();
	}
}

/// <summary>How long one of Planetsmith's passes took.</summary>
public class PassTiming
{
	public string pass = "";
	public int milliseconds;
}

/// <summary>How much of an area's land a biome took.</summary>
public class BiomeShare
{
	public string biome = "";
	public float share;
	
	public static void WriteAll(JsonWriter writer, string name, List<BiomeShare> shares)
	{
		writer.BeginArray(name);
		foreach (BiomeShare share in shares)
		{
			writer.BeginObject();
			writer.Property("biome", share.biome);
			writer.Property("share", share.share);
			writer.EndObject();
		}
		writer.EndArray();
	}
}

/// <summary>
/// Just enough of a JSON writer for the results: objects, arrays, strings, numbers and
/// booleans, indented with tabs so a results file can be read and diffed by hand.
/// </summary>
public class JsonWriter
{
	//// References and State
	
	private readonly StringBuilder builder = new();
	private int depth;
	
	// Whether the object or array being written already holds a value, which decides
	// whether the next one needs a comma before it.
	private bool hasValue;
	
	//// Private Functions
	
	private void BeginValue(string? name)
	{
		if (hasValue)
		{
			builder.Append(',');
		}
		if (depth > 0)
		{
			builder.Append('\n').Append('\t', depth);
		}
		if (name != null)
		{
			AppendString(name);
			builder.Append(": ");
		}
		hasValue = true;
	}
	
	private void Open(string? name, char bracket)
	{
		BeginValue(name);
		builder.Append(bracket);
		depth++;
		hasValue = false;
	}
	
	private void Close(char bracket)
	{
		depth--;
		builder.Append('\n').Append('\t', depth).Append(bracket);
		hasValue = true;
	}
	
	private void AppendString(string value)
	{
		builder.Append('"');
		foreach (char character in value)
		{
			switch (character)
			{
				case '"': builder.Append("\\\""); break;
				case '\\': builder.Append("\\\\"); break;
				case '\n': builder.Append("\\n"); break;
				case '\r': builder.Append("\\r"); break;
				case '\t': builder.Append("\\t"); break;
				default:
					// Any other control character has to be escaped as a code point, or the
					// file stops being valid JSON. Error messages can carry them.
					if (character < ' ')
					{
						builder.Append("\\u").Append(((int)character).ToString("x4"));
					}
					else
					{
						builder.Append(character);
					}
					break;
			}
		}
		builder.Append('"');
	}
	
	//// Public API
	
	public void BeginObject(string? name = null) => Open(name, '{');
	public void EndObject() => Close('}');
	public void BeginArray(string name) => Open(name, '[');
	public void EndArray() => Close(']');
	
	public void Property(string name, string value)
	{
		BeginValue(name);
		AppendString(value);
	}
	
	public void Property(string name, bool value)
	{
		BeginValue(name);
		builder.Append(value ? "true" : "false");
	}
	
	public void Property(string name, int value)
	{
		BeginValue(name);
		builder.Append(value.ToString(CultureInfo.InvariantCulture));
	}
	
	public void Property(string name, float value)
	{
		// "R" keeps every digit a float holds, and the invariant culture keeps a decimal
		// point where the player's locale would put a comma.
		BeginValue(name);
		builder.Append(value.ToString("R", CultureInfo.InvariantCulture));
	}
	
	public void Property(string name, List<string> values)
	{
		BeginArray(name);
		foreach (string value in values)
		{
			BeginValue(null);
			AppendString(value);
		}
		EndArray();
	}
	
	public override string ToString() => builder.ToString();
}
