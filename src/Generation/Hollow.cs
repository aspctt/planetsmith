// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (C) 2026 aspctt

//// Dependencies

using System;
using System.Collections.Generic;

namespace Planetsmith.Generation;

/// <summary>
/// Works out which tiles lie under water once a hollow in the land has filled. Kept apart
/// from the pass that makes the lakes so it needs no world: it only reads heights, and asks
/// for a tile's neighbours.
/// </summary>
public static class Hollow
{
	//// Private Functions
	
	/// <summary>Adds the neighbours of a tile the water has just covered to its shore.</summary>
	private static void ExtendShore(int tileId, Action<int, List<int>> listNeighbors, List<int> neighbors, HashSet<int> reached, List<int> shore)
	{
		listNeighbors(tileId, neighbors);
		foreach (int neighbor in neighbors)
		{
			if (reached.Add(neighbor))
			{
				shore.Add(neighbor);
			}
		}
	}
	
	private static int FindLowest(List<int> shore, float[] heights)
	{
		int lowest = 0;
		for (int index = 1; index < shore.Count; index++)
		{
			if (heights[shore[index]] < heights[shore[lowest]])
			{
				lowest = index;
			}
		}
		return lowest;
	}
	
	//// Public API
	
	/// <summary>
	/// Lists the tiles under water in the hollow whose lowest point is the given tile, lowest
	/// first. The water rises tile by tile, always over the lowest part of its shore, until it
	/// would run out over the rim, covers as many tiles as allowed or stands as deep as
	/// allowed. A tile that water can leave comes back with none.
	///
	/// Stopping at the rim is what makes it a lake. Carried on past it, the water runs down
	/// the far side and follows the next valley for as long as it is allowed to.
	/// </summary>
	public static void Fill(int bottom, float[] heights, Action<int, List<int>> listNeighbors, int maximumTiles, float maximumDepth, List<int> water)
	{
		// Start from the lowest point
		List<int> neighbors = new();
		List<int> shore = new();
		HashSet<int> reached = new() { bottom };
		water.Clear();
		water.Add(bottom);
		float level = heights[bottom];
		ExtendShore(bottom, listNeighbors, neighbors, reached, shore);
		
		// Raise the water over the lowest part of its shore
		while (shore.Count > 0)
		{
			int lowest = FindLowest(shore, heights);
			int next = shore[lowest];
			if (heights[next] < level)
			{
				// The last tile covered was the rim, with lower ground behind it
				// The water stands just short of that height, so the rim comes back out along
				// with anything level with it.
				while (water.Count > 0 && heights[water[^1]] >= level)
				{
					water.RemoveAt(water.Count - 1);
				}
				return;
			}
			if (water.Count >= maximumTiles || heights[next] > heights[bottom] + maximumDepth)
			{
				return;
			}
			
			level = heights[next];
			water.Add(next);
			shore.RemoveAt(lowest);
			ExtendShore(next, listNeighbors, neighbors, reached, shore);
		}
	}
}
