using FluentAssertions;
using WorkTracker.Avalonia.Services;
using WorkTracker.Tests.Common.Builders;

namespace WorkTracker.Avalonia.Tests.Services;

public class TrayToolTipTests
{
	private static readonly DateTime s_start = new(2026, 12, 14, 9, 0, 0);

	[Fact]
	public void RunningWorkWithATicket_ShowsTheTicketAndTheTimeSoFar()
	{
		var work = new WorkEntryBuilder().WithTicketId("DEMO-151").WithDescription("Review").WithStartTime(s_start).Active().Build();

		TrayIconServiceBase.RunningToolTip("WorkTracker", work, new TimeSpan(1, 25, 40))
			.Should().Be("WorkTracker · DEMO-151 · 1:25");
	}

	[Fact]
	public void RunningWorkWithoutATicket_ShowsItsDescription()
	{
		var work = new WorkEntryBuilder().WithTicketId(null).WithDescription(" Planning ").WithStartTime(s_start).Active().Build();

		TrayIconServiceBase.RunningToolTip("WorkTracker", work, TimeSpan.FromMinutes(7))
			.Should().Be("WorkTracker · Planning · 0:07");
	}

	[Fact]
	public void ALongDescription_IsCutShort()
	{
		var work = new WorkEntryBuilder().WithTicketId(null).WithDescription(new string('a', 200)).WithStartTime(s_start).Active().Build();

		var toolTip = TrayIconServiceBase.RunningToolTip("WorkTracker", work, TimeSpan.Zero);

		toolTip.Should().Be($"WorkTracker · {new string('a', 60)}… · 0:00");
		toolTip.Length.Should().BeLessThan(128);
	}
}
