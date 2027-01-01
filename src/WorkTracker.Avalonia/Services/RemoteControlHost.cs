using Microsoft.Extensions.Logging;
using WorkTracker.Application.Common;
using WorkTracker.Application.DTOs;
using WorkTracker.Application.Services;
using WorkTracker.Domain.Entities;
using WorkTracker.Domain.Services;
using WorkTracker.Plugin.Abstractions;
using WorkTracker.Avalonia.Helpers;
using WorkTracker.Avalonia.Models;
using WorkTracker.Avalonia.Orchestrators;

namespace WorkTracker.Avalonia.Services;

/// <summary>
/// Gives remote control plugins access to the application. Commands run on the UI thread, the same as
/// when they start from the window, and the dialogs can't run anywhere else.
/// </summary>
public sealed class RemoteControlHost : IRemoteControlHost, IDisposable
{
	/// <summary>
	/// The same as the longest worklog that can be submitted.
	/// </summary>
	private static readonly TimeSpan MaxEntryLength = TimeSpan.FromHours(24);

	private readonly IWorklogStateService _worklogStateService;
	private readonly IPomodoroService _pomodoroService;
	private readonly ISettingsService _settingsService;
	private readonly ISettingsUpdater _settingsUpdater;
	private readonly IWorkSuggestionOrchestrator _suggestionOrchestrator;
	private readonly IDialogService _dialogService;
	private readonly IActionFeedbackService _actionFeedback;
	private readonly ILocalizationService _localization;
	private readonly IWorkEntryService _workEntryService;
	private readonly IDateRangeService _dateRangeService;
	private readonly IWorklogSubmissionService _submissionService;
	private readonly IUiDispatcher _uiDispatcher;
	private readonly TimeProvider _timeProvider;
	private readonly ILogger<RemoteControlHost> _logger;
	private readonly Lock _stateChangeTimerLock = new();
	private ITimer? _stateChangeTimer;
	private double _dailyTargetHours;

	public RemoteControlHost(
		IWorklogStateService worklogStateService,
		IPomodoroService pomodoroService,
		ISettingsService settingsService,
		ISettingsUpdater settingsUpdater,
		IWorkSuggestionOrchestrator suggestionOrchestrator,
		IDialogService dialogService,
		IActionFeedbackService actionFeedback,
		ILocalizationService localization,
		IWorkEntryService workEntryService,
		IDateRangeService dateRangeService,
		IWorklogSubmissionService submissionService,
		IUiDispatcher uiDispatcher,
		TimeProvider timeProvider,
		ILogger<RemoteControlHost> logger)
	{
		_worklogStateService = worklogStateService;
		_pomodoroService = pomodoroService;
		_settingsService = settingsService;
		_settingsUpdater = settingsUpdater;
		_suggestionOrchestrator = suggestionOrchestrator;
		_dialogService = dialogService;
		_actionFeedback = actionFeedback;
		_localization = localization;
		_workEntryService = workEntryService;
		_dateRangeService = dateRangeService;
		_submissionService = submissionService;
		_uiDispatcher = uiDispatcher;
		_timeProvider = timeProvider;
		_logger = logger;

		_worklogStateService.CurrentWorkChanged += (_, _) => RaiseStateChanged();
		_worklogStateService.WorkEntriesModified += (_, _) => RaiseStateChanged();
		_pomodoroService.PhaseChanged += (_, _) => RaiseStateChanged();
		_dailyTargetHours = _settingsService.Settings.DailyTargetHours;
		_settingsService.SettingsChanged += (_, _) => OnSettingsChanged();
	}

	public event EventHandler? StateChanged;

	public async Task<RemoteControlState> GetStateAsync(TimeSpan lastWorkMaxAge, CancellationToken cancellationToken)
	{
		var now = Now;
		var weekStart = _dateRangeService.GetWeekRange(now).start;
		var lastWorkOldest = now - lastWorkMaxAge;
		var activeWork = _worklogStateService.ActiveWork;
		var entries = await GetEntriesSinceAsync(lastWorkOldest < weekStart ? lastWorkOldest : weekStart, now, cancellationToken);
		var scheduledWork = _worklogStateService.ScheduledWork;
		var lastWork = activeWork == null ? FindLastWork(entries, lastWorkOldest, now) : null;
		var pomodoro = _pomodoroService.GetSnapshot();

		ScheduleStateChange(now);

		return new RemoteControlState(
			activeWork == null ? null : ToRemoteWorkEntry(activeWork),
			ToRemoteScheduledWork(scheduledWork),
			lastWork == null ? null : ToRemoteWorkEntry(lastWork),
			GetWorkedTime(entries, weekStart, now),
			new RemotePomodoroState(
				ToIndicatorState(pomodoro.CurrentPhase),
				pomodoro.TimeRemaining,
				pomodoro.CompletedPomodoros,
				pomodoro.PomodorosBeforeLongBreak));
	}

	public Task<PluginResult<RemoteWrittenEntry>> StartWorkAsync(string? ticketId, string? description, CancellationToken cancellationToken)
	{
		return RunAsync(
			async () =>
			{
				WorkEntry?[] couldEnd = [_worklogStateService.ActiveWork, _worklogStateService.ScheduledWork];
				var result = await _worklogStateService.StartTrackingAsync(ticketId, description, cancellationToken);

				// The caller gave no times, so the general advice to check them would not help
				return result.ErrorDetail?.Code == WorkEntryErrors.Overlap.Code
					? PluginResult<RemoteWrittenEntry>.Failure(_localization["RemoteStartOverlap"], PluginErrorCategory.Validation)
					: await ToWrittenResultAsync(result, couldEnd.OfType<WorkEntry>().Select(e => (e.Id, e.EndTime)), cancellationToken);
			},
			() => _localization.GetFormattedString("WorkStarted", DescribeWork(ticketId, description)),
			cancellationToken);
	}

