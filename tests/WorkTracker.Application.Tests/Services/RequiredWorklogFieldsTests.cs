using WorkTracker.Application.Common;
using FluentAssertions;
using WorkTracker.Application.DTOs;
using WorkTracker.Application.Services;
using WorkTracker.Plugin.Abstractions;

namespace WorkTracker.Application.Tests.Services;

public class RequiredWorklogFieldsTests
{
	[Theory]
	[InlineData(null)]
	[InlineData("")]
	[InlineData("   ")]
	public void FindMissing_TicketRequiredAndEmpty_IsTheMissingTicket(string? ticketId)
	{
		var worklog = new WorklogDto { TicketId = ticketId, Description = "Meeting" };

		RequiredWorklogFields.FindMissing(worklog, WorklogFields.Ticket).Should().Be(WorklogErrors.MissingTicket);
	}

	[Fact]
	public void FindMissing_TicketRequiredAndFilledIn_IsNull()
	{
		var worklog = new WorklogDto { TicketId = "PROJ-1" };

		RequiredWorklogFields.FindMissing(worklog, WorklogFields.Ticket).Should().BeNull();
	}

	[Fact]
	public void FindMissing_NothingRequired_IsNull()
	{
		var worklog = new WorklogDto { Description = "Meeting" };

		RequiredWorklogFields.FindMissing(worklog, WorklogFields.None).Should().BeNull();
	}
}
