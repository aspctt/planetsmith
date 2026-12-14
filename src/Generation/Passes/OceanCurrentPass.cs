// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (C) 2026 aspctt

//// Dependencies

using System.Collections.Generic;
using RimWorld.Planet;
using UnityEngine;

namespace Planetsmith.Generation.Passes;

/// <summary>
/// Coastal climate anomalies from the sea and its currents. Which coast of a
/// landmass you are on matters enormously on a real planet, and the deciding factor
/// is whether the prevailing wind arrives off the water or off the land.
///
/// Where the wind blows onshore, the sea hands the coast mild, moist air, so those
/// shores run warmer and wetter than their latitude suggests. Where it blows
/// offshore in the subtropics, water welling up from the deep runs cold along the
/// shore: it chills the air and kills the rainfall, which is how Earth ends up with
/// deserts (the Atacama, the Namib) sitting directly on an ocean.
///
/// The onshore/offshore call is made once at the waterline, where the advected
/// moisture still cleanly reflects wind direction, and is then carried inland across
/// the coastal band. Testing every tile against the moisture directly would instead
/// measure distance from the sea, since moisture decays inland on any coast, and
/// would wrongly flip a genuine maritime coast to offshore a few tiles in.
/// </summary>
public sealed class OceanCurrentPass : IGenerationPass
{
	//// Types
	
	/// <summary>Which way the wind crosses a tile in the coastal band.</summary>
	private enum CoastWind : sbyte
	{
		Unclassified = 0,
		Onshore = 1,
		Offshore = -1,
	}
	
	//// Constants
	
	// How far inland each influence reaches, in an ordinary planet's tiles. Upwelling
	// deserts hug the shore far more tightly than general maritime mildness.
	private const int COASTAL_REACH = 6;
	private const int UPWELLING_REACH = 3;
	
	// Distance of the land touching the sea.
	private const int SHORELINE_DISTANCE = 1;
	
	// Share of ocean moisture still in the air above which a shoreline tile counts
	// as having the wind at its back off the water, on an ordinary planet.
	private const float ONSHORE_MOISTURE = 0.75f;
	
	// How fast the share of sea air a coast needs to count as onshore grows with the width of
	// its tiles. Wide tiles round off the bays and headlands of a shore, and more of them
	// touch some sea upwind. Fitted on three seeds, where it keeps the same half of every
	// planet's shores onshore.
	private const float SEA_SHARE_WIDTH_POWER = 0.25f;
	
	// The most sea air a coast on wide tiles is ever asked for. A shore with nothing but sea
	// upwind has a share of 1, so with the reach dial turned down the growth above could ask
	// for more than any coast can have, and leave a small planet without a mild shore.
	private const float MAXIMUM_WIDE_SEA_SHARE = 0.95f;
	
	// Onshore wind: mild, damp maritime air.
	private const float MARITIME_WARMING = 2.5f;
	private const float MARITIME_RAIN_BOOST = 0.25f;
	
	// Offshore wind over subtropical upwelling: cold water, suppressed rainfall.
	private const float UPWELLING_COOLING = 3.5f;
	private const float UPWELLING_RAIN_SUPPRESSION = 0.55f;
	private const float UPWELLING_MINIMUM_LATITUDE = 12f;
	private const float UPWELLING_MAXIMUM_LATITUDE = 38f;
	
	//// References and State
	
	private static readonly List<PlanetTile> neighbors = new();
	
	//// Private Functions
	
	/// <summary>
	/// How strongly the sea is felt on a tile, when what it does there reaches so many of an
	/// ordinary planet's tiles inland. It fades evenly from the shore, and a wide tile gets the
	/// average over the ground it covers, with nothing from the part past the reach. Read at
	/// its middle alone, a tile wider than the reach would feel all of it or nothing.
	/// </summary>
	private static float InfluenceOver(TileScale scale, int coastDistance, int reach)
	{
		// Find the part of the tile within reach
		// The reach ends at the far edge of its last tile.
		float start = scale.DistanceToEdge(coastDistance);
		float end = Mathf.Min(scale.DistanceToEdge(coastDistance + 1), reach + 0.5f);
		if (end <= start)
		{
			return 0f;
		}
		
		float middle = (start + end) * 0.5f;
		return Mathf.Clamp01(1f - (middle - 1f) / COASTAL_REACH) * ((end - start) / scale.Width);
	}
	
	/// <summary>
	/// The moisture air settles at as it runs along a straight shore, where this share of it
	/// comes fresh off the sea at every tile and the tile leaves so much of what arrives.
	/// </summary>
	private static float ShoreMoisture(float seaShare, float leftAfterTile)
	{
		return leftAfterTile * seaShare / (1f - leftAfterTile * (1f - seaShare));
	}
	
