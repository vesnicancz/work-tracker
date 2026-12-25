using Microsoft.Extensions.Logging;
using WorkTracker.Application.Plugins;
using WorkTracker.Avalonia.Helpers;
using WorkTracker.Plugin.Abstractions;

namespace WorkTracker.Avalonia.Services;

/// <summary>
/// Runs <see cref="PomodoroCycle"/> on a timer and acts on what happens in it: status indicators,
/// notifications and automatic tracking.
/// </summary>
public sealed class PomodoroService : IPomodoroService, IAsyncDisposable
{
	private readonly ISettingsService _settingsService;
	private readonly IWorklogStateService _worklogStateService;
	private readonly IPluginManager _pluginManager;
	private readonly ILocalizationService _localization;
	private readonly IActionFeedbackService _actionFeedback;
	private readonly TimeProvider _timeProvider;
	private readonly ILogger<PomodoroService> _logger;

	private readonly Lock _lock = new();
	private readonly PomodoroCycle _cycle = new();
	private ITimer? _timer;
	private bool _disposed;

	// Remember what was being tracked for auto-resume after break
	private string? _lastTicketId;
	private string? _lastDescription;

	public PomodoroService(
		ISettingsService settingsService,
		IWorklogStateService worklogStateService,
		IPluginManager pluginManager,
		ILocalizationService localization,
		IActionFeedbackService actionFeedback,
		TimeProvider timeProvider,
		ILogger<PomodoroService> logger)
	{
		_actionFeedback = actionFeedback;
		_settingsService = settingsService;
		_worklogStateService = worklogStateService;
		_pluginManager = pluginManager;
		_localization = localization;
		_timeProvider = timeProvider;
		_logger = logger;

		_pluginManager.PluginStarted += OnPluginStarted;
		_settingsService.SettingsChanged += OnSettingsChanged;
	}

	public PomodoroPhase CurrentPhase => _cycle.Phase;

	public TimeSpan TimeRemaining => _cycle.TimeRemaining;

	public int CompletedPomodoros => _cycle.CompletedPomodoros;

	public int PomodorosBeforeLongBreak => _cycle.Settings.PomodorosBeforeLongBreak;

	public bool IsRunning => _cycle.IsRunning;

	public PomodoroSnapshot GetSnapshot()
	{
		lock (_lock)
		{
			return new PomodoroSnapshot(
				_cycle.Phase,
				_cycle.TimeRemaining,
				_cycle.PhaseDuration,
				_cycle.CompletedPomodoros,
				_cycle.Settings.PomodorosBeforeLongBreak,
				_cycle.IsRunning);
		}
	}

	public event EventHandler<PomodoroPhase>? PhaseChanged;
	public event EventHandler? Tick;
	public event EventHandler? PomodoroCompleted;

	public void Start()
	{
		if (_disposed)
		{
			return;
		}

		PomodoroPhase newPhase;

		lock (_lock)
		{
			if (!_cycle.Start(_settingsService.Settings.Pomodoro))
			{
				return;
			}

			newPhase = _cycle.Phase;

			RememberCurrentTracking();
			StartTimer();
		}

		_logger.LogInformation("Pomodoro started: {Phase}, {Duration}min", newPhase, _cycle.Settings.WorkMinutes);

		FireAndForget(SetStatusIndicatorsForPhaseAsync(newPhase));

		// The user started the Pomodoro, and with it the tracking, so there is nothing to tell them
		FireAndForget(AutoStartTracking());
		PhaseChanged?.Invoke(this, newPhase);
	}

	public void Stop()
	{
		if (_disposed)
		{
			return;
		}

		lock (_lock)
		{
			if (!_cycle.Stop())
			{
				return;
			}

			StopTimer();
		}

		_logger.LogInformation("Pomodoro stopped");

		FireAndForget(SetStatusIndicatorsForPhaseAsync(PomodoroPhase.Idle));
		PhaseChanged?.Invoke(this, PomodoroPhase.Idle);
	}

	public void Skip()
	{
		if (_disposed)
		{
			return;
		}

		lock (_lock)
		{
			if (!_cycle.IsRunning)
			{
				return;
			}
		}

		_logger.LogInformation("Pomodoro phase skipped");
		TransitionToNextPhase();
	}

	public void Reset()
	{
		if (_disposed)
		{
			return;
		}

		lock (_lock)
		{
			_cycle.Reset();
			StopTimer();
		}

		_logger.LogInformation("Pomodoro reset");

		FireAndForget(SetStatusIndicatorsForPhaseAsync(PomodoroPhase.Idle));
		PhaseChanged?.Invoke(this, PomodoroPhase.Idle);
	}

