// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (C) 2026 aspctt

//// Dependencies

using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;
using Planetsmith.Compatibility;
using Planetsmith.Generation;
using Planetsmith.Overlay;

namespace Planetsmith.UI;

/// <summary>
/// Per-biome controls for the planet being generated: whether a biome may appear at
/// all, how much ground it takes where it already suits the climate, and a flat nudge
/// to its score. Lists every biome that generates naturally, including modded ones,
/// since they are read straight from the def database.
/// </summary>
public class Dialog_BiomeSettings : PlanetsmithDialog
{
	//// Constants
	
	private const float ROW_HEIGHT = 34f;
	private const float NAME_WIDTH = 240f;
	private const float VALUE_WIDTH = 60f;
	private const float SLIDER_WIDTH = 190f;
	private const float COLUMN_GAP = 12f;
	private const float SHARE_WIDTH = 90f;
	private const float BOTTOM_BAR_HEIGHT = 40f;
	
	//// References and State
	
	private Vector2 scrollPosition;
	private List<BiomeDef> biomes = new();
	
	// The planet type Alien Worlds had in force as the menu opened, or null without one.
	private AlienPlanet? planet;
	
	public override Vector2 InitialSize => new(980f, 760f);
	
	//// Private Functions
	
	/// <summary>
	/// Whether a biome belongs in the list. Sea, lake and ice-sheet water are left out:
	/// those tiles have no dry-land alternative to fall back on, so switching one off
	/// could only produce a planet that fails to draw. Ice sheet itself stays, being dry
	/// land, and a world without polar caps is a perfectly sensible thing to ask for. Biomes
	/// the planet type bans are left out as well, since no setting here can bring them back.
	/// </summary>
	private bool IsListed(BiomeDef biome)
	{
		return biome.implemented && biome.generatesNaturally && planet?.Allows(biome) != false && !BiomeProfiler.IsWaterBiome(biome, planet);
	}
	
	private static string SortName(BiomeDef biome)
	{
		return biome.label ?? biome.defName;
	}
	
	/// <summary>A column heading, lit under the mouse so its explanation can be found.</summary>
	private static void DrawColumnHeading(Rect rect, string label, string tooltip)
	{
		Widgets.DrawHighlightIfMouseover(rect);
		Widgets.Label(rect, label);
		TooltipHandler.TipRegion(rect, tooltip);
	}
	
	private static void DrawHeader(Rect rect)
	{
		// The two columns are easy to mix up, and frequency looks broken on a biome that
		// scores zero or below almost everywhere: it has nothing there to scale, so the
		// biome stays as rare as ever however far the slider goes. Players met this with
		// a volcano biome kept to hot, high ground, and the tooltips explain it.
		GUI.color = new Color(1f, 1f, 1f, 0.55f);
		float x = rect.x + NAME_WIDTH + COLUMN_GAP;
		DrawColumnHeading(new Rect(x, rect.y, VALUE_WIDTH + SLIDER_WIDTH, rect.height), "Planetsmith_BiomeFrequency".Translate(), "Planetsmith_BiomeFrequencyTip".Translate());
		x += VALUE_WIDTH + SLIDER_WIDTH + COLUMN_GAP;
		DrawColumnHeading(new Rect(x, rect.y, VALUE_WIDTH + SLIDER_WIDTH, rect.height), "Planetsmith_BiomeScoreOffset".Translate(), "Planetsmith_BiomeScoreOffsetTip".Translate());
		x += VALUE_WIDTH + SLIDER_WIDTH + COLUMN_GAP;
		DrawColumnHeading(new Rect(x, rect.y, SHARE_WIDTH, rect.height), "Planetsmith_BiomeLastWorld".Translate(), "Planetsmith_BiomeLastWorldTip".Translate());
		GUI.color = Color.white;
	}
	
