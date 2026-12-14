// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (C) 2026 aspctt

//// Dependencies

using System;
using System.Collections.Generic;
using UnityEngine;
using Verse;

namespace Planetsmith.Overlay;

/// <summary>
/// A run of colours a map mode shades values with, and the words its legend puts beside
/// them. Values between two stops blend their colours.
/// </summary>
public sealed class ColorScale
{
	//// Types
	
	/// <summary>A value on the scale and the colour it is drawn in.</summary>
	public readonly struct Stop
	{
		public readonly float Value;
		public readonly Color Color;
		
		public Stop(float value, Color color)
		{
			Value = value;
			Color = color;
		}
	}
	
	//// References and State
	
	private readonly Stop[] stops;
	private readonly Func<float, string> describe;
	
	//// Public API
	
	/// <summary>
	/// Takes the stops from the lowest value to the highest, and what the legend calls each
	/// of those values. A value described as nothing is left out of the legend.
	/// </summary>
	public ColorScale(Func<float, string> describe, params Stop[] stops)
	{
		this.describe = describe;
		this.stops = stops;
	}
	
	/// <summary>The colour a value falls on, blended between the stops either side of it.</summary>
	public Color ColorAt(float value)
	{
		// Clamp to the ends of the scale
		if (value <= stops[0].Value)
		{
			return stops[0].Color;
		}
		Stop last = stops[^1];
		if (value >= last.Value)
		{
			return last.Color;
		}
		
		// Blend between the stops either side
		for (int index = 1; index < stops.Length; index++)
		{
			if (value <= stops[index].Value)
			{
				float blend = Mathf.InverseLerp(stops[index - 1].Value, stops[index].Value, value);
				return Color.Lerp(stops[index - 1].Color, stops[index].Color, blend);
			}
		}
		return last.Color;
	}
	
	/// <summary>Adds a legend row per described stop.</summary>
	public void AddLegendRows(List<LegendRow> rows)
	{
		// Stops that read the same as the one before are left out
		// Two distances from the sea can both lie on the coast where the tiles are very wide.
		string previous = "";
		foreach (Stop stop in stops)
		{
			string label = describe(stop.Value);
			if (!label.NullOrEmpty() && label != previous)
			{
				rows.Add(new LegendRow(stop.Color, label));
				previous = label;
			}
		}
	}
}
