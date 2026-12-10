using System.ComponentModel;
using Avalonia.Threading;
using Microsoft.Extensions.Logging;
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
	private readonly CancellationTokenSource _cts = new();
	private TrayFlyoutWindow? _flyout;
	private bool _isInitialized;

	protected TrayIconServiceBase(
		IDialogService dialogService,
		IWorklogStateService worklogStateService,
		ISettingsService settingsService,
		ILocalizationService localizationService,
		IActionFeedbackService actionFeedback,
		IMainWindowAccessor mainWindowAccessor,
		MainViewModel viewModel,
		ILogger logger)
	{
		DialogService = dialogService;
		WorklogStateService = worklogStateService;
		SettingsService = settingsService;
		LocalizationService = localizationService;
		_actionFeedback = actionFeedback;
		MainWindowAccessor = mainWindowAccessor;
		_viewModel = viewModel;
		Logger = logger;
	}

	protected IDialogService DialogService { get; }

	protected IWorklogStateService WorklogStateService { get; }

	protected ISettingsService SettingsService { get; }

	protected ILocalizationService LocalizationService { get; }

	protected IMainWindowAccessor MainWindowAccessor { get; }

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
			}

			return _flyout;
		}
	}

	/// <summary>
	/// Scheduled work in progress, such as a meeting, counts as work too.
	/// </summary>
	protected string ToolTipText =>
		WorklogStateService.ScheduledWork?.EndTime is { } scheduledEnd
			? LocalizationService.GetFormattedString("TrayTooltipScheduled", scheduledEnd.ToString("HH:mm"))
			: WorklogStateService.IsWorking
				? LocalizationService["TrayTooltipActive"]
				: LocalizationService["TrayTooltip"];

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
		UpdateWorkState();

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
		_cts.Cancel();
		_cts.Dispose();
		_flyout?.Close();
		_flyout = null;
		DisposeIcon();
		_isInitialized = false;
	}

	/// <summary>Puts the icon on screen.</summary>
	protected abstract void CreateIcon();

	/// <summary>Shows whether work is running, in the icon, its tooltip and wherever else it matters.</summary>
	protected abstract void UpdateWorkState();

	protected abstract void DisposeIcon();

	/// <summary>
	/// Pushes the texts of the new language into what holds them as plain strings.
	/// </summary>
	protected virtual void RefreshTexts()
	{
		UpdateWorkState();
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
		UpdateWorkState();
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
