// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (C) 2026 aspctt

//// Dependencies

using System;
using System.Collections.Generic;
using RimWorld.Planet;
using UnityEngine;

namespace Planetsmith.Generation.Passes;

/// <summary>
/// Traces where the rain goes once it lands. Water runs downhill, so each patch of
/// ground sheds its rainfall onto the lowest neighbour it touches, and that neighbour
/// passes on everything it received along with its own. Work down the slopes from the
/// peaks and the totals build: ridges carry almost nothing, valley floors gather
/// whole watersheds, and the places rivers would run stand out on their own.
///
/// Tiles ringed entirely by higher ground keep what reaches them, which is the right
/// answer rather than an oversight: that is how a basin with no outlet to the sea
/// works, and it is where salt flats and inland lakes belong.
///
/// The totals span such a range that they are stored on a logarithmic scale, so a
/// mere damp hollow can still be told apart from a major river's floodplain. The
/// number of tiles draining through each one is counted alongside.
/// </summary>
public sealed class DrainagePass : IGenerationPass
{
	//// Constants
	
	/// <summary>Accumulated flow (in mm of gathered rainfall) treated as a full watercourse.</summary>
	public const float FULL_FLOW = 400000f;
	
	// Downhill neighbour of a tile every neighbour stands above.
	private const int NO_OUTLET = -1;
	
	//// Private Functions
	
	/// <summary>
	/// The neighbour water would run to, or -1 when every neighbour stands higher.
	/// Ocean counts, so coastal tiles drain to the sea rather than pooling.
	/// </summary>
	private static int LowestNeighbor(PlanetLayer layer, List<Tile> tiles, int tileId, int count, List<PlanetTile> neighbors)
	{
		layer.GetTileNeighbors(tileId, neighbors);
		float lowest = tiles[tileId].elevation;
		int result = NO_OUTLET;
		foreach (PlanetTile neighbor in neighbors)
		{
			int neighborId = neighbor.tileId;
			if (neighborId < 0 || neighborId >= count)
			{
				continue;
			}
			float elevation = tiles[neighborId].elevation;
			if (elevation < lowest)
			{
				lowest = elevation;
				result = neighborId;
			}
		}
		return result;
	}
	
	//// Public API
	
	public string Name => "Drainage";
	
	public void Run(GenerationContext context)
	{
		// Give each land tile the water that fell on it
		PlanetLayer layer = context.Layer;
		List<Tile> tiles = layer.Tiles;
		int count = tiles.Count;
		int[] downhill = new int[count];
		float[] flow = new float[count];
		int[] upstream = context.UpstreamTiles;
		List<int> landTiles = new(count);
		for (int tileId = 0; tileId < count; tileId++)
		{
			if (tiles[tileId].elevation <= 0f)
			{
				continue;
			}
			landTiles.Add(tileId);
			flow[tileId] = Mathf.Max(0f, tiles[tileId].rainfall);
			upstream[tileId] = 1;
		}
		
		void FindOutlets(int start, int end)
		{
			List<PlanetTile> neighbors = new();
			for (int tileId = start; tileId < end; tileId++)
			{
				downhill[tileId] = tiles[tileId].elevation > 0f ? LowestNeighbor(layer, tiles, tileId, count, neighbors) : NO_OUTLET;
			}
		}
		
		TileWork.ForEachRange(count, FindOutlets);
		
		// Pass the water downhill, highest ground first
		// Settle the high ground first so every tile has already collected from upstream
		// by the time it hands its own total onwards.
		// Sorted by a plain list of heights, negated to put the highest first. Comparing the
		// tiles themselves took five sixths of the whole pass.
		int[] order = landTiles.ToArray();
		float[] depths = new float[order.Length];
		for (int index = 0; index < order.Length; index++)
		{
			depths[index] = -tiles[order[index]].elevation;
		}
		Array.Sort(depths, order);
		foreach (int tileId in order)
		{
			int next = downhill[tileId];
			if (next >= 0 && tiles[next].elevation > 0f)
			{
				flow[next] += flow[tileId];
				upstream[next] += upstream[tileId];
			}
		}
		
		// Store the flow on a logarithmic scale
		float logFull = Mathf.Log(FULL_FLOW + 1f);
		for (int tileId = 0; tileId < count; tileId++)
		{
			if (tiles[tileId].elevation <= 0f)
			{
				continue;
			}
			context.FlowAccumulation[tileId] = Mathf.Clamp01(Mathf.Log(flow[tileId] + 1f) / logFull);
		}
	}
}
