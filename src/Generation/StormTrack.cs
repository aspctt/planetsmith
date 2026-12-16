// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (C) 2026 aspctt

//// Dependencies

using System;
using UnityEngine;

namespace Planetsmith.Generation;

/// <summary>
/// The path the storms of the middle latitudes follow round the planet, and how far it
/// carries the belts of wind and rain with it.
///
/// On a real planet the belts are nowhere near straight. The jet stream above the middle
/// latitudes swings toward the pole and back toward the equator several times on its way
/// round, and the weather goes where it goes: warm dry air reaches far poleward under a
/// swing one way, cold wet air far toward the equator under a swing the other. Without
/// that, every belt is drawn with a ruler, and a planet with little sea to break it up
/// comes out striped.
///
/// Two things bend the stream. Some waves are simply there, different on every planet.
/// The rest are stood up by the land: air pushed over high ground swings into a wave that
/// trails off downwind, which is how the Rockies set the weather of half a continent. That
/// part follows the classic model of Charney and Eliassen (1949), where a wave answers the
/// ground more strongly the closer its length is to the one that stands still against the
/// westerlies.
///
/// Other mods use BeltLatitude, the constructor and North and South, and the guide promises
/// them that these stay. Keep their names, and keep the arrays measuring the same thing:
/// saves hold them as they are, so a change would bend the belts of every old world.
/// </summary>
public sealed class StormTrack
{
	//// Constants
	
	/// <summary>Samples around the planet, one per degree of longitude from 180 west.</summary>
	public const int SAMPLES = 360;
	
	/// <summary>The most the belts are ever carried off their usual latitude, in degrees.</summary>
	public const float MAXIMUM_DISPLACEMENT = 16f;
	
	/// <summary>Belts that run straight round the planet, as on worlds made before they wandered.</summary>
	public static readonly StormTrack STRAIGHT = new(new float[SAMPLES], new float[SAMPLES]);
	
	// The waves a planet has whatever its land looks like: how many swings round the planet,
	// and how far they carry the belts on average, in degrees.
	private const int SHORTEST_FREE_WAVE = 5;
	private const int LONGEST_FREE_WAVE = 2;
	private const float FREE_DISPLACEMENT = 5.5f;
	
	// Swings of the wave that stands still against the westerlies, and how far friction
	// spreads the ground's hold over the waves either side of it.
	private const float STANDING_WAVE = 4f;
	private const float FRICTION = 6f;
	
	// Shortest wave the land raises. Past this the ground hardly moves the air at all.
	private const int SHORTEST_LAND_WAVE = 8;
	
	// Degrees the belts move per metre of high ground in the standing wave.
	private const float DISPLACEMENT_PER_METRE = 0.03f;
	
	// Mixed into the planet's seed, so each hemisphere gets waves of its own.
	private const int NORTH_SEED_SALT = 0x57023A;
	private const int SOUTH_SEED_SALT = 0x1E7571;
	
	//// References and State
	
	/// <summary>How far toward the north pole the belts are carried at each sample, in degrees.</summary>
	public readonly float[] North;
	
	/// <summary>How far toward the south pole the belts are carried at each sample, in degrees.</summary>
	public readonly float[] South;
	
	//// Private Functions
	
	private static float SampleAngle(int sample)
	{
		return sample * 2f * Mathf.PI / SAMPLES;
	}
	
	/// <summary>Adds the waves a planet has of its own, a random mix of a few lengths.</summary>
	private static void AddFreeWaves(float[] displacement, int seed)
	{
		// Pick each wave's strength and where it starts
		System.Random random = new(seed);
		int waves = SHORTEST_FREE_WAVE - LONGEST_FREE_WAVE + 1;
		float[] strengths = new float[waves];
		float[] phases = new float[waves];
		float power = 0f;
		for (int index = 0; index < waves; index++)
		{
			// Random hands out doubles, far finer than a wave needs.
			strengths[index] = 0.5f + (float)random.NextDouble();
			phases[index] = (float)random.NextDouble() * 2f * Mathf.PI;
			power += strengths[index] * strengths[index] * 0.5f;
		}
		
		// Add them up, scaled so every planet's wander comes to the same on average
		float scale = FREE_DISPLACEMENT / Mathf.Sqrt(power);
		for (int sample = 0; sample < SAMPLES; sample++)
		{
			for (int index = 0; index < waves; index++)
			{
				displacement[sample] += strengths[index] * scale * Mathf.Cos((LONGEST_FREE_WAVE + index) * SampleAngle(sample) + phases[index]);
			}
		}
	}
	
