// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (C) 2026 aspctt

//// Dependencies

using System.Collections.Generic;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;
using Planetsmith.Generation;

namespace Planetsmith.Overlay;

/// <summary>
/// The wind map mode: each belt of prevailing wind in a colour of its own, with arrows over
/// it pointing the way the air moves. It shows where the storm track wanders, and which
/// side of a mountain range ought to be the wet one.
/// </summary>
public static class WindMapMode
{
	//// Types
	
	/// <summary>An arrow on the planet: its tail, its tip and the unit direction across it.</summary>
	public readonly struct Arrow
	{
		public readonly Vector3 Tail;
		public readonly Vector3 Tip;
		public readonly Vector3 Across;
		
		public Arrow(Vector3 tail, Vector3 tip, Vector3 across)
		{
			Tail = tail;
			Tip = tip;
			Across = across;
		}
	}
	
	//// Constants
	
	// One colour per belt, in the order WindBelt lists them.
	private static readonly Color[] COLORS =
	{
		new(0.12f, 0.68f, 0.62f),
		new(0.94f, 0.64f, 0.18f),
		new(0.52f, 0.46f, 0.88f),
	};
	
	// How bright the sea is drawn next to the land. The wind blows over both, and without a
	// difference the coastline would be lost.
	private const float SEA_BRIGHTNESS = 0.45f;
	
	// The grid the arrows stand on and how long they are, in degrees. Every row holds as
	// many as fit, so they stay evenly spread toward the poles.
	private const float ARROW_SPACING = 4f;
	private const float ARROW_LENGTH = 2.6f;
	private const float HIGHEST_ARROW_ROW = 82f;
	
	// How far above the ground the arrows float, as a share of the planet's radius. They are
	// straight and the ground is not, so any lower and their middles would sink into it.
	private const float ARROW_HEIGHT = 0.002f;
	
	// How far to look back along the wind to see where it comes from, as a share of the
	// planet's radius.
	private const float LOOK_BACK = 0.01f;
	
	//// References and State
	
	private static StormTrack Track => PlanetsmithClimateCache.StormTrack;
	
	//// Private Functions
	
	/// <summary>The point on a unit globe at a longitude and latitude, as PlanetLayer.LongLatOf reads them.</summary>
	private static Vector3 PointAt(Vector2 longLat)
	{
		float longitude = longLat.x * Mathf.Deg2Rad;
		float latitude = longLat.y * Mathf.Deg2Rad;
		return new Vector3(Mathf.Cos(latitude) * Mathf.Sin(longitude), Mathf.Sin(latitude), -Mathf.Cos(latitude) * Mathf.Cos(longitude));
	}
	
	private static string NameOf(WindBelt belt)
	{
		return ("Planetsmith_Wind" + belt).Translate();
	}
	
	//// Public API
	
	public static Color32 ColorFor(PlanetLayer layer, int tileIndex, Tile tile)
	{
		Color color = COLORS[(int)WindModel.BeltAt(Track.BeltLatitude(layer.LongLatOf(tileIndex)))];
		return tile.WaterCovered ? color * SEA_BRIGHTNESS : color;
	}
	
	/// <summary>Adds a legend row per belt, from the equator to the pole.</summary>
	public static void AddLegendRows(List<LegendRow> rows)
	{
		for (int index = 0; index < COLORS.Length; index++)
		{
			rows.Add(new LegendRow(COLORS[index], NameOf((WindBelt)index)));
		}
	}
	
	/// <summary>The belt a tile lies in and where its wind comes from, such as "Westerlies, from W".</summary>
	public static string Describe(PlanetLayer layer, int tileIndex)
	{
		Vector2 longLat = layer.LongLatOf(tileIndex);
		Vector3 center = layer.GetTileCenter(tileIndex);
		Vector3 source = center - WindModel.PrevailingWind(center, longLat, Track) * layer.Radius * LOOK_BACK;
		// Eight directions of 45 degrees each, counted clockwise from north, which is the
		// order Direction8Way lists them in.
		int direction = Mathf.RoundToInt(layer.GetHeadingFromTo(center, source) / 45f) % 8;
		return "Planetsmith_WindFrom".Translate(NameOf(WindModel.BeltAt(Track.BeltLatitude(longLat))), ((Direction8Way)direction).LabelShort());
	}
	
	/// <summary>The arrows for the part of the planet that exists.</summary>
	public static IEnumerable<Arrow> Arrows(PlanetLayer layer)
	{
		float radius = layer.Radius * (1f + ARROW_HEIGHT);
		float halfLength = radius * ARROW_LENGTH * Mathf.Deg2Rad / 2f;
		int row = 0;
		for (float latitude = -HIGHEST_ARROW_ROW; latitude <= HIGHEST_ARROW_ROW; latitude += ARROW_SPACING)
		{
			// Set every other row off by half a step, so the arrows do not line up in columns
			int count = Mathf.Max(1, Mathf.RoundToInt(360f * Mathf.Cos(latitude * Mathf.Deg2Rad) / ARROW_SPACING));
			float start = row % 2 == 0 ? 0f : 0.5f;
			row++;
			for (int index = 0; index < count; index++)
			{
				// Skip the side of the planet a smaller coverage leaves out
				Vector2 longLat = new((index + start) * 360f / count - 180f, latitude);
				Vector3 point = PointAt(longLat);
				if (Vector3.Angle(layer.ViewCenter, point) > layer.ViewAngle)
				{
					continue;
				}
				
				Vector3 wind = WindModel.PrevailingWind(point, longLat, Track);
				yield return new Arrow(point * radius - wind * halfLength, point * radius + wind * halfLength, Vector3.Cross(wind, point).normalized);
			}
		}
	}
}
