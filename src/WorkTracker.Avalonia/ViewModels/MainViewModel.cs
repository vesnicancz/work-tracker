using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows.Input;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using WorkTracker.Application.Services;
using WorkTracker.Domain.Entities;
using WorkTracker.Avalonia;
using WorkTracker.Avalonia.Orchestrators;
using WorkTracker.Avalonia.Services;
using WorkTracker.Avalonia.ViewModels;

namespace WorkTracker.Avalonia.ViewModels;

public class MainViewModel : ViewModelBase, IDisposable
{
	private readonly IWorkEntryService _workEntryService;
	private readonly IDialogService _dialogService;
	private readonly INotificationService _notificationService;
	private readonly IWorklogStateService _worklogStateService;
	private readonly IWorkEntryEditOrchestrator _editOrchestrator;
	private readonly IWorkSuggestionOrchestrator _suggestionOrchestrator;
	private readonly IPomodoroService _pomodoroService;
	private readonly TimeProvider _timeProvider;
	private readonly ILocalizationService _localization;
	private readonly IUiDispatcher _uiDispatcher;
	private readonly ILogger<MainViewModel> _logger;
	private readonly ITimer _timer;
	private readonly CancellationTokenSource _cts = new();
	private bool _disposed;
	private bool _timerPaused;

	private string _elapsedTime = "00:00:00";

	private string _workInput = string.Empty;
	private string? _detectedTicketId;
	private string? _detectedDescription;
	private ObservableCollection<WorkEntry> _workEntries = new();
	private DateTime _selectedDate;
	private WorkEntry? _selectedWorkEntry;
	private string _totalDayDuration = "00:00:00";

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
		_localization = localization;
		_timeProvider = timeProvider;
		_uiDispatcher = uiDispatcher;
		_logger = logger;
		_selectedDate = _timeProvider.GetLocalNow().Date;

		// The Pomodoro service raises these on its timer thread
		Pomodoro = new PomodoroViewModel(pomodoroService, settingsService, localization);
		Pomodoro.PhaseChangedOnService += (_, phase) => _uiDispatcher.Post(() => Pomodoro.UpdatePhase(phase));
		Pomodoro.TickOnService += (_, _) => _uiDispatcher.Post(Pomodoro.UpdateTimeDisplay);
		_localization.PropertyChanged += OnLocalizationChanged;

		// Initial sync with current service state (may already be running)
		Pomodoro.UpdatePhase(pomodoroService.CurrentPhase);

		_worklogStateService.CurrentWorkChanged += OnCurrentWorkChanged;
		_worklogStateService.WorkEntriesModified += OnWorkEntriesModified;

		_timer = _timeProvider.CreateTimer(_ => _uiDispatcher.Post(OnTimerTick), null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);

		StartWorkCommand = new AsyncRelayCommand(StartWorkAsync, CanStartWork);
		StopWorkCommand = new AsyncRelayCommand(StopWorkAsync, CanStopWork);
		AddWorkEntryCommand = new AsyncRelayCommand(AddWorkEntryAsync);
		EditWorkEntryCommand = new AsyncRelayCommand<WorkEntry>(EditWorkEntryAsync);
		DeleteWorkEntryCommand = new AsyncRelayCommand<WorkEntry>(DeleteWorkEntryAsync);
		SubmitWorklogCommand = new AsyncRelayCommand(SubmitWorklogAsync);
		RefreshCommand = new AsyncRelayCommand(RefreshWorkEntriesAsync);
		OpenSettingsCommand = new AsyncRelayCommand(OpenSettingsAsync);
		StartWorkFromHistoryCommand = new AsyncRelayCommand<WorkEntry>(StartWorkFromHistoryAsync);
		PreviousDayCommand = new RelayCommand(PreviousDay);
		NextDayCommand = new RelayCommand(NextDay);
		GoToTodayCommand = new RelayCommand(GoToToday);
		OpenSuggestionsCommand = new AsyncRelayCommand(OpenSuggestionsAsync);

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

