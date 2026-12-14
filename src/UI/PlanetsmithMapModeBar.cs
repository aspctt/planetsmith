// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (C) 2026 aspctt

//// Dependencies

using System;
using System.Collections.Generic;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;
using Planetsmith.Addons;
using Planetsmith.Generation;
using Planetsmith.Overlay;

namespace Planetsmith.UI;

/// <summary>
/// A button on the planet view for switching Planetsmith's map modes, so the climate
/// behind a world can be read without turning on development mode. Sits against the
/// empty left edge of the screen, clear of the tile inspector, the page buttons and
/// the compass.
/// </summary>
public static class PlanetsmithMapModeBar
{
	//// Constants
	
	// Two lines tall, so the mode name sits under its heading rather than being
	// squeezed onto one long line beside it.
	private const float BUTTON_WIDTH = 172f;
	private const float BUTTON_HEIGHT = 52f;
	private const float EDGE_MARGIN = 10f;
	private const float TOP_OFFSET = 200f;
	
	// The legend, under the button. Narrow rows in the small font, so even a planet with
	// every climate class fits on a 1080p screen. The margin keeps it off the buttons along
	// the bottom.
	private const float LEGEND_GAP = 6f;
	private const float LEGEND_WIDTH = 300f;
	private const float LEGEND_PADDING = 6f;
	private const float LEGEND_ROW_HEIGHT = 20f;
	private const float LEGEND_SWATCH_SIZE = 14f;
	private const float LEGEND_SWATCH_GAP = 8f;
	private const float LEGEND_BOTTOM_MARGIN = 60f;
	
	//// Private Functions
	
	private static int CompareByLabel(FloatMenuOption first, FloatMenuOption second)
	{
		return string.Compare(first.Label, second.Label, StringComparison.CurrentCultureIgnoreCase);
	}
	
	/// <summary>
	/// Every mode, the addons' included, listed alphabetically by the name the player sees.
	/// Sorted each time the menu opens rather than written out in order, so a mode added later
	/// cannot end up out of place and the order follows whichever language is being played.
	/// Off stays pinned at the top: it turns the shading off rather than being a view
	/// of its own, and sorting it into the middle of the list would hide it among them.
	/// </summary>
	private static List<FloatMenuOption> BuildMenuOptions()
	{
		// List Planetsmith's own modes
		// Enum.GetValues predates generics and hands each value back boxed, so the loop
		// unboxes them as it goes.
		List<FloatMenuOption> options = new();
		bool hasData = PlanetsmithClimateCache.IsValid;
		foreach (OverlayMode mode in Enum.GetValues(typeof(OverlayMode)))
		{
			if (mode is OverlayMode.None or OverlayMode.Addon)
			{
				continue;
			}
			
			// These layers are worked out while a world is generated and kept in its save.
			// A world saved by an older version, or one Planetsmith's climate never ran on,
			// has none, and the tooltip says why rather than leaving a dead entry.
			string label = PlanetsmithOverlay.Label(mode);
			if (PlanetsmithOverlay.IsBuiltDuringGeneration(mode) && !hasData)
			{
				options.Add(new FloatMenuOption("Planetsmith_MapModeNeedsRegeneration".Translate(label), null) { tooltip = "Planetsmith_MapModeNeedsRegenerationTip".Translate() });
				continue;
			}
			options.Add(CreateModeOption(mode, label));
		}
		
		// List the addons' modes
		foreach (PlanetsmithAddon addon in PlanetsmithAddons.All)
		{
			foreach (AddonMapMode mode in addon.MapModes)
			{
				options.Add(CreateAddonModeOption(mode));
			}
		}
		
		// Sort them by name, with Off on top
		options.Sort(CompareByLabel);
		options.Insert(0, CreateModeOption(OverlayMode.None, PlanetsmithOverlay.Label(OverlayMode.None)));
		return options;
	}
	