	/// <summary>
	/// Adds the waves the land stands up, from the mean height of the ground at each sample.
	/// Every length of wave in that profile is answered on its own: long waves swing the
	/// belts the other way round to short ones, and the one that stands still swings them
	/// toward the equator a quarter of its length downwind of the mountains.
	/// </summary>
	private static void AddLandWaves(float[] displacement, float[] heights)
	{
		for (int wave = 1; wave <= SHORTEST_LAND_WAVE; wave++)
		{
			// Measure this wave in the profile of the land
			float cosine = 0f;
			float sine = 0f;
			for (int sample = 0; sample < SAMPLES; sample++)
			{
				cosine += heights[sample] * Mathf.Cos(wave * SampleAngle(sample));
				sine += heights[sample] * Mathf.Sin(wave * SampleAngle(sample));
			}
			cosine *= 2f / SAMPLES;
			sine *= 2f / SAMPLES;
			
			// Work out how the air answers it
			// The answer is the height divided by (mismatch - i friction), written out in its
			// cosine and sine parts. Scaled by the friction, so a wave that stands still
			// moves the belts by its height alone.
			float mismatch = wave * wave - STANDING_WAVE * STANDING_WAVE;
			float strength = DISPLACEMENT_PER_METRE * FRICTION / (mismatch * mismatch + FRICTION * FRICTION);
			float cosineAnswer = strength * (mismatch * cosine + FRICTION * sine);
			float sineAnswer = strength * (mismatch * sine - FRICTION * cosine);
			for (int sample = 0; sample < SAMPLES; sample++)
			{
				displacement[sample] += cosineAnswer * Mathf.Cos(wave * SampleAngle(sample)) + sineAnswer * Mathf.Sin(wave * SampleAngle(sample));
			}
		}
	}
	
	private static float[] BuildHemisphere(float[] heights, int seed, float meander)
	{
		// Add the waves up
		float[] displacement = new float[SAMPLES];
		AddFreeWaves(displacement, seed);
		AddLandWaves(displacement, heights);
		
		// Hold them within bounds
		// Bent toward the limit rather than cut off at it, so a large swing keeps its shape.
		// Past the limit the belts would start folding over themselves.
		for (int sample = 0; sample < SAMPLES; sample++)
		{
			displacement[sample] = MAXIMUM_DISPLACEMENT * MathF.Tanh(displacement[sample] * meander / MAXIMUM_DISPLACEMENT);
		}
		return displacement;
	}
	
	/// <summary>
	/// How much of the stream's swing a latitude feels: all of it in the middle latitudes,
	/// fading to nothing at the equator and the pole. It fades slowly enough that the edge
	/// of the tropics still wanders. Fading by the square of this left the deserts' equator
	/// side as straight as ever.
	/// </summary>
	private static float Reach(float absoluteLatitude)
	{
		return Mathf.Sin(2f * absoluteLatitude * Mathf.Deg2Rad);
	}
	
	/// <summary>How fast the reach grows with latitude, per degree.</summary>
	private static float ReachGrowth(float absoluteLatitude)
	{
		return 2f * Mathf.Cos(2f * absoluteLatitude * Mathf.Deg2Rad) * Mathf.Deg2Rad;
	}
	
	/// <summary>A hemisphere's swing at any longitude, blended between the samples either side.</summary>
	private static float Sample(float[] displacement, float longitude)
	{
		// The samples wrap round the planet, so the last one's neighbour is the first.
		float position = Mathf.Repeat(longitude + 180f, 360f) * SAMPLES / 360f;
		int west = Mathf.FloorToInt(position);
		float blend = position - west;
		return Mathf.Lerp(displacement[west % SAMPLES], displacement[(west + 1) % SAMPLES], blend);
	}
	
	//// Public API
	
	/// <summary>Takes each hemisphere's swing at every sample, as a save keeps them.</summary>
	public StormTrack(float[] north, float[] south)
	{
		North = north;
		South = south;
	}
	
	/// <summary>
	/// Bends the belts of a planet from the mean height of the ground in each hemisphere's
	/// middle latitudes, in metres at every sample. A meander of 0 leaves them straight, and
	/// 1 bends them as far as a planet like this would.
	/// </summary>
	public static StormTrack Build(float[] northHeights, float[] southHeights, int seed, float meander)
	{
		return new StormTrack(BuildHemisphere(northHeights, seed ^ NORTH_SEED_SALT, meander), BuildHemisphere(southHeights, seed ^ SOUTH_SEED_SALT, meander));
	}
	
	/// <summary>
	/// The latitude whose belt a place lies in, from its longitude and latitude in degrees.
	/// Where the stream swings toward the pole it brings the belts from nearer the equator.
	/// </summary>
	public float BeltLatitude(Vector2 longLat)
	{
		float absoluteLatitude = Mathf.Abs(longLat.y);
		float swing = Sample(longLat.y < 0f ? South : North, longLat.x) * Reach(absoluteLatitude);
		return Mathf.Sign(longLat.y) * (absoluteLatitude - swing);
	}
	
	/// <summary>
	/// How steeply the belts run toward the nearest pole going east: 0 where they run
	/// straight, 1 where they climb as fast as they go round.
	/// </summary>
	public float PolewardSlope(Vector2 longLat)
	{
		// Sanity check
		// At the poles there is no going east.
		float absoluteLatitude = Mathf.Abs(longLat.y);
		float shrink = Mathf.Cos(absoluteLatitude * Mathf.Deg2Rad);
		if (shrink <= 0.01f)
		{
			return 0f;
		}
		
		// Follow the belt a step either way
		// The swing itself changes with latitude, so a belt climbing into stronger swings
		// climbs faster still, which is what the division is for.
		float[] displacement = longLat.y < 0f ? South : North;
		float climb = (Sample(displacement, longLat.x + 1f) - Sample(displacement, longLat.x - 1f)) / 2f;
		float climbPerDegree = climb * Reach(absoluteLatitude) / (1f - Sample(displacement, longLat.x) * ReachGrowth(absoluteLatitude));
		return climbPerDegree / shrink;
	}
}
