using FluentAssertions;
using WorkTracker.Avalonia.Helpers;
using WorkTracker.Domain.Entities;
using WorkTracker.Tests.Common.Builders;

namespace WorkTracker.Avalonia.Tests.Helpers;

public class RecentWorkFilterTests
{
	private static readonly DateTime Now = new(2026, 1, 15, 12, 0, 0);

	private static WorkEntry Finished(int id, string? ticket, string? description, double startHour, double endHour, int daysAgo = 0) =>
		new WorkEntryBuilder().WithId(id).WithTicketId(ticket).WithDescription(description)
			.WithTimes(Now.Date.AddDays(-daysAgo).AddHours(startHour), Now.Date.AddDays(-daysAgo).AddHours(endHour)).Build();

	[Fact]
	public void Select_PutsTheMostRecentlyFinishedFirst()
	{
		var entries = new[]
		{
			Finished(1, "A-1", "first", 8, 9),
			Finished(2, "B-1", "yesterday", 15, 16, daysAgo: 1),
			Finished(3, "C-1", "latest", 10, 11),
		};

		RecentWorkFilter.Select(entries, null, Now).Select(e => e.Id).Should().Equal(3, 1, 2);
	}

	[Fact]
	public void Select_KeepsOneEntryPerTicketAndDescription()
	{
		var entries = new[]
		{
			Finished(1, "A-1", "review", 8, 9),
			Finished(2, "a-1", "Review ", 10, 11),
			Finished(3, "A-1", "other work", 9, 10),
			Finished(4, null, "review", 7, 8),
		};

		RecentWorkFilter.Select(entries, null, Now).Select(e => e.Id).Should().Equal(2, 3, 4);
	}

	[Fact]
	public void Select_LeavesOutTheSameWorkAsTheCurrentOne()
	{
		var current = new WorkEntryBuilder().WithId(9).WithTicketId("A-1").WithDescription("review")
			.WithStartTime(Now.AddMinutes(-30)).Active().Build();
		var entries = new[]
		{
			Finished(1, "A-1", "review", 8, 9),
			Finished(2, "B-1", "other", 9, 10),
			current,
		};

		RecentWorkFilter.Select(entries, current, Now).Select(e => e.Id).Should().Equal(2);
	}

	[Fact]
	public void Select_ReturnsAtMostThree()
	{
		var entries = Enumerable.Range(1, 6).Select(i => Finished(i, $"A-{i}", "work", i, i + 0.5)).ToList();

		RecentWorkFilter.Select(entries, null, Now).Select(e => e.Id).Should().Equal(6, 5, 4);
	}

	/// <summary>
	/// An entry planned for later, such as a meeting this afternoon, has not been worked on yet, and
	/// one still running is no work to continue.
	/// </summary>
	[Fact]
	public void Select_LeavesOutWorkNotFinishedYet()
	{
		var running = new WorkEntryBuilder().WithId(1).WithTicketId("A-1").WithStartTime(Now.AddHours(-1)).Active().Build();
		var meetingInProgress = Finished(2, null, "meeting", 11.5, 12.5);
		var planned = Finished(3, null, "planned", 14, 15);

		RecentWorkFilter.Select([running, meetingInProgress, planned], null, Now).Should().BeEmpty();
	}
}
