using Microsoft.Extensions.Logging;
using WorkTracker.Application.Common;
using WorkTracker.Application.Services;
using WorkTracker.Avalonia.Helpers;
using WorkTracker.Avalonia.Models;
using WorkTracker.Domain.Entities;
using WorkTracker.Domain.Services;
using WorkTracker.Avalonia.Services;

namespace WorkTracker.Avalonia.Orchestrators;

public class WorkEntryEditOrchestrator : IWorkEntryEditOrchestrator
{
	private readonly IWorklogStateService _worklogStateService;
	private readonly IWorkEntryService _workEntryService;
	private readonly IDialogService _dialogService;
	private readonly ILocalizationService _localization;
	private readonly TimeProvider _timeProvider;
	private readonly ILogger<WorkEntryEditOrchestrator> _logger;

	public WorkEntryEditOrchestrator(
		IWorklogStateService worklogStateService,
		IWorkEntryService workEntryService,
		IDialogService dialogService,
		ILocalizationService localization,
		TimeProvider timeProvider,
		ILogger<WorkEntryEditOrchestrator> logger)
	{
		_worklogStateService = worklogStateService;
		_workEntryService = workEntryService;
		_dialogService = dialogService;
		_localization = localization;
		_timeProvider = timeProvider;
		_logger = logger;
	}

	public string? Validate(string? ticketId, string? description, bool hasEndTime, DateTime startDateTime, DateTime? endDateTime)
	{
		if (!WorkEntry.IsIdentifiable(ticketId, description))
		{
			return _localization["EitherTicketOrDescriptionRequired"];
		}

		if (hasEndTime && !WorkEntry.AreValidTimes(startDateTime, endDateTime))
		{
			return _localization["EndTimeMustBeAfterStartTime"];
		}

		return null;
	}

	public Task<Result<bool>> SaveNewAsync(string? ticketId, DateTime startDateTime, DateTime? endDateTime, string? description, CancellationToken cancellationToken)
	{
		return SaveWithOverlapHandlingAsync(
			excludeEntryId: null,
			new OverlapNewEntry(ticketId, description, startDateTime, endDateTime),
			async (plan, ct) => (Result)await _worklogStateService.CreateWorkEntryWithResolutionAsync(ticketId, startDateTime, description, endDateTime, plan, ct),
			async ct => (Result)await _worklogStateService.CreateWorkEntryAsync(ticketId, startDateTime, description, endDateTime, ct),
			cancellationToken);
	}

	public Task<Result<bool>> SaveExistingAsync(int entryId, string? ticketId, DateTime startDateTime, DateTime? endDateTime, string? description, CancellationToken cancellationToken)
	{
		return SaveWithOverlapHandlingAsync(
			excludeEntryId: entryId,
			new OverlapNewEntry(ticketId, description, startDateTime, endDateTime),
			async (plan, ct) => (Result)await _worklogStateService.UpdateWorkEntryWithResolutionAsync(entryId, ticketId, startDateTime, endDateTime, description, plan, ct),
			async ct => (Result)await _worklogStateService.UpdateWorkEntryAsync(entryId, ticketId, startDateTime, endDateTime, description, ct),
			cancellationToken);
	}

	private async Task<Result<bool>> SaveWithOverlapHandlingAsync(
		int? excludeEntryId,
		OverlapNewEntry entry,
		Func<OverlapResolutionPlan, CancellationToken, Task<Result>> withResolution,
		Func<CancellationToken, Task<Result>> withoutResolution,
		CancellationToken cancellationToken)
	{
		var plan = await _worklogStateService.ComputeOverlapResolutionAsync(excludeEntryId, entry.Start, entry.End, cancellationToken);

		if (plan.HasAdjustments)
		{
			if (!plan.IsOnlyClosingActiveEntry)
			{
				if (!await ConfirmOverlapAsync(entry, plan, cancellationToken))
				{
					return Result.Success(false);
				}
			}

			var result = await withResolution(plan, cancellationToken);
			if (result.IsFailure)
			{
				_logger.LogWarning("Failed to save work entry with resolution: {Error}", result.Error);
				return Result.Failure<bool>(result);
			}

			return Result.Success(true);
		}

		var saveResult = await withoutResolution(cancellationToken);
		if (saveResult.IsFailure)
		{
			_logger.LogWarning("Failed to save work entry: {Error}", saveResult.Error);
			return Result.Failure<bool>(saveResult);
		}

		return Result.Success(true);
	}

	/// <summary>
	/// Shows how the entry changes the others, in the colours their projects have in the overview of
	/// its day.
	/// </summary>
	private async Task<bool> ConfirmOverlapAsync(OverlapNewEntry entry, OverlapResolutionPlan plan, CancellationToken cancellationToken)
	{
		var now = _timeProvider.GetLocalNow().DateTime;
		var day = entry.Start.Date;
		var dayEntries = await _workEntryService.GetWorkEntriesByDateAsync(day, cancellationToken);
		var overview = DayOverview.Build(dayEntries, day, now, TimelineRange.Default, null);
		return await _dialogService.ShowOverlapResolutionAsync(entry, plan, overview, now);
	}
}
