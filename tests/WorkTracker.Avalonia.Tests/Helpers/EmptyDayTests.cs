using FluentAssertions;
using WorkTracker.Avalonia.Helpers;

namespace WorkTracker.Avalonia.Tests.Helpers;

public class EmptyDayTests
{
	private static readonly DateTime Now = new(2026, 12, 9, 17, 12, 0);

	[Fact]
	public void For_Today_InvitesToStartTheWork()
	{
		EmptyDay.For(Now.Date, Now).Should().Be(new EmptyDay("EmptyToday", "EmptyTodayText", CanAddEntry: true, CanSuggest: true));
	}

	[Fact]
	public void For_PastDay_OffersOnlyToAddAnEntry()
	{
		EmptyDay.For(Now.Date.AddDays(-1), Now).Should().Be(new EmptyDay("EmptyPastDay", null, CanAddEntry: true, CanSuggest: false));
	}

	[Fact]
	public void For_DayToCome_OffersNothing()
	{
		EmptyDay.For(Now.Date.AddDays(1), Now).Should().Be(new EmptyDay("EmptyFutureDay", null, CanAddEntry: false, CanSuggest: false));
	}
}
