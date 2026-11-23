// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (C) 2026 aspctt

//// Dependencies

using UnityEngine;

namespace Planetsmith.Generation;

//// Types

/// <summary>
/// The Köppen climate classes a RimWorld planet can have. There are no dry-summer classes
/// (Cs, Ds): nothing in the game or in Planetsmith makes summers drier than winters, so
/// none could ever be chosen.
/// </summary>
public enum KoppenClass
{
	Af,
	Am,
	Aw,
	BWh,
	BWk,
	BSh,
	BSk,
	Cfa,
	Cfb,
	Cfc,
	Cwa,
	Cwb,
	Cwc,
	Dfa,
	Dfb,
	Dfc,
	Dfd,
	Dwa,
	Dwb,
	Dwc,
	Dwd,
	ET,
	EF,
}

/// <summary>
/// A tile's year as the Köppen rules read it. Temperatures are the means of the coldest
/// and hottest months, and a month is one of the game's twelfths.
/// </summary>
public readonly struct ClimateYear
{
	public readonly float MeanTemperature;
	public readonly float ColdestMonth;
	public readonly float HottestMonth;
	
	// Months whose mean is 10 degrees or more, which decides how long the summer is.
	public readonly int WarmMonths;
	
	// All the rain of a year, and the part of it a monsoon brings in summer. The rest
	// falls evenly through the year, as all rain does in RimWorld.
	public readonly float AnnualRainfall;
	public readonly float MonsoonRainfall;
	
	public ClimateYear(float meanTemperature, float coldestMonth, float hottestMonth, int warmMonths, float annualRainfall, float monsoonRainfall)
	{
		MeanTemperature = meanTemperature;
		ColdestMonth = coldestMonth;
		HottestMonth = hottestMonth;
		WarmMonths = warmMonths;
		AnnualRainfall = annualRainfall;
		MonsoonRainfall = monsoonRainfall;
	}
}

/// <summary>
/// Sorts a tile's climate into the Köppen classes, following the rules of Peel,
/// Finlayson and McMahon (2007), the version most modern climate maps are drawn with.
///
/// Two things are fixed by RimWorld rather than by the rules. The game's rain does not
/// change with the seasons, so a month's share of the year's rain is the same all year
/// round. The one exception is a Planetsmith monsoon, which is rain brought by summer
/// winds off the sea, and which this treats as falling evenly over the summer half of
/// the year. That is what gives the tropics their monsoon and savanna classes and
/// gives the dry-winter classes somewhere to appear.
/// </summary>
public static class KoppenClimate
{
	//// Constants
	
	public const int MONTHS = 12;
	
	// A month this warm counts towards the summer.
	public const float WARM_MONTH = 10f;
	
	// The hottest month below which a climate is polar, and below which polar ground
	// never thaws at all.
	private const float POLAR_HOTTEST_MONTH = 10f;
	private const float ICE_CAP_HOTTEST_MONTH = 0f;
	
	// The coldest month at or above which a climate is tropical, and above which it is
	// temperate rather than continental.
	private const float TROPICAL_COLDEST_MONTH = 18f;
	private const float TEMPERATE_COLDEST_MONTH = 0f;
	
	// Summers: hot from this hottest month, warm from this many warm months, and
	// extremely cold winters below this coldest month.
	private const float HOT_SUMMER_MONTH = 22f;
	private const int WARM_SUMMER_MONTHS = 4;
	private const float EXTREME_WINTER_MONTH = -38f;
	
	// The rain a dry country needs to stop being dry at all, and to be steppe rather than
	// desert, both as multiples of its threshold. The threshold rises with heat, and with
	// rain that comes in summer, when more of it evaporates.
	private const float ARID_THRESHOLD_MULTIPLE = 10f;
	private const float DESERT_THRESHOLD_MULTIPLE = 5f;
	private const float THRESHOLD_PER_DEGREE = 2f;
	private const float THRESHOLD_SUMMER_RAIN = 28f;
	private const float THRESHOLD_EVEN_RAIN = 14f;
	private const float SUMMER_RAIN_SHARE = 0.7f;
	
	// The mean temperature from which a dry country is hot rather than cold.
	private const float HOT_DRY_MEAN = 18f;
	
	// Rain (mm) in the driest month that keeps a tropical climate a rainforest. Below it
	// a wet enough year still makes a monsoon climate, falling by a millimetre for every
	// MONSOON_RAIN_PER_MILLIMETRE of the year's rain.
	private const float RAINFOREST_DRIEST_MONTH = 60f;
	private const float MONSOON_DRIEST_MONTH = 100f;
	private const float MONSOON_RAIN_PER_MILLIMETRE = 25f;
	
	// A winter is dry when its driest month gets less than this fraction of the wettest
	// summer month.
	private const float DRY_WINTER_FRACTION = 0.1f;
	
	private const int SUMMER_MONTHS = MONTHS / 2;
	
	// The summer classes of the temperate and continental climates, in the order of
	// their third letter: a, b, c, then d for the continental ones alone.
	private static readonly KoppenClass[] TEMPERATE_HUMID = { KoppenClass.Cfa, KoppenClass.Cfb, KoppenClass.Cfc };
	private static readonly KoppenClass[] TEMPERATE_DRY_WINTER = { KoppenClass.Cwa, KoppenClass.Cwb, KoppenClass.Cwc };
	private static readonly KoppenClass[] CONTINENTAL_HUMID = { KoppenClass.Dfa, KoppenClass.Dfb, KoppenClass.Dfc, KoppenClass.Dfd };
	private static readonly KoppenClass[] CONTINENTAL_DRY_WINTER = { KoppenClass.Dwa, KoppenClass.Dwb, KoppenClass.Dwc, KoppenClass.Dwd };
	
