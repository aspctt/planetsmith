// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (C) 2026 aspctt

//// Dependencies

using RimWorld.Planet;
using UnityEngine;

namespace Planetsmith.Generation;

/// <summary>
/// How wide a planet's tiles are, next to the tiles of the game's ordinary planet.
///
/// The climate model counts distance in tiles and was fitted to that planet, where 20 of them
/// take you out of the sea's reach. Mods that change a planet's size leave its continents as
/// they are and cut them into fewer, wider tiles, or more and narrower ones. Counted in plain
/// tiles, sea air crossed half a continent on a small planet and its deserts all but went.
/// Everything that reaches, fades or gathers over a distance goes through here instead, so a
/// seed keeps its climate whatever the size. On an ordinary planet every answer is exactly
/// the number that went in, so no seed there changes.
/// </summary>
public sealed class TileScale
{
	//// Constants
	
	/// <summary>The tiles of the game's ordinary planet.</summary>
	public static readonly TileScale NORMAL = new(1f);
	
	// The width of an ordinary planet's average tile over the planet's radius.
	private const float NORMAL_RELATIVE_WIDTH = 0.004957625f;
	
	// Each step down in size leaves a third of the tiles, so they are wider by its root.
	private const float TILES_PER_SIZE_STEP = 3f;
	
	//// References and State
	
	/// <summary>How many of an ordinary planet's tiles would fit side by side across one of these.</summary>
	public readonly float Width;
	
	/// <summary>How many of an ordinary planet's tiles would cover the ground one of these does.</summary>
	public float Area => Width * Width;
	
	//// Public API
	
	public TileScale(float width)
	{
		Width = width;
	}
	
	public static TileScale Of(PlanetLayer layer)
	{
		return Of(layer.AverageTileSize, layer.Radius);
	}
	
	/// <summary>
	/// The scale of tiles of a given average width on a planet of a given radius. The average
	/// moves by a percent or so with how much of the planet is made, so it is taken to the
	/// nearest size a planet can have. An ordinary planet then comes out at exactly 1 at any
	/// coverage.
	/// </summary>
	public static TileScale Of(float averageWidth, float radius)
	{
		float ratio = averageWidth / radius / NORMAL_RELATIVE_WIDTH;
		int halfSteps = Mathf.RoundToInt(2f * Mathf.Log(ratio) / Mathf.Log(TILES_PER_SIZE_STEP));
		return halfSteps == 0 ? NORMAL : new TileScale(Mathf.Pow(TILES_PER_SIZE_STEP, halfSteps * 0.5f));
	}
	
	/// <summary>
	/// How far the middle of a tile lies, counted in an ordinary planet's tiles, when it is so
	/// many tiles away. Measured from where the first tile starts, half a tile before its
	/// middle, so the shore stays the shore on a planet of any size.
	/// </summary>
	public float DistanceTo(int tiles)
	{
		return (tiles - 0.5f) * Width + 0.5f;
	}
	
	/// <summary>How far the near edge of a tile lies, counted the same way. The tile's far edge is the near edge of the next.</summary>
	public float DistanceToEdge(int tiles)
	{
		return (tiles - 1) * Width + 0.5f;
	}
	
	/// <summary>How many tiles away a distance counted in an ordinary planet's tiles lies. Undoes <see cref="DistanceTo"/>.</summary>
	public float TilesAt(float distance)
	{
		return (distance - 0.5f) / Width + 0.5f;
	}
	
	/// <summary>The share of something left after crossing one tile, from what one of an ordinary planet's tiles leaves.</summary>
	public float LeftAfterTile(float leftAfterNormalTile)
	{
		return Mathf.Pow(leftAfterNormalTile, Width);
	}
	
	/// <summary>
	/// The share of something left on average over the ground of a tile, where
	/// <see cref="LeftAfterTile"/> is what is left once it is crossed. That is the same on an
	/// ordinary planet, whose tiles are each read at a single point.
	/// </summary>
	public float LeftOverTile(float leftAfterNormalTile)
	{
		return leftAfterNormalTile * ((1f - LeftAfterTile(leftAfterNormalTile)) / (Width * (1f - leftAfterNormalTile)));
	}
	
	/// <summary>How many tiles it takes to cover a distance counted in an ordinary planet's tiles.</summary>
	public int TilesToCover(int distance)
	{
		return Mathf.Max(1, Mathf.CeilToInt(distance / Width));
	}
}
