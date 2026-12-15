// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (C) 2026 aspctt

//// Dependencies

using System;
using System.Collections.Generic;

namespace Planetsmith.Addons;

/// <summary>
/// A mod built on Planetsmith that has settings of its own for every planet. Once registered
/// with <see cref="PlanetsmithAddons"/> it gets a button in the planet parameters window, its
/// settings travel with the planet's and its map modes join the list.
/// </summary>
public abstract class PlanetsmithAddon
{
	//// Public API
	
	/// <summary>
	/// What its settings are filed under in saves and presets, such as its package id. It has to
	/// be a valid XML name without a colon, starting with a letter, and may never change, or
	/// everything saved before is lost.
	/// </summary>
	public abstract string Id { get; }
	
	/// <summary>The text on its button. Asked for every time the button is drawn, so it can say whether anything was adjusted.</summary>
	public abstract string ButtonLabel { get; }
	
	/// <summary>The map modes it brings along, none unless it says so.</summary>
	public virtual IReadOnlyList<AddonMapMode> MapModes => Array.Empty<AddonMapMode>();
	
	/// <summary>The settings a new planet starts from.</summary>
	public abstract AddonWorldSettings CreateSettings();
	
	/// <summary>
	/// Opens the addon's window on the creation page. The settings to change there are the pending
	/// ones, and loading a preset replaces them, so the window has to ask for them again every
	/// time it is drawn.
	/// </summary>
	public abstract void OpenSettings();
}
