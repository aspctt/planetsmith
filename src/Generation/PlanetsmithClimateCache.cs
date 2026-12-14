// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (C) 2026 aspctt

//// Dependencies

using UnityEngine;
using Verse;

namespace Planetsmith.Generation;

/// <summary>
/// Holds the climate fields worked out while a world is generated that are not kept on
/// the tiles themselves (continentality, seasonal extremes, coastal currents, aridity,
/// monsoon, drainage, rain shadow and the storm track), so the map modes can show them.
/// They are filled as a world is generated and saved with it, so loading the save brings
/// them back. Worlds saved before they were stored have none, and those map modes stay
/// unavailable.
///
/// Other mods read these too, and the guide tells them how. The class, IsValid and the eight
/// fields must keep their names, and each field has to go on measuring the same thing in the
/// same units, or those mods break.
/// </summary>
public static class PlanetsmithClimateCache
{
	//// Constants
	
	private const string SAVE_NODE = "climateFields";
	
	// The storm track's labels, in the same node. Kept apart from the fields below because
	// saves from 1.3.0 have those and no track, and their belts did run straight.
	private const string STORM_TRACK_NORTH_LABEL = "stormTrackNorth";
	private const string STORM_TRACK_SOUTH_LABEL = "stormTrackSouth";
	
	// The label of the tiles' width, in the same node again. An ordinary planet's is left out
	// of the save.
	private const string TILE_WIDTH_LABEL = "tileWidth";
	
	// The label each field is saved under, in the order Fields() lists them. Never rename
	// one: a save made before the rename would load without that field, and since every
	// field has to be present, it would lose its map modes altogether.
	private static readonly string[] SAVE_LABELS =
	{
		"continentality",
		"winterMinimumTemperature",
		"summerMaximumTemperature",
		"coastalAnomaly",
		"aridityIndex",
		"monsoonStrength",
		"flowAccumulation",
		"rainShadow",
	};
	
	//// References and State
	
	public static bool IsValid { get; private set; }
	public static float[]? Continentality { get; private set; }
	public static float[]? WinterMinimumTemperature { get; private set; }
	public static float[]? SummerMaximumTemperature { get; private set; }
	public static float[]? CoastalAnomaly { get; private set; }
	public static float[]? AridityIndex { get; private set; }
	public static float[]? MonsoonStrength { get; private set; }
	public static float[]? FlowAccumulation { get; private set; }
	public static float[]? RainShadow { get; private set; }
	
	/// <summary>Where the world's belts of wind and rain run, straight for a world without a track of its own.</summary>
	public static StormTrack StormTrack { get; private set; } = StormTrack.STRAIGHT;
	
	/// <summary>
	/// The tiles the world's distances were counted in. Worlds from 2.2.0 and older counted
	/// them in their own tiles, whatever size those were, and are read back that way.
	/// </summary>
	public static TileScale TileScale { get; private set; } = TileScale.NORMAL;
	
	//// Private Functions
	
	/// <summary>Every field, in the order SAVE_LABELS names them.</summary>
	private static float[]?[] Fields()
	{
		return new[]
		{
			Continentality,
			WinterMinimumTemperature,
			SummerMaximumTemperature,
			CoastalAnomaly,
			AridityIndex,
			MonsoonStrength,
			FlowAccumulation,
			RainShadow,
		};
	}
	
	/// <summary>
	/// Packs a field as 16-bit floats. They keep about three significant digits, far
	/// finer than any map mode can show, at half the size of full floats; a world at full
	/// coverage has over half a million tiles, and each field costs two bytes for every
	/// one of them before compression. Every field fits a 16-bit float's range: the
	/// temperatures and anomalies are in degrees and the rest run from 0 to a few.
	/// </summary>
	private static byte[] Encode(float[] values)
	{
		ushort[] halves = new ushort[values.Length];
		for (int index = 0; index < values.Length; index++)
		{
			halves[index] = Mathf.FloatToHalf(values[index]);
		}
		return DataSerializeUtility.SerializeUshort(halves);
	}
	
	private static float[] Decode(byte[] bytes)
	{
		ushort[] halves = DataSerializeUtility.DeserializeUshort(bytes);
		float[] values = new float[halves.Length];
		for (int index = 0; index < halves.Length; index++)
		{
			values[index] = Mathf.HalfToFloat(halves[index]);
		}
		return values;
	}
	
	/// <summary>The number of tiles on the surface the fields cover, or 0 when there is no world.</summary>
	private static int SurfaceTileCount()
	{
		return Find.WorldGrid?.Surface?.TilesCount ?? 0;
	}
	
	private static void SaveFields()
	{
		// Sanity check
		// A world loaded from a save made before the fields were stored has none, and
		// writes none, so it keeps offering to regenerate rather than saving empty data.
		if (!IsValid)
		{
			return;
		}
		
		// Make sure every field belongs to this world before writing any
		float[]?[] fields = Fields();
		int tileCount = SurfaceTileCount();
		foreach (float[]? field in fields)
		{
			if (field == null || field.Length != tileCount)
			{
				Log.Warning($"[Planetsmith] Not saving the climate fields: they do not match this world's {tileCount} tiles.");
				return;
			}
		}
		
		// Write them
		if (!Scribe.EnterNode(SAVE_NODE))
		{
			return;
		}
		try
		{
			for (int index = 0; index < fields.Length; index++)
			{
				byte[] bytes = Encode(fields[index]!);
				DataExposeUtility.LookByteArray(ref bytes, SAVE_LABELS[index]);
			}
			byte[] north = Encode(StormTrack.North);
			byte[] south = Encode(StormTrack.South);
			DataExposeUtility.LookByteArray(ref north, STORM_TRACK_NORTH_LABEL);
			DataExposeUtility.LookByteArray(ref south, STORM_TRACK_SOUTH_LABEL);
			float tileWidth = TileScale.Width;
			Scribe_Values.Look(ref tileWidth, TILE_WIDTH_LABEL, TileScale.NORMAL.Width);
		}
		finally
		{
			Scribe.ExitNode();
		}
	}
	
