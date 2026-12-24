using FluentAssertions;
using WorkTracker.Avalonia.Models;

namespace WorkTracker.Avalonia.Tests.Models;

public class WorkTargetTests
{
	[Theory]
	[InlineData(0.5)]
	[InlineData(7.5)]
	[InlineData(8)]
	[InlineData(24)]
	public void Normalize_AllowedHours_KeepsThem(double hours)
	{
		WorkTarget.Normalize(hours).Should().Be(hours);
	}

	[Theory]
	[InlineData(0)]
	[InlineData(-1)]
	[InlineData(24.5)]
	[InlineData(7.25)]
	[InlineData(double.NaN)]
	[InlineData(double.PositiveInfinity)]
	public void Normalize_OtherHours_FallBackToEight(double hours)
	{
		WorkTarget.Normalize(hours).Should().Be(8);
	}

	[Theory]
	[InlineData(7.25, 7.5)]
	[InlineData(7.2, 7)]
	[InlineData(0.1, 0.5)]
	[InlineData(100, 24)]
	[InlineData(double.NaN, 8)]
	[InlineData(double.NegativeInfinity, 0.5)]
	public void Coerce_MovesHoursToTheNearestAllowed(double hours, double expected)
	{
		WorkTarget.Coerce(hours).Should().Be(expected);
	}

	[Fact]
	public void Weekly_IsFiveDays()
	{
		WorkTarget.Weekly(7.5).Should().Be(TimeSpan.FromHours(37.5));
	}
}