	public ObservableCollection<WorkEntry> WorkEntries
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
				_ = RefreshWorkEntriesAsync();
			}
		}
	}

	public WorkEntry? SelectedWorkEntry
	{
		get => _selectedWorkEntry;
		set => SetProperty(ref _selectedWorkEntry, value);
	}

	public string ActiveTicketDisplay => CurrentWork?.TicketId ?? _localization["NoTicket"];
	public string ActiveDescriptionDisplay => CurrentWork?.Description ?? _localization["NoDescription"];

	public string TotalDayDuration
	{
		get => _totalDayDuration;
		set => SetProperty(ref _totalDayDuration, value);
	}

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
	public ICommand StartWorkFromHistoryCommand { get; }
	public ICommand PreviousDayCommand { get; }
	public ICommand NextDayCommand { get; }
	public ICommand GoToTodayCommand { get; }
	public ICommand OpenSuggestionsCommand { get; }

	#endregion Commands

	private async Task InitializeAsync()
	{
		try
		{
			if (IsWorking)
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
				await _dialogService.ShowErrorAsync(_localization.LocalizeError(result));
				return;
			}
			WorkInput = string.Empty;
			_notificationService.ShowSuccess(_localization["WorkTrackingStarted"]);
		}
		catch (OperationCanceledException) when (_disposed) { }
		catch (Exception ex)
		{
			_logger.LogError(ex, "Unexpected error starting work");
			await _dialogService.ShowErrorAsync(_localization.GetFormattedString("FailedToStartWork", ex.Message));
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
				await _dialogService.ShowErrorAsync(_localization.LocalizeError(result));
				return;
			}
			_notificationService.ShowSuccess(_localization["WorkTrackingStopped"]);
		}
		catch (OperationCanceledException) when (_disposed) { }
		catch (Exception ex)
		{
			_logger.LogError(ex, "Unexpected error stopping work");
			await _dialogService.ShowErrorAsync(_localization.GetFormattedString("FailedToStopWork", ex.Message));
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
			await _dialogService.ShowErrorAsync(_localization.GetFormattedString("FailedToCreateWorkEntry", ex.Message));
		}
	}

	private async Task EditWorkEntryAsync(WorkEntry? workEntry)
	{
		if (workEntry == null)
		{
			return;
		}

		try
		{
			var result = await _dialogService.ShowEditWorkEntryDialogAsync(workEntry);
			if (result)
			{
				_notificationService.ShowSuccess(_localization["WorkEntryUpdated"]);
			}
		}
		catch (Exception ex)
		{
			_logger.LogError(ex, "Failed to edit work entry");
			await _dialogService.ShowErrorAsync(_localization.GetFormattedString("FailedToEditWorkEntry", ex.Message));
		}
	}

	private async Task DeleteWorkEntryAsync(WorkEntry? workEntry)
	{
		if (workEntry == null)
		{
			return;
		}

		try
		{
			var confirmed = await _dialogService.ShowConfirmationAsync(
				_localization.GetFormattedString("ConfirmDeleteMessage",
					workEntry.TicketId ?? "N/A",
					workEntry.Description ?? "N/A",
					$"{workEntry.StartTime:HH:mm} - {workEntry.EndTime?.ToString("HH:mm") ?? "Active"}"),
				_localization["ConfirmDelete"]);

			if (confirmed)
			{
				var result = await _worklogStateService.DeleteWorkEntryAsync(workEntry.Id, _cts.Token);
				if (result.IsFailure)
				{
					await _dialogService.ShowErrorAsync(_localization.LocalizeError(result));
					return;
				}

				_notificationService.ShowSuccess(_localization["WorkEntryDeleted"]);
			}
		}
		catch (OperationCanceledException) when (_disposed) { }
		catch (Exception ex)
		{
			_logger.LogError(ex, "Failed to delete work entry");
			await _dialogService.ShowErrorAsync(_localization.GetFormattedString("FailedToDeleteWorkEntry", ex.Message));
		}
	}

	private async Task StartWorkFromHistoryAsync(WorkEntry? workEntry)
	{
		if (workEntry == null)
		{
			return;
		}

		try
		{
			var startTime = _timeProvider.GetLocalNow().DateTime;
			var result = await _editOrchestrator.SaveNewAsync(workEntry.TicketId, startTime, null, workEntry.Description, _cts.Token);
			if (result.IsFailure)
			{
				_logger.LogWarning("Failed to restart work from history: {Error}", result.Error);
				await _dialogService.ShowErrorAsync(_localization.LocalizeError(result));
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
			await _dialogService.ShowErrorAsync(_localization.GetFormattedString("FailedToRestartWork", ex.Message));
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
			await _dialogService.ShowErrorAsync(_localization.GetFormattedString("FailedToSubmitWorklogs", ex.Message));
		}
	}

	private async Task OpenSettingsAsync()
	{
		try
		{
			await _dialogService.ShowSettingsDialogAsync();
			Pomodoro.RefreshEnabled();
			OnPropertyChanged(nameof(HasSuggestionPlugins));
		}
		catch (Exception ex)
		{
			_logger.LogError(ex, "Failed to open settings");
			await _dialogService.ShowErrorAsync(_localization.GetFormattedString("FailedToOpenSettings", ex.Message));
		}
	}

	private async Task RefreshWorkEntriesAsync()
	{
		try
		{
			_cts.Token.ThrowIfCancellationRequested();
			var entries = await _workEntryService.GetWorkEntriesByDateAsync(SelectedDate, _cts.Token);
			WorkEntries = new ObservableCollection<WorkEntry>(entries.OrderBy(e => e.StartTime));
			UpdateTotalDayDuration();
		}
		catch (OperationCanceledException) { /* ViewModel is being disposed */ }
		catch (Exception ex)
		{
			_logger.LogError(ex, "Failed to refresh work entries");
			_notificationService.ShowError(_localization["FailedToLoadWorkEntries"]);
		}
	}

	private void UpdateTotalDayDuration()
	{
		var totalSeconds = 0.0;
		foreach (var entry in WorkEntries)
		{
			if (entry.IsActive)
			{
				totalSeconds += (_timeProvider.GetLocalNow().DateTime - entry.StartTime).TotalSeconds;
			}
			else if (entry.Duration.HasValue)
			{
				totalSeconds += entry.Duration.Value.TotalSeconds;
			}
		}
		var total = TimeSpan.FromSeconds(totalSeconds);
		TotalDayDuration = $"{(int)total.TotalHours:D2}:{total.Minutes:D2}:{total.Seconds:D2}";
	}

	private void PreviousDay() => SelectedDate = SelectedDate.AddDays(-1);

	private void NextDay() => SelectedDate = SelectedDate.AddDays(1);

	private void GoToToday() => SelectedDate = _timeProvider.GetLocalNow().Date;

	#region Suggestions

	private async Task OpenSuggestionsAsync()
	{
		try
		{
			var selected = await _dialogService.ShowSuggestionsDialogAsync(SelectedDate);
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
	/// resources cannot - ActiveTicketDisplay/ActiveDescriptionDisplay read the service on each get,
	/// and PomodoroViewModel caches its phase label in a field. Both need a nudge after a switch.
	/// </summary>
	private void OnLocalizationChanged(object? sender, PropertyChangedEventArgs e)
	{
		if (!string.IsNullOrEmpty(e.PropertyName))
		{
			return;
		}

		_uiDispatcher.Post(() =>
		{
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

		var currentWork = CurrentWork;
		if (currentWork != null)
		{
			var elapsed = _timeProvider.GetLocalNow().DateTime - currentWork.StartTime;
			ElapsedTime = $"{(int)elapsed.TotalHours:D2}:{elapsed.Minutes:D2}:{elapsed.Seconds:D2}";
			UpdateTotalDayDuration();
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
		if (currentWork != null && !_timerPaused)
		{
			StartTimer();
			OnTimerTick();
		}
		else
		{
			StopTimer();
			ElapsedTime = "00:00:00";
		}

		OnPropertyChanged(nameof(CurrentWork));
		OnPropertyChanged(nameof(ActiveTicketDisplay));
		OnPropertyChanged(nameof(ActiveDescriptionDisplay));
		OnPropertyChanged(nameof(ScheduledEndDisplay));
		OnPropertyChanged(nameof(IsWorking));
		StartWorkCommand.NotifyCanExecuteChanged();
		StopWorkCommand.NotifyCanExecuteChanged();
	}

	/// <summary>
	/// Called after plugin initialization completes to refresh plugin-dependent UI.
	/// </summary>
	public void NotifyPluginsLoaded()
	{
		OnPropertyChanged(nameof(HasSuggestionPlugins));
	}

	public void PauseTimer()
	{
		_timerPaused = true;
		StopTimer();
	}

	public void ResumeTimer()
	{
		_timerPaused = false;
		if (IsWorking)
		{
			StartTimer();
			OnTimerTick();
		}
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
		_worklogStateService.CurrentWorkChanged -= OnCurrentWorkChanged;
		_worklogStateService.WorkEntriesModified -= OnWorkEntriesModified;
		Pomodoro.Dispose();
		_localization.PropertyChanged -= OnLocalizationChanged;
	}
}
