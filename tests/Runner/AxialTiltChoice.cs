// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (C) 2026 aspctt

//// Dependencies

using System;
using System.Reflection;
using Verse;

namespace Planetsmith.TestRunner;

/// <summary>
/// Sets the tilt a world is made with where Realistic Axial Tilt owns it, as its slider on the
/// world creation page does. A Planetsmith preset cannot: Planetsmith's own tilt stands down
/// with that mod installed.
/// </summary>
public static class AxialTiltChoice
{
	//// Constants
	
	/// <summary>What the slider starts at, which is the tilt of the Earth.</summary>
	public const float DEFAULT_TILT = 23.45f;
	
	//// References and State
	
	private static readonly FieldInfo? pendingTilt = GenTypes.GetTypeInAnyAssembly("RealisticAxialTilt.AxialTiltWorldComp")?.GetField("PendingAxialTiltDeg", BindingFlags.Public | BindingFlags.Static);
	
	//// Public API
	
	/// <summary>
	/// Makes a tilt the one the next world gets. Throws when a job asks for one and there is no
	/// slider to set, which would otherwise test the usual tilt and pass.
	/// </summary>
	public static void Choose(float degrees)
	{
		if (pendingTilt != null)
		{
			pendingTilt.SetValue(null, degrees);
			return;
		}
		if (degrees != DEFAULT_TILT)
		{
			throw new InvalidOperationException($"A tilt of {degrees} degrees needs Realistic Axial Tilt, and its slider was not found in this job's mod list.");
		}
	}
}
