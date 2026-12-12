// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (C) 2026 aspctt

//// Dependencies

using UnityEngine;

namespace Planetsmith.Generation;

//// Types

/// <summary>The belts of prevailing wind, from the equator to the pole.</summary>
public enum WindBelt
{
	TradeWinds,
	Westerlies,
	PolarEasterlies,
}

/// <summary>
/// Prevailing surface wind: the three classic zonal bands (tropical trade winds,
/// mid-latitude westerlies, polar easterlies), blowing along the belts wherever the storm
/// track carries them. Shared by every pass that carries something on the wind.
/// </summary>
public static class WindModel
{
	//// Constants
	
	// Latitudes where the trade winds give way to the westerlies, and the westerlies to
	// the polar easterlies.
	private const float TRADE_WIND_LIMIT = 30f;
	private const float WESTERLY_LIMIT = 60f;
	
	// Below this squared length there is no east to speak of, as at the poles.
	private const float MINIMUM_EAST_SQUARED = 1e-8f;
	
	//// Public API
	
	/// <summary>The belt at a latitude, or at a tile's belt latitude where the storm track has bent them.</summary>
	public static WindBelt BeltAt(float latitude)
	{
		float absoluteLatitude = Mathf.Abs(latitude);
		if (absoluteLatitude < TRADE_WIND_LIMIT)
		{
			return WindBelt.TradeWinds;
		}
		return absoluteLatitude < WESTERLY_LIMIT ? WindBelt.Westerlies : WindBelt.PolarEasterlies;
	}
	
	/// <summary>+1 = wind blows toward the east, -1 = toward the west, at a belt's latitude.</summary>
	public static float ZonalSign(float latitude)
	{
		return BeltAt(latitude) == WindBelt.Westerlies ? 1f : -1f;
	}
	
	/// <summary>Unit tangent pointing east (increasing longitude) at a point on the globe.</summary>
	public static Vector3 EastTangent(Vector3 tileCenter)
	{
		// The centre crossed with the axis, in that order, is what points toward increasing
		// longitude, which RimWorld labels east and gives a later local time. The other order
		// pointed west and turned every prevailing wind around.
		Vector3 east = Vector3.Cross(tileCenter.normalized, Vector3.up);
		return east.sqrMagnitude < MINIMUM_EAST_SQUARED ? Vector3.zero : east.normalized;
	}
	
	/// <summary>
	/// Unit prevailing wind direction (the way the air moves) at a tile, from its center and
	/// its longitude and latitude in degrees.
	/// </summary>
	public static Vector3 PrevailingWind(Vector3 tileCenter, Vector2 longLat, StormTrack stormTrack)
	{
		// Sanity check
		Vector3 east = EastTangent(tileCenter);
		if (east == Vector3.zero)
		{
			return Vector3.zero;
		}
		
		// Follow the belt, which climbs toward the pole and falls back as it goes round
		// East crossed with the center points north, whichever hemisphere it is in.
		Vector3 poleward = Vector3.Cross(east, tileCenter.normalized) * Mathf.Sign(longLat.y);
		Vector3 alongBelt = (east + poleward * stormTrack.PolewardSlope(longLat)).normalized;
		return alongBelt * ZonalSign(stormTrack.BeltLatitude(longLat));
	}
}
