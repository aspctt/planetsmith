// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (C) 2026 aspctt

//// Dependencies

using UnityEngine;
using Verse;
using Planetsmith.Generation;
using Planetsmith.Generation.Passes;

namespace Planetsmith.Overlay;

/// <summary>
/// How Planetsmith's climate values read in words. Shared by the map mode legends and the
/// tile readout, so the two can never name the same value differently.
/// </summary>
public static class ClimateText
{
	//// Constants
	
	// Effective moisture at which dry ground stops being arid, semi-arid and dry sub-humid,
	// on the standard aridity bands.
	private const float SEMI_ARID_INDEX = 0.2f;
	private const float SUB_HUMID_INDEX = 0.5f;
	private const float HUMID_INDEX = 0.65f;
	
	// Monsoon rain, in mm a year, too slight to mention.
	private const float MINIMUM_MONSOON_RAINFALL = 1f;
	
	// Shares below this are written with a decimal, and below the smallest the decimal can
	// show they are only called less than that.
	private const float DECIMAL_SHARE = 0.1f;
	private const float SMALLEST_SHARE = 0.001f;
	
	//// Private Functions
	
	private static string AridityName(float aridityIndex)
	{
		if (aridityIndex < SEMI_ARID_INDEX)
		{
			return "Planetsmith_Arid".Translate();
		}
		if (aridityIndex < SUB_HUMID_INDEX)
		{
			return "Planetsmith_SemiArid".Translate();
		}
		if (aridityIndex < HUMID_INDEX)
		{
			return "Planetsmith_DrySubHumid".Translate();
		}
		return "Planetsmith_Humid".Translate();
	}
	
	//// Public API
	
	public static string Temperature(float temperature)
	{
		return temperature.ToStringTemperature("F0");
	}
	
	/// <summary>Rain in mm, written the way the game's own tile info writes it.</summary>
	public static string Rainfall(float rainfall)
	{
		return rainfall.ToString("F0") + "mm";
	}
	
	public static string Share(float share)
	{
		if (share < SMALLEST_SHARE)
		{
			return "Planetsmith_LessThan".Translate(SMALLEST_SHARE.ToStringPercent("0.0"));
		}
		return share.ToStringPercent(share < DECIMAL_SHARE ? "0.0" : "0");
	}
	
	/// <summary>A share read off a colour scale, where a bare 0% is meant as none at all.</summary>
	public static string Percent(float share)
	{
		return share.ToStringPercent("0");
	}
	
	public static string Aridity(float aridityIndex)
	{
		return "Planetsmith_ValueAndName".Translate(aridityIndex.ToString("0.0#"), AridityName(aridityIndex));
	}
	
	/// <summary>The rain a year a monsoon of a given strength brings on the current planet.</summary>
	public static string Monsoon(float strength)
	{
		float rainfall = MonsoonPass.RainfallAt(strength, PlanetsmithWorldParameters.Active.tuning);
		return rainfall < MINIMUM_MONSOON_RAINFALL ? "Planetsmith_NoMonsoon".Translate() : "Planetsmith_RainPerYear".Translate(Rainfall(rainfall));
	}
	
	/// <summary>How far inland a tile lies, which is only counted up to where the sea stops mattering.</summary>
	public static string Continentality(float continentality)
	{
		// Turn it back into this planet's tiles, which are fewer and wider on a small one
		float tiles = PlanetsmithClimateCache.TileScale.TilesAt(continentality * ContinentalityPass.FULLY_CONTINENTAL_DISTANCE);
		if (continentality >= 1f)
		{
			// The first tile to get this far, which a distance in wide tiles can fall just short of
			return "Planetsmith_TilesInlandOrMore".Translate(Mathf.CeilToInt(tiles));
		}
		int wholeTiles = Mathf.RoundToInt(tiles);
		return wholeTiles <= 1 ? "Planetsmith_OnTheCoast".Translate() : "Planetsmith_TilesInland".Translate(wholeTiles);
	}
	
	/// <summary>What the sea does to a coast, or nothing for a value between the named ones.</summary>
	public static string CoastalAnomaly(float anomaly)
	{
		return anomaly switch
		{
			1f => "Planetsmith_MildSeaAir".Translate(),
			0f => "Planetsmith_NoCoastalEffect".Translate(),
			-1f => "Planetsmith_ColdUpwelling".Translate(),
			_ => "",
		};
	}
	
	/// <summary>What ground a runoff score belongs to, or nothing for a value between the named ones.</summary>
	public static string Drainage(float flow)
	{
		return flow switch
		{
			0f => "Planetsmith_DryGround".Translate(),
			0.6f => "Planetsmith_Slopes".Translate(),
			0.8f => "Planetsmith_Valleys".Translate(),
			1f => "Planetsmith_MajorRivers".Translate(),
			_ => "",
		};
	}
}
