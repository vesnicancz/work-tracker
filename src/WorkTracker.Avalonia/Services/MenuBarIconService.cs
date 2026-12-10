using System.Runtime.Versioning;
using Avalonia;
using Avalonia.Threading;
using Microsoft.Extensions.Logging;
using WorkTracker.Avalonia.Helpers;
using WorkTracker.Avalonia.Services.MacOS;
using WorkTracker.Avalonia.ViewModels;

namespace WorkTracker.Avalonia.Services;

/// <summary>
/// The item in the macOS menu bar. A click opens the panel right below it; the panel carries every
/// action, so there is no menu. While work is going on, the item shows how long beside its image.
/// </summary>
[SupportedOSPlatform("macos")]
public sealed class MenuBarIconService : TrayIconServiceBase
{
	private readonly TimeProvider _timeProvider;
	private readonly DispatcherTimer _clockTimer = new();

	// The button drops its highlight when the mouse goes up after the click that opened the panel,
	// and tells nobody. While the panel is open the highlight is put back at the pace of the screen.
	private readonly DispatcherTimer _highlightTimer = new() { Interval = TimeSpan.FromMilliseconds(16) };
	private StatusItem? _statusItem;
	private bool _followsPanel;

	public MenuBarIconService(
		IDialogService dialogService,
		IWorklogStateService worklogStateService,
		ILocalizationService localizationService,
		IActionFeedbackService actionFeedback,
		IMainWindowAccessor mainWindowAccessor,
		MainViewModel viewModel,
		TimeProvider timeProvider,
		ILogger<MenuBarIconService> logger)
		: base(dialogService, worklogStateService, localizationService, actionFeedback, mainWindowAccessor, viewModel, logger)
	{
		_timeProvider = timeProvider;
		_clockTimer.Tick += (_, _) => UpdateClock();
		_highlightTimer.Tick += (_, _) => _statusItem?.SetHighlighted(true);
	}

	public override void Show()
	{
		_statusItem?.SetVisible(true);
	}

	public override void Hide()
	{
		_statusItem?.SetVisible(false);
	}

	/// <summary>
	/// The panel lists the favorites from the main view model, which keeps them up to date itself.
	/// </summary>
	public override void RefreshFavoritesMenu()
	{
	}

	protected override void CreateIcon()
	{
		try
		{
			_statusItem = new StatusItem(Logger);
			_statusItem.Clicked += OnClicked;
		}
		catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException or InvalidOperationException)
		{
			// The app works without the item; the window, the Dock and the global shortcut still reach it.
			Logger.LogWarning(ex, "Could not add the item to the menu bar");
		}
	}

	protected override void UpdateWorkState()
	{
		if (_statusItem == null)
		{
			return;
		}

		if (AppIconProvider.GetTrayTemplatePng(WorklogStateService.IsWorking) is { } image)
		{
			_statusItem.SetImage(image);
		}

		_statusItem.SetToolTip(ToolTipText);
		UpdateClock();
	}

	/// <summary>
	/// Shows the hours and minutes of the work going on, and comes back when the minute turns.
	/// </summary>
	private void UpdateClock()
	{
		_clockTimer.Stop();
		if (_statusItem == null)
		{
			return;
		}

		if (WorklogStateService.CurrentWork is not { } work)
		{
			_statusItem.SetTitle(string.Empty);
			return;
		}

		var now = _timeProvider.GetLocalNow().DateTime;
		var elapsed = now > work.StartTime ? now - work.StartTime : TimeSpan.Zero;
		_statusItem.SetTitle(DurationFormatter.FormatHoursMinutes(elapsed));

		_clockTimer.Interval = TimeSpan.FromMinutes(1) - TimeSpan.FromTicks(elapsed.Ticks % TimeSpan.TicksPerMinute);
		_clockTimer.Start();
	}

	protected override void DisposeIcon()
	{
		_clockTimer.Stop();
		_highlightTimer.Stop();
		if (_statusItem != null)
		{
			_statusItem.Clicked -= OnClicked;
			_statusItem.Dispose();
			_statusItem = null;
		}
	}

	/// <summary>
	/// The item stays highlighted for as long as its panel is open.
	/// </summary>
	private void OnPanelPropertyChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
	{
		if (e.Property != Visual.IsVisibleProperty)
		{
			return;
		}

		var open = e.NewValue is true;
		_highlightTimer.IsEnabled = open;
		_statusItem?.SetHighlighted(open);
	}

	/// <summary>
	/// The click comes from inside AppKit's handling of the mouse; the panel opens once that is done.
	/// </summary>
	private void OnClicked()
	{
		Dispatcher.UIThread.Post(() =>
		{
			if (IsDisposed || _statusItem == null)
			{
				return;
			}

			if (!_followsPanel)
			{
				_followsPanel = true;
				Flyout.PropertyChanged += OnPanelPropertyChanged;
			}

			Flyout.ToggleBelow(_statusItem.Frame);
		});
	}
}
