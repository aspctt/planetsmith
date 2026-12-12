// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (C) 2026 aspctt

//// Dependencies

using System.Linq;
using NUnit.Framework;
using UnityEngine;
using Planetsmith.Generation;

namespace Planetsmith.UnitTests;

/// <summary>Checks that the belts of wind and rain bend the way the storm track says they should.</summary>
[TestFixture]
public class StormTrackTests
{
	//// Constants
	
	private const float TOLERANCE = 0.0001f;
	private const int SEED = 20261212;
	
	// Where the test planet's one mountain range stands, as a sample and as a longitude,
	// and how high and how many samples wide it is.
	private const int RANGE_SAMPLE = 180;
	private const float RANGE_LONGITUDE = 0f;
	private const float RANGE_HEIGHT = 2000f;
	private const int RANGE_HALF_WIDTH = 10;
	
	// How far downwind of a range its trough is looked for, in samples. A standing wave with
	// four swings round the planet is 90 degrees long, so half of one covers it.
	private const int HALF_STANDING_WAVE = 45;
	
	//// Private Functions
	
	private static float[] FlatGround()
	{
		return new float[StormTrack.SAMPLES];
	}
	
	private static float[] OneMountainRange()
	{
		float[] heights = FlatGround();
		for (int sample = RANGE_SAMPLE - RANGE_HALF_WIDTH; sample <= RANGE_SAMPLE + RANGE_HALF_WIDTH; sample++)
		{
			heights[sample] = RANGE_HEIGHT;
		}
		return heights;
	}
	
	private static StormTrack FullTrack()
	{
		return StormTrack.Build(OneMountainRange(), FlatGround(), SEED, 1f);
	}
	
	/// <summary>The point on a unit globe at a longitude and latitude, as PlanetLayer.LongLatOf reads them.</summary>
	private static Vector3 PointAt(Vector2 longLat)
	{
		float longitude = longLat.x * Mathf.Deg2Rad;
		float latitude = longLat.y * Mathf.Deg2Rad;
		return new Vector3(Mathf.Cos(latitude) * Mathf.Sin(longitude), Mathf.Sin(latitude), -Mathf.Cos(latitude) * Mathf.Cos(longitude));
	}
	
	private static Vector2 LongLatOf(Vector3 point)
	{
		return new Vector2(Mathf.Atan2(point.x, -point.z) * Mathf.Rad2Deg, Mathf.Asin(point.normalized.y) * Mathf.Rad2Deg);
	}
	
	//// Public API
	
	[TestCase(45f)]
	[TestCase(-45f)]
	public void NoMeanderLeavesTheBeltsStraight(float latitude)
	{
		StormTrack track = StormTrack.Build(OneMountainRange(), OneMountainRange(), SEED, 0f);
		for (float longitude = -180f; longitude <= 180f; longitude += 7f)
		{
			Vector2 place = new(longitude, latitude);
			Assert.That(track.BeltLatitude(place), Is.EqualTo(latitude).Within(TOLERANCE), $"belt at {longitude}");
			Assert.That(track.PolewardSlope(place), Is.EqualTo(0f).Within(TOLERANCE), $"slope at {longitude}");
		}
	}
	
	[Test]
	public void TheSameSeedAlwaysBendsTheSameWay()
	{
		Assert.That(FullTrack().North, Is.EqualTo(FullTrack().North));
		Assert.That(FullTrack().South, Is.EqualTo(FullTrack().South));
	}
	
	[Test]
	public void BeltsNeverMovePastTheLimit()
	{
		float[] heights = OneMountainRange().Select(height => height * 10f).ToArray();
		StormTrack track = StormTrack.Build(heights, heights, SEED, 2f);
		Assert.That(track.North.Concat(track.South).Max(Mathf.Abs), Is.LessThanOrEqualTo(StormTrack.MAXIMUM_DISPLACEMENT));
	}
	
