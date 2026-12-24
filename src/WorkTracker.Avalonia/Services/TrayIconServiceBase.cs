using System.ComponentModel;
using Avalonia.Threading;
using Microsoft.Extensions.Logging;
using WorkTracker.Avalonia.Helpers;
using WorkTracker.Avalonia.Models;
using WorkTracker.Avalonia.ViewModels;
using WorkTracker.Avalonia.Views;
using WorkTracker.Domain.Entities;

namespace WorkTracker.Avalonia.Services;

/// <summary>
/// What the icon in the notification area and the item in the macOS menu bar share: the panel they
/// open and what it asks for, the tooltip, and following the running work and the language.
/// </summary>
public abstract class TrayIconServiceBase : ITrayIconService, IDisposable
{
	private readonly IActionFeedbackService _actionFeedback;
	private readonly MainViewModel _viewModel;
	private readonly TimeProvider _timeProvider;
	private readonly DispatcherTimer _clockTimer = new();
	private readonly CancellationTokenSource _cts = new();
	private TrayFlyoutWindow? _flyout;
	private bool _isInitialized;

	private const int MaxToolTipLabelLength = 60;

	protected TrayIconServiceBase(
		IDialogService dialogService,
		IWorklogStateService worklogStateService,
		ISettingsService settingsService,
		ILocalizationService localizationService,
		IActionFeedbackService actionFeedback,
		IMainWindowAccessor mainWindowAccessor,
		IHotkeyService hotkeys,
		MainViewModel viewModel,
		TimeProvider timeProvider,
		ILogger logger)
	{
		Hotkeys = hotkeys;
		Hotkeys.ShortcutChanged += OnShortcutChanged;
		DialogService = dialogService;
		WorklogStateService = worklogStateService;
		SettingsService = settingsService;
		LocalizationService = localizationService;
		_actionFeedback = actionFeedback;
		MainWindowAccessor = mainWindowAccessor;
		_viewModel = viewModel;
		_timeProvider = timeProvider;
		Logger = logger;
		_clockTimer.Tick += (_, _) => ShowWorkState();
	}

	protected IDialogService DialogService { get; }

	protected IWorklogStateService WorklogStateService { get; }

	protected ISettingsService SettingsService { get; }

	protected ILocalizationService LocalizationService { get; }

	protected IMainWindowAccessor MainWindowAccessor { get; }

	protected IHotkeyService Hotkeys { get; }

	protected ILogger Logger { get; }

	protected bool IsDisposed { get; private set; }

	/// <summary>Cancelled when the service is disposed.</summary>
	protected CancellationToken DisposalToken => _cts.Token;

	/// <summary>
	/// The window with the panel, created on first use and only ever hidden after that.
	/// </summary>
	protected TrayFlyoutWindow Flyout
	{
		get
		{
			if (_flyout == null)
			{
				_flyout = new TrayFlyoutWindow { DataContext = _viewModel };
				_flyout.TrayContent.ActionRequested += OnFlyoutActionRequested;
				_flyout.TrayContent.ShowGlobalShortcut(Hotkeys.ShortcutText(GlobalShortcutAction.NewWorkEntry));
			}

			return _flyout;
		}
	}

	/// <summary>
	/// How long the current work has been going on, null when there is none.
	/// </summary>
	protected TimeSpan? Elapsed
	{
		get
		{
			if (WorklogStateService.CurrentWork is not { } work)
			{
				return null;
			}

			var now = _timeProvider.GetLocalNow().DateTime;
			return now > work.StartTime ? now - work.StartTime : TimeSpan.Zero;
		}
	}

	/// <summary>
	/// Scheduled work in progress, such as a meeting, says when it ends; other work says what it is
	/// and how long it has been going on.
	/// </summary>
	protected string ToolTipText
	{
		get
		{
			if (WorklogStateService.ScheduledWork?.EndTime is { } scheduledEnd)
			{
				return LocalizationService.GetFormattedString("TrayTooltipScheduled", scheduledEnd.ToString("HH:mm"));
			}

			var name = LocalizationService["TrayTooltip"];
			return WorklogStateService.CurrentWork is { } work && Elapsed is { } elapsed
				? RunningToolTip(name, work, elapsed)
				: name;
		}
	}