	private void OnTimerTick(object? state)
	{
		if (_disposed)
		{
			return;
		}

		bool phaseExpired;

		lock (_lock)
		{
			if (!_cycle.IsRunning)
			{
				return;
			}

			phaseExpired = _cycle.Tick(TimeSpan.FromSeconds(1));
		}

		if (phaseExpired)
		{
			TransitionToNextPhase();
		}
		else
		{
			Tick?.Invoke(this, EventArgs.Empty);
		}
	}

	private void TransitionToNextPhase()
	{
		PomodoroTransition? transition;

		lock (_lock)
		{
			transition = _cycle.Advance();
		}

		if (transition is not { From: var oldPhase, To: var newPhase, CompletedPomodoro: var pomodoroCompleted })
		{
			return;
		}

		_logger.LogInformation("Pomodoro phase transition: {OldPhase} -> {NewPhase}", oldPhase, newPhase);

		if (pomodoroCompleted)
		{
			PomodoroCompleted?.Invoke(this, EventArgs.Empty);
		}

		// Status indicators (LED devices etc.)
		FireAndForget(SetStatusIndicatorsForPhaseAsync(newPhase));

		var tracking = Task.FromResult<string?>(null);
		if (oldPhase == PomodoroPhase.Work && newPhase != PomodoroPhase.Work)
		{
			tracking = AutoStopTracking();
		}
		else if (oldPhase != PomodoroPhase.Work && newPhase == PomodoroPhase.Work)
		{
			tracking = AutoStartTracking();
		}

		FireAndForget(ReportTransitionAsync(newPhase, tracking));

		PhaseChanged?.Invoke(this, newPhase);
	}

	/// <summary>
	/// A status indicator that just started knows nothing about the phase: it was enabled or reconfigured
	/// during a Pomodoro, or a connection test put it aside for a moment. With no Pomodoro running there is
	/// nothing to show, and the device stays as the plugin left it.
	/// </summary>
	private void OnPluginStarted(object? sender, IPlugin plugin)
	{
		var phase = _cycle.Phase;
		if (_disposed || phase == PomodoroPhase.Idle || plugin is not IStatusIndicatorPlugin indicator)
		{
			return;
		}

		FireAndForget(SetPluginStateSafe(indicator, ToIndicatorState(phase), phase));
	}

	/// <summary>
	/// Turning the Pomodoro off hides its controls, so one left running could not be stopped any more
	/// and would go on changing the tracking.
	/// </summary>
	private void OnSettingsChanged(object? sender, EventArgs e)
	{
		if (!_settingsService.Settings.Pomodoro.Enabled)
		{
			Stop();
		}
	}

	private static StatusIndicatorState ToIndicatorState(PomodoroPhase phase) => phase switch
	{
		PomodoroPhase.Work => StatusIndicatorState.Work,
		PomodoroPhase.ShortBreak => StatusIndicatorState.ShortBreak,
		PomodoroPhase.LongBreak => StatusIndicatorState.LongBreak,
		_ => StatusIndicatorState.Idle
	};

	private async Task SetStatusIndicatorsForPhaseAsync(PomodoroPhase phase)
	{
		var state = ToIndicatorState(phase);

		var tasks = _pluginManager.StatusIndicatorPlugins
			.Select(plugin => SetPluginStateSafe(plugin, state, phase));
		await Task.WhenAll(tasks);
	}

	private async Task SetPluginStateSafe(IStatusIndicatorPlugin plugin, StatusIndicatorState state, PomodoroPhase phase)
	{
		try
		{
			await plugin.SetStateAsync(state, CancellationToken.None);
		}
		catch (Exception ex)
		{
			_logger.LogWarning(ex, "Failed to set status indicator for phase {Phase} on plugin {Plugin}", phase, plugin.Metadata.Name);
		}
	}

	/// <summary>
	/// One message for the whole transition: the phase that begins and what the Pomodoro did to the tracking,
	/// each as far as the settings ask for it. Two would take each other's place, as the newer report does.
	/// </summary>
	private async Task ReportTransitionAsync(PomodoroPhase phase, Task<string?> tracking)
	{
		var trackingMessage = await tracking;
		var settings = _settingsService.Settings;
		var parts = new List<string>();

		if (settings.Pomodoro.ShowPhaseNotifications && PhaseMessage(phase) is { } phaseMessage)
		{
			parts.Add(phaseMessage);
		}

		if (settings.NotifyAutomaticChanges && trackingMessage != null)
		{
			parts.Add(trackingMessage);
		}

		if (parts.Count != 0)
		{
			await _actionFeedback.ReportInformationAsync(string.Join(" ", parts), CancellationToken.None);
		}
	}

	/// <summary>
	/// A break always follows a finished work phase, a skipped one included.
	/// </summary>
	private string? PhaseMessage(PomodoroPhase phase) => phase switch
	{
		PomodoroPhase.Work => _localization["PomodoroBreakOver"],
		PomodoroPhase.ShortBreak => _localization["PomodoroCompleted"],
		PomodoroPhase.LongBreak => _localization["PomodoroLongBreakStarted"],
		_ => null
	};

