// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (C) 2026 aspctt

//// Dependencies

using System.Collections.Generic;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace Planetsmith.Generation.Passes;

/// <summary>
/// Fills the hollows that rivers run into but never out of. Drainage has already
/// worked out how much water crosses every tile; where a great deal of it arrives at
/// ground ringed entirely by higher land, it has nowhere left to go and stands there.
/// That is how the Caspian and the Great Salt Lake came to be, and it is the one
/// place a large body of water belongs nowhere near a coast.
///
/// The hollow is flooded up to the lip of the surrounding land, unless it is too deep or too
/// wide for that, so a shallow wide basin becomes a broad lake and a tight one a small tarn.
///
/// The game takes a tile for water only when it lies below sea level, and has no other way
/// to hold a lake up in the hills. The whole lake is therefore lowered until its surface
/// stands there, however high the hollow was, and the lake and ocean biomes claim it on
/// their own. Lowering it by a fixed amount instead left every hollow more than 30m up dry,
/// which was nearly all of them. The climate is finished by then, so the water keeps the
/// temperature of the height it really lies at.
///
/// Runs after drainage, which tells it where the water goes, and before the biome
/// pass, which needs the finished coastline.
/// </summary>
public sealed class BasinLakePass : IGenerationPass
{
	//// Constants
	
	// Share of the landscape's runoff a hollow must gather before it holds a lake. Read
	// this against the logarithmic scale it is measured on, not as a plain fraction:
	// because the flow field is compressed, even a middling-looking figure here amounts
	// to barely one tile's rainfall, which every dip in the ground clears. This asks for
	// something closer to a hundred tiles draining in on an ordinary planet.
	private const float MINIMUM_INFLOW = 0.855f;
	
	// Most tiles one lake may cover, so a vast flat interior cannot become a sea. This is
	// also the most the game still calls a lake. It names anything larger ocean, and starts
	// rivers from it as it would from a coast. Wider tiles make the same lake out of fewer, but
	// narrower ones cannot have more than the game allows.
	private const int MAXIMUM_LAKE_TILES = 15;
	
	// Fewest tiles that make a lake; a single dimple is a puddle.
	private const int MINIMUM_LAKE_TILES = 2;
	
	// How far above the deepest point the water may climb, which keeps a deep hollow from
	// filling to the top of the mountains around it.
	private const float MAXIMUM_LAKE_DEPTH = 50f;
	
	// Metres of water over the shallowest part of a lake.
	private const float SHORE_DEPTH = 30f;
	
	//// Private Functions
	
	/// <summary>The height of every tile before any lake is made.</summary>
	private static float[] CopyHeights(List<Tile> tiles)
	{
		float[] heights = new float[tiles.Count];
		for (int tileId = 0; tileId < heights.Length; tileId++)
		{
			heights[tileId] = tiles[tileId].elevation;
		}
		return heights;
	}
	
	/// <summary>Lowers a lake until its surface stands at sea level, keeping the shape of its bed.</summary>
	private static void Sink(List<Tile> tiles, float[] heights, List<int> lake, float[] lakeSurface)
	{
		// The tiles come lowest first, so the last one is where the water is shallowest
		float shallowest = heights[lake[^1]];
		foreach (int tileId in lake)
		{
			lakeSurface[tileId] = shallowest;
			tiles[tileId].elevation = heights[tileId] - shallowest - SHORE_DEPTH;
			tiles[tileId].hilliness = Hilliness.Flat;
		}
	}
	
	/// <summary>
	/// The share of the runoff a lake needs on tiles of a given width. A planet cut into fewer,
	/// wider tiles has less draining into any one of them, and by the ordinary measure its lakes
	/// all but went. Asking for as many times less as the tiles are wider keeps about the same
	/// share of the land under these lakes on every size.
	/// </summary>
	private static float MinimumInflow(TileScale scale)
	{
		return MINIMUM_INFLOW - Mathf.Log(scale.Width) / Mathf.Log(DrainagePass.FULL_FLOW + 1f);
	}
	
	//// Public API
	
	public string Name => "BasinLakes";
	
	public void Run(GenerationContext context)
	{
		// Sanity check
		// On a planet type that allows no sea or lake, the water would keep a land biome.
		if (context.Planet is { CanHaveWater: false })
		{
			return;
		}
		
		// Read the ground as it is before any lake
		// A lake already made would otherwise look like the sea to the hollow beside it.
		PlanetLayer layer = context.Layer;
		List<Tile> tiles = layer.Tiles;
		float[] heights = CopyHeights(tiles);
		List<PlanetTile> layerNeighbors = new();
		
		void ListNeighbors(int tileId, List<int> neighbors)
		{
			neighbors.Clear();
			layer.GetTileNeighbors(tileId, layerNeighbors);
			foreach (PlanetTile neighbor in layerNeighbors)
			{
				if (neighbor.tileId >= 0 && neighbor.tileId < heights.Length)
				{
					neighbors.Add(neighbor.tileId);
				}
			}
		}
		
		// Fill every hollow enough water drains into
		List<int> lake = new();
		int maximumTiles = Mathf.Clamp(Mathf.RoundToInt(MAXIMUM_LAKE_TILES / context.TileScale.Area), MINIMUM_LAKE_TILES, MAXIMUM_LAKE_TILES);
		float minimumInflow = MinimumInflow(context.TileScale);
		int lakes = 0;
		int lakeTiles = 0;
		for (int tileId = 0; tileId < heights.Length; tileId++)
		{
			// Skip the sea, the lakes made so far and ground too little water reaches
			if (tiles[tileId].elevation <= 0f || context.FlowAccumulation[tileId] < minimumInflow)
			{
				continue;
			}
			
			// Most of these are valley floors the water runs on from, which hold none
			Hollow.Fill(tileId, heights, ListNeighbors, maximumTiles, MAXIMUM_LAKE_DEPTH, lake);
			if (lake.Count < MINIMUM_LAKE_TILES)
			{
				continue;
			}
			Sink(tiles, heights, lake, context.LakeSurface);
			lakes++;
			lakeTiles += lake.Count;
		}
		
		// Report the lakes
		if (lakes > 0)
		{
			Log.Message($"[Planetsmith] Filled {lakes} inland hollows with water, covering {lakeTiles} tiles.");
		}
	}
}
