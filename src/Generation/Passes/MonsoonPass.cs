// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (C) 2026 aspctt

//// Dependencies

using System.Collections.Generic;
using RimWorld.Planet;
using UnityEngine;

namespace Planetsmith.Generation.Passes;

/// <summary>
/// Monsoon rains. Land gains and loses heat far faster than the sea, so a big
/// landmass in the tropics ends up much hotter than the water beside it each summer.
/// The air above it rises, ocean air floods in to replace it, and it arrives carrying
/// the sea with it: months of torrential rain, then a dry season when the flow
/// reverses in winter.
///
/// Three things have to line up for that to happen, and all three are already known
/// by the time this runs: the tile has to be in the tropics or subtropics, its
/// climate has to swing hard between summer and winter (which is the land-sea heat
/// contrast driving the whole thing), and the sea has to be close enough for the
/// inflowing air to still be wet. Where all three hold, a great deal of rain is
/// added; where any one fails, nothing happens.
///
/// How much rain that is follows the planet. The same air brings less water on a dry world
/// than on a wet one, as every other source of rain does.
///
/// Runs after seasonality, which supplies the swing, and before aridity, which has to
/// see the final rainfall.
/// </summary>
public sealed class MonsoonPass : IGenerationPass
{
	//// Constants
	
	// Monsoons belong to the tropics and subtropics, strongest around this latitude.
	private const float PEAK_LATITUDE = 18f;
	private const float LATITUDE_SPREAD = 13f;
	
	// Latitude factor below which a tile lies too far from the monsoon belt to bother.
	private const float MINIMUM_LATITUDE_FACTOR = 0.01f;
	
	// Half the summer-to-winter swing (deg C) at which land-sea contrast is at full
	// strength. Calibrated to what the tropics actually reach, not to temperate
	// extremes: a monsoon is driven by how much hotter the land gets than the sea in
	// summer, and the belt this happens in has a modest annual range to begin with.
	// Judging it against temperate swings leaves every monsoon at half strength.
	private const float FULL_CONTRAST_SWING = 7f;
	
	// Distance inland, in an ordinary planet's tiles, beyond which the inflowing air has given
	// up its water.
	private const float MOISTURE_REACH = 18f;
	
	// Rain (mm/year) delivered by a monsoon at full strength, which is about what the most
	// favourable coast gets on a world with Normal rainfall.
	private const float MONSOON_RAINFALL = 1400f;
	
	//// Public API
	
	public string Name => "Monsoon";
	
	/// <summary>
	/// The rain a monsoon of a given strength brings, in mm a year. Also how the map modes
	/// tell a tile's summer rain apart from the rest once the world is made. They only have
	/// the player's dials by then, so those are the ones to pass, and whatever the world's
	/// rainfall or a planet type does to the monsoon has to be in the strength.
	/// </summary>
	public static float RainfallAt(float strength, ClimateTuning tuning)
	{
		return MONSOON_RAINFALL * strength * tuning.monsoonStrength;
	}
	
	public void Run(GenerationContext context)
	{
		PlanetLayer layer = context.Layer;
		List<Tile> tiles = layer.Tiles;
		float typeStrength = context.Planet?.OptIn?.tuning.monsoonStrength ?? 1f;
		bool isRainfallKept = context.Planet is { HasOwnRainfall: true };
		
		// Bring less of it to a dry planet and more to a wet one
		// The belts scale with the same two. The monsoon once brought every planet the same,
		// which on a world with almost no rain left the tropics wetter than the equator. A type
		// with a curve of its own for the world's setting has that setting in its rain already,
		// as far as its author wanted any of it.
		float settingWetness = context.Planet is { ReplacesRainfallSetting: true } ? 1f : context.RainfallMultiplier;
		float planetWetness = settingWetness * context.Tuning.rainfallScale;
		
		// Work out every tile's share
		for (int tileId = 0; tileId < tiles.Count; tileId++)
		{
			// Skip the sea and anywhere outside the monsoon belt
			Tile tile = tiles[tileId];
			if (tile.elevation <= 0f)
			{
				continue;
			}
			float latitude = Mathf.Abs(layer.LongLatOf(tileId).y);
			float latitudeFactor = ClimateMath.Gaussian(latitude, PEAK_LATITUDE, LATITUDE_SPREAD);
			if (latitudeFactor <= MINIMUM_LATITUDE_FACTOR)
			{
				continue;
			}
			
			// Weigh the land-sea contrast and the reach of the sea air
			float swing = (context.SummerMaximumTemperature[tileId] - context.WinterMinimumTemperature[tileId]) * 0.5f;
			float contrast = Mathf.Clamp01(swing / FULL_CONTRAST_SWING);
			float moistureAccess = Mathf.Clamp01(1f - context.TileScale.DistanceTo(context.CoastDistance[tileId]) / MOISTURE_REACH);
			float strength = latitudeFactor * contrast * moistureAccess * typeStrength * planetWetness;
			
			// Let it no more than double the rain of a planet type that sets its own
			// Its size knows nothing of how dry the type's own curves leave a belt, so it could
			// turn one meant to be dry into the wettest place on the planet.
			// The player's dial still weakens it, but cannot lift it past that.
			if (isRainfallKept)
			{
				strength = Mathf.Min(strength, tile.rainfall / (MONSOON_RAINFALL * Mathf.Max(1f, context.PlayerTuning.monsoonStrength)));
			}
			if (strength <= 0f)
			{
				continue;
			}
			
			// Bring the rains
			context.MonsoonStrength[tileId] = strength;
			tile.rainfall += RainfallAt(strength, context.PlayerTuning);
		}
	}
}
