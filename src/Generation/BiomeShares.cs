// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (C) 2026 aspctt

//// Dependencies

using System.Collections.Generic;
using RimWorld;
using RimWorld.Planet;
using Verse;

namespace Planetsmith.Generation;

/// <summary>How much of a planet's land each of its biomes covers.</summary>
public sealed class BiomeShares
{
	//// Types
	
	/// <summary>A biome and the land tiles it covers.</summary>
	public readonly struct Entry
	{
		public readonly BiomeDef Biome;
		public readonly int TileCount;
		
		public Entry(BiomeDef biome, int tileCount)
		{
			Biome = biome;
			TileCount = tileCount;
		}
	}
	
	//// References and State
	
	/// <summary>
	/// The shares on the last world generated since the game started, or null before the
	/// first. Kept past that world, so the biome menu can show what its settings led to once
	/// the player steps back to the creation page to change them.
	/// </summary>
	public static BiomeShares? LastGenerated { get; private set; }
	
	/// <summary>The biomes on the planet's land, from the most common to the rarest.</summary>
	public readonly List<Entry> Ranked = new();
	
	private readonly Dictionary<BiomeDef, float> shares = new();
	
	//// Private Functions
	
	private BiomeShares(Dictionary<BiomeDef, int> counts, int land)
	{
		foreach (KeyValuePair<BiomeDef, int> count in counts)
		{
			Ranked.Add(new Entry(count.Key, count.Value));
			// A share of whole tile counts, so one side becomes a float to keep the division
			// from rounding down to nothing.
			shares[count.Key] = (float)count.Value / land;
		}
		Ranked.Sort(CompareByTileCount);
	}
	
	/// <summary>Orders biomes from the most tiles to the fewest, and equals by name so the order never changes.</summary>
	private static int CompareByTileCount(Entry first, Entry second)
	{
		int byCount = second.TileCount.CompareTo(first.TileCount);
		return byCount != 0 ? byCount : string.CompareOrdinal(first.Biome.defName, second.Biome.defName);
	}
	
	//// Public API
	
	/// <summary>The share of the land a biome covers, 0 when the planet has none of it.</summary>
	public float ShareOf(BiomeDef biome)
	{
		return shares.TryGetValue(biome, out float share) ? share : 0f;
	}
	
	public static BiomeShares Measure(PlanetLayer layer)
	{
		Dictionary<BiomeDef, int> counts = new();
		int land = 0;
		foreach (Tile tile in layer.Tiles)
		{
			BiomeDef? biome = tile.PrimaryBiome;
			if (tile.WaterCovered || biome == null)
			{
				continue;
			}
			land++;
			counts[biome] = counts.GetValueOrDefault(biome) + 1;
		}
		return new BiomeShares(counts, land);
	}
	
	/// <summary>Measures a world just generated and remembers its shares for the biome menu.</summary>
	public static void RecordGenerated(PlanetLayer layer)
	{
		LastGenerated = Measure(layer);
	}
}
