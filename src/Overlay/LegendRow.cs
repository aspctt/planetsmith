// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (C) 2026 aspctt

//// Dependencies

using UnityEngine;

namespace Planetsmith.Overlay;

/// <summary>A colour on the planet and what it stands for.</summary>
public readonly struct LegendRow
{
	public readonly Color Color;
	public readonly string Label;
	
	public LegendRow(Color color, string label)
	{
		Color = color;
		Label = label;
	}
}
