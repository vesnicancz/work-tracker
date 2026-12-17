using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.Windows.Input;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using WorkTracker.Application.Common;
using WorkTracker.Application.Services;
using WorkTracker.Domain.Entities;
using WorkTracker.Avalonia;
using WorkTracker.Avalonia.Helpers;
using WorkTracker.Avalonia.Models;
using WorkTracker.Avalonia.Orchestrators;
using WorkTracker.Avalonia.Services;
using WorkTracker.Avalonia.ViewModels;

namespace WorkTracker.Avalonia.ViewModels;

public class MainViewModel : ViewModelBase, IDisposable
{
	private const string IdleElapsedTime = "0:00:00";

	private readonly IWorkEntryService _workEntryService;
	private readonly IDialogService _dialogService;
	private readonly INotificationService _notificationService;
	private readonly IWorklogStateService _worklogStateService;
	private readonly IWorkEntryEditOrchestrator _editOrchestrator;
	private readonly IWorkSuggestionOrchestrator _suggestionOrchestrator;
	private readonly IPomodoroService _pomodoroService;
	private readonly ISettingsService _settingsService;
	private readonly TimeProvider _timeProvider;
	private readonly ILocalizationService _localization;
	private readonly IUiDispatcher _uiDispatcher;
	private readonly ILogger<MainViewModel> _logger;
	private readonly ITimer _timer;

	/// <summary>
	/// Shows the loading state when a day takes longer than <see cref="LoadingDelay"/> to load.
	/// </summary>
	private readonly ITimer _loadingTimer;

	/// <summary>
	/// A quicker load never shows the loading state, so it doesn't flash.
	/// </summary>
	private static readonly TimeSpan LoadingDelay = TimeSpan.FromMilliseconds(300);

	private int _loadVersion;
	private bool _isLoadPending;
	private bool _isLoading;
	private readonly CancellationTokenSource _cts = new();
	private bool _disposed;
	private bool _timerPaused;
	private DateTime _overviewTime;
	private IReadOnlyList<DayCategoryItem> _overviewCategories = [];

	private string _elapsedTime = IdleElapsedTime;

	private string _workInput = string.Empty;
	private string? _detectedTicketId;
	private string? _detectedDescription;
	private ObservableCollection<WorkEntryRowViewModel> _workEntries = new();
	private DateTime _selectedDate;
	/// <summary>The day whose loaded list is empty, <c>null</c> while it has entries.</summary>
	private DateTime? _emptyDate;
	private WorkEntryRowViewModel? _selectedWorkEntry;
	private DayOverview _overview = DayOverview.Empty;
	private IReadOnlyList<FavoriteWorkItem> _favorites;
	private IReadOnlyList<WorkEntryRowViewModel> _recentWork = [];
	/// <summary>The entries of the days <see cref="RecentWork"/> looks at, for <see cref="TodayOverview"/>.</summary>
	private IReadOnlyList<WorkEntry> _recentEntries = [];
	private DayOverview? _todayOverview;
	private int _recentWorkVersion;