	public Task<PluginResult<RemoteWorkEntry?>> StopWorkAsync(CancellationToken cancellationToken)
	{
		var stoppedWork = string.Empty;

		return RunAsync(
			async () =>
			{
				var currentWork = _worklogStateService.CurrentWork;
				stoppedWork = DescribeWork(currentWork?.TicketId, currentWork?.Description);
				var result = await _worklogStateService.StopCurrentWorkAsync(cancellationToken);
				return result.IsSuccess
					? PluginResult<RemoteWorkEntry?>.Success(result.Value == null ? null : ToRemoteWorkEntry(result.Value))
					: PluginResult<RemoteWorkEntry?>.Failure(_localization.LocalizeError(result), PluginErrorCategory.Validation);
			},
			() => _localization.GetFormattedString("WorkStopped", stoppedWork),
			cancellationToken);
	}

	public async Task<PluginResult<RemoteWrittenEntry>> ResumeLastWorkAsync(TimeSpan lastWorkMaxAge, CancellationToken cancellationToken)
	{
		// The most recent work would be the one being tracked, and resuming it would only split it in two
		if (_worklogStateService.ActiveWork != null)
		{
			return await FailEntryAsync(_localization["RemoteWorkAlreadyTracked"], PluginErrorCategory.Validation, cancellationToken);
		}

		var lastWork = await FindLastWorkAsync(lastWorkMaxAge, cancellationToken);
		if (lastWork == null)
		{
			return await FailEntryAsync(_localization["RemoteNoRecentWork"], PluginErrorCategory.NotFound, cancellationToken);
		}

		return await StartWorkAsync(lastWork.TicketId, lastWork.Description, cancellationToken);
	}

	/// <remarks>
	/// Reports only a failure: the dial is a continuous gesture with feedback on the device itself.
	/// </remarks>
	public Task<PluginResult> ShiftActiveWorkStartAsync(TimeSpan delta, CancellationToken cancellationToken)
	{
		return RunAsync(
			async () =>
			{
				var activeWork = _worklogStateService.ActiveWork;
				if (activeWork == null)
				{
					return PluginResult.Failure(_localization["RemoteNoActiveWork"], PluginErrorCategory.NotFound);
				}

				var newStart = activeWork.StartTime + delta;
				if (newStart > Now)
				{
					return PluginResult.Failure(_localization["RemoteStartInFuture"], PluginErrorCategory.Validation);
				}

				return ToPluginResult(await _worklogStateService.ShiftActiveWorkStartAsync(delta, cancellationToken));
			},
			() => null,
			cancellationToken);
	}

	public Task<PluginResult<RemoteWrittenEntry>> AddWorkEntryAsync(string? ticketId, string? description, DateTimeOffset startTime, DateTimeOffset? endTime, CancellationToken cancellationToken)
	{
		return RunAsync(
			async () =>
			{
				var start = ToLocalTime(startTime);
				DateTime? end = endTime == null ? null : ToLocalTime(endTime.Value);
				if (CheckTimes(start, end) is { } error)
				{
					return PluginResult<RemoteWrittenEntry>.Failure(error, PluginErrorCategory.Validation);
				}

				var plan = await _worklogStateService.ComputeOverlapResolutionAsync(null, start, end, cancellationToken);
				if (plan.HasAdjustments && !plan.IsOnlyClosingActiveEntry)
				{
					return PluginResult<RemoteWrittenEntry>.Failure(_localization["RemoteEntryWouldChangeOthers"], PluginErrorCategory.Validation);
				}

				var result = plan.HasAdjustments
					? await _worklogStateService.CreateWorkEntryWithResolutionAsync(ticketId, start, description, end, plan, cancellationToken)
					: await _worklogStateService.CreateWorkEntryAsync(ticketId, start, description, end, cancellationToken);
				return await ToWrittenResultAsync(result, CouldEnd(plan), cancellationToken);
			},
			() => _localization.GetFormattedString("RemoteEntryAdded", DescribeWork(ticketId, description), DescribeTimeRange(startTime, endTime)),
			cancellationToken);
	}

	public async Task<RemoteSuggestions> GetSuggestionsAsync(CancellationToken cancellationToken)
	{
		var today = _timeProvider.GetLocalNow().Date;
		var groups = await _suggestionOrchestrator.GetGroupedSuggestionsAsync(today, cancellationToken);

		return new RemoteSuggestions(
			groups.SelectMany(g => g.Items)
				.Select(ToRemoteSuggestion)
				.ToList(),
			groups.Where(g => g.Error != null).Select(g => new RemoteFailedSource(g.PluginName, g.Error!)).ToList());
	}

	public async Task<RemoteWorkedTimeSummary> GetWorkedTimeAsync(DateOnly date, RemoteWorkedTimePeriod period, CancellationToken cancellationToken)
	{
		var day = date.ToDateTime(TimeOnly.MinValue);
		var (firstDay, lastDay) = period == RemoteWorkedTimePeriod.Week ? _dateRangeService.GetWeekRange(day) : (day, day);
		var now = Now;
		var end = lastDay.AddDays(1) < now ? lastDay.AddDays(1) : now;

		// From the day before: an entry from that evening can reach past midnight into the first day
		var entries = await _workEntryService.GetWorkEntriesByDateRangeAsync(firstDay.AddDays(-1), lastDay, cancellationToken);

		var dailyTargetHours = _settingsService.Settings.DailyTargetHours;
		var target = period == RemoteWorkedTimePeriod.Week ? WorkTarget.Weekly(dailyTargetHours) : WorkTarget.Daily(dailyTargetHours);

		return new RemoteWorkedTimeSummary(DateOnly.FromDateTime(firstDay), DateOnly.FromDateTime(lastDay), SumWorkedTime(entries, firstDay, end), target);
	}

