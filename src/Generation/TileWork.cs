// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (C) 2026 aspctt

//// Dependencies

using System;
using System.Threading.Tasks;

namespace Planetsmith.Generation;

/// <summary>
/// Shares a walk over the planet's tiles out between the processor's cores.
///
/// Only for work where each tile writes to itself alone and reads nothing another tile
/// is writing during the same walk. Such a walk comes out identical in any order, which
/// is what keeps a seed giving the same world on every computer. Sums are the usual
/// trap: adding the same numbers in another order rounds differently, so totals belong
/// in a plain loop or in whole numbers.
///
/// Meant for a walk made once. Work that repeats in small steps, each waiting for the
/// last, is better left on one thread. A computer busy with other things holds every step
/// up for its slowest thread: carrying moisture inland this way took five times as long.
///
/// Other mods' code never belongs in here either. The game calls it from one thread, so
/// nothing says it can stand being called from several.
/// </summary>
public static class TileWork
{
	//// Constants
	
	// Tiles handed to a thread at a time. Small enough that a core stuck with a continent
	// does not leave the others waiting on it, and large enough that handing the ranges out
	// costs nothing next to the work in them.
	private const int TILES_PER_RANGE = 4096;
	
	//// Public API
	
	/// <summary>
	/// Calls the work for every range of tiles, from its first tile up to but not including
	/// its end, and returns once all of them are done. Work that needs a buffer makes its
	/// own per range.
	/// </summary>
	public static void ForEachRange(int tileCount, Action<int, int> work)
	{
		void RunRange(int range)
		{
			int start = range * TILES_PER_RANGE;
			work(start, Math.Min(start + TILES_PER_RANGE, tileCount));
		}
		
		Parallel.For(0, (tileCount + TILES_PER_RANGE - 1) / TILES_PER_RANGE, RunRange);
	}
}
