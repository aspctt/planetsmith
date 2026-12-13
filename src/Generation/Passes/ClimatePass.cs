// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (C) 2026 aspctt

//// Dependencies

using System.Collections.Generic;
using RimWorld.Planet;
using UnityEngine;
using Verse;
using Planetsmith.Compatibility;

namespace Planetsmith.Generation.Passes;

/// <summary>
/// Assigns each tile an annual mean temperature and rainfall from a compact
/// latitude + elevation model, with the latitudes bent along the storm track. This is
/// deliberately a first approximation: the mountain, wind, coast and monsoon passes refine
/// it afterwards. An Alien Worlds planet type that sets temperatures or rainfall of its own
/// keeps them in place of the model's.
/// </summary>
public sealed class ClimatePass : IGenerationPass
{
	//// Constants
	
	// Environmental lapse: temperature falls with elevation above a threshold, at
	// roughly 6 deg C per kilometre, capped so peaks don't run away.
	private const float LAPSE_START_ALTITUDE = 250f;
	private const float LAPSE_RATE_PER_METRE = 0.006f;
	private const float MAXIMUM_LAPSE_REDUCTION = 45f;
	
	// The game's own cooling with height, which is steeper: from the same height up, it
	// reaches this much at the top of the highest mountains.
	private const float GAME_LAPSE_END_ALTITUDE = 5000f;
	private const float GAME_MAXIMUM_LAPSE = 40f;
	
	// Latitude of, and spread around, each rainfall band (degrees).
	private const float BAND_SPREAD = 17f;
	private const float SUBTROPICAL_DRY_LATITUDE = 25f;
	private const float MID_LATITUDE_WET_LATITUDE = 50f;
	
	// The dry belt is narrower than the wet belts either side of it. Air sinks back to
	// the ground over a tighter run of latitudes than the two it rose over, so giving all
	// three the same width spread the drought far past where it belongs: it was still
	// taking half the rain at 35 degrees and a third at 40, latitudes that should be
	// Mediterranean and temperate. That left the most habitable band of the planet as
	// desert, with the deserts themselves no drier for it.
	private const float SUBTROPICAL_SPREAD = 10f;
	
	// Rain that reaches everywhere, before the belts add their share.
	private const float BASE_RAINFALL = 450f;
	
	// Peak rain each wet belt adds, in mm a year.
	private const float EQUATORIAL_RAINFALL = 2600f;
	private const float MID_LATITUDE_RAINFALL = 1000f;
	
	// How much of the rain the subtropical high holds back at its worst.
	private const float SUBTROPICAL_SUPPRESSION = 0.72f;
	
	// Crude high-elevation drying, a stand-in until orographic rain shadows land: rain
	// thins from this height upwards, down to a share of itself over the span above it.
	private const float HIGH_DRYING_START = 1000f;
	private const float HIGH_DRYING_SPAN = 3000f;
	private const float HIGH_DRYING_FLOOR = 0.5f;
	
	// Strength of the coherent noise that dapples the otherwise-smooth bands.
	private const float TEMPERATURE_NOISE_AMPLITUDE = 4f; // deg C
	private const float RAINFALL_NOISE_AMPLITUDE = 0.35f; // fraction of local rainfall
	
	// How far the warmth follows the storm track when it swings, next to the rain, which
	// follows it all the way. Sunlight keeps to the latitude whatever the wind does, so only
	// the part of the warmth the air carries moves with it.
	private const float TEMPERATURE_SWING_SHARE = 0.5f;
	
	/// <summary>
	/// How much of the equator-to-pole warmth survives at a given fraction of the way
	/// to the pole. Sunlight thins out faster than a plain cosine suggests once past
	/// the tropics, and this follows the profile RimWorld itself uses, which is what
	/// the biome workers were balanced against. A gentler falloff leaves the middle
	/// latitudes several degrees too warm and pushes hot, dry biomes polewards.
	/// </summary>
	private static readonly SimpleCurve LATITUDE_WARMTH_CURVE = new()
	{
		new CurvePoint(0f, 1f),
		new CurvePoint(0.1f, 0.985f),
		new CurvePoint(0.5f, 0.657f),
		new CurvePoint(1f, 0f),
	};
	
	//// Private Functions
	
