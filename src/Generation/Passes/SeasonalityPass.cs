// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (C) 2026 aspctt

//// Dependencies

using System.Collections.Generic;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace Planetsmith.Generation.Passes;

/// <summary>
/// Derives each tile's seasonal temperature extremes (coldest and warmest of the
/// year) around its annual mean. The swing grows with latitude (poles have long
/// dark winters) and with continentality (the sea moderates coasts, so interiors
/// bake in summer and freeze in winter). These extremes feed the biome scoring
/// gates; vanilla biome workers only see the annual mean, so this is where
/// Planetsmith adds the "a warm average with a lethal winter isn't tropical" rule.
/// They are also the seasons the game plays on the finished world (see
/// PlanetsmithSeasons), so the year a biome was chosen for is the year a colony gets. An
/// Alien Worlds planet type with a swing of its own keeps it, calmed by the sea as usual.
/// </summary>
public sealed class SeasonalityPass : IGenerationPass
{
	//// Constants
	
	// Half of the summer-to-winter swing (deg C) at the equator and at the poles.
	private const float EQUATOR_HALF_SWING = 3f;
	private const float POLE_HALF_SWING = 22f;
	
	// Extra swing in deep interiors relative to the coast.
	private const float CONTINENTALITY_BOOST = 0.6f;
	
	// The boost halfway between the coast and the deep interior. A planet type's swing means
	// its land as a whole, so it lands there: coasts stay a quarter under it and interiors
	// go as much over.
	private const float TYPICAL_BOOST = 1f + CONTINENTALITY_BOOST * 0.5f;
	
	// Residual swing on a world with no tilt, from its elliptical orbit alone.
	private const float MINIMUM_TILT_FACTOR = 0.12f;
	
	// The most a tile may swing either way of its mean. The swing grows in step with tilt,
	// and since the seasons in play follow it, a world tilted on its side would otherwise
	// bake its middle latitudes above 100 degrees each summer and freeze them below -80
	// each winter. An Earth-like world peaks around 35 in deep polar interiors, so only
	// steep tilts and a raised Season intensity ever reach this.
	private const float MAXIMUM_HALF_SWING = 40f;
	
	//// Private Functions
	
	/// <summary>How far a planet type's own swing carries a coast, before the interior's boost.</summary>
	private static float CoastSwing(SimpleCurve typeSwing, PlanetTile tile)
	{
		// Asked by the game's own measure of how far a tile is from the equator, which is how
		// the game reads this curve in play. It runs ahead of the latitude: halfway to the pole
		// in degrees is already 0.71 of the way by it.
		return Mathf.Max(0f, typeSwing.Evaluate(Find.WorldGrid.DistanceFromEquatorNormalized(tile))) / TYPICAL_BOOST;
	}
	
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
		SimpleCurve? typeSwing = context.Planet?.SeasonalSwing;
		
		// Swing each tile's mean either way
		for (int tileId = 0; tileId < tiles.Count; tileId++)
		{
			float latitudeFraction = Mathf.Clamp01(Mathf.Abs(layer.LongLatOf(tileId).y) / 90f);
			float baseSwing = typeSwing != null ? CoastSwing(typeSwing, tiles[tileId].tile) : Mathf.Lerp(EQUATOR_HALF_SWING, POLE_HALF_SWING, latitudeFraction);
			
			// The limit only stops the tilt and the dials from running away, so a planet type
			// that asks for more than that gets it
			float limit = Mathf.Max(MAXIMUM_HALF_SWING, baseSwing * (1f + CONTINENTALITY_BOOST));
			float swing = Mathf.Min(limit, baseSwing * tiltScale * (1f + CONTINENTALITY_BOOST * context.Continentality[tileId]));
			float mean = tiles[tileId].temperature;
			context.WinterMinimumTemperature[tileId] = mean - swing;
			context.SummerMaximumTemperature[tileId] = mean + swing;
		}
	}
}