	public MainViewModel(
		IWorkEntryService workEntryService,
		IDialogService dialogService,
		INotificationService notificationService,
		IWorklogStateService worklogStateService,
		IWorkEntryEditOrchestrator editOrchestrator,
		IWorkSuggestionOrchestrator suggestionOrchestrator,
		IPomodoroService pomodoroService,
		ISettingsService settingsService,
		ILocalizationService localization,
		TimeProvider timeProvider,
		IUiDispatcher uiDispatcher,
		ILogger<MainViewModel> logger)
	{
		_workEntryService = workEntryService;
		_dialogService = dialogService;
		_notificationService = notificationService;
		_worklogStateService = worklogStateService;
		_editOrchestrator = editOrchestrator;
		_suggestionOrchestrator = suggestionOrchestrator;
		_pomodoroService = pomodoroService;
		_settingsService = settingsService;
		_localization = localization;
		_timeProvider = timeProvider;
		_uiDispatcher = uiDispatcher;
		_logger = logger;
		_selectedDate = _timeProvider.GetLocalNow().Date;
		_favorites = SnapshotFavorites();

		// The Pomodoro service raises these on its timer thread
		Pomodoro = new PomodoroViewModel(pomodoroService, settingsService, localization, timeProvider);
		Pomodoro.PhaseChangedOnService += (_, phase) => _uiDispatcher.Post(() => Pomodoro.UpdatePhase(phase));
		Pomodoro.TickOnService += (_, _) => _uiDispatcher.Post(Pomodoro.UpdateTimeDisplay);
		_localization.PropertyChanged += OnLocalizationChanged;
		_settingsService.SettingsChanged += OnSettingsChanged;

		// Initial sync with current service state (may already be running)
		Pomodoro.UpdatePhase(pomodoroService.CurrentPhase);

		_worklogStateService.CurrentWorkChanged += OnCurrentWorkChanged;
		_worklogStateService.WorkEntriesModified += OnWorkEntriesModified;

		_timer = _timeProvider.CreateTimer(_ => _uiDispatcher.Post(OnTimerTick), null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
		_loadingTimer = _timeProvider.CreateTimer(_ => _uiDispatcher.Post(OnLoadingDelayElapsed), null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);

		StartWorkCommand = new AsyncRelayCommand(StartWorkAsync, CanStartWork);
		StopWorkCommand = new AsyncRelayCommand(StopWorkAsync, CanStopWork);
		AddWorkEntryCommand = new AsyncRelayCommand(AddWorkEntryAsync);
		EditWorkEntryCommand = new AsyncRelayCommand<WorkEntryRowViewModel>(EditWorkEntryAsync);
		DeleteWorkEntryCommand = new AsyncRelayCommand<WorkEntryRowViewModel>(DeleteWorkEntryAsync);
		SubmitWorklogCommand = new AsyncRelayCommand(SubmitWorklogAsync);
		RefreshCommand = new AsyncRelayCommand(RefreshWorkEntriesAsync);
		OpenSettingsCommand = new AsyncRelayCommand(() => OpenSettingsAsync(_dialogService.ShowSettingsDialogAsync));
		OpenAboutCommand = new AsyncRelayCommand(() => OpenSettingsAsync(_dialogService.ShowAboutAsync));
		StartWorkFromHistoryCommand = new AsyncRelayCommand<WorkEntryRowViewModel>(StartWorkFromHistoryAsync);
		StartFavoriteCommand = new AsyncRelayCommand<FavoriteWorkItem>(StartFavoriteAsync);
		PreviousDayCommand = new RelayCommand(PreviousDay);
		NextDayCommand = new RelayCommand(NextDay);
		GoToTodayCommand = new RelayCommand(GoToToday);
		// The button stays enabled while the suggestions are open, its pressed look says they are
		OpenSuggestionsCommand = new AsyncRelayCommand(OpenSuggestionsAsync, AsyncRelayCommandOptions.AllowConcurrentExecutions);

		_ = InitializeAsync()
			.SafeFireAndForgetAsync(ex => _logger.LogError(ex, "MainViewModel initialization failed"));
	}

	#region Properties

	/// <summary>
	/// The tracked work, or else the scheduled work in progress, such as a meeting.
	/// </summary>
	public WorkEntry? CurrentWork => _worklogStateService.CurrentWork;

	public string ElapsedTime
	{
		get => _elapsedTime;
		set => SetProperty(ref _elapsedTime, value);
	}

	public bool IsWorking => _worklogStateService.IsWorking;

	/// <summary>
	/// When the current work started, <c>null</c> when nothing runs.
	/// </summary>
	public string? RunningSinceDisplay => CurrentWork is { } work
		? _localization.GetFormattedString("RunningSince", FormatTime(work.StartTime))
		: null;

	/// <summary>
	/// When the scheduled work in progress ends, <c>null</c> when the current work is tracked or there is none.
	/// </summary>
	public string? ScheduledEndDisplay => _worklogStateService.ScheduledWork?.EndTime is { } end
		? _localization.GetFormattedString("ScheduledWorkUntil", end.ToString("HH:mm"))
		: null;

	public string WorkInput
	{
		get => _workInput;
		set
		{
			if (SetProperty(ref _workInput, value))
			{
				ParseWorkInput(value);
				StartWorkCommand.NotifyCanExecuteChanged();
			}
		}
	}

	public string? DetectedTicketId
	{
		get => _detectedTicketId;
		set => SetProperty(ref _detectedTicketId, value);
	}

	public string? DetectedDescription
	{
		get => _detectedDescription;
		set => SetProperty(ref _detectedDescription, value);
	}

	public ObservableCollection<WorkEntryRowViewModel> WorkEntries
	{
		get => _workEntries;
		set => SetProperty(ref _workEntries, value);
	}

	public DateTime SelectedDate
	{
		get => _selectedDate;
		set
		{
			if (SetProperty(ref _selectedDate, value))
			{
				OnPropertyChanged(nameof(SelectedDateDisplay));
				OnPropertyChanged(nameof(IsSelectedDateToday));
				OnPropertyChanged(nameof(ShowsTodayLabel));
				_ = RefreshWorkEntriesAsync();
			}
		}
	}

	/// <summary>
	/// The selected day as a long date in the language of the application, such as "Středa 9. prosince 2026".
	/// </summary>
	public string SelectedDateDisplay
	{
		get
		{
			var culture = _localization.CurrentCulture;
			return DisplayText.Capitalize(SelectedDate.ToString("D", culture), culture);
		}
	}

	public bool IsSelectedDateToday => SelectedDate.Date == _timeProvider.GetLocalNow().Date;

	/// <summary>
	/// Whether the loaded day has no entries, so the list makes way for what <see cref="EmptyDay"/> offers.
	/// </summary>
	public bool IsDayEmpty => _emptyDate != null;

	/// <summary>
	/// Whether the day has taken a while to load, so its overview and list are shown as grey shapes.
	/// </summary>
	public bool IsLoading
	{
		get => _isLoading;
		private set
		{
			if (SetProperty(ref _isLoading, value))
			{
				OnPropertyChanged(nameof(ShowsEntries));
				OnPropertyChanged(nameof(ShowsEmptyDay));
				OnPropertyChanged(nameof(EntriesSummary));
			}
		}
	}

	public bool ShowsEntries => !IsLoading && !IsDayEmpty;

	public bool ShowsEmptyDay => !IsLoading && IsDayEmpty;

	public string? EmptyDayTitle => CurrentEmptyDay is { } day ? _localization[day.TitleKey] : null;

	public string? EmptyDayText => CurrentEmptyDay?.TextKey is { } key ? _localization[key] : null;

	public bool CanAddOnEmptyDay => CurrentEmptyDay?.CanAddEntry == true;

	public bool CanSuggestOnEmptyDay => CurrentEmptyDay?.CanSuggest == true && HasSuggestionPlugins;

	private EmptyDay? CurrentEmptyDay => _emptyDate is { } date ? EmptyDay.For(date, _timeProvider.GetLocalNow().DateTime) : null;

	/// <summary>
	/// Whether the total says it is today's: the daily target takes its place, and an empty day says so below.
	/// </summary>
	public bool ShowsTodayLabel => IsSelectedDateToday && !HasGoal && !IsDayEmpty;

	public WorkEntryRowViewModel? SelectedWorkEntry
	{
		get => _selectedWorkEntry;
		set => SetProperty(ref _selectedWorkEntry, value);
	}

	public string ActiveDescriptionDisplay => CurrentWork?.Description ?? _localization["NoDescription"];

	/// <summary>
	/// The selected day split by project, refreshed with the entries and every second while work runs.
	/// </summary>
	public DayOverview Overview
	{
		get => _overview;
		private set
		{
			if (SetProperty(ref _overview, value))
			{
				OnPropertyChanged(nameof(DayTotalDisplay));
				OnPropertyChanged(nameof(HasGoal));
				OnPropertyChanged(nameof(ShowsTodayLabel));
				OnPropertyChanged(nameof(IsGoalReached));
				OnPropertyChanged(nameof(IsGoalPending));
				OnPropertyChanged(nameof(GoalProgress));
				OnPropertyChanged(nameof(GoalTargetDisplay));
				OnPropertyChanged(nameof(GoalStatus));
				OnPropertyChanged(nameof(GoalReachedDisplay));
				OnPropertyChanged(nameof(GoalOvertimeDisplay));
				OnPropertyChanged(nameof(GoalMarkerDisplay));
				RefreshOverviewCategories();
			}
		}
	}

	public string DayTotalDisplay => DurationFormatter.FormatLong(Overview.Total, _localization);

	/// <summary>
	/// Whether the overview shows the day against the daily target, see <see cref="DayOverview.Goal"/>.
	/// </summary>
	public bool HasGoal => Overview.Goal != null;

	public bool IsGoalReached => Overview.Goal is { IsReached: true };

	public bool IsGoalPending => Overview.Goal is { IsReached: false };

	public double GoalProgress => Overview.Goal?.Progress ?? 0;

	/// <summary>
	/// The target beside the total, such as "of 8 h". When the total holds entries still ahead of now, which
	/// the target does not count yet, the time worked so far comes first: "2 h 00 min of 8 h".
	/// </summary>
	public string? GoalTargetDisplay
	{
		get
		{
			if (Overview.Goal is not { } goal)
			{
				return null;
			}

			var target = DurationFormatter.FormatTarget(goal.Target, _localization);
			var worked = DurationFormatter.FormatLong(goal.Worked, _localization);
			return worked == DayTotalDisplay
				? _localization.GetFormattedString("DailyGoalOf", target)
				: _localization.GetFormattedString("DailyGoalWorkedOf", worked, target);
		}
	}

	/// <summary>
	/// What is left of a target not reached, with the time it is expected to be reached while work runs today:
	/// "18 min left · reached around 17:30". On a day that is over, how much was missing.
	/// </summary>
	public EmphasizedText? GoalStatus
	{
		get
		{
			if (Overview.Goal is not { IsReached: false } goal)
			{
				return null;
			}

			var status = EmphasizedText.Format(_localization[goal.IsOpen ? "DailyGoalRemaining" : "DailyGoalMissed"], FormatRemaining(goal));
			return goal.IsEstimate && goal.ReachedAt is { } estimate
				? status with { After = $"{status.After} · {_localization.GetFormattedString("DailyGoalEstimate", FormatTime(RoundToMinute(estimate)))}" }
				: status;
		}
	}

	/// <summary>
	/// When the target was reached, such as "Reached at 17:30".
	/// </summary>
	public string? GoalReachedDisplay => Overview.Goal is { IsReached: true, ReachedAt: { } reachedAt }
		? _localization.GetFormattedString("DailyGoalReachedAt", FormatTime(RoundToMinute(reachedAt)))
		: null;

	/// <summary>
	/// The time worked past the target, such as "+25 min overtime"; <c>null</c> under a minute.
	/// </summary>
	public string? GoalOvertimeDisplay => Overview.Goal is { } goal ? FormatOvertime(goal) : null;

	/// <summary>
	/// The label of the target's line on the timeline, <c>null</c> when there is no line.
	/// </summary>
	public string? GoalMarkerDisplay => Overview.Goal is { Position: not null } goal
		? _localization.GetFormattedString("DailyGoalMarker", DurationFormatter.FormatTarget(goal.Target, _localization))
		: null;

	public IReadOnlyList<DayCategoryItem> OverviewCategories
	{
		get => _overviewCategories;
		private set => SetProperty(ref _overviewCategories, value);
	}

	/// <summary>
	/// The overview is rebuilt every second while work runs, but its legend only changes with the
	/// minute, so the list is replaced only when its texts differ.
	/// </summary>
	private void RefreshOverviewCategories()
	{
		var categories = Overview.Categories
			.Select(category => new DayCategoryItem(
				category.Project ?? _localization["NoTicket"],
				DurationFormatter.FormatLong(category.Duration, _localization),
				category.Index))
			.ToList();

		if (!categories.SequenceEqual(_overviewCategories))
		{
			OverviewCategories = categories;
		}
	}

	/// <summary>
	/// The count of the entries of the selected day, and how many of them run.
	/// </summary>
	public string EntriesSummary
	{
		get
		{
			if (IsLoading)
			{
				return _localization["LoadingEntries"];
			}

			if (WorkEntries.Count == 0)
			{
				return _localization["NoEntries"];
			}

			var summary = DisplayText.FormatCount(_localization, "EntryCount", WorkEntries.Count);

			var running = WorkEntries.Count(row => row.IsActive);
			return running == 0
				? summary
				: $"{summary} · {_localization.GetFormattedString("RunningCount", running)}";
		}
	}

	public IReadOnlyList<FavoriteWorkItem> Favorites
	{
		get => _favorites;
		private set
		{
			if (SetProperty(ref _favorites, value))
			{
				OnPropertyChanged(nameof(HasFavorites));
			}
		}
	}

	public bool HasFavorites => Favorites.Count > 0;

	/// <summary>
	/// The work finished lately that can be started again, see <see cref="RecentWorkFilter"/>. Filled by
	/// <see cref="RefreshRecentWorkAsync"/>, and again whenever the current work changes.
	/// </summary>
	public IReadOnlyList<WorkEntryRowViewModel> RecentWork
	{
		get => _recentWork;
		private set
		{
			if (SetProperty(ref _recentWork, value))
			{
				OnPropertyChanged(nameof(HasRecentWork));
				OnPropertyChanged(nameof(LastWork));
				OnPropertyChanged(nameof(LastWorkDisplay));
			}
		}
	}

	public bool HasRecentWork => RecentWork.Count > 0;

	/// <summary>
	/// The work finished last, which the card shown while nothing runs offers to continue.
	/// </summary>
	public WorkEntryRowViewModel? LastWork => RecentWork.Count > 0 ? RecentWork[0] : null;

	/// <summary>
	/// When <see cref="LastWork"/> ran, said from today: "today", "yesterday" or the date.
	/// </summary>
	public string? LastWorkDisplay => LastWork is { } work
		? LastWorkText.Format(work.Entry, _timeProvider.GetLocalNow().DateTime, _localization)
		: null;

	/// <summary>
	/// Today against the daily target, whichever day the main window shows; <c>null</c> while today has no
	/// entries. Refreshed with <see cref="RecentWork"/>, and with the overview while work runs.
	/// </summary>
	public DayOverview? TodayOverview
	{
		get => _todayOverview;
		private set
		{
			if (SetProperty(ref _todayOverview, value))
			{
				OnPropertyChanged(nameof(TodayTotalDisplay));
				OnPropertyChanged(nameof(TodayGoalDisplay));
				OnPropertyChanged(nameof(IsTodayOvertime));
				OnPropertyChanged(nameof(TodaySummary));
			}
		}
	}

	/// <summary>
	/// The time worked today, whichever day the main window shows.
	/// </summary>
	public string TodayTotalDisplay => DurationFormatter.FormatLong(TodayOverview?.Total ?? TimeSpan.Zero, _localization);

	/// <summary>
	/// What is left of today's target, "18 min left", or the time past it, "+25 min overtime"; <c>null</c>
	/// without a target and when it is reached without overtime.
	/// </summary>
	public string? TodayGoalDisplay => TodayOverview?.Goal switch
	{
		{ IsReached: false } goal => _localization.GetFormattedString("DailyGoalRemaining", FormatRemaining(goal)),
		{ } goal => FormatOvertime(goal),
		null => null
	};

	public bool IsTodayOvertime => TodayOverview?.Goal is { IsReached: true };

	/// <summary>
	/// Today in one line, such as "Today 7 h 42 min · 18 min left".
	/// </summary>
	public string TodaySummary => TodayGoalDisplay is { } goal
		? $"{_localization["Today"]} {TodayTotalDisplay} · {goal}"
		: $"{_localization["Today"]} {TodayTotalDisplay}";

	public PomodoroViewModel Pomodoro { get; }

	public bool HasSuggestionPlugins => _suggestionOrchestrator.HasSuggestionPlugins;

	#endregion Properties

	#region Commands

	public IAsyncRelayCommand StartWorkCommand { get; }
	public IAsyncRelayCommand StopWorkCommand { get; }
	public ICommand AddWorkEntryCommand { get; }
	public ICommand EditWorkEntryCommand { get; }
	public ICommand DeleteWorkEntryCommand { get; }
	public ICommand SubmitWorklogCommand { get; }
	public ICommand RefreshCommand { get; }
	public ICommand OpenSettingsCommand { get; }
	public ICommand OpenAboutCommand { get; }
	public ICommand StartWorkFromHistoryCommand { get; }
	public ICommand StartFavoriteCommand { get; }
	public ICommand PreviousDayCommand { get; }
	public ICommand NextDayCommand { get; }
	public ICommand GoToTodayCommand { get; }
	public ICommand OpenSuggestionsCommand { get; }

	#endregion Commands

	private async Task InitializeAsync()
	{
		try
		{
			if (!_timerPaused)
			{
				StartTimer();
			}

			await RefreshWorkEntriesAsync();
		}
		catch (Exception ex)
		{
			_logger.LogError(ex, "Failed to initialize MainViewModel");
			_notificationService.ShowError(_localization["FailedToLoadWorkEntries"]);
		}
	}

	private void ParseWorkInput(string input)
	{
		var (ticketId, description) = WorkInputParser.Parse(input);
		DetectedTicketId = ticketId;
		DetectedDescription = description;
	}

	private bool CanStartWork() => !string.IsNullOrWhiteSpace(WorkInput);

	private async Task StartWorkAsync()
	{
		try
		{
			var result = await _worklogStateService.StartTrackingAsync(DetectedTicketId, DetectedDescription, _cts.Token);
			if (result.IsFailure)
			{
				await ShowFailureAsync("FailedToStartWork", result);
				return;
			}
			WorkInput = string.Empty;
			_notificationService.ShowSuccess(_localization["WorkTrackingStarted"]);
		}
		catch (OperationCanceledException) when (_disposed) { }
		catch (Exception ex)
		{
			_logger.LogError(ex, "Unexpected error starting work");
			await ShowFailureAsync("FailedToStartWork", ex);
		}
	}

	private bool CanStopWork() => IsWorking;

	private async Task StopWorkAsync()
	{
		try
		{
			var result = await _worklogStateService.StopCurrentWorkAsync(_cts.Token);
			if (result.IsFailure)
			{
				await ShowFailureAsync("FailedToStopWork", result);
				return;
			}
			_notificationService.ShowSuccess(_localization["WorkTrackingStopped"]);
		}
		catch (OperationCanceledException) when (_disposed) { }
		catch (Exception ex)
		{
			_logger.LogError(ex, "Unexpected error stopping work");
			await ShowFailureAsync("FailedToStopWork", ex);
		}
	}

	private async Task AddWorkEntryAsync()
	{
		try
		{
			var result = await _dialogService.ShowNewWorkEntryDialogAsync(date: SelectedDate);
			if (result)
			{
				_notificationService.ShowSuccess(_localization["WorkEntryCreated"]);
			}
		}
		catch (Exception ex)
		{
			_logger.LogError(ex, "Failed to create work entry");
			await ShowFailureAsync("FailedToCreateWorkEntry", ex);
		}
	}

	private async Task EditWorkEntryAsync(WorkEntryRowViewModel? row)
	{
		if (row == null)
		{
			return;
		}

		try
		{
			var result = await _dialogService.ShowEditWorkEntryDialogAsync(row.Entry);
			if (result)
			{
				_notificationService.ShowSuccess(_localization["WorkEntryUpdated"]);
			}
		}
		catch (Exception ex)
		{
			_logger.LogError(ex, "Failed to edit work entry");
			await ShowFailureAsync("FailedToEditWorkEntry", ex);
		}
	}

	private async Task DeleteWorkEntryAsync(WorkEntryRowViewModel? row)
	{
		if (row == null)
		{
			return;
		}

		var workEntry = row.Entry;
		try
		{
			var confirmed = await _dialogService.ShowAlertAsync(
				Alerts.DeleteEntry(workEntry, _timeProvider.GetLocalNow().DateTime, _localization));

			if (confirmed)
			{
				var result = await _worklogStateService.DeleteWorkEntryAsync(workEntry.Id, _cts.Token);
				if (result.IsFailure)
				{
					await ShowFailureAsync("FailedToDeleteWorkEntry", result);
					return;
				}

				_notificationService.ShowSuccess(_localization["WorkEntryDeleted"]);
			}
		}
		catch (OperationCanceledException) when (_disposed) { }
		catch (Exception ex)
		{
			_logger.LogError(ex, "Failed to delete work entry");
			await ShowFailureAsync("FailedToDeleteWorkEntry", ex);
		}
	}

	private async Task StartWorkFromHistoryAsync(WorkEntryRowViewModel? row)
	{
		if (row == null)
		{
			return;
		}

		var workEntry = row.Entry;
		try
		{
			var startTime = _timeProvider.GetLocalNow().DateTime;
			var result = await _editOrchestrator.SaveNewAsync(workEntry.TicketId, startTime, null, workEntry.Description, _cts.Token);
			if (result.IsFailure)
			{
				_logger.LogWarning("Failed to restart work from history: {Error}", result.Error);
				await ShowFailureAsync("FailedToRestartWork", result);
				return;
			}
			if (result.Value)
			{
				_notificationService.ShowSuccess(_localization["WorkRestartedSuccessfully"]);
			}
		}
		catch (OperationCanceledException) when (_disposed) { }
		catch (Exception ex)
		{
			_logger.LogError(ex, "Unexpected error restarting work from history");
			await ShowFailureAsync("FailedToRestartWork", ex);
		}
	}

	private async Task StartFavoriteAsync(FavoriteWorkItem? favorite)
	{
		if (favorite == null)
		{
			return;
		}

		try
		{
			if (favorite.ShowAsTemplate)
			{
				await _dialogService.ShowNewWorkEntryDialogAsync(favorite.TicketId, favorite.Description);
				return;
			}

			var result = await _worklogStateService.StartTrackingAsync(favorite.TicketId, favorite.Description, _cts.Token);
			if (result.IsFailure)
			{
				await ShowFailureAsync("FailedToStartWork", result);
				return;
			}
			_notificationService.ShowSuccess(_localization["WorkTrackingStarted"]);
		}
		catch (OperationCanceledException) when (_disposed) { }
		catch (Exception ex)
		{
			_logger.LogError(ex, "Unexpected error starting favorite work");
			await ShowFailureAsync("FailedToStartWork", ex);
		}
	}

	private async Task SubmitWorklogAsync()
	{
		try
		{
			await _dialogService.ShowSubmitWorklogDialogAsync(SelectedDate, false);
		}
		catch (Exception ex)
		{
			_logger.LogError(ex, "Failed to submit worklogs");
			await ShowFailureAsync("FailedToSubmitWorklogs", ex);
		}
	}

	private async Task OpenSettingsAsync(Func<Task> show)
	{
		try
		{
			await show();
			// Not on SettingsChanged: a plugin is started or stopped only after its settings are saved
			OnPropertyChanged(nameof(HasSuggestionPlugins));
		}
		catch (Exception ex)
		{
			_logger.LogError(ex, "Failed to open settings");
			await ShowFailureAsync("FailedToOpenSettings", ex);
		}
	}

	/// <summary>
	/// What didn't work in the title, why in the text.
	/// </summary>
	private Task ShowFailureAsync(string titleKey, Result result) =>
		_dialogService.ShowAlertAsync(Alerts.Failure(_localization[titleKey], result, _localization));

	/// <summary>
	/// What didn't work in the title, the exception folded in the details.
	/// </summary>
	private Task ShowFailureAsync(string titleKey, Exception exception) =>
		_dialogService.ShowAlertAsync(Alerts.UnexpectedFailure(_localization[titleKey], exception, _localization));

	private async Task RefreshWorkEntriesAsync()
	{
		var version = ++_loadVersion;
		_isLoadPending = true;
		_loadingTimer.Change(LoadingDelay, Timeout.InfiniteTimeSpan);
		try
		{
			_cts.Token.ThrowIfCancellationRequested();
			var date = SelectedDate;
			var entries = await _workEntryService.GetWorkEntriesByDateAsync(date, _cts.Token);
			if (date != SelectedDate)
			{
				// Another day was selected meanwhile, and its own refresh is on the way
				return;
			}

			var ordered = entries.OrderBy(e => e.StartTime).ToList();
			var now = _timeProvider.GetLocalNow().DateTime;
			var overview = DayOverview.Build(ordered, date, now, Timeline, DailyTarget);
			WorkEntries = new ObservableCollection<WorkEntryRowViewModel>(
				ordered.Select(e => new WorkEntryRowViewModel(e, ProjectRank(overview, e), _localization, now)));
			Overview = overview;
			_emptyDate = ordered.Count == 0 ? date : null;
			OnPropertyChanged(nameof(EntriesSummary));
			NotifyEmptyDayChanged();
		}
		catch (OperationCanceledException) { /* ViewModel is being disposed */ }
		catch (Exception ex)
		{
			_logger.LogError(ex, "Failed to refresh work entries");
			_notificationService.ShowError(_localization["FailedToLoadWorkEntries"]);
		}
		finally
		{
			// A later refresh, for another day, ends the loading itself
			if (version == _loadVersion && !_disposed)
			{
				_isLoadPending = false;
				_loadingTimer.Change(Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
				IsLoading = false;
			}
		}
	}

	private void OnLoadingDelayElapsed()
	{
		if (_isLoadPending && !_disposed)
		{
			IsLoading = true;
		}
	}

	/// <summary>
	/// Reloads <see cref="RecentWork"/> and <see cref="TodayOverview"/> from the entries of the
	/// last <see cref="RecentWorkFilter.Days"/> days. A ticket is colored by how recently its project
	/// was worked on, as the entries list colors the projects by their time.
	/// </summary>
	public async Task RefreshRecentWorkAsync()
	{
		if (_disposed)
		{
			return;
		}

		var version = ++_recentWorkVersion;
		try
		{
			var now = _timeProvider.GetLocalNow().DateTime;
			var today = now.Date;
			var entries = (await _workEntryService.GetWorkEntriesByDateRangeAsync(today.AddDays(1 - RecentWorkFilter.Days), today, _cts.Token)).ToList();
			if (version != _recentWorkVersion)
			{
				// A later refresh is on the way
				return;
			}

			var recent = RecentWorkFilter.Select(entries, CurrentWork, now);
			var projects = recent
				.Select(entry => DayOverview.ProjectOf(entry.TicketId))
				.OfType<string>()
				.Distinct(StringComparer.Ordinal)
				.ToList();
			RecentWork = recent
				.Select(entry => new WorkEntryRowViewModel(entry, DayOverview.ProjectOf(entry.TicketId) is { } project ? projects.IndexOf(project) : -1, _localization, now))
				.ToList();

			_recentEntries = entries;
			UpdateToday(now);
		}
		catch (OperationCanceledException) { /* ViewModel is being disposed */ }
		catch (Exception ex)
		{
			_logger.LogError(ex, "Failed to load the recent work");
		}
	}

	/// <summary>
	/// Brings the running clocks and the overview up to <paramref name="now"/>.
	/// </summary>
	private void UpdateRunningRows(DateTime now)
	{
		var overview = DayOverview.Build(WorkEntries.Select(row => row.Entry), SelectedDate, now, Timeline, DailyTarget);
		foreach (var row in WorkEntries)
		{
			row.UpdateProjectRank(ProjectRank(overview, row.Entry));
			if (row.IsActive)
			{
				row.Refresh(now);
			}
		}

		Overview = overview;
		_overviewTime = now;
		UpdateToday(now);
	}

	private void UpdateToday(DateTime now)
	{
		var entries = _recentEntries.Where(entry => entry.StartTime.Date == now.Date).ToList();
		TodayOverview = entries.Count == 0 ? null : DayOverview.Build(entries, now.Date, now, Timeline, DailyTarget);
	}

	/// <summary>
	/// What is left of the target in whole minutes, which add up with the total that drops the seconds.
	/// </summary>
	private string FormatRemaining(DayGoal goal) =>
		DurationFormatter.FormatLong(TimeSpan.FromMinutes(Math.Ceiling(goal.Remaining.TotalMinutes)), _localization);

	/// <summary>
	/// The time worked past the target, such as "+25 min overtime"; <c>null</c> under a minute.
	/// </summary>
	private string? FormatOvertime(DayGoal goal) => goal.IsReached && goal.Overtime >= TimeSpan.FromMinutes(1)
		? _localization.GetFormattedString("DailyGoalOvertime", DurationFormatter.FormatLong(goal.Overtime, _localization))
		: null;

	private static int ProjectRank(DayOverview overview, WorkEntry entry)
	{
		var project = DayOverview.ProjectOf(entry.TicketId);
		return project is null
			? -1
			: overview.Categories.First(category => category.Project == project).Index;
	}

	private static string FormatTime(DateTime time) => time.ToString("H:mm", CultureInfo.InvariantCulture);

	private static DateTime RoundToMinute(DateTime time)
	{
		var shifted = time.AddSeconds(30);
		return shifted.AddTicks(-(shifted.Ticks % TimeSpan.TicksPerMinute));
	}

	private IReadOnlyList<FavoriteWorkItem> SnapshotFavorites() => _settingsService.Settings.FavoriteWorkItems.ToList();

	private TimelineRange Timeline => _settingsService.Settings.Timeline;

	/// <summary>
	/// The daily target the overview shows, <c>null</c> when the user turned it off.
	/// </summary>
	private TimeSpan? DailyTarget => _settingsService.Settings.ShowDailyTarget
		? WorkTarget.Daily(_settingsService.Settings.DailyTargetHours)
		: null;

	private void OnSettingsChanged(object? sender, EventArgs e)
	{
		_uiDispatcher.Post(() =>
		{
			if (_disposed)
			{
				return;
			}

			Favorites = SnapshotFavorites();
			Pomodoro.RefreshEnabled();
			// The timeline range or the daily target may have changed
			UpdateRunningRows(_timeProvider.GetLocalNow().DateTime);
		});
	}

	private void PreviousDay() => SelectedDate = SelectedDate.AddDays(-1);

	private void NextDay() => SelectedDate = SelectedDate.AddDays(1);

	private void GoToToday() => SelectedDate = _timeProvider.GetLocalNow().Date;

	#region Suggestions

	private async Task OpenSuggestionsAsync()
	{
		try
		{
			var selected = await _dialogService.ShowSuggestionsAsync(SelectedDate, Overview.Categories);
			if (selected == null)
			{
				return;
			}

			await _dialogService.ShowNewWorkEntryDialogAsync(
				ticketId: selected.TicketId,
				description: selected.Title,
				date: SelectedDate,
				startTime: selected.StartTime,
				endTime: selected.EndTime);
		}
		catch (Exception ex)
		{
			_logger.LogError(ex, "Failed to open suggestions");
		}
	}

	#endregion Suggestions

	/// <summary>
	/// XAML {markup:Localize} bindings repaint themselves, but strings this ViewModel computed from
	/// resources cannot - ActiveDescriptionDisplay reads the service on each get,
	/// while the rows and PomodoroViewModel cache their texts in fields. Both need a nudge after a switch.
	/// </summary>
	private void OnLocalizationChanged(object? sender, PropertyChangedEventArgs e)
	{
		if (!string.IsNullOrEmpty(e.PropertyName))
		{
			return;
		}

		_uiDispatcher.Post(() =>
		{
			var now = _timeProvider.GetLocalNow().DateTime;
			foreach (var row in WorkEntries)
			{
				row.Refresh(now);
			}

			RefreshOverviewCategories();
			OnPropertyChanged(string.Empty);
			Pomodoro.UpdatePhase(_pomodoroService.CurrentPhase);
		});
	}

	private void StartTimer() => _timer.Change(TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(1));

	private void StopTimer() => _timer.Change(Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);

	private void OnTimerTick()
	{
		// A tick already on its way when the timer stopped
		if (_disposed || _timerPaused)
		{
			return;
		}

		var now = _timeProvider.GetLocalNow().DateTime;
		if (now.Date != _overviewTime.Date)
		{
			// Today becomes a past day
			NotifyEmptyDayChanged();
		}

		var currentWork = CurrentWork;
		if (currentWork != null)
		{
			ElapsedTime = DurationFormatter.FormatClock(now > currentWork.StartTime ? now - currentWork.StartTime : TimeSpan.Zero);
			UpdateRunningRows(now);
		}
		else if (now.Minute != _overviewTime.Minute || now.Date != _overviewTime.Date)
		{
			// Nothing runs, so only the line at the current time moves, and "today" ends at midnight
			UpdateRunningRows(now);
			OnPropertyChanged(nameof(IsSelectedDateToday));
			OnPropertyChanged(nameof(ShowsTodayLabel));
			OnPropertyChanged(nameof(LastWorkDisplay));
		}
	}

	private async void OnWorkEntriesModified(object? sender, EventArgs e)
	{
		if (_disposed)
		{
			return;
		}

		try { await RefreshWorkEntriesAsync(); }
		catch (Exception ex) { _logger.LogError(ex, "Failed to refresh work entries after modification"); }
	}

	private void OnCurrentWorkChanged(object? sender, WorkEntry? currentWork)
	{
		if (currentWork == null)
		{
			ElapsedTime = IdleElapsedTime;
		}
		else if (!_timerPaused)
		{
			OnTimerTick();
		}

		OnPropertyChanged(nameof(CurrentWork));
		OnPropertyChanged(nameof(RunningSinceDisplay));
		OnPropertyChanged(nameof(ActiveDescriptionDisplay));
		OnPropertyChanged(nameof(ScheduledEndDisplay));
		OnPropertyChanged(nameof(IsWorking));
		StartWorkCommand.NotifyCanExecuteChanged();
		StopWorkCommand.NotifyCanExecuteChanged();

		_ = RefreshRecentWorkAsync();
	}

	/// <summary>
	/// Called after plugin initialization completes to refresh plugin-dependent UI.
	/// </summary>
	public void NotifyPluginsLoaded()
	{
		OnPropertyChanged(nameof(HasSuggestionPlugins));
		OnPropertyChanged(nameof(CanSuggestOnEmptyDay));
	}

	private void NotifyEmptyDayChanged()
	{
		OnPropertyChanged(nameof(IsDayEmpty));
		OnPropertyChanged(nameof(ShowsEntries));
		OnPropertyChanged(nameof(ShowsEmptyDay));
		OnPropertyChanged(nameof(ShowsTodayLabel));
		OnPropertyChanged(nameof(EmptyDayTitle));
		OnPropertyChanged(nameof(EmptyDayText));
		OnPropertyChanged(nameof(CanAddOnEmptyDay));
		OnPropertyChanged(nameof(CanSuggestOnEmptyDay));
	}

	public void PauseTimer()
	{
		_timerPaused = true;
		StopTimer();
	}

	public void ResumeTimer()
	{
		_timerPaused = false;
		StartTimer();
		OnTimerTick();
	}

	public void Dispose()
	{
		if (_disposed)
		{
			return;
		}

		_disposed = true;
		_cts.Cancel();
		_cts.Dispose();
		_timer.Dispose();
		_loadingTimer.Dispose();
		_worklogStateService.CurrentWorkChanged -= OnCurrentWorkChanged;
		_worklogStateService.WorkEntriesModified -= OnWorkEntriesModified;
		Pomodoro.Dispose();
		_localization.PropertyChanged -= OnLocalizationChanged;
		_settingsService.SettingsChanged -= OnSettingsChanged;
	}
}