	/// <summary>Lists what the mode's colours stand for, each beside its colour.</summary>
	private static void DrawLegend(float top)
	{
		// Sanity check
		// Some legends list what the planet turned out to have, so they stay empty until it
		// has been coloured, a frame or so after the mode is picked.
		List<LegendRow> rows = PlanetsmithOverlay.Legend();
		if (rows.Count == 0)
		{
			return;
		}
		
		// Leave out the rows that would run off the screen
		// Only a planet with a great many biomes from other mods gets there, and its legend
		// lists the most common first, so the rarest are what goes. The last row that fits
		// says how many.
		int capacity = Mathf.Max(1, Mathf.FloorToInt((Verse.UI.screenHeight - top - LEGEND_BOTTOM_MARGIN - 2f * LEGEND_PADDING) / LEGEND_ROW_HEIGHT));
		int shown = rows.Count <= capacity ? rows.Count : capacity - 1;
		
		// Draw the box
		Rect box = new(EDGE_MARGIN, top, LEGEND_WIDTH, Mathf.Min(rows.Count, capacity) * LEGEND_ROW_HEIGHT + 2f * LEGEND_PADDING);
		Widgets.DrawWindowBackground(box);
		
		// Draw a row per colour
		Text.Font = GameFont.Tiny;
		Text.Anchor = TextAnchor.MiddleLeft;
		float y = box.y + LEGEND_PADDING;
		float labelX = box.x + LEGEND_PADDING + LEGEND_SWATCH_SIZE + LEGEND_SWATCH_GAP;
		float labelWidth = box.xMax - LEGEND_PADDING - labelX;
		for (int index = 0; index < shown; index++)
		{
			Widgets.DrawBoxSolid(new Rect(box.x + LEGEND_PADDING, y + (LEGEND_ROW_HEIGHT - LEGEND_SWATCH_SIZE) / 2f, LEGEND_SWATCH_SIZE, LEGEND_SWATCH_SIZE), rows[index].Color);
			Widgets.Label(new Rect(labelX, y, labelWidth, LEGEND_ROW_HEIGHT), rows[index].Label);
			y += LEGEND_ROW_HEIGHT;
		}
		if (shown < rows.Count)
		{
			Widgets.Label(new Rect(labelX, y, labelWidth, LEGEND_ROW_HEIGHT), "Planetsmith_LegendMore".Translate(rows.Count - shown));
		}
		
		// Put the text settings back for whatever draws next
		Text.Anchor = TextAnchor.UpperLeft;
		Text.Font = GameFont.Small;
	}
	
	/// <summary>A menu entry that switches the planet to one map mode.</summary>
	private static FloatMenuOption CreateModeOption(OverlayMode mode, string label)
	{
		void OnModeChosen()
		{
			PlanetsmithOverlay.SetMode(mode);
		}
		
		return new FloatMenuOption(label, OnModeChosen);
	}
	
	/// <summary>The same for a map mode of an addon's.</summary>
	private static FloatMenuOption CreateAddonModeOption(AddonMapMode mode)
	{
		void OnModeChosen()
		{
			PlanetsmithOverlay.SetMode(mode);
		}
		
		return new FloatMenuOption(mode.Label, OnModeChosen);
	}
	
	//// Event Wiring
	
	public static void OnGUI()
	{
		// Sanity check
		PlanetsmithSettings? settings = PlanetsmithMod.Settings;
		if (settings == null || !settings.shouldShowMapModeButton)
		{
			return;
		}
		// The game also counts the planet as rendered while it sits behind a map in orbit as
		// a backdrop. The shading only ever draws on the surface while the planet view is
		// open, so the button stays hidden everywhere else.
		if (!WorldRendererUtility.WorldSelected)
		{
			return;
		}
		if (PlanetLayer.Selected.Def != PlanetLayerDefOf.Surface)
		{
			return;
		}
		
		// Drop a mode the loaded world has no data for
		// Loading a save made before these layers were kept leaves a generated layer
		// selected but with nothing behind it.
		// Fall back rather than naming a view that cannot be drawn.
		OverlayMode current = PlanetsmithOverlay.Mode;
		if (PlanetsmithOverlay.IsBuiltDuringGeneration(current) && !PlanetsmithClimateCache.IsValid)
		{
			PlanetsmithOverlay.SetMode(OverlayMode.None);
			current = OverlayMode.None;
		}
		
		// Draw the button
		string label = current == OverlayMode.None ? "Planetsmith_MapModesButton".Translate() : "Planetsmith_MapModeButton".Translate(PlanetsmithOverlay.Label(current));
		Rect rect = new(EDGE_MARGIN, TOP_OFFSET, BUTTON_WIDTH, BUTTON_HEIGHT);
		if (Widgets.ButtonText(rect, label))
		{
			Find.WindowStack.Add(new FloatMenu(BuildMenuOptions()));
		}
		TooltipHandler.TipRegion(rect, "Planetsmith_MapModesTip".Translate());
		
		// Explain the colours
		if (current != OverlayMode.None)
		{
			DrawLegend(rect.yMax + LEGEND_GAP);
		}
	}
}