	public async Task<IReadOnlyList<RemoteWorkEntry>> GetWorkEntriesAsync(DateOnly from, DateOnly to, CancellationToken cancellationToken)
	{
		var firstDay = from.ToDateTime(TimeOnly.MinValue);
		var lastDay = to.ToDateTime(TimeOnly.MinValue);
		var entries = await _workEntryService.GetWorkEntriesByDateRangeAsync(firstDay, lastDay, cancellationToken);

		return entries
			.Where(e => e.StartTime.Date >= firstDay && e.StartTime.Date <= lastDay)
			.OrderBy(e => e.StartTime)
			.Select(ToRemoteWorkEntry)
			.ToList();
	}

	public Task<PluginResult<RemoteWrittenEntry>> UpdateWorkEntryAsync(int id, RemoteWorkEntryChanges changes, CancellationToken cancellationToken)
	{
		Func<string?> successMessage = () => null;

		return RunAsync(
			async () =>
			{
				var entry = await _workEntryService.GetWorkEntryByIdAsync(id, cancellationToken);
				if (entry == null)
				{
					return PluginResult<RemoteWrittenEntry>.Failure(_localization.GetFormattedString("RemoteEntryNotFound", id), PluginErrorCategory.NotFound);
				}

				var ticketId = changes.TicketId ?? entry.TicketId;
				var description = changes.Description ?? entry.Description;
				var start = changes.StartTime is { } startTime ? ToLocalTime(startTime) : entry.StartTime;
				var end = changes.EndTime is { } endTime ? ToLocalTime(endTime) : entry.EndTime;

				Result<WorkEntry> result;
				IEnumerable<(int Id, DateTime? EndTime)> couldEnd = [];
				if (start == entry.StartTime && end == entry.EndTime)
				{
					result = await _worklogStateService.UpdateWorkEntryAsync(id, ticketId, start, end, description, cancellationToken);
					successMessage = () => _localization.GetFormattedString("RemoteEntryUpdated", DescribeWork(result.Value!.TicketId, result.Value.Description));
				}
				else
				{
					if (CheckTimes(start, end) is { } error)
					{
						return PluginResult<RemoteWrittenEntry>.Failure(error, PluginErrorCategory.Validation);
					}

					var plan = await _worklogStateService.ComputeOverlapResolutionAsync(id, start, end, cancellationToken);
					if (plan.HasAdjustments && !plan.IsOnlyClosingActiveEntry)
					{
						return PluginResult<RemoteWrittenEntry>.Failure(_localization["RemoteTimesWouldChangeOthers"], PluginErrorCategory.Validation);
					}

					couldEnd = CouldEnd(plan);

					result = plan.HasAdjustments
						? await _worklogStateService.UpdateWorkEntryWithResolutionAsync(id, ticketId, start, end, description, plan, cancellationToken)
						: await _worklogStateService.UpdateWorkEntryAsync(id, ticketId, start, end, description, cancellationToken);
					successMessage = () => _localization.GetFormattedString(
						"RemoteEntryTimesChanged",
						DescribeWork(result.Value!.TicketId, result.Value.Description),
						DescribeTimeRange(ToLocalOffset(result.Value.StartTime), ToLocalOffset(result.Value.EndTime)));
				}

				return await ToWrittenResultAsync(result, couldEnd, cancellationToken);
			},
			() => successMessage(),
			cancellationToken);
	}

	public Task<PluginResult<RemoteWorkEntry>> DeleteWorkEntryAsync(int id, CancellationToken cancellationToken)
	{
		var deletedWork = string.Empty;

		return RunAsync(
			async () =>
			{
				var entry = await _workEntryService.GetWorkEntryByIdAsync(id, cancellationToken);
				if (entry == null)
				{
					return PluginResult<RemoteWorkEntry>.Failure(_localization.GetFormattedString("RemoteEntryNotFound", id), PluginErrorCategory.NotFound);
				}

				deletedWork = DescribeWork(entry.TicketId, entry.Description);
				var result = await _worklogStateService.DeleteWorkEntryAsync(id, cancellationToken);
				return result.IsSuccess
					? PluginResult<RemoteWorkEntry>.Success(ToRemoteWorkEntry(entry))
					: PluginResult<RemoteWorkEntry>.Failure(_localization.LocalizeError(result), PluginErrorCategory.Validation);
			},
			() => _localization.GetFormattedString("RemoteEntryDeleted", deletedWork),
			cancellationToken);
	}

	public IReadOnlyList<RemoteWorklogProvider> GetWorklogProviders()
	{
		return _submissionService.GetAvailableProviders()
			.Select(p => new RemoteWorklogProvider(p.Id, p.Name, p.SupportedModes, p.RequiredFields))
			.ToList();
	}

