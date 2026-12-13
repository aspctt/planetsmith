// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (C) 2026 aspctt

//// Dependencies

using System.Collections.Generic;
using RimWorld.Planet;
using Verse;

namespace Planetsmith.Generation.Passes;

/// <summary>
/// Gives the land of an Alien Worlds planet type as much rain as the type meant it to have.
/// The type's rainfall is what its author wants on the ground, while the passes before this
/// one only ever expected to start from rain they would go on to take from the interiors:
/// left alone, they dry such a planet out by a quarter or so. Where the rain falls stays as
/// they left it, and only the total is put back.
///
/// Does nothing on any other planet. Runs after the last pass that moves rain, and before
/// aridity, which weighs the final rainfall.
/// </summary>
public sealed class RainfallTotalPass : IGenerationPass
{
	//// Public API
	
	public string Name => "RainfallTotal";
	
	public void Run(GenerationContext context)
	{
		// Sanity check
		if (context.Planet is not { HasOwnRainfall: true })
		{
			return;
		}
		float rainfall = context.MeasureLandRainfall();
		if (rainfall <= 0f)
		{
			return;
		}
		
		// Scale every tile's rain by the same amount
		// The monsoon's part scales along with the rest, since the map modes work that part
		// out again from its strength.
		float intended = context.VanillaRainfallMean * context.Tuning.rainfallScale;
		float factor = intended / rainfall;
		List<Tile> tiles = context.Layer.Tiles;
		for (int tileId = 0; tileId < tiles.Count; tileId++)
		{
			Tile tile = tiles[tileId];
			if (tile.elevation > 0f)
			{
				tile.rainfall *= factor;
				context.MonsoonStrength[tileId] *= factor;
			}
		}
		Log.Message($"[Planetsmith] Set the land's rain to {intended:F0}mm, the planet type's own with the rainfall dials applied, from {rainfall:F0}mm.");
	}
}
