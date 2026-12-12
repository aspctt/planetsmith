// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (C) 2026 aspctt

//// Dependencies

using System.Collections.Generic;
using System.Linq;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace Planetsmith.Generation.Passes;

/// <summary>
/// Works out where the storm track runs over this planet's land (see
/// <see cref="StormTrack"/>). Runs right after the sea level is settled, since the high
/// ground that bends the track has to be where it will stay, and before the climate, which
/// is laid out along it.
/// </summary>
public sealed class StormTrackPass : IGenerationPass
{
	//// Constants
	
	// The latitudes whose ground the westerlies blow over, in degrees.
	private const float LOWEST_LATITUDE = 30f;
	private const float HIGHEST_LATITUDE = 65f;
	
	//// Private Functions
	
	/// <summary>Turns the summed heights at each sample into means, leaving samples with no tiles at sea level.</summary>
	private static float[] MeanHeights(float[] totals, int[] counts)
	{
		float[] means = new float[totals.Length];
		for (int sample = 0; sample < totals.Length; sample++)
		{
			means[sample] = counts[sample] > 0 ? totals[sample] / counts[sample] : 0f;
		}
		return means;
	}
	
	//// Public API
	
	public string Name => "StormTrack";
	
	public void Run(GenerationContext context)
	{
		// Add up the height of the ground along the middle latitudes
		// The sea counts as flat ground at sea level, so a continent stands out from the
		// ocean either side of it even where it has no mountains.
		PlanetLayer layer = context.Layer;
		List<Tile> tiles = layer.Tiles;
		float[] northTotals = new float[StormTrack.SAMPLES];
		float[] southTotals = new float[StormTrack.SAMPLES];
		int[] northCounts = new int[StormTrack.SAMPLES];
		int[] southCounts = new int[StormTrack.SAMPLES];
		for (int tileId = 0; tileId < tiles.Count; tileId++)
		{
			Vector2 longLat = layer.LongLatOf(tileId);
			float absoluteLatitude = Mathf.Abs(longLat.y);
			if (absoluteLatitude < LOWEST_LATITUDE || absoluteLatitude > HIGHEST_LATITUDE)
			{
				continue;
			}
			int sample = Mathf.FloorToInt(Mathf.Repeat(longLat.x + 180f, 360f) * StormTrack.SAMPLES / 360f) % StormTrack.SAMPLES;
			(longLat.y < 0f ? southTotals : northTotals)[sample] += Mathf.Max(0f, tiles[tileId].elevation);
			(longLat.y < 0f ? southCounts : northCounts)[sample]++;
		}
		
		// Bend the track over it
		context.StormTrack = StormTrack.Build(MeanHeights(northTotals, northCounts), MeanHeights(southTotals, southCounts), context.Seed, context.Tuning.stormTrackMeander);
		Log.Message($"[Planetsmith] Storm track swings between {-context.StormTrack.North.Min():F0}° toward the equator and {context.StormTrack.North.Max():F0}° toward the pole in the north, {-context.StormTrack.South.Min():F0}° and {context.StormTrack.South.Max():F0}° in the south.");
	}
}