	/// <summary>
	/// How far another mod's tilt moves each tile's temperature, or null when Planetsmith
	/// models the tilt itself. Asked for tile by tile up front because it is the other mod's
	/// code that answers, and that only ever runs on the generation thread.
	/// </summary>
	private static float[]? GatherTiltCorrections(GenerationContext context)
	{
		// Sanity check
		if (!context.IsTiltHandledExternally)
		{
			return null;
		}
		
		// Ask for every tile's latitude
		float[] corrections = new float[context.TileCount];
		for (int tileId = 0; tileId < corrections.Length; tileId++)
		{
			corrections[tileId] = ModCompatibility.AnnualTemperatureCorrection(context.Layer.LongLatOf(tileId).y);
		}
		return corrections;
	}
	
	private static float Temperature(GenerationContext context, float latitude, float elevation, float tiltCorrection)
	{
		// Warm the latitude between pole and equator
		// The warmth is 1 at the equator and 0 at the poles.
		float warmth = LATITUDE_WARMTH_CURVE.Evaluate(Mathf.Clamp01(Mathf.Abs(latitude) / 90f));
		float baseTemperature = Mathf.Lerp(context.PoleMeanTemperature, context.EquatorMeanTemperature, warmth);
		
		// Take another mod's answer for what the tilt does
		// Where another mod works out what the tilt does to the sunlight a latitude
		// receives, take its answer here rather than ours; with none, the correction is
		// zero. Folding it in this early matters: everything after this reads the
		// temperature we write, so the seasons, the frost gates and the biomes all end up
		// describing the same planet the player will actually be living on.
		baseTemperature += tiltCorrection;
		
		// Cool the air with height
		float lapse = 0f;
		if (elevation > LAPSE_START_ALTITUDE)
		{
			lapse = Mathf.Min(MAXIMUM_LAPSE_REDUCTION, (elevation - LAPSE_START_ALTITUDE) * LAPSE_RATE_PER_METRE * context.Tuning.elevationCooling);
		}
		return baseTemperature - lapse + context.Tuning.temperatureOffset;
	}
	
	/// <summary>How far the game cools a tile for its height.</summary>
	private static float GameLapse(float elevation)
	{
		return GAME_MAXIMUM_LAPSE * Mathf.InverseLerp(LAPSE_START_ALTITUDE, GAME_LAPSE_END_ALTITUDE, elevation);
	}
	
	/// <summary>
	/// Cools a temperature the game has finished with, as though it had been cooler to begin
	/// with. The game bends temperatures through a curve for every world setting but Normal,
	/// after taking the height off them, so a degree of height is worth less than a degree on
	/// the tile. Giving back whole degrees made mountains warmer than the valleys below them.
	/// </summary>
	private static float CoolBeforeSetting(float temperature, float cooling, SimpleCurve? setting)
	{
		// Sanity check
		if (setting == null)
		{
			return temperature - cooling;
		}
		
		// Give nothing back where the curve is flat
		// Hot and Very hot turn everything below their first point into one temperature, so
		// the height never took anything off it.
		float unbent = setting.EvaluateInverted(temperature);
		if (unbent <= setting[0].x)
		{
			cooling = Mathf.Max(0f, cooling);
		}
		
		// Added as one difference, which is exactly nothing when there is no cooling
		return temperature + (setting.Evaluate(unbent - cooling) - setting.Evaluate(unbent));
	}
	
	/// <summary>
	/// The temperature the game gave a tile of a planet type with its own, moved only by what
	/// the player has changed. The world's temperature setting, the noise and another mod's
	/// tilt are all in it already, so none of those is added again.
	/// </summary>
	private static float KeptTemperature(GenerationContext context, Tile tile, float gameElevation, float latitude, SimpleCurve? setting)
	{
		// Cool the tile for the height it has now, by as much as the dial asks
		// Comes to nothing while the sea level and the dial are left alone.
		float cooling = Mathf.Min(MAXIMUM_LAPSE_REDUCTION, GameLapse(tile.elevation) * context.Tuning.elevationCooling) - GameLapse(gameElevation);
		
		// Warm the poles for the planet's tilt
		float tiltWarming = context.PoleTiltWarming * (1f - LATITUDE_WARMTH_CURVE.Evaluate(Mathf.Clamp01(Mathf.Abs(latitude) / 90f)));
		return CoolBeforeSetting(tile.temperature, cooling, setting) + tiltWarming + context.Tuning.temperatureOffset;
	}
	
