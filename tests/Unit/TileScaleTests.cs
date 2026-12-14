// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (C) 2026 aspctt

//// Dependencies

using NUnit.Framework;
using UnityEngine;
using Planetsmith.Generation;

namespace Planetsmith.UnitTests;

/// <summary>Checks that distances keep their length on planets cut into wider or narrower tiles.</summary>
[TestFixture]
public class TileScaleTests
{
	//// Constants
	
	private const float TOLERANCE = 0.001f;
	private const float RADIUS = 100f;
	
	// The game's average tile widths on a planet of that radius, whole and at 30% coverage
	private const float ORDINARY_WIDTH = 0.4957625f;
	private const float ORDINARY_WIDTH_AT_30_PERCENT = 0.4996656f;
	private const float ONE_STEP_SMALLER_WIDTH = 0.8586725f;
	private const float TWO_STEPS_SMALLER_WIDTH = 1.487196f;
	private const float ONE_STEP_LARGER_WIDTH_AT_30_PERCENT = 0.2884826f;
	
	//// Public API
	
	[TestCase(ORDINARY_WIDTH)]
	[TestCase(ORDINARY_WIDTH_AT_30_PERCENT)]
	public void AnOrdinaryPlanetIsExactlyNormal(float averageWidth)
	{
		// Anything but exactly 1 would change every seed there is
		Assert.That(TileScale.Of(averageWidth, RADIUS).Width, Is.EqualTo(1f));
	}
	
	[TestCase(ONE_STEP_SMALLER_WIDTH, 1.7320508f)]
	[TestCase(TWO_STEPS_SMALLER_WIDTH, 3f)]
	[TestCase(ONE_STEP_LARGER_WIDTH_AT_30_PERCENT, 0.57735027f)]
	public void EachStepOfSizeWidensTheTilesByTheRootOfThree(float averageWidth, float expected)
	{
		Assert.That(TileScale.Of(averageWidth, RADIUS).Width, Is.EqualTo(expected).Within(TOLERANCE));
	}
	
	[Test]
	public void ThePlanetsRadiusMakesNoDifference()
	{
		// Half the radius halves the width of the very same tiles
		Assert.That(TileScale.Of(ONE_STEP_SMALLER_WIDTH / 2f, RADIUS / 2f).Width, Is.EqualTo(1.7320508f).Within(TOLERANCE));
	}
	
	[Test]
	public void NothingChangesOnAnOrdinaryPlanet([Values(0, 1, 2, 6, 20, 64, 127)] int tiles)
	{
		// Exact on purpose: the passes rely on it to leave ordinary planets as they were
		Assert.That(TileScale.NORMAL.DistanceTo(tiles), Is.EqualTo((float)tiles));
		Assert.That(TileScale.NORMAL.TilesAt(tiles), Is.EqualTo((float)tiles));
		Assert.That(TileScale.NORMAL.DistanceToEdge(tiles), Is.EqualTo(tiles - 0.5f));
		Assert.That(TileScale.NORMAL.LeftAfterTile(0.94f), Is.EqualTo(0.94f));
		Assert.That(TileScale.NORMAL.LeftOverTile(0.94f), Is.EqualTo(0.94f));
		Assert.That(TileScale.NORMAL.LeftOverTile(0.85f), Is.EqualTo(0.85f));
		Assert.That(TileScale.NORMAL.TilesToCover(64), Is.EqualTo(64));
		Assert.That(TileScale.NORMAL.Area, Is.EqualTo(1f));
	}
	
	[Test]
	public void TilesAtUndoesDistanceTo([Values(0.57735027f, 1.7320508f, 3f, 9f)] float width, [Values(1, 2, 7, 30)] int tiles)
	{
		TileScale scale = new(width);
		
		Assert.That(scale.TilesAt(scale.DistanceTo(tiles)), Is.EqualTo(tiles).Within(TOLERANCE));
	}
	
	[Test]
	public void AWideTileCoversTheDistanceOfTheOnesItReplaces()
	{
		// Three ordinary tiles from the sea, the middle one is the second
		Assert.That(new TileScale(3f).DistanceTo(1), Is.EqualTo(2f).Within(TOLERANCE));
		Assert.That(new TileScale(3f).DistanceTo(2), Is.EqualTo(5f).Within(TOLERANCE));
	}
	
	[Test]
	public void AirLosesAsMuchOverOneWideTileAsOverTheOnesItReplaces()
	{
		Assert.That(new TileScale(3f).LeftAfterTile(0.94f), Is.EqualTo(Mathf.Pow(0.94f, 3f)).Within(TOLERANCE));
	}
	
	[Test]
	public void AWideTileLiesInTheAverageOfTheAirOverTheOnesItReplaces([Values(0.94f, 0.85f, 0.5f)] float leftAfterNormalTile)
	{
		float average = (leftAfterNormalTile + Mathf.Pow(leftAfterNormalTile, 2f) + Mathf.Pow(leftAfterNormalTile, 3f)) / 3f;
		
		Assert.That(new TileScale(3f).LeftOverTile(leftAfterNormalTile), Is.EqualTo(average).Within(TOLERANCE));
	}
	
	[Test]
	public void ATileEndsWhereTheNextBegins([Values(0.57735027f, 1f, 3f)] float width, [Values(1, 2, 7)] int tiles)
	{
		TileScale scale = new(width);
		
		Assert.That(scale.DistanceToEdge(tiles + 1) - scale.DistanceToEdge(tiles), Is.EqualTo(width).Within(TOLERANCE));
		Assert.That((scale.DistanceToEdge(tiles) + scale.DistanceToEdge(tiles + 1)) / 2f, Is.EqualTo(scale.DistanceTo(tiles)).Within(TOLERANCE));
	}
	
	[TestCase(3f, 22)]
	[TestCase(0.57735027f, 111)]
	[TestCase(100f, 1)]
	public void TheReachIsCoveredWhateverTheWidth(float width, int expected)
	{
		Assert.That(new TileScale(width).TilesToCover(64), Is.EqualTo(expected));
	}
}
