// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (C) 2026 aspctt

//// Dependencies

using Verse;

namespace Planetsmith.Addons;

/// <summary>
/// What an addon sets for one planet. Planetsmith keeps it next to its own settings: it starts
/// from the addon's defaults on the world creation page, goes into presets, and is saved with
/// the world it made.
/// </summary>
public abstract class AddonWorldSettings : IExposable
{
	//// Public API
	
	/// <summary>A copy that shares nothing with this one, as the world made keeps its own while the next is set up.</summary>
	public abstract AddonWorldSettings Clone();
	
	/// <summary>
	/// Saves or loads the values, in a node of the addon's own. Presets and worlds from before the
	/// addon have no such node, so nothing is read and they keep the defaults. Loading also calls
	/// this in the game's later passes for cross references and fixes after loading, with or
	/// without the node, so references to other objects cannot be kept here.
	/// </summary>
	public abstract void ExposeData();
}