	/// <summary>
	/// Labels every tile in the coastal band as sitting on an onshore or offshore
	/// wind. Tiles touching the sea are judged from the moisture the wind carries;
	/// tiles further in adopt the verdict of the shore they belong to, walking out
	/// one ring at a time so a coastal strip stays of one mind.
	/// </summary>
	private static CoastWind[] ClassifyCoast(GenerationContext context, PlanetLayer layer, int count)
	{
		// Work out how moist the wind has to be on tiles of this width
		// The limit stands for a share of the arriving air coming fresh off the sea. A wide
		// tile keeps less of the same air, so the share is what is carried over to it. Holding
		// wide tiles to the ordinary limit called nearly every coast of a small planet offshore.
		TileScale scale = context.TileScale;
		float retention = MoistureAdvectionPass.Retention(context.Tuning);
		float left = scale.LeftAfterTile(retention);
		float seaShare = ONSHORE_MOISTURE * (1f - retention) / (retention * (1f - ONSHORE_MOISTURE));
		float wideSeaShare = Mathf.Min(seaShare * Mathf.Pow(scale.Width, SEA_SHARE_WIDTH_POWER), Mathf.Max(seaShare, MAXIMUM_WIDE_SEA_SHARE));
		float onshoreMoisture = ONSHORE_MOISTURE * (ShoreMoisture(wideSeaShare, left) / ShoreMoisture(seaShare, retention)) * (scale.LeftOverTile(retention) / left);
		
		// Judge the shoreline by the moisture the wind brings
		List<Tile> tiles = layer.Tiles;
		CoastWind[] wind = new CoastWind[count];
		for (int tileId = 0; tileId < count; tileId++)
		{
			if (tiles[tileId].elevation > 0f && context.CoastDistance[tileId] == SHORELINE_DISTANCE)
			{
				wind[tileId] = context.OceanicMoisture[tileId] >= onshoreMoisture ? CoastWind.Onshore : CoastWind.Offshore;
			}
		}
		
		// Carry each verdict inland, one ring at a time
		for (int ring = SHORELINE_DISTANCE + 1; scale.DistanceToEdge(ring) < COASTAL_REACH + 0.5f; ring++)
		{
			for (int tileId = 0; tileId < count; tileId++)
			{
				if (wind[tileId] != CoastWind.Unclassified || tiles[tileId].elevation <= 0f || context.CoastDistance[tileId] != ring)
				{
					continue;
				}
				layer.GetTileNeighbors(tileId, neighbors);
				foreach (PlanetTile neighbor in neighbors)
				{
					int neighborId = neighbor.tileId;
					if (neighborId < 0 || neighborId >= count || context.CoastDistance[neighborId] != ring - 1)
					{
						continue;
					}
					if (wind[neighborId] != CoastWind.Unclassified)
					{
						wind[tileId] = wind[neighborId];
						break;
					}
				}
			}
		}
		
		return wind;
	}
	
	//// Public API
	
	public string Name => "OceanCurrents";
	
	public void Run(GenerationContext context)
	{
		PlanetLayer layer = context.Layer;
		List<Tile> tiles = layer.Tiles;
		int count = tiles.Count;
		CoastWind[] wind = ClassifyCoast(context, layer, count);
		float influence = context.Tuning.coastalInfluence;
		
		for (int tileId = 0; tileId < count; tileId++)
		{
			// Skip tiles outside the coastal band
			CoastWind kind = wind[tileId];
			if (kind == CoastWind.Unclassified)
			{
				continue;
			}
			
			// Warm and wet the coast the wind blows onto
			int coastDistance = context.CoastDistance[tileId];
			Tile tile = tiles[tileId];
			if (kind == CoastWind.Onshore)
			{
				float mildness = InfluenceOver(context.TileScale, coastDistance, COASTAL_REACH);
				tile.temperature += MARITIME_WARMING * mildness * influence;
				tile.rainfall *= 1f + MARITIME_RAIN_BOOST * mildness * influence;
				context.CoastalAnomaly[tileId] = mildness;
				continue;
			}
			
			// Chill and dry the subtropical coast the wind blows off
			float upwelling = InfluenceOver(context.TileScale, coastDistance, UPWELLING_REACH);
			if (upwelling <= 0f)
			{
				continue;
			}
			float absoluteLatitude = Mathf.Abs(layer.LongLatOf(tileId).y);
			if (absoluteLatitude >= UPWELLING_MINIMUM_LATITUDE && absoluteLatitude <= UPWELLING_MAXIMUM_LATITUDE)
			{
				tile.temperature -= UPWELLING_COOLING * upwelling * influence;
				// Held at nothing, since the dial turned up far enough would take more rain than
				// there is
				tile.rainfall *= Mathf.Max(0f, 1f - UPWELLING_RAIN_SUPPRESSION * upwelling * influence);
				context.CoastalAnomaly[tileId] = -upwelling;
			}
		}
	}
}