	/// <summary>A belt that folded over itself would give two latitudes the same climate.</summary>
	[Test]
	public void BeltsNeverFoldOverThemselves()
	{
		StormTrack track = new(Enumerable.Repeat(StormTrack.MAXIMUM_DISPLACEMENT, StormTrack.SAMPLES).ToArray(), Enumerable.Repeat(-StormTrack.MAXIMUM_DISPLACEMENT, StormTrack.SAMPLES).ToArray());
		float previous = float.MinValue;
		for (float latitude = -90f; latitude <= 90f; latitude += 1f)
		{
			float belt = track.BeltLatitude(new Vector2(0f, latitude));
			Assert.That(belt, Is.GreaterThan(previous), $"at {latitude}");
			previous = belt;
		}
	}
	
	[TestCase(0f)]
	[TestCase(90f)]
	[TestCase(-90f)]
	public void TheEquatorAndThePolesStayPut(float latitude)
	{
		Assert.That(FullTrack().BeltLatitude(new Vector2(30f, latitude)), Is.EqualTo(latitude).Within(0.001f));
	}
	
	/// <summary>
	/// The land's own wave is what is left when the same planet without the range is taken
	/// away from it. Air over a range swings toward the equator in its lee, as it does east
	/// of the Rockies.
	/// </summary>
	[Test]
	public void AMountainRangePullsTheBeltsTowardTheEquatorDownwind()
	{
		// A small meander keeps the two waves far from the limit, where they simply add up
		StormTrack with = StormTrack.Build(OneMountainRange(), FlatGround(), SEED, 0.01f);
		StormTrack without = StormTrack.Build(FlatGround(), FlatGround(), SEED, 0.01f);
		float[] wave = with.North.Zip(without.North, (first, second) => first - second).ToArray();
		float downwind = Enumerable.Range(RANGE_SAMPLE, HALF_STANDING_WAVE).Average(sample => wave[sample]);
		float upwind = Enumerable.Range(RANGE_SAMPLE - HALF_STANDING_WAVE, HALF_STANDING_WAVE).Average(sample => wave[sample]);
		Assert.That(downwind, Is.LessThan(0f));
		Assert.That(upwind, Is.GreaterThan(downwind));
	}
	
	[TestCase(50f)]
	[TestCase(-50f)]
	public void BeltsMeetAcrossTheDateLine(float latitude)
	{
		StormTrack track = FullTrack();
		Assert.That(track.BeltLatitude(new Vector2(179.999f, latitude)), Is.EqualTo(track.BeltLatitude(new Vector2(-179.999f, latitude))).Within(0.01f));
	}
	
	/// <summary>Air that follows its belt stays at the latitude the belt belongs to.</summary>
	[TestCase(20f)]
	[TestCase(45f)]
	[TestCase(70f)]
	[TestCase(-45f)]
	public void TheWindBlowsAlongTheBelts(float latitude)
	{
		StormTrack track = FullTrack();
		for (float longitude = -175f; longitude < 180f; longitude += 10f)
		{
			Vector2 place = new(longitude, latitude);
			Vector3 point = PointAt(place);
			Vector3 downwind = point + WindModel.PrevailingWind(point, place, track) * 0.01f;
			Assert.That(track.BeltLatitude(LongLatOf(downwind)), Is.EqualTo(track.BeltLatitude(place)).Within(0.05f), $"at {longitude}");
		}
	}
	
	[TestCase(10f, WindBelt.TradeWinds)]
	[TestCase(-45f, WindBelt.Westerlies)]
	[TestCase(75f, WindBelt.PolarEasterlies)]
	public void StraightBeltsSitAtTheirUsualLatitudes(float latitude, WindBelt expected)
	{
		Assert.That(WindModel.BeltAt(StormTrack.STRAIGHT.BeltLatitude(new Vector2(RANGE_LONGITUDE, latitude))), Is.EqualTo(expected));
	}
}