	public async Task<PluginResult<IReadOnlyList<RemoteWorklogDay>>> PreviewWorklogsAsync(DateOnly date, RemoteWorkedTimePeriod period, WorklogSubmissionMode mode, CancellationToken cancellationToken)
	{
		if (!mode.IsSingleMode())
		{
			return PluginResult<IReadOnlyList<RemoteWorklogDay>>.Failure(_localization["RemoteSubmissionModeInvalid"], PluginErrorCategory.Validation);
		}

		var days = await _submissionService.PreviewAsync(ToSubmissionPeriod(date, period), mode, cancellationToken);

		return PluginResult<IReadOnlyList<RemoteWorklogDay>>.Success(days
			.Select(day => new RemoteWorklogDay(
				DateOnly.FromDateTime(day.SubmissionDate),
				day.Worklogs.Select(w => new RemoteWorklog(w.TicketId, w.Description, ToLocalOffset(w.StartTime), w.DurationMinutes)).ToList()))
			.ToList());
	}

	/// <remarks>
	/// Builds the worklogs again instead of taking them from the caller, and stays off the UI thread:
	/// it needs nothing from the window and an upload can take long.
	/// </remarks>
	public async Task<PluginResult<RemoteSubmissionResult>> SubmitWorklogsAsync(DateOnly date, RemoteWorkedTimePeriod period, WorklogSubmissionMode mode, string providerId, CancellationToken cancellationToken)
	{
		try
		{
			var provider = _submissionService.GetAvailableProviders().FirstOrDefault(p => p.Id == providerId);
			if (provider == null)
			{
				return await FailSubmissionAsync(_localization.GetFormattedString("RemoteProviderNotFound", providerId), PluginErrorCategory.NotFound, cancellationToken);
			}

			if (!mode.IsSingleMode() || !provider.SupportedModes.HasFlag(mode))
			{
				return await FailSubmissionAsync(_localization["RemoteSubmissionModeInvalid"], PluginErrorCategory.Validation, cancellationToken);
			}

			var days = await _submissionService.PreviewAsync(ToSubmissionPeriod(date, period), mode, cancellationToken);
			List<WorklogDto> worklogs = [.. days.SelectMany(day => day.Worklogs)];
			if (worklogs.Count == 0)
			{
				return await FailSubmissionAsync(_localization["RemoteNothingToSubmit"], PluginErrorCategory.NotFound, cancellationToken);
			}

			var result = await _submissionService.SubmitCustomWorklogsAsync(worklogs, provider.Id, mode, cancellationToken);
			if (result.IsFailure)
			{
				return await FailSubmissionAsync(_localization.LocalizeError(result), PluginErrorCategory.Internal, cancellationToken);
			}

			var submission = result.Value!;
			await ReportSubmissionAsync(submission, provider.Name, cancellationToken);

			return PluginResult<RemoteSubmissionResult>.Success(new RemoteSubmissionResult(
				submission.TotalEntries,
				submission.SuccessfulEntries,
				submission.FailedEntries,
				submission.Errors.Select(e => new RemoteSubmissionError(e.WorklogIndex, _localization.LocalizeError(e))).ToList()));
		}
		catch (Exception ex) when (ex is not OperationCanceledException)
		{
			await _actionFeedback.ReportFailureAsync(_localization.GetFormattedString("RemoteActionFailed", ex.Message), cancellationToken);
			throw;
		}
	}

	public IReadOnlyList<RemoteFavorite> GetFavorites()
	{
		return _settingsService.Settings.FavoriteWorkItems
			.Select(ToRemoteFavorite)
			.ToList();
	}

	public Task<PluginResult<RemoteFavorite>> AddFavoriteAsync(string name, string? ticketId, string? description, bool showAsTemplate, int? position, CancellationToken cancellationToken)
	{
		return RunAsync(
			async () =>
			{
				if (string.IsNullOrWhiteSpace(name))
				{
					return PluginResult<RemoteFavorite>.Failure(_localization["RemoteFavoriteNeedsName"], PluginErrorCategory.Validation);
				}

				if (position < 1)
				{
					return PluginResult<RemoteFavorite>.Failure(_localization["RemoteFavoritePositionInvalid"], PluginErrorCategory.Validation);
				}

				var favorite = FavoriteList.Create(Guid.NewGuid(), name, ticketId, description, showAsTemplate);
				var error = await ChangeSettingsAsync(
					stored =>
					{
						FavoriteList.Put(stored.FavoriteWorkItems, favorite);
						MoveFavorite(stored.FavoriteWorkItems, favorite.Id, position);
					},
					cancellationToken);

				return error != null
					? PluginResult<RemoteFavorite>.Failure(error, PluginErrorCategory.Internal)
					: PluginResult<RemoteFavorite>.Success(ToRemoteFavorite(favorite));
			},
			() => _localization.GetFormattedString("RemoteFavoriteAdded", name),
			cancellationToken);
	}

