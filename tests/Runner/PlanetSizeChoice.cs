// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (C) 2026 aspctt

//// Dependencies

using System;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Planetsmith.Generation;

namespace Planetsmith.TestRunner;

/// <summary>
/// Sets the size of the planet a world is made on. The game offers no such choice, but My
/// Little Planet and Worldbuilder both add a slider for it, and this is the value they write.
/// </summary>
public static class PlanetSizeChoice
{
	//// Constants
	
	/// <summary>The size of the game's ordinary planet. Each step below it leaves a third of the tiles.</summary>
	public const int DEFAULT_SIZE = 10;
	
	// Each step down leaves a third of the tiles, and how far the widths may miss that by
	private const float TILES_PER_STEP = 3f;
	private const float WIDTH_TOLERANCE = 0.001f;
	
	//// Public API
	
	/// <summary>
	/// Makes a size the one the next world gets. It lives on a def the whole session shares, so
	/// every world has to choose one, the ordinary size included.
	/// </summary>
	public static void Choose(int size)
	{
		PlanetLayerSettingsDefOf.Surface.settings.subdivisions = size;
	}
	
	/// <summary>
	/// Throws when a planet did not come out in the size asked for. Another mod can write the
	/// setting back, and an ordinary planet would then pass for a small one that kept its
	/// climate. Planetsmith is asked for the width of the tiles, so this also shows that it
	/// reads real planets right.
	/// </summary>
	public static void Verify(World world, int size)
	{
		float expected = Mathf.Pow(TILES_PER_STEP, (DEFAULT_SIZE - size) * 0.5f);
		float width = TileScale.Of(world.grid.Surface).Width;
		if (Mathf.Abs(width / expected - 1f) > WIDTH_TOLERANCE)
		{
			throw new InvalidOperationException($"The job asked for a planet of size {size}, with tiles {expected:F3} times as wide as usual, and got {world.grid.Surface.TilesCount} tiles {width:F3} times as wide.");
		}
	}
}