	/// <summary>
	/// The tooltip of running work: the ticket, or the description of work without one, and the time
	/// so far. The description is cut short, the notification area of Windows shows 127 characters at most.
	/// </summary>
	internal static string RunningToolTip(string name, WorkEntry work, TimeSpan elapsed)
	{
		var label = string.IsNullOrWhiteSpace(work.TicketId) ? work.Description?.Trim() : work.TicketId;
		if (label is { Length: > MaxToolTipLabelLength })
		{
			label = label[..MaxToolTipLabelLength].TrimEnd() + "…";
		}

		var time = DurationFormatter.FormatHoursMinutes(elapsed);
		return string.IsNullOrEmpty(label) ? $"{name} · {time}" : $"{name} · {label} · {time}";
	}

	/// <summary>
	/// What a click on the icon opens. Linux has no panel, so there it is always the window. On macOS
	/// a click with Option held opens the other one, so both stay a click away.
	/// </summary>
	internal static TrayIconClickBehavior ClickOpens(DesignPlatform platform, TrayIconClickBehavior setting, bool optionHeld)
	{
		if (platform == DesignPlatform.Linux)
		{
			return TrayIconClickBehavior.OpenWindow;
		}

		var opensWindow = setting == TrayIconClickBehavior.OpenWindow;
		if (platform == DesignPlatform.MacOS && optionHeld)
		{
			opensWindow = !opensWindow;
		}

		return opensWindow ? TrayIconClickBehavior.OpenWindow : TrayIconClickBehavior.OpenPanel;
	}

	public void Initialize()
	{
		if (_isInitialized)
		{
			return;
		}

		CreateIcon();

		WorklogStateService.CurrentWorkChanged += OnCurrentWorkChanged;
		ShowWorkState();

		LocalizationService.PropertyChanged += OnLocalizationChanged;

		_isInitialized = true;
	}

	public abstract void Show();

	public abstract void Hide();

	public abstract void RefreshFavoritesMenu();

	public void Dispose()
	{
		// Called both from MainWindow.OnWindowClosing and from host/container disposal —
		// the second call must not touch the already-disposed CancellationTokenSource
		if (IsDisposed)
		{
			return;
		}
		IsDisposed = true;

		WorklogStateService.CurrentWorkChanged -= OnCurrentWorkChanged;
		LocalizationService.PropertyChanged -= OnLocalizationChanged;
		Hotkeys.ShortcutChanged -= OnShortcutChanged;
		_clockTimer.Stop();
		_cts.Cancel();
		_cts.Dispose();
		_flyout?.Close();
		_flyout = null;
		DisposeIcon();
		_isInitialized = false;
	}

	/// <summary>Puts the icon on screen.</summary>
	protected abstract void CreateIcon();

	/// <summary>
	/// Shows whether work is running, in the icon, its tooltip and wherever else it matters. Called
	/// again at every minute of running work, for the time so far.
	/// </summary>
	protected abstract void UpdateWorkState();

	protected abstract void DisposeIcon();

	/// <summary>
	/// Shows the keys of the global shortcuts where the icon's menu has them.
	/// </summary>
	protected virtual void ShowGlobalShortcut()
	{
	}

	private void OnShortcutChanged(object? sender, EventArgs e)
	{
		_flyout?.TrayContent.ShowGlobalShortcut(Hotkeys.ShortcutText(GlobalShortcutAction.NewWorkEntry));
		ShowGlobalShortcut();
	}

	/// <summary>
	/// Pushes the texts of the new language into what holds them as plain strings.
	/// </summary>
	protected virtual void RefreshTexts()
	{
		UpdateWorkState();
	}