	public Task<PluginResult<RemoteFavorite>> UpdateFavoriteAsync(Guid id, RemoteFavoriteChanges changes, CancellationToken cancellationToken)
	{
		FavoriteWorkItem? updated = null;

		return RunAsync(
			async () =>
			{
				if (changes.Name != null && string.IsNullOrWhiteSpace(changes.Name))
				{
					return PluginResult<RemoteFavorite>.Failure(_localization["RemoteFavoriteNeedsName"], PluginErrorCategory.Validation);
				}

				if (changes.Position < 1)
				{
					return PluginResult<RemoteFavorite>.Failure(_localization["RemoteFavoritePositionInvalid"], PluginErrorCategory.Validation);
				}

				if (!HasFavorite(id))
				{
					return FavoriteNotFound(id);
				}

				// Read again inside the change, from the favorites as they are when it is made
				var error = await ChangeSettingsAsync(
					stored =>
					{
						var favorite = stored.FavoriteWorkItems.FirstOrDefault(item => item.Id == id);
						if (favorite == null)
						{
							return;
						}

						updated = FavoriteList.Create(
							id,
							changes.Name ?? favorite.Name,
							changes.TicketId ?? favorite.TicketId,
							changes.Description ?? favorite.Description,
							changes.ShowAsTemplate ?? favorite.ShowAsTemplate);
						FavoriteList.Put(stored.FavoriteWorkItems, updated);
						MoveFavorite(stored.FavoriteWorkItems, id, changes.Position);
					},
					cancellationToken);

				if (error != null)
				{
					return PluginResult<RemoteFavorite>.Failure(error, PluginErrorCategory.Internal);
				}

				return updated == null
					? FavoriteNotFound(id)
					: PluginResult<RemoteFavorite>.Success(ToRemoteFavorite(updated));
			},
			() => _localization.GetFormattedString("RemoteFavoriteUpdated", updated!.Name),
			cancellationToken);
	}

	public Task<PluginResult<RemoteFavorite>> RemoveFavoriteAsync(Guid id, CancellationToken cancellationToken)
	{
		FavoriteWorkItem? removed = null;

		return RunAsync(
			async () =>
			{
				if (!HasFavorite(id))
				{
					return FavoriteNotFound(id);
				}

				var error = await ChangeSettingsAsync(
					stored =>
					{
						removed = stored.FavoriteWorkItems.FirstOrDefault(item => item.Id == id);
						FavoriteList.Remove(stored.FavoriteWorkItems, id);
					},
					cancellationToken);

				if (error != null)
				{
					return PluginResult<RemoteFavorite>.Failure(error, PluginErrorCategory.Internal);
				}

				return removed == null
					? FavoriteNotFound(id)
					: PluginResult<RemoteFavorite>.Success(ToRemoteFavorite(removed));
			},
			() => _localization.GetFormattedString("RemoteFavoriteRemoved", removed!.Name),
			cancellationToken);
	}

	public IReadOnlyList<RemoteTicketRule> GetTicketRules()
	{
		return _settingsService.Settings.TicketRules
			.Where(rule => rule.IsKnownMatch)
			.Select(ToRemoteTicketRule)
			.ToList();
	}

	public Task<PluginResult<RemoteTicketRule>> SetTicketRuleAsync(RemoteTicketRule rule, CancellationToken cancellationToken)
	{
		var saved = ToTicketRuleMatch(rule.Match) is { } match ? TicketRuleList.Create(match, rule.Text, rule.TicketId) : null;

		return RunAsync(
			async () =>
			{
				if (saved == null)
				{
					return PluginResult<RemoteTicketRule>.Failure(_localization["RemoteTicketRuleIncomplete"], PluginErrorCategory.Validation);
				}

				var error = await ChangeSettingsAsync(stored => TicketRuleList.Set(stored.TicketRules, saved, null), cancellationToken);
				return error != null
					? PluginResult<RemoteTicketRule>.Failure(error, PluginErrorCategory.Internal)
					: PluginResult<RemoteTicketRule>.Success(ToRemoteTicketRule(saved));
			},
			() => _localization.GetFormattedString("RemoteTicketRuleSet", saved!.Text, saved.TicketId),
			cancellationToken);
	}

	public Task<PluginResult<RemoteTicketRule>> RemoveTicketRuleAsync(RemoteTicketRuleMatch match, string text, CancellationToken cancellationToken)
	{
		TicketRule? removed = null;

		return RunAsync(
			async () =>
			{
				var notFound = PluginResult<RemoteTicketRule>.Failure(_localization.GetFormattedString("RemoteTicketRuleNotFound", text), PluginErrorCategory.NotFound);
				if (ToTicketRuleMatch(match) is not { } ruleMatch)
				{
					return notFound;
				}

				var key = new TicketRule { Match = ruleMatch, Text = text };
				if (!_settingsService.Settings.TicketRules.Any(key.MatchesTheSameAs))
				{
					return notFound;
				}

				// Read again inside the change, from the rules as they are when it is made
				var error = await ChangeSettingsAsync(
					stored =>
					{
						removed = stored.TicketRules.FirstOrDefault(key.MatchesTheSameAs);
						if (removed != null)
						{
							TicketRuleList.Remove(stored.TicketRules, removed);
						}
					},
					cancellationToken);

				if (error != null)
				{
					return PluginResult<RemoteTicketRule>.Failure(error, PluginErrorCategory.Internal);
				}

				return removed == null ? notFound : PluginResult<RemoteTicketRule>.Success(ToRemoteTicketRule(removed));
			},
			() => _localization.GetFormattedString("RemoteTicketRuleRemoved", removed!.Text, removed.TicketId),
			cancellationToken);
	}

	public Task<PluginResult> ShowNewWorkEntryDialogAsync(string? ticketId, string? description, CancellationToken cancellationToken)
	{
		return OnUiThreadAsync(() =>
		{
			// Not awaited: it completes when the user closes the dialog, and the caller cannot wait for that
			_ = ShowNewWorkEntryDialogCoreAsync(ticketId, description);
		}, cancellationToken);
	}

	public Task<PluginResult> StartPomodoroAsync(CancellationToken cancellationToken)
	{
		if (!_settingsService.Settings.Pomodoro.Enabled)
		{
			return FailAsync(_localization["RemotePomodoroDisabled"], PluginErrorCategory.Validation, cancellationToken);
		}

		return RunPomodoroCommandAsync(_pomodoroService.Start, "RemotePomodoroStarted", cancellationToken);
	}