	private void RememberCurrentTracking()
	{
		var active = _worklogStateService.IsInitialized ? _worklogStateService.ActiveWork : null;
		if (active != null)
		{
			_lastTicketId = active.TicketId;
			_lastDescription = active.Description;
		}
	}

	/// <returns>What was started, for the report, or <c>null</c> when nothing was.</returns>
	private Task<string?> AutoStartTracking()
	{
		if (!_cycle.Settings.AutoStartWorkTracking
			|| !_worklogStateService.IsInitialized
			|| _worklogStateService.IsTracking
			|| (_lastTicketId == null && _lastDescription == null))
		{
			return Task.FromResult<string?>(null);
		}

		return AutoStartTrackingSafe(_lastTicketId, _lastDescription);
	}

	/// <returns>What was stopped, for the report, or <c>null</c> when nothing was.</returns>
	private Task<string?> AutoStopTracking()
	{
		if (!_cycle.Settings.AutoStopWorkTracking
			|| !_worklogStateService.IsInitialized
			|| !_worklogStateService.IsTracking)
		{
			return Task.FromResult<string?>(null);
		}

		// Remember before stopping
		RememberCurrentTracking();

		return AutoStopTrackingSafe(_lastTicketId, _lastDescription);
	}

	private async Task<string?> AutoStartTrackingSafe(string? ticketId, string? description)
	{
		try
		{
			var result = await _worklogStateService.StartTrackingAsync(ticketId, description, CancellationToken.None);
			if (result.IsSuccess)
			{
				return _localization.GetFormattedString("WorkStarted", WorkDescription.Describe(ticketId, description));
			}

			await ReportAutoTrackingFailureAsync("PomodoroAutoStartFailed", _localization.LocalizeError(result));
		}
		catch (Exception ex)
		{
			_logger.LogWarning(ex, "Failed to auto-start work tracking");
			await ReportAutoTrackingFailureAsync("PomodoroAutoStartFailed", ex.Message);
		}

		return null;
	}

	private async Task<string?> AutoStopTrackingSafe(string? ticketId, string? description)
	{
		try
		{
			var result = await _worklogStateService.StopTrackingAsync(CancellationToken.None);
			if (result.IsSuccess)
			{
				return _localization.GetFormattedString("WorkStopped", WorkDescription.Describe(ticketId, description));
			}

			await ReportAutoTrackingFailureAsync("PomodoroAutoStopFailed", _localization.LocalizeError(result));
		}
		catch (Exception ex)
		{
			_logger.LogWarning(ex, "Failed to auto-stop work tracking");
			await ReportAutoTrackingFailureAsync("PomodoroAutoStopFailed", ex.Message);
		}

		return null;
	}

	/// <summary>
	/// Nobody clicked anything here, so without a report the user would only find out from the entries:
	/// work still being tracked through a break, or a work phase that was never tracked.
	/// </summary>
	private Task ReportAutoTrackingFailureAsync(string messageKey, string reason)
	{
		_logger.LogWarning("Pomodoro auto tracking failed: {Reason}", reason);
		return _actionFeedback.ReportFailureAsync(_localization.GetFormattedString(messageKey, reason), CancellationToken.None);
	}

	private void FireAndForget(Task task)
	{
		task.ContinueWith(
			t => _logger.LogError(t.Exception, "Unobserved error in background task"),
			CancellationToken.None,
			TaskContinuationOptions.OnlyOnFaulted,
			TaskScheduler.Default);
	}

	private void StartTimer()
	{
		StopTimer();
		_timer = _timeProvider.CreateTimer(OnTimerTick, null, TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(1));
	}

	private void StopTimer()
	{
		_timer?.Dispose();
		_timer = null;
	}

	public async ValueTask DisposeAsync()
	{
		if (_disposed)
		{
			return;
		}

		_disposed = true;

		_pluginManager.PluginStarted -= OnPluginStarted;
		_settingsService.SettingsChanged -= OnSettingsChanged;
		StopTimer();

		// Outside a Pomodoro there is nothing to turn off, and asking would open a device nothing has used
		if (_cycle.Phase == PomodoroPhase.Idle)
		{
			GC.SuppressFinalize(this);
			return;
		}

		// Best-effort: turn off indicators with a timeout to avoid blocking app shutdown
		try
		{
			using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(3));
			await SetStatusIndicatorsForPhaseAsync(PomodoroPhase.Idle).WaitAsync(cts.Token);
		}
		catch (OperationCanceledException)
		{
			_logger.LogWarning("Timed out waiting for status indicators to turn off during dispose");
		}
		catch (Exception ex)
		{
			_logger.LogWarning(ex, "Failed to turn off status indicators during dispose");
		}

		GC.SuppressFinalize(this);
	}
}
