// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (C) 2026 aspctt

//// Dependencies

using System.Collections.Generic;
using RimWorld.Planet;
using UnityEngine;
using Planetsmith.Overlay;

namespace Planetsmith.Addons;

/// <summary>A map mode an addon brings along. It is listed among Planetsmith's own, by name.</summary>
public abstract class AddonMapMode
{
	//// Public API
	
	/// <summary>What the player picks it by.</summary>
	public abstract string Label { get; }
	
	/// <summary>Gets ready to colour a planet, right before its tiles are asked for.</summary>
	public abstract void BeginBuild(PlanetLayer layer);
	
	/// <summary>A tile's colour, or null to have it as dark as the sea is in modes that only describe land.</summary>
	public abstract Color32? ColorFor(int tileIndex, Tile tile);
	
	/// <summary>Lists what the colours stand for, top to bottom. Asked again once the planet has its colours.</summary>
	public abstract void AddLegendRows(List<LegendRow> rows);
}