	public Task<PluginResult> StopPomodoroAsync(CancellationToken cancellationToken)
	{
		return RunPomodoroCommandAsync(_pomodoroService.Stop, "RemotePomodoroStopped", cancellationToken);
	}

	/// <remarks>
	/// Reports nothing of its own: the phase transition already shows its notification.
	/// </remarks>
	public Task<PluginResult> SkipPomodoroPhaseAsync(CancellationToken cancellationToken)
	{
		return OnUiThreadAsync(_pomodoroService.Skip, cancellationToken);
	}

	public void Dispose()
	{
		lock (_stateChangeTimerLock)
		{
			_stateChangeTimer?.Dispose();
			_stateChangeTimer = null;
		}
	}

	private DateTime Now => _timeProvider.GetLocalNow().DateTime;

	/// <summary>
	/// The end can't be before the start. A remote entry may start later today, such as a meeting, but only
	/// with an end: one without would be tracked work that hasn't begun. Days after today are not for remote control.
	/// </summary>
	private string? CheckTimes(DateTime start, DateTime? end)
	{
		var now = Now;
		if (start.Date > now.Date)
		{
			return _localization["RemoteEntryAfterToday"];
		}

		if (end < start)
		{
			return _localization["ErrorInvalidEndTime"];
		}

		// Catches a wrong day in the end, which nobody sees here the way they would in the window
		if (end - start > MaxEntryLength)
		{
			return _localization["RemoteEntryTooLong"];
		}

		return end == null && start > now ? _localization["RemoteStartInFuture"] : null;
	}

	private bool HasFavorite(Guid id) => _settingsService.Settings.FavoriteWorkItems.Any(item => item.Id == id);

	/// <summary>
	/// Without a position the favorite stays where it is.
	/// </summary>
	private static void MoveFavorite(List<FavoriteWorkItem> favorites, Guid id, int? position)
	{
		if (position is { } place)
		{
			FavoriteList.Move(favorites, id, place - 1);
		}
	}

	private PluginResult<RemoteFavorite> FavoriteNotFound(Guid id)
	{
		return PluginResult<RemoteFavorite>.Failure(_localization.GetFormattedString("RemoteFavoriteNotFound", id), PluginErrorCategory.NotFound);
	}

	private void RaiseStateChanged() => StateChanged?.Invoke(this, EventArgs.Empty);

	/// <summary>
	/// The state changes on its own at midnight, when the time worked today starts again, and nothing
	/// else would say so; when scheduled work begins or ends, <see cref="IWorklogStateService.CurrentWorkChanged"/>
	/// does. Each read of the state sets the timer again, the one that follows this one included.
	/// </summary>
	private void ScheduleStateChange(DateTime now)
	{
		var next = now.Date.AddDays(1);

		lock (_stateChangeTimerLock)
		{
			_stateChangeTimer?.Dispose();
			_stateChangeTimer = _timeProvider.CreateTimer(_ => RaiseStateChanged(), null, next - now, Timeout.InfiniteTimeSpan);
		}
	}

	/// <summary>
	/// Of all the settings, the state holds only the targets.
	/// </summary>
	private void OnSettingsChanged()
	{
		var dailyTargetHours = _settingsService.Settings.DailyTargetHours;
		if (Interlocked.Exchange(ref _dailyTargetHours, dailyTargetHours) != dailyTargetHours)
		{
			RaiseStateChanged();
		}
	}

	private RemoteWorkedTime GetWorkedTime(IReadOnlyList<WorkEntry> entries, DateTime weekStart, DateTime now)
	{
		var dailyTargetHours = _settingsService.Settings.DailyTargetHours;

		return new RemoteWorkedTime(
			SumWorkedTime(entries, now.Date, now),
			SumWorkedTime(entries, weekStart, now),
			entries.Any(e => e.StartTime <= now && (e.EndTime == null || e.EndTime > now)),
			WorkTarget.Daily(dailyTargetHours),
			WorkTarget.Weekly(dailyTargetHours));
	}

	/// <summary>
	/// Counts only the part of each entry between <paramref name="since"/> and <paramref name="until"/>,
	/// which is never later than now: an entry over midnight splits between the days, one planned for later
	/// counts from its start and the one being tracked up to now.
	/// </summary>
	private static TimeSpan SumWorkedTime(IEnumerable<WorkEntry> entries, DateTime since, DateTime until)
	{
		var total = TimeSpan.Zero;
		foreach (var entry in entries)
		{
			var start = entry.StartTime > since ? entry.StartTime : since;
			var end = entry.EndTime is { } endTime && endTime < until ? endTime : until;
			if (end > start)
			{
				total += end - start;
			}
		}

		return total;
	}

	/// <summary>
	/// Runs a command on the UI thread and tells the user how it turned out. The report lives here and
	/// not on the state events because those cannot tell a remote command from a click or the Pomodoro
	/// timer. A failure is always reported; a success only if the settings ask for it and
	/// <paramref name="successMessage"/> has something to say.
	/// </summary>
	private async Task<T> RunAsync<T>(Func<Task<T>> action, Func<string?> successMessage, CancellationToken cancellationToken)
		where T : PluginResult
	{
		T result;
		try
		{
			result = await OnUiThreadAsync(action, cancellationToken);
		}
		catch (Exception ex) when (ex is not OperationCanceledException)
		{
			await _actionFeedback.ReportFailureAsync(_localization.GetFormattedString("RemoteActionFailed", ex.Message), cancellationToken);
			throw;
		}

		if (result.IsFailure)
		{
			await _actionFeedback.ReportFailureAsync(result.Error!, cancellationToken);
		}
		else if (_settingsService.Settings.NotifyActionsOutsideWindow && successMessage() is { } message)
		{
			await _actionFeedback.ReportSuccessAsync(message, cancellationToken);
		}

		return result;
	}

