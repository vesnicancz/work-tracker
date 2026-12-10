using WorkTracker.Application.Common;
using WorkTracker.Application.DTOs;
using WorkTracker.Plugin.Abstractions;

namespace WorkTracker.Application.Services;

public static class RequiredWorklogFields
{
	/// <summary>
	/// Why <paramref name="worklog"/> cannot go to a provider that requires <paramref name="required"/>:
	/// the first of those fields it leaves empty, or null when it has them all.
	/// </summary>
	public static ResultError? FindMissing(WorklogDto worklog, WorklogFields required)
	{
		if (required.HasFlag(WorklogFields.Ticket) && string.IsNullOrWhiteSpace(worklog.TicketId))
		{
			return WorklogErrors.MissingTicket;
		}

		return null;
	}
}