	//// Private Functions
	
	/// <summary>
	/// The threshold the year's rain is measured against for a dry climate, in millimetres.
	/// Ten times it stops a climate being dry at all, and five times it makes steppe
	/// rather than desert.
	/// </summary>
	private static float AridThreshold(ClimateYear year, float monsoon)
	{
		// Half the even rain falls in summer, and all of the monsoon
		float summerShare = year.AnnualRainfall > 0f ? ((year.AnnualRainfall - monsoon) / 2f + monsoon) / year.AnnualRainfall : 0f;
		
		// The rules also lower the threshold where most rain falls in winter, but no rain
		// in RimWorld does, so only the summer case can apply.
		return THRESHOLD_PER_DEGREE * year.MeanTemperature + (summerShare >= SUMMER_RAIN_SHARE ? THRESHOLD_SUMMER_RAIN : THRESHOLD_EVEN_RAIN);
	}
	
	/// <summary>The index of the third letter: 0 for a hot summer, 1 warm, 2 short, 3 short with an extreme winter.</summary>
	private static int SummerIndex(ClimateYear year)
	{
		if (year.HottestMonth >= HOT_SUMMER_MONTH)
		{
			return 0;
		}
		if (year.WarmMonths >= WARM_SUMMER_MONTHS)
		{
			return 1;
		}
		return year.ColdestMonth < EXTREME_WINTER_MONTH ? 3 : 2;
	}
	
	//// Public API
	
	/// <summary>
	/// Sums up twelve monthly mean temperatures with the year's rain. The months can
	/// start anywhere in the year, since only the coldest, the hottest and how many are
	/// warm matter.
	/// </summary>
	public static ClimateYear Summarize(float[] monthTemperatures, float annualRainfall, float monsoonRainfall)
	{
		float total = 0f;
		float coldest = float.MaxValue;
		float hottest = float.MinValue;
		int warmMonths = 0;
		foreach (float temperature in monthTemperatures)
		{
			total += temperature;
			coldest = Mathf.Min(coldest, temperature);
			hottest = Mathf.Max(hottest, temperature);
			if (temperature >= WARM_MONTH)
			{
				warmMonths++;
			}
		}
		return new ClimateYear(total / monthTemperatures.Length, coldest, hottest, warmMonths, annualRainfall, monsoonRainfall);
	}
	
	public static KoppenClass Classify(ClimateYear year)
	{
		// Polar climates
		// Checked before the dry ones, so ice caps and tundra with little snowfall are not
		// called deserts. The published maps do the same, Antarctica included.
		if (year.HottestMonth < POLAR_HOTTEST_MONTH)
		{
			return year.HottestMonth > ICE_CAP_HOTTEST_MONTH ? KoppenClass.ET : KoppenClass.EF;
		}
		
		// Split the rain into what falls every month and what the summer adds
		// A monsoon cannot bring more than the whole year's rain, whatever another mod
		// did to the tile's rainfall after Planetsmith set it.
		float monsoon = Mathf.Clamp(year.MonsoonRainfall, 0f, year.AnnualRainfall);
		float evenMonth = (year.AnnualRainfall - monsoon) / MONTHS;
		
		// Dry climates
		float aridThreshold = AridThreshold(year, monsoon);
		if (year.AnnualRainfall < ARID_THRESHOLD_MULTIPLE * aridThreshold)
		{
			bool isDesert = year.AnnualRainfall < DESERT_THRESHOLD_MULTIPLE * aridThreshold;
			bool isHot = year.MeanTemperature >= HOT_DRY_MEAN;
			if (isDesert)
			{
				return isHot ? KoppenClass.BWh : KoppenClass.BWk;
			}
			return isHot ? KoppenClass.BSh : KoppenClass.BSk;
		}
		
		// Tropical climates
		// The driest month is a winter one, which only gets the even rain.
		if (year.ColdestMonth >= TROPICAL_COLDEST_MONTH)
		{
			if (evenMonth >= RAINFOREST_DRIEST_MONTH)
			{
				return KoppenClass.Af;
			}
			return evenMonth >= MONSOON_DRIEST_MONTH - year.AnnualRainfall / MONSOON_RAIN_PER_MILLIMETRE ? KoppenClass.Am : KoppenClass.Aw;
		}
		
		// Temperate and continental climates
		// The wettest summer month gets its share of the monsoon on top of the even rain.
		bool hasDryWinter = evenMonth < (evenMonth + monsoon / SUMMER_MONTHS) * DRY_WINTER_FRACTION;
		int summer = SummerIndex(year);
		if (year.ColdestMonth > TEMPERATE_COLDEST_MONTH)
		{
			// An extreme winter cannot happen above freezing, so a short summer is all a
			// temperate climate can have past the second letter.
			KoppenClass[] temperate = hasDryWinter ? TEMPERATE_DRY_WINTER : TEMPERATE_HUMID;
			return temperate[Mathf.Min(summer, temperate.Length - 1)];
		}
		return (hasDryWinter ? CONTINENTAL_DRY_WINTER : CONTINENTAL_HUMID)[summer];
	}
}