	/// <summary>
	/// Makes a change to the settings and returns what went wrong, if anything did. Writing the settings
	/// file is what these commands do, so its failure is theirs to return, with the reason, not to throw.
	/// </summary>
	private async Task<string?> ChangeSettingsAsync(Action<ApplicationSettings> change, CancellationToken cancellationToken)
	{
		try
		{
			await _settingsUpdater.UpdateSettingsAsync(change, cancellationToken);
			return null;
		}
		catch (Exception ex) when (ex is not OperationCanceledException)
		{
			_logger.LogError(ex, "Remote change to the settings failed");
			return _localization.GetFormattedString("RemoteActionFailed", ex.Message);
		}
	}

	private async Task<PluginResult> FailAsync(string error, PluginErrorCategory category, CancellationToken cancellationToken)
	{
		await _actionFeedback.ReportFailureAsync(error, cancellationToken);
		return PluginResult.Failure(error, category);
	}

	private async Task<PluginResult<RemoteWrittenEntry>> FailEntryAsync(string error, PluginErrorCategory category, CancellationToken cancellationToken)
	{
		await _actionFeedback.ReportFailureAsync(error, cancellationToken);
		return PluginResult<RemoteWrittenEntry>.Failure(error, category);
	}

	private async Task<PluginResult<RemoteSubmissionResult>> FailSubmissionAsync(string error, PluginErrorCategory category, CancellationToken cancellationToken)
	{
		await _actionFeedback.ReportFailureAsync(error, cancellationToken);
		return PluginResult<RemoteSubmissionResult>.Failure(error, category);
	}

	private Task ReportSubmissionAsync(SubmissionResult submission, string providerName, CancellationToken cancellationToken)
	{
		var message = _localization.FormatSubmissionStatus(submission, providerName);
		if (submission.HasFailures)
		{
			return _actionFeedback.ReportFailureAsync(message, cancellationToken);
		}

		return _settingsService.Settings.NotifyActionsOutsideWindow
			? _actionFeedback.ReportSuccessAsync(message, cancellationToken)
			: Task.CompletedTask;
	}

	/// <summary>
	/// Start and Stop quietly do nothing when the timer is already in that state, and then there is
	/// nothing to confirm.
	/// </summary>
	private Task<PluginResult> RunPomodoroCommandAsync(Action command, string successMessageKey, CancellationToken cancellationToken)
	{
		var changed = false;

		return RunAsync(
			() =>
			{
				var wasRunning = _pomodoroService.IsRunning;
				command();
				changed = _pomodoroService.IsRunning != wasRunning;
				return Task.FromResult(PluginResult.Success());
			},
			() => changed ? _localization[successMessageKey] : null,
			cancellationToken);
	}

	private static string DescribeWork(string? ticketId, string? description)
	{
		return WorkDescription.Describe(ticketId, description);
	}

	private string DescribeTimeRange(DateTimeOffset startTime, DateTimeOffset? endTime)
	{
		var start = ToLocalTime(startTime).ToString("HH:mm");
		return endTime == null ? start : $"{start} – {ToLocalTime(endTime.Value):HH:mm}";
	}

	private Task<T> OnUiThreadAsync<T>(Func<Task<T>> action, CancellationToken cancellationToken)
	{
		return _uiDispatcher.InvokeAsync(action, cancellationToken);
	}

	private Task<PluginResult> OnUiThreadAsync(Action action, CancellationToken cancellationToken)
	{
		return OnUiThreadAsync(() =>
		{
			action();
			return Task.FromResult(PluginResult.Success());
		}, cancellationToken);
	}

	private async Task ShowNewWorkEntryDialogCoreAsync(string? ticketId, string? description)
	{
		try
		{
			await _dialogService.ShowNewWorkEntryDialogAsync(ticketId, description);
		}
		catch (Exception ex)
		{
			_logger.LogWarning(ex, "The new work entry dialog failed");
		}
	}

	private async Task<WorkEntry?> FindLastWorkAsync(TimeSpan maxAge, CancellationToken cancellationToken)
	{
		var now = Now;
		return FindLastWork(await GetEntriesSinceAsync(now - maxAge, now, cancellationToken), now - maxAge, now);
	}

	private async Task<IReadOnlyList<WorkEntry>> GetEntriesSinceAsync(DateTime oldest, DateTime now, CancellationToken cancellationToken)
	{
		return [.. await _workEntryService.GetWorkEntriesByDateRangeAsync(oldest, now, cancellationToken)];
	}

	/// <summary>
	/// The work the window offers to continue, so that resuming does the same everywhere: the most recently
	/// finished, never the scheduled work in progress. During a meeting that is the work before it.
	/// </summary>
	/// <remarks>
	/// The range of the query covers whole days, so it can return entries from earlier on the oldest day.
	/// </remarks>
	private WorkEntry? FindLastWork(IEnumerable<WorkEntry> entries, DateTime oldest, DateTime now)
	{
		return RecentWorkFilter.Select(entries.Where(e => e.StartTime >= oldest), _worklogStateService.CurrentWork, now).FirstOrDefault();
	}

	private RemoteScheduledWork? ToRemoteScheduledWork(WorkEntry? entry)
	{
		if (entry?.EndTime == null)
		{
			return null;
		}

		return new RemoteScheduledWork(entry.Id, entry.TicketId, entry.Description, ToLocalOffset(entry.StartTime), ToLocalOffset(entry.EndTime.Value));
	}

