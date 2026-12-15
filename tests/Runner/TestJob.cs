// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (C) 2026 aspctt

//// Dependencies

using System.Collections.Generic;
using RimWorld;
using RimWorld.Planet;

namespace Planetsmith.TestRunner;

//// Types

// Job files are XML read with the game's own loader, the one that reads defs, so each
// tag is a field name, lists use <li> and enums are written by name. Fields a job leaves
// out keep the values written here.
//
// They were JSON read with Unity's JsonUtility at first, which came back empty: Unity's
// serializer did not see the classes at all, presumably because the game loads mod
// assemblies itself rather than through Unity.

/// <summary>A test job: the mods to load and the worlds to generate, in order.</summary>
public class TestJob
{
	// A file in tests/profiles, read only by the test script, which writes the mod list.
	public string profile = "core";
	
	// Read only by the test script as well, which then runs the job a second time in a new
	// game with the worlds in the opposite order. It is declared here because the loader
	// reports any tag without a field.
	public bool checkReversedOrder;
	
	public List<TestWorld> worlds = new();
}

/// <summary>Who decides the seasons a world is played with, as far as its mods go.</summary>
public enum SeasonOwner
{
	/// <summary>Planetsmith, on any world it builds.</summary>
	Planetsmith,
	
	/// <summary>Another mod, which Planetsmith has to leave them to.</summary>
	OtherMod,
	
	/// <summary>
	/// Two other mods that leave them to each other. Planetsmith plays its own there, except on
	/// worlds made before it did.
	/// </summary>
	Unclaimed,
}

/// <summary>One world to generate, with the same settings the world creation page offers.</summary>
public class TestWorld
{
	// Name used in the results and when comparing against a baseline.
	public string name = "";
	public string seed = "gray";
	public float coverage = 0.3f;
	public OverallRainfall rainfall = OverallRainfall.Normal;
	public OverallTemperature temperature = OverallTemperature.Normal;
	public OverallPopulation population = OverallPopulation.Normal;
	public LandmarkDensity landmarkDensity = LandmarkDensity.Normal;
	
	// Factions to take off the creation page's list before generating and to add at its end, by
	// defName, as a player can there. The rest of the list stays what the page came up with.
	public List<string> withoutFactions = new();
	public List<string> withFactions = new();
	
	// Generating the same world more than once checks that a seed always gives the same
	// planet. Every comparison against a baseline depends on that being true.
	public int repeats = 1;
	
	// A Planetsmith preset from tests/presets, by file name without the extension, made
	// the planet being set up as the preset dialog does. Empty keeps the defaults.
	public string preset = "";
	
	// The tilt in degrees on Realistic Axial Tilt's own slider, for jobs that load it.
	// Planetsmith's comes from the preset.
	public float realisticAxialTilt = AxialTiltChoice.DEFAULT_TILT;
	
	// The highest tech level on the world, for jobs that load World Tech Level.
	public TechLevel techLevel = TechLevelChoice.DEFAULT_LEVEL;
	
	// The size of the planet, 10 for the game's own. Mods that change it go from 5 to 11.
	public int planetSize = PlanetSizeChoice.DEFAULT_SIZE;
	
	// An Alien Worlds planet type to make the world as, by defName. Where the mod list has
	// Worldbuilder it is the name of one of its presets instead, since planet types are
	// presets there. Empty makes the game's ordinary planet.
	public string planetType = "";
	
	// Whether Planetsmith has to leave the world to its planet type, as it does for any type
	// nobody has opted in. The test script fails a world that went the other way.
	public bool shouldStandAside;
	
	// Whose seasons the world has to play. The script fails a world that plays another's.
	public SeasonOwner seasons = SeasonOwner.Planetsmith;
	
	// Another world of the job, by name, that has to come out with the very same climate. Empty
	// for none. Comparing with a baseline only shows that a world changed, not that two
	// settings make no difference.
	public string sameClimateAs = "";
	
	// Another world of the job, by name, whose climate this one has to resemble, for the same
	// planet made in another size. Empty for none.
	public string similarClimateTo = "";
	
	// How many times the usual limits its climate may differ by. A planet with few land tiles
	// moves by more for every one of them.
	public float similarityMargin = 1f;
	
	// Saves the world and loads it back, then checks the loaded tiles and Planetsmith's
	// climate fields against the ones generated.
	public bool saveAndLoad;
}
