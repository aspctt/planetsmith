// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (C) 2026 aspctt

//// Dependencies

using System.Collections.Generic;
using RimWorld.Planet;
using UnityEngine;

namespace Planetsmith.Generation;

/// <summary>Shared per-tile geometry helpers for generation passes.</summary>
public static class TileGeometry
{
	//// Public API
	
	/// <summary>
	/// Returns the neighbour lying furthest upwind of the tile (the one whose
	/// direction is most opposed to the wind flow), or -1 if there is none. The list
	/// is only a buffer, which the caller keeps so that each thread has its own.
	/// </summary>
	public static int UpwindNeighbor(PlanetLayer layer, int tileId, Vector3 center, Vector3 wind, List<PlanetTile> neighbors)
	{
		// Gather the neighbours
		layer.GetTileNeighbors(tileId, neighbors);
		int tileCount = layer.Tiles.Count;
		
		// Keep the one lying most squarely against the wind
		float bestAlignment = 0f;
		int upwind = -1;
		foreach (PlanetTile neighbor in neighbors)
		{
			int neighborId = neighbor.tileId;
			if (neighborId < 0 || neighborId >= tileCount)
			{
				continue;
			}
			Vector3 direction = (layer.GetTileCenter(neighborId) - center).normalized;
			float alignment = Vector3.Dot(direction, wind);
			if (alignment < bestAlignment)
			{
				bestAlignment = alignment;
				upwind = neighborId;
			}
		}
		return upwind;
	}
}
