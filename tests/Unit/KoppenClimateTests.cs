// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (C) 2026 aspctt

//// Dependencies

using NUnit.Framework;
using Planetsmith.Generation;

namespace Planetsmith.UnitTests;

/// <summary>
/// Checks the Köppen rules against climates whose class is well known, with the numbers
/// rounded from real stations, and against the edges Planetsmith's own rain adds.
/// </summary>
[TestFixture]
public class KoppenClimateTests
{
	//// Private Functions
	
	/// <summary>A year with no monsoon, from its extremes, its warm months and its rain.</summary>
	private static ClimateYear Year(float mean, float coldest, float hottest, int warmMonths, float rainfall)
	{
		return new ClimateYear(mean, coldest, hottest, warmMonths, rainfall, 0f);
	}
	
	//// Public API
	
	[Test]
	public void SummarizeFindsTheExtremesAndWarmMonths()
	{
		float[] months = { -5f, -3f, 2f, 9f, 10f, 15f, 18f, 17f, 12f, 6f, 1f, -2f };
		ClimateYear year = KoppenClimate.Summarize(months, 600f, 0f);
		Assert.That(year.ColdestMonth, Is.EqualTo(-5f));
		Assert.That(year.HottestMonth, Is.EqualTo(18f));
		Assert.That(year.WarmMonths, Is.EqualTo(5), "10 degrees exactly counts as warm");
		Assert.That(year.MeanTemperature, Is.EqualTo(80f / 12f).Within(0.0001f));
	}
	
	[Test]
	public void EvenTropicalRainIsRainforest()
	{
		// Singapore: hot all year and wet in every month
		Assert.That(KoppenClimate.Classify(Year(27f, 26f, 28f, 12, 2300f)), Is.EqualTo(KoppenClass.Af));
	}
	
	[Test]
	public void ThinEvenTropicalRainIsSavanna()
	{
		// Under 60mm in the driest month with too little rain overall for a monsoon class
		Assert.That(KoppenClimate.Classify(Year(26f, 24f, 28f, 12, 700f)), Is.EqualTo(KoppenClass.Aw));
	}
	
	[Test]
	public void AMonsoonOverAWetYearIsTropicalMonsoon()
	{
		// 400mm spread over the year leaves 33mm in the driest month, which the 1800mm year
		// allows (100 - 1800/25 = 28)
		ClimateYear year = new(27f, 24f, 29f, 12, 1800f, 1400f);
		Assert.That(KoppenClimate.Classify(year), Is.EqualTo(KoppenClass.Am));
	}
	
	[Test]
	public void AMonsoonOverADrierYearIsSavanna()
	{
		ClimateYear year = new(27f, 24f, 29f, 12, 1000f, 800f);
		Assert.That(KoppenClimate.Classify(year), Is.EqualTo(KoppenClass.Aw));
	}
	
	[Test]
	public void HotAndAlmostRainlessIsHotDesert()
	{
		// Cairo
		Assert.That(KoppenClimate.Classify(Year(22f, 14f, 28f, 12, 25f)), Is.EqualTo(KoppenClass.BWh));
	}
	
	[Test]
	public void ColdAndDryIsColdSteppe()
	{
		// Denver-like: threshold 2 * 10 + 14 = 34, so steppe between 170 and 340mm
		Assert.That(KoppenClimate.Classify(Year(10f, -1f, 23f, 6, 300f)), Is.EqualTo(KoppenClass.BSk));
	}
	
	[TestCase(0f, KoppenClass.BSh)]
	[TestCase(300f, KoppenClass.BWh)]
	public void SummerRainRaisesTheDryThreshold(float monsoon, KoppenClass expected)
	{
		// At a mean of 25 the threshold is 2 * 25 + 14 = 64 with even rain, so 350mm clears
		// the desert line of 5 * 64 = 320 and is steppe. With most of it falling as summer
		// monsoon the threshold becomes 2 * 25 + 28 = 78, and 350mm falls short of 390.
		ClimateYear year = new(25f, 20f, 30f, 12, 350f, monsoon);
		Assert.That(KoppenClimate.Classify(year), Is.EqualTo(expected));
	}
	
	[Test]
	public void MildWetYearIsOceanic()
	{
		// London
		Assert.That(KoppenClimate.Classify(Year(11f, 5f, 18f, 6, 600f)), Is.EqualTo(KoppenClass.Cfb));
	}
	
	[Test]
	public void HotSummerAboveFreezingIsHumidSubtropical()
	{
		// Atlanta
		Assert.That(KoppenClimate.Classify(Year(17f, 6f, 27f, 8, 1250f)), Is.EqualTo(KoppenClass.Cfa));
	}
	
	[Test]
	public void FreezingWinterWithWarmSummerIsContinental()
	{
		// Moscow
		Assert.That(KoppenClimate.Classify(Year(6f, -7f, 19f, 5, 700f)), Is.EqualTo(KoppenClass.Dfb));
	}
	
	[Test]
	public void ShortSummerAndExtremeWinterIsExtremelyColdSubarctic()
	{
		// Yakutsk: too cold for its little rain to make it dry
		Assert.That(KoppenClimate.Classify(Year(-9f, -39f, 19f, 3, 240f)), Is.EqualTo(KoppenClass.Dfd));
	}
	
	[Test]
	public void AStrongMonsoonOverLittleWinterRainMakesADryWinter()
	{
		// 60mm spread over the year is 5mm a month, while summer months get 5 plus a sixth
		// of 900, which is over ten times as much
		ClimateYear year = new(14f, 2f, 25f, 7, 960f, 900f);
		Assert.That(KoppenClimate.Classify(year), Is.EqualTo(KoppenClass.Cwa));
	}
	
	[TestCase(5f, KoppenClass.ET)]
	[TestCase(-5f, KoppenClass.EF)]
	public void PolarClimatesFollowTheHottestMonth(float hottest, KoppenClass expected)
	{
		// Almost no rain, which would be desert anywhere warmer
		Assert.That(KoppenClimate.Classify(Year(hottest - 20f, hottest - 40f, hottest, 0, 50f)), Is.EqualTo(expected));
	}
	
	[Test]
	public void AMonsoonLargerThanTheYearIsHeldToIt()
	{
		// Another mod lowering the rainfall after Planetsmith cannot leave negative even rain
		ClimateYear year = new(27f, 24f, 29f, 12, 500f, 1400f);
		Assert.That(KoppenClimate.Classify(year), Is.EqualTo(KoppenClass.BSh));
	}
}