	/// <summary>The storm track in the save being read, or a straight one when it has none.</summary>
	private static StormTrack ReadStormTrack()
	{
		// Sanity check
		byte[]? north = null;
		byte[]? south = null;
		DataExposeUtility.LookByteArray(ref north, STORM_TRACK_NORTH_LABEL);
		DataExposeUtility.LookByteArray(ref south, STORM_TRACK_SOUTH_LABEL);
		if (north == null || south == null)
		{
			return StormTrack.STRAIGHT;
		}
		
		// Unpack it
		StormTrack stormTrack = new(Decode(north), Decode(south));
		if (stormTrack.North.Length != StormTrack.SAMPLES || stormTrack.South.Length != StormTrack.SAMPLES)
		{
			Log.Warning("[Planetsmith] The saved storm track could not be read, so the wind map mode shows straight belts.");
			return StormTrack.STRAIGHT;
		}
		return stormTrack;
	}
	
	/// <summary>Every field in the save being read, or null when one is missing or belongs to a world of another size.</summary>
	private static float[][]? ReadFields()
	{
		int tileCount = SurfaceTileCount();
		float[][] fields = new float[SAVE_LABELS.Length][];
		for (int index = 0; index < fields.Length; index++)
		{
			byte[]? bytes = null;
			DataExposeUtility.LookByteArray(ref bytes, SAVE_LABELS[index]);
			if (bytes == null)
			{
				Log.Warning($"[Planetsmith] The saved climate fields are missing '{SAVE_LABELS[index]}', so the map modes that need them stay unavailable.");
				return null;
			}
			
			fields[index] = Decode(bytes);
			if (fields[index].Length != tileCount)
			{
				Log.Warning($"[Planetsmith] The saved climate fields cover {fields[index].Length} tiles but this world has {tileCount}, so the map modes that need them stay unavailable.");
				return null;
			}
		}
		return fields;
	}
	
	/// <summary>
	/// Puts the fields in the save being read back. Only a complete set that matches the
	/// world's tiles is used: half a set, or one from a grid of another size, would paint the
	/// wrong climate on the map.
	/// </summary>
	private static void RestoreFields()
	{
		// Sanity check
		// A save made before the fields were stored has no node at all.
		if (!Scribe.EnterNode(SAVE_NODE))
		{
			return;
		}
		
		try
		{
			// Read everything before using any of it
			float[][]? fields = ReadFields();
			StormTrack stormTrack = ReadStormTrack();
			float tileWidth = TileScale.NORMAL.Width;
			Scribe_Values.Look(ref tileWidth, TILE_WIDTH_LABEL, TileScale.NORMAL.Width);
			if (fields == null)
			{
				return;
			}
			
			// Use it
			Continentality = fields[0];
			WinterMinimumTemperature = fields[1];
			SummerMaximumTemperature = fields[2];
			CoastalAnomaly = fields[3];
			AridityIndex = fields[4];
			MonsoonStrength = fields[5];
			FlowAccumulation = fields[6];
			RainShadow = fields[7];
			StormTrack = stormTrack;
			// A width the game could not read comes back as 0
			TileScale = tileWidth > 0f ? new TileScale(tileWidth) : TileScale.NORMAL;
			IsValid = true;
		}
		finally
		{
			Scribe.ExitNode();
		}
	}
	
	//// Public API
	
	/// <summary>
	/// Forgets the last world's fields. Called as each world is built, including one
	/// being loaded from a save, before that world's own fields are generated or read.
	/// Without this the overlays would happily paint one planet's climate onto another
	/// of the same size.
	/// </summary>
	public static void Invalidate()
	{
		IsValid = false;
		Continentality = null;
		WinterMinimumTemperature = null;
		SummerMaximumTemperature = null;
		CoastalAnomaly = null;
		AridityIndex = null;
		MonsoonStrength = null;
		FlowAccumulation = null;
		RainShadow = null;
		StormTrack = StormTrack.STRAIGHT;
		TileScale = TileScale.NORMAL;
	}
	
	public static void Store(GenerationContext context)
	{
		Continentality = context.Continentality;
		WinterMinimumTemperature = context.WinterMinimumTemperature;
		SummerMaximumTemperature = context.SummerMaximumTemperature;
		CoastalAnomaly = context.CoastalAnomaly;
		AridityIndex = context.AridityIndex;
		MonsoonStrength = context.MonsoonStrength;
		FlowAccumulation = context.FlowAccumulation;
		RainShadow = context.RainShadow;
		StormTrack = context.StormTrack;
		TileScale = context.TileScale;
		IsValid = true;
	}
	
	/// <summary>
	/// Saves the fields with the world, or reads them back while that world loads. Called
	/// from the world component's ExposeData, so it runs in each of the game's save and load
	/// passes. The tiles are read before any world component, so the fields can be checked
	/// against them and used in the first pass. They used to wait for the last, which comes
	/// only after the game has worked out what travel costs in the current season.
	/// </summary>
	public static void ExposeData()
	{
		switch (Scribe.mode)
		{
			case LoadSaveMode.Saving:
				SaveFields();
				break;
			case LoadSaveMode.LoadingVars:
				RestoreFields();
				break;
		}
	}
}
