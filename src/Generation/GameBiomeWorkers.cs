// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (C) 2026 aspctt

//// Dependencies

using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using Verse;

namespace Planetsmith.Generation;

/// <summary>
/// The biome workers that are the game's own, and a new set of them for each world.
///
/// Lava fields, scarlands and glacial plains only grow in patches, which their workers
/// take from noise made from the world's seed. They make that noise once and keep it for
/// as long as the game runs, so every later world of a session got the patches of the
/// first one, and the same seed gave a different planet depending on what had been
/// generated before it. Only a worker that has not seen another world can be trusted to
/// follow the seed.
/// </summary>
public static class GameBiomeWorkers
{
	//// Constants
	
	// Holds the warning about a missing field to one a session.
	private const int MISSING_FIELD_WARNING_KEY = 0x570B11;
	
	//// References and State
	
	// Where a biome keeps its worker once it has been asked for.
	private static readonly FieldInfo? workerField = AccessTools.Field(typeof(BiomeDef), "worker");
	
	//// Public API
	
	/// <summary>Whether a worker class comes with the game rather than with a mod.</summary>
	public static bool Includes(Type workerClass)
	{
		return workerClass.Assembly == typeof(BiomeWorker).Assembly;
	}
	
	/// <summary>
	/// Gives every biome that uses one of the game's own workers a new one. Workers from
	/// other mods stay as they are: their authors may keep things in them that are meant to
	/// last.
	/// </summary>
	public static void Renew()
	{
		// Sanity check
		if (workerField == null)
		{
			Log.WarningOnce("[Planetsmith] The game no longer keeps biome workers where Planetsmith looks for them, so lava fields, scarlands and glacial plains may not follow the seed.", MISSING_FIELD_WARNING_KEY);
			return;
		}
		
		// Replace the workers, one per class as the game has it
		// Put in place ready made rather than cleared for the game to make again. The game
		// keeps its own list of one worker per class and would hand the old one straight back.
		Dictionary<Type, BiomeWorker> renewed = new();
		foreach (BiomeDef biome in DefDatabase<BiomeDef>.AllDefsListForReading)
		{
			// Skip biomes that never generate
			// Nothing ever asks one for its worker, so a placeholder from another mod can name
			// a class that could not be made, and the game would never notice.
			if (!biome.implemented || !biome.generatesNaturally)
			{
				continue;
			}
			
			// Leave a biome alone when a mod has put a worker of its own on it
			Type? workerClass = biome.workerClass;
			if (workerClass == null || !Includes(workerClass))
			{
				continue;
			}
			if (workerField.GetValue(biome) is BiomeWorker current && current.GetType() != workerClass)
			{
				continue;
			}
			
			if (!renewed.TryGetValue(workerClass, out BiomeWorker? worker))
			{
				// A biome that generates has to name a real worker class, or the game's own
				// terrain step would fail on it just the same.
				worker = (BiomeWorker)Activator.CreateInstance(workerClass)!;
				renewed[workerClass] = worker;
			}
			workerField.SetValue(biome, worker);
		}
	}
}
