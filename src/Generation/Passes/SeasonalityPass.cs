// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (C) 2026 aspctt

//// Dependencies

using System.Collections.Generic;
using RimWorld.Planet;
using UnityEngine;

namespace Planetsmith.Generation.Passes;

/// <summary>
/// Derives each tile's seasonal temperature extremes (coldest and warmest of the
/// year) around its annual mean. The swing grows with latitude (poles have long
/// dark winters) and with continentality (the sea moderates coasts, so interiors
/// bake in summer and freeze in winter). These extremes feed the biome scoring
/// gates; vanilla biome workers only see the annual mean, so this is where
/// Planetsmith adds the "a warm average with a lethal winter isn't tropical" rule.
/// They are also the seasons the game plays on the finished world (see
/// PlanetsmithSeasons), so the year a biome was chosen for is the year a colony gets.
/// </summary>
public sealed class SeasonalityPass : IGenerationPass
{
	//// Constants
	
	// Half of the summer-to-winter swing (deg C) at the equator and at the poles.
	private const float EQUATOR_HALF_SWING = 3f;
	private const float POLE_HALF_SWING = 22f;
	
	// Extra swing in deep interiors relative to the coast.
	private const float CONTINENTALITY_BOOST = 0.6f;
	
	// Residual swing on a world with no tilt, from its elliptical orbit alone.
	private const float MINIMUM_TILT_FACTOR = 0.12f;
	
	// The most a tile may swing either way of its mean. The swing grows in step with tilt,
	// and since the seasons in play follow it, a world tilted on its side would otherwise
	// bake its middle latitudes above 100 degrees each summer and freeze them below -80
	// each winter. An Earth-like world peaks around 35 in deep polar interiors, so only
	// steep tilts and a raised Season intensity ever reach this.
	private const float MAXIMUM_HALF_SWING = 40f;
	
	//// Public API
	
	public string Name => "Seasonality";
	
	public void Run(GenerationContext context)
	{
		// Scale the swing by the planet's tilt
		// Seasons exist because the planet is tilted, so the whole swing scales with it:
		// an upright world has near-constant temperatures year round.
		PlanetLayer layer = context.Layer;
		List<Tile> tiles = layer.Tiles;
		float tiltScale = Mathf.Max(MINIMUM_TILT_FACTOR, context.TiltFactor) * context.Tuning.seasonIntensity;
		
		// Swing each tile's mean either way
		for (int tileId = 0; tileId < tiles.Count; tileId++)
		{
			float latitudeFraction = Mathf.Clamp01(Mathf.Abs(layer.LongLatOf(tileId).y) / 90f);
			float baseSwing = Mathf.Lerp(EQUATOR_HALF_SWING, POLE_HALF_SWING, latitudeFraction);
			float swing = baseSwing * tiltScale * (1f + CONTINENTALITY_BOOST * context.Continentality[tileId]);
			
			// Hold extreme seasons to a survivable swing
			// Written as a comparison rather than Mathf.Min: the game's runtime rounds a value
			// passed through a method differently, which would shift every tile's extremes
			// by a hair even where the cap never applies.
			if (swing > MAXIMUM_HALF_SWING)
			{
				swing = MAXIMUM_HALF_SWING;
			}
			float mean = tiles[tileId].temperature;
			context.WinterMinimumTemperature[tileId] = mean - swing;
			context.SummerMaximumTemperature[tileId] = mean + swing;
		}
	}
}
