// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (C) 2026 aspctt

//// Dependencies

using System.Collections.Generic;
using NUnit.Framework;
using Planetsmith.Generation;

namespace Planetsmith.UnitTests;

/// <summary>Checks that water gathering in a hollow stops at its rim, and at the limits it is given.</summary>
[TestFixture]
public class HollowTests
{
	//// Constants
	
	// Limits high enough that only the ground holds the water
	private const int ANY_SIZE = 1000;
	private const float ANY_DEPTH = 10000f;
	
	//// Private Functions
	
	/// <summary>
	/// The tiles under water in a row of ground, where every tile touches the ones either side
	/// of it. A row is enough to show a rim, and its heights can be read off the test.
	/// </summary>
	private static List<int> FillRow(int bottom, float[] heights, int maximumTiles, float maximumDepth)
	{
		void ListNeighbors(int tileId, List<int> neighbors)
		{
			neighbors.Clear();
			if (tileId > 0)
			{
				neighbors.Add(tileId - 1);
			}
			if (tileId < heights.Length - 1)
			{
				neighbors.Add(tileId + 1);
			}
		}
		
		List<int> water = new();
		Hollow.Fill(bottom, heights, ListNeighbors, maximumTiles, maximumDepth, water);
		return water;
	}
	
	//// Public API
	
	[Test]
	public void WaterStopsAtTheLowerRim()
	{
		// The rim on the right is the lower one, with a deeper valley behind it
		float[] heights = { 900f, 420f, 400f, 410f, 430f, 300f, 200f, 100f };
		
		Assert.That(FillRow(2, heights, ANY_SIZE, ANY_DEPTH), Is.EqualTo(new[] { 2, 3, 1 }));
	}
	
	[Test]
	public void WaterStopsAtARimBesideTheSea()
	{
		float[] heights = { 900f, 40f, 30f, 50f, -20f };
		
		Assert.That(FillRow(2, heights, ANY_SIZE, ANY_DEPTH), Is.EqualTo(new[] { 2, 1 }));
	}
	
	[Test]
	public void GroundWaterCanLeaveHoldsNone()
	{
		float[] heights = { 500f, 400f, 300f, 200f };
		
		Assert.That(FillRow(2, heights, ANY_SIZE, ANY_DEPTH), Is.Empty);
	}
	
	[Test]
	public void FlatGroundAboveAValleyHoldsNone()
	{
		// Level with the tile beside it, which the water leaves by
		float[] heights = { 500f, 300f, 300f, 200f };
		
		Assert.That(FillRow(1, heights, ANY_SIZE, ANY_DEPTH), Is.Empty);
	}
	
	[Test]
	public void WaterStopsAtTheDepthAllowed()
	{
		float[] heights = { 900f, 440f, 400f, 460f, 900f };
		
		Assert.That(FillRow(2, heights, ANY_SIZE, 50f), Is.EqualTo(new[] { 2, 1 }));
	}
	
	[Test]
	public void WaterStopsAtTheSizeAllowed()
	{
		float[] heights = { 900f, 430f, 420f, 400f, 410f, 440f, 900f };
		
		Assert.That(FillRow(3, heights, 3, ANY_DEPTH), Is.EqualTo(new[] { 3, 4, 2 }));
	}
	
	[Test]
	public void AHollowTheSizeAllowedStillStopsAtItsRim()
	{
		// The rim is the last tile the limit has room for
		float[] heights = { 900f, 400f, 410f, 430f, 300f };
		
		Assert.That(FillRow(1, heights, 3, ANY_DEPTH), Is.EqualTo(new[] { 1, 2 }));
	}
}
