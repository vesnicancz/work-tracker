using FluentAssertions;
using WorkTracker.Avalonia.Models;

namespace WorkTracker.Avalonia.Tests.Models;

public class TimelineRangeTests
{
	[Theory]
	[InlineData(8, 18)]
	[InlineData(0, 24)]
	[InlineData(23, 24)]
	[InlineData(0, 1)]
	public void Normalize_ValidRange_KeepsIt(int start, int end)
	{
		TimelineRange.Normalize(new TimelineRange(start, end)).Should().Be(new TimelineRange(start, end));
	}

	[Theory]
	[InlineData(10, 10)]
	[InlineData(18, 8)]
	[InlineData(-1, 18)]
	[InlineData(8, 25)]
	[InlineData(0, 0)]
	public void Normalize_InvalidRange_FallsBackToDefault(int start, int end)
	{
		TimelineRange.Normalize(new TimelineRange(start, end)).Should().Be(TimelineRange.Default);
	}

	[Fact]
	public void Normalize_Missing_FallsBackToDefault()
	{
		TimelineRange.Normalize(null).Should().Be(TimelineRange.Default);
	}

	[Fact]
	public void Default_IsEightToSix()
	{
		TimelineRange.Default.Should().Be(new TimelineRange(8, 18));
	}
}