	private RemoteWorkEntry ToRemoteWorkEntry(WorkEntry entry) =>
		new(entry.Id, entry.TicketId, entry.Description, ToLocalOffset(entry.StartTime), ToLocalOffset(entry.EndTime));

	/// <summary>
	/// With the texts an entry started from it gets, because Stream Deck compares them to tell whether it is running.
	/// </summary>
	private RemoteSuggestion ToRemoteSuggestion(WorkSuggestion suggestion)
	{
		var (ticketId, title) = WorkEntry.NormalizeTexts(suggestion.TicketId, suggestion.Title);
		return new RemoteSuggestion(title ?? string.Empty, ticketId, ToLocalOffset(suggestion.StartTime), ToLocalOffset(suggestion.EndTime), suggestion.Source);
	}

	/// <summary>
	/// With the texts an entry started from it gets, as in <see cref="ToRemoteSuggestion"/>. A template only
	/// fills in the dialog, where a space at the end, such as in "Call with ", is there to type after.
	/// </summary>
	private static RemoteFavorite ToRemoteFavorite(FavoriteWorkItem favorite)
	{
		var (ticketId, description) = favorite.ShowAsTemplate
			? (favorite.TicketId, favorite.Description)
			: WorkEntry.NormalizeTexts(favorite.TicketId, favorite.Description);
		return new RemoteFavorite(favorite.Id, favorite.Name, ticketId, description, favorite.ShowAsTemplate);
	}

	private static RemoteTicketRule ToRemoteTicketRule(TicketRule rule)
	{
		return new RemoteTicketRule(rule.IsExact ? RemoteTicketRuleMatch.Exact : RemoteTicketRuleMatch.Contains, rule.Text, rule.TicketId);
	}

	/// <summary>
	/// Null for a value that is none of the kinds, which a caller can make by casting a number.
	/// </summary>
	private static TicketRuleMatch? ToTicketRuleMatch(RemoteTicketRuleMatch match) => match switch
	{
		RemoteTicketRuleMatch.Contains => TicketRuleMatch.Contains,
		RemoteTicketRuleMatch.Exact => TicketRuleMatch.Exact,
		_ => null
	};

	private static SubmissionPeriod ToSubmissionPeriod(DateOnly date, RemoteWorkedTimePeriod period)
	{
		var day = date.ToDateTime(TimeOnly.MinValue);
		return period == RemoteWorkedTimePeriod.Week ? SubmissionPeriod.WeekOf(day) : SubmissionPeriod.Day(day);
	}

	private DateTime ToLocalTime(DateTimeOffset time) => TimeZoneInfo.ConvertTime(time, _timeProvider.LocalTimeZone).DateTime;

	private DateTimeOffset? ToLocalOffset(DateTime? time) => time == null ? null : ToLocalOffset(time.Value);

	private DateTimeOffset ToLocalOffset(DateTime time)
	{
		var local = DateTime.SpecifyKind(time, DateTimeKind.Unspecified);
		return new DateTimeOffset(local, _timeProvider.LocalTimeZone.GetUtcOffset(local));
	}

	private static StatusIndicatorState ToIndicatorState(PomodoroPhase phase) => phase switch
	{
		PomodoroPhase.Work => StatusIndicatorState.Work,
		PomodoroPhase.ShortBreak => StatusIndicatorState.ShortBreak,
		PomodoroPhase.LongBreak => StatusIndicatorState.LongBreak,
		_ => StatusIndicatorState.Idle
	};

	private async Task<PluginResult<RemoteWrittenEntry>> ToWrittenResultAsync(Result<WorkEntry> result, IEnumerable<(int Id, DateTime? EndTime)> couldEnd, CancellationToken cancellationToken)
	{
		return result.IsSuccess
			? PluginResult<RemoteWrittenEntry>.Success(new RemoteWrittenEntry(ToRemoteWorkEntry(result.Value!), await FindEndedAsync(couldEnd, result.Value!.Id, cancellationToken)))
			: PluginResult<RemoteWrittenEntry>.Failure(_localization.LocalizeError(result), PluginErrorCategory.Validation);
	}

	/// <summary>
	/// The entries the plan would end, as they were before.
	/// </summary>
	private static IEnumerable<(int Id, DateTime? EndTime)> CouldEnd(OverlapResolutionPlan plan)
	{
		return plan.Adjustments.Select(a => (a.WorkEntryId, a.OriginalEnd));
	}

	/// <summary>
	/// Reads the entries a write could have ended again, as the write may have left them as they were:
	/// those whose end changed did end.
	/// </summary>
	private async Task<IReadOnlyList<RemoteWorkEntry>> FindEndedAsync(IEnumerable<(int Id, DateTime? EndTime)> couldEnd, int writtenId, CancellationToken cancellationToken)
	{
		List<RemoteWorkEntry> ended = [];
		foreach (var (id, endTime) in couldEnd.Where(e => e.Id != writtenId).Distinct())
		{
			var entry = await _workEntryService.GetWorkEntryByIdAsync(id, cancellationToken);
			if (entry != null && entry.EndTime != endTime)
			{
				ended.Add(ToRemoteWorkEntry(entry));
			}
		}

		return ended;
	}

	private PluginResult ToPluginResult(Result result)
	{
		return result.IsSuccess ? PluginResult.Success() : PluginResult.Failure(_localization.LocalizeError(result), PluginErrorCategory.Validation);
	}
}