	private static float Rainfall(GenerationContext context, float latitude, float elevation)
	{
		// Add the two wet belts every planet has
		// Rain rising off the equator, and the storm track of the middle latitudes.
		float absoluteLatitude = Mathf.Abs(latitude);
		float equatorial = EQUATORIAL_RAINFALL * ClimateMath.Gaussian(absoluteLatitude, 0f, BAND_SPREAD);
		float midLatitude = MID_LATITUDE_RAINFALL * ClimateMath.Gaussian(absoluteLatitude, MID_LATITUDE_WET_LATITUDE, BAND_SPREAD);
		float rain = BASE_RAINFALL + equatorial + midLatitude;
		
		// Hold the rain down under the subtropical high
		// Between the belts sits the subtropical high, where descending air suppresses
		// rain. It has to hold rainfall down rather than subtract from it: taking a fixed
		// amount away drove the whole belt to nothing at all, and nothing is a floor that
		// mountains, coasts and every tuning dial multiply straight back into nothing. A
		// desert should be dry, not empty.
		rain *= 1f - SUBTROPICAL_SUPPRESSION * ClimateMath.Gaussian(absoluteLatitude, SUBTROPICAL_DRY_LATITUDE, SUBTROPICAL_SPREAD);
		
		// Scale by the world's rainfall and the player's tuning
		rain *= context.RainfallMultiplier * context.Tuning.rainfallScale;
		
		// Dry out the high ground
		if (elevation > HIGH_DRYING_START)
		{
			rain *= Mathf.Lerp(1f, HIGH_DRYING_FLOOR, Mathf.Clamp01((elevation - HIGH_DRYING_START) / HIGH_DRYING_SPAN));
		}
		return rain;
	}
	
	//// Public API
	
	public string Name => "Climate";
	
	public void Run(GenerationContext context)
	{
		// Measure vanilla's rainfall before replacing it
		// This is the only moment vanilla's own rainfall still exists, and it is the
		// yardstick for whether the rivers the game builds afterwards have as much water to
		// work with as they used to.
		PlanetLayer layer = context.Layer;
		List<Tile> tiles = layer.Tiles;
		context.VanillaRainfallMean = context.MeasureLandRainfall();
		float[]? gameElevation = context.GameElevation;
		float[]? tiltCorrections = gameElevation == null ? GatherTiltCorrections(context) : null;
		SimpleCurve? temperatureSetting = Find.World.info.overallTemperature.GetTemperatureCurve();
		bool isRainfallKept = context.Planet is { HasOwnRainfall: true };
		
		// Work out the climate from latitude and height, dappled by the noise
		void SetClimates(int start, int end)
		{
			for (int tileId = start; tileId < end; tileId++)
			{
				Tile tile = tiles[tileId];
				Vector2 longLat = layer.LongLatOf(tileId);
				float beltLatitude = context.StormTrack.BeltLatitude(longLat);
				float warmthLatitude = Mathf.Lerp(longLat.y, beltLatitude, TEMPERATURE_SWING_SHARE);
				Vector3 center = layer.GetTileCenter(tileId);
				float temperatureOffset = context.TemperatureNoise.GetValue(center) * TEMPERATURE_NOISE_AMPLITUDE;
				float rainfallFactor = 1f + Mathf.Clamp(context.RainfallNoise.GetValue(center), -1f, 1f) * RAINFALL_NOISE_AMPLITUDE;
				tile.temperature = gameElevation != null ? KeptTemperature(context, tile, gameElevation[tileId], longLat.y, temperatureSetting) : Temperature(context, warmthLatitude, tile.elevation, tiltCorrections?[tileId] ?? 0f) + temperatureOffset;
				tile.rainfall = Mathf.Max(0f, isRainfallKept ? tile.rainfall * context.Tuning.rainfallScale : Rainfall(context, beltLatitude, tile.elevation) * rainfallFactor);
			}
		}
		
		TileWork.ForEachRange(tiles.Count, SetClimates);
	}
}