	private static void DrawBiomeRow(Rect rect, BiomeDef biome, PlanetsmithWorldSettings world)
	{
		// Highlight the row under the mouse
		if (Mouse.IsOver(rect))
		{
			Widgets.DrawHighlight(rect);
		}
		
		// Read the biome's current settings
		BiomeSettings? existing = world.ForBiomeOrNull(biome.defName);
		bool isEnabled = existing?.isEnabled ?? true;
		float commonality = existing?.commonality ?? 1f;
		float offset = existing?.scoreOffset ?? 0f;
		
		// Draw the switch and the name
		Rect checkboxRect = new(rect.x, rect.y + 4f, 24f, 24f);
		bool isEnabledBefore = isEnabled;
		Widgets.Checkbox(checkboxRect.position, ref isEnabled, 24f);
		Rect labelRect = new(rect.x + 30f, rect.y + 4f, NAME_WIDTH - 30f, 26f);
		Widgets.Label(labelRect, biome.LabelCap);
		if (!biome.description.NullOrEmpty())
		{
			TooltipHandler.TipRegion(labelRect, biome.description);
		}
		
		// Draw the frequency slider
		float x = rect.x + NAME_WIDTH + COLUMN_GAP;
		Widgets.Label(new Rect(x, rect.y + 4f, VALUE_WIDTH, 26f), commonality.ToString("0.0") + "x");
		float newCommonality = Widgets.HorizontalSlider(new Rect(x + VALUE_WIDTH, rect.y + 8f, SLIDER_WIDTH, 20f), commonality, 0f, BiomeSettings.MAXIMUM_COMMONALITY, roundTo: 0.1f);
		
		// Draw the offset slider
		x += VALUE_WIDTH + SLIDER_WIDTH + COLUMN_GAP;
		Widgets.Label(new Rect(x, rect.y + 4f, VALUE_WIDTH, 26f), offset.ToString("+0;-0;0"));
		float newOffset = Widgets.HorizontalSlider(new Rect(x + VALUE_WIDTH, rect.y + 8f, SLIDER_WIDTH, 20f), offset, -BiomeSettings.MAXIMUM_SCORE_OFFSET, BiomeSettings.MAXIMUM_SCORE_OFFSET, roundTo: 1f);
		
		// Show how much of the last world's land it took
		// Each world generated updates this, so a setting can be judged by stepping back
		// here from the planet it made. Before the first there is nothing to show.
		x += VALUE_WIDTH + SLIDER_WIDTH + COLUMN_GAP;
		float share = BiomeShares.LastGenerated?.ShareOf(biome) ?? 0f;
		Widgets.Label(new Rect(x, rect.y + 4f, SHARE_WIDTH, 26f), share > 0f ? ClimateText.Share(share) : "-");
		
		// Store what changed
		// Only materialise an entry once the player actually changes something, so a
		// planet's saved settings stay limited to what was deliberately adjusted.
		if (isEnabled != isEnabledBefore || newCommonality != commonality || newOffset != offset)
		{
			BiomeSettings settings = world.ForBiome(biome.defName);
			settings.isEnabled = isEnabled;
			settings.commonality = newCommonality;
			settings.scoreOffset = newOffset;
		}
	}
	
	//// Event Wiring
	
	public override void PreOpen()
	{
		base.PreOpen();
		planet = AlienWorlds.ReadActivePlanet();
		biomes = DefDatabase<BiomeDef>.AllDefsListForReading.Where(IsListed).OrderBy(SortName).ToList();
	}
	
	public override void DoWindowContents(Rect inRect)
	{
		// Draw the title and explanation
		PlanetsmithWorldSettings world = PlanetsmithWorldParameters.Pending;
		float y = inRect.y;
		Text.Font = GameFont.Medium;
		Widgets.Label(new Rect(inRect.x, y, inRect.width, 36f), "Planetsmith_BiomesTitle".Translate());
		Text.Font = GameFont.Small;
		y += 40f;
		// Two lines tall: this sentence wraps at the dialog's width.
		Widgets.Label(new Rect(inRect.x, y, inRect.width, 52f), "Planetsmith_BiomesIntro".Translate());
		y += 62f;
		
		// Draw the column headings
		DrawHeader(new Rect(inRect.x, y, inRect.width, 24f));
		y += 26f;
		
		// Draw a row per biome
		Rect outRect = new(inRect.x, y, inRect.width, inRect.height - y - BOTTOM_BAR_HEIGHT);
		Rect viewRect = new(0f, 0f, outRect.width - 20f, biomes.Count * ROW_HEIGHT);
		Widgets.BeginScrollView(outRect, ref scrollPosition, viewRect);
		float rowY = 0f;
		foreach (BiomeDef biome in biomes)
		{
			DrawBiomeRow(new Rect(0f, rowY, viewRect.width, ROW_HEIGHT), biome, world);
			rowY += ROW_HEIGHT;
		}
		Widgets.EndScrollView();
		
		// Draw the reset button
		Rect resetRect = new(inRect.x, inRect.yMax - 32f, 200f, 30f);
		if (Widgets.ButtonText(resetRect, "Planetsmith_ResetAllBiomes".Translate()))
		{
			world.ResetAllBiomes();
		}
		
		// Draw the offset limit switch
		Rect limitRect = new(resetRect.xMax + COLUMN_GAP * 2f, resetRect.y + 3f, inRect.xMax - resetRect.xMax - COLUMN_GAP * 2f, 24f);
		Widgets.CheckboxLabeled(limitRect, "Planetsmith_LimitOffsets".Translate(), ref world.shouldLimitOffsetsToSuitableGround, placeCheckboxNearText: true);
		TooltipHandler.TipRegion(limitRect, "Planetsmith_LimitOffsetsTip".Translate());
	}
}
