// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (C) 2026 aspctt

//// Dependencies

using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace Planetsmith.UI;

/// <summary>
/// Saves the current planet parameters under a name, and brings saved ones back.
/// Presets live outside any world, so a favourite set of settings can be reused for
/// every planet you make afterwards. Opened during a game, it saves the settings the
/// world being played was generated with instead, and offers no loading, since that
/// world is already made and only the creation page has a planet to load into.
/// </summary>
public class Dialog_PlanetsmithPresets : PlanetsmithDialog
{
	//// Constants
	
	private const float ROW_HEIGHT = 34f;
	
	//// References and State
	
	private string nameBuffer = string.Empty;
	private Vector2 scrollPosition;
	private List<string> presets = new();
	
	public override Vector2 InitialSize => new(560f, 520f);
	
	//// Private Functions
	
	/// <summary>Whether a game is being played, rather than a new one set up.</summary>
	private static bool IsInGame()
	{
		return Current.ProgramState == ProgramState.Playing;
	}
	
	/// <summary>
	/// The settings the save button writes. On the creation page that is the planet being
	/// set up there. A world left over from an earlier generation can still exist at that
	/// point, after going back from the landing site page, so the world's own settings
	/// are only used once the game is actually being played.
	/// </summary>
	private static PlanetsmithWorldSettings SettingsToSave()
	{
		return IsInGame() ? PlanetsmithWorldParameters.Active : PlanetsmithWorldParameters.Pending;
	}
	
	private void RefreshPresets()
	{
		presets = PlanetsmithPresets.AllNames();
	}
	
	private void SavePreset(string name)
	{
		// Sanity check
		if (!PlanetsmithPresets.Save(name, SettingsToSave()))
		{
			return;
		}
		
		// Confirm and clear the name
		Messages.Message("Planetsmith_PresetSaved".Translate(name), MessageTypeDefOf.TaskCompletion, historical: false);
		nameBuffer = string.Empty;
		RefreshPresets();
	}
	
	private static void LoadPreset(string name)
	{
		// Sanity check
		PlanetsmithWorldSettings? loaded = PlanetsmithPresets.Load(name);
		if (loaded == null)
		{
			Messages.Message("Planetsmith_PresetLoadFailed".Translate(name), MessageTypeDefOf.RejectInput, historical: false);
			return;
		}
		
		// Make it the planet being edited
		PlanetsmithWorldParameters.Pending = loaded;
		Messages.Message("Planetsmith_PresetLoaded".Translate(name), MessageTypeDefOf.TaskCompletion, historical: false);
	}
	
	/// <summary>Asks before deleting a preset, since there is no undo.</summary>
	private void ConfirmDelete(string name)
	{
		void OnDeleteConfirmed()
		{
			PlanetsmithPresets.Delete(name);
			RefreshPresets();
		}
		
		Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation("Planetsmith_ConfirmDeletePreset".Translate(name), OnDeleteConfirmed, destructive: true));
	}
	
	//// Event Wiring
	
	public override void PreOpen()
	{
		base.PreOpen();
		RefreshPresets();
	}
	
	public override void DoWindowContents(Rect inRect)
	{
		// Draw the title
		float y = inRect.y;
		Text.Font = GameFont.Medium;
		bool isInGame = IsInGame();
		Widgets.Label(new Rect(inRect.x, y, inRect.width, 36f), (isInGame ? "Planetsmith_WorldPresetsTitle" : "Planetsmith_PresetsTitle").Translate());
		Text.Font = GameFont.Small;
		y += 44f;
		
		// Draw the save row, dimmed until there is a name to save under
		Rect fieldRect = new(inRect.x, y, inRect.width - 130f, 30f);
		nameBuffer = Widgets.TextField(fieldRect, nameBuffer);
		Rect saveRect = new(fieldRect.xMax + 10f, y, 120f, 30f);
		string trimmed = PlanetsmithPresets.SanitizeName(nameBuffer);
		bool canSave = !trimmed.NullOrEmpty();
		if (!canSave)
		{
			GUI.color = new Color(1f, 1f, 1f, 0.4f);
		}
		if (Widgets.ButtonText(saveRect, (PlanetsmithPresets.Exists(trimmed) ? "Planetsmith_OverwritePreset" : "Planetsmith_SavePreset").Translate()) && canSave)
		{
			SavePreset(trimmed);
		}
		GUI.color = Color.white;
		y += 40f;
		Widgets.DrawLineHorizontal(inRect.x, y, inRect.width);
		y += 8f;
		
		// Say so when there is nothing saved
		if (presets.Count == 0)
		{
			GUI.color = new Color(1f, 1f, 1f, 0.5f);
			Widgets.Label(new Rect(inRect.x, y, inRect.width, 30f), "Planetsmith_NoPresets".Translate());
			GUI.color = Color.white;
			return;
		}
		
		// Draw a row per preset
		Rect outRect = new(inRect.x, y, inRect.width, inRect.height - y - 8f);
		Rect viewRect = new(0f, 0f, outRect.width - 20f, presets.Count * ROW_HEIGHT);
		Widgets.BeginScrollView(outRect, ref scrollPosition, viewRect);
		float rowY = 0f;
		string? toDelete = null;
		foreach (string preset in presets)
		{
			Rect rowRect = new(0f, rowY, viewRect.width, ROW_HEIGHT);
			if (Mouse.IsOver(rowRect))
			{
				Widgets.DrawHighlight(rowRect);
			}
			Widgets.Label(new Rect(rowRect.x, rowRect.y + 5f, rowRect.width - 190f, 26f), preset);
			if (!isInGame && Widgets.ButtonText(new Rect(rowRect.xMax - 185f, rowRect.y + 2f, 90f, 28f), "Planetsmith_LoadPreset".Translate()))
			{
				LoadPreset(preset);
			}
			if (Widgets.ButtonText(new Rect(rowRect.xMax - 90f, rowRect.y + 2f, 90f, 28f), "Planetsmith_DeletePreset".Translate()))
			{
				toDelete = preset;
			}
			rowY += ROW_HEIGHT;
		}
		Widgets.EndScrollView();
		
		// Ask about a deletion once the list is drawn
		if (toDelete != null)
		{
			ConfirmDelete(toDelete);
		}
	}
}