	/// <summary>
	/// Shows the state of the work, and comes back when its next minute begins.
	/// </summary>
	private void ShowWorkState()
	{
		_clockTimer.Stop();
		if (IsDisposed)
		{
			return;
		}

		UpdateWorkState();

		if (Elapsed is { } elapsed)
		{
			_clockTimer.Interval = TimeSpan.FromMinutes(1) - TimeSpan.FromTicks(elapsed.Ticks % TimeSpan.TicksPerMinute);
			_clockTimer.Start();
		}
	}

	/// <summary>
	/// What a click on the icon opens now; the setting is read at the click, so a change applies at once.
	/// </summary>
	protected TrayIconClickBehavior ClickOpens(bool optionHeld)
	{
		return ClickOpens(PlatformDesign.Current, SettingsService.Settings.TrayIconClickBehavior, optionHeld);
	}

	protected async Task OpenNewWorkEntryAsync()
	{
		try
		{
			await DialogService.ShowNewWorkEntryDialogAsync();
		}
		catch (Exception ex)
		{
			Logger.LogWarning(ex, "Failed to open new work entry dialog from tray");
			await ReportFailureAsync(LocalizationService.GetFormattedString("TrayOpenDialogError", ex.Message));
		}
	}

	/// <summary>
	/// The menu closes as soon as an item is chosen, so nothing would show that it worked.
	/// </summary>
	protected Task ReportSuccessAsync(string message)
	{
		return IsDisposed || !SettingsService.Settings.NotifyActionsOutsideWindow
			? Task.CompletedTask
			: _actionFeedback.ReportSuccessAsync(message, _cts.Token);
	}

	/// <summary>
	/// A click on the icon has no other way to show that it failed. The token source is gone once the
	/// service is disposed, and by then nobody is looking.
	/// </summary>
	protected Task ReportFailureAsync(string message)
	{
		return IsDisposed ? Task.CompletedTask : _actionFeedback.ReportFailureAsync(message, _cts.Token);
	}

	/// <summary>
	/// The flyout makes way for the main window, which has to be on screen before a dialog can open over it.
	/// </summary>
	private void OnFlyoutActionRequested(object? sender, TrayPanelAction action)
	{
		_flyout?.Dismiss();
		Perform(action);
	}

	/// <summary>
	/// Does what the panel or the menu of the icon asks for.
	/// </summary>
	protected void Perform(TrayPanelAction action)
	{
		switch (action)
		{
			case TrayPanelAction.OpenMainWindow:
				MainWindowAccessor.BringForward();
				break;
			case TrayPanelAction.NewEntry:
				_ = OpenNewWorkEntryAsync();
				break;
			case TrayPanelAction.SubmitWorklogs:
				MainWindowAccessor.BringForward();
				_viewModel.SubmitWorklogCommand.Execute(null);
				break;
			case TrayPanelAction.Settings:
				MainWindowAccessor.BringForward();
				_viewModel.OpenSettingsCommand.Execute(null);
				break;
			case TrayPanelAction.Quit:
				MainWindowAccessor.RequestShutdown();
				break;
		}
	}

	private void OnCurrentWorkChanged(object? sender, WorkEntry? currentWork)
	{
		ShowWorkState();
	}

	/// <summary>
	/// Reacts only to the "all changed" signal - the localization service also raises the indexer
	/// name for XAML bindings, which would double-fire this.
	/// </summary>
	private void OnLocalizationChanged(object? sender, PropertyChangedEventArgs e)
	{
		if (!string.IsNullOrEmpty(e.PropertyName))
		{
			return;
		}

		if (Dispatcher.UIThread.CheckAccess())
		{
			RefreshTextsIfAlive();
		}
		else
		{
			Dispatcher.UIThread.Post(RefreshTextsIfAlive);
		}
	}

	private void RefreshTextsIfAlive()
	{
		if (IsDisposed || !_isInitialized)
		{
			return;
		}

		RefreshTexts();
	}
}
