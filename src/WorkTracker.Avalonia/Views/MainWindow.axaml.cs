using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using WorkTracker.Avalonia.Services;
using WorkTracker.Avalonia.Services.MacOS;
using WorkTracker.Avalonia.ViewModels;
using WorkTracker.Avalonia.Models;

namespace WorkTracker.Avalonia.Views;

public partial class MainWindow : Window
{
	private ITrayIconService? _trayIconService;
	private ISettingsService? _settingsService;
	private Calendar? _toolbarCalendar;
	private bool _calendarUsesKeyboard;

	public MainWindow()
	{
		InitializeComponent();

		Closing += OnWindowClosing;
		// Subscribed here rather than in OnOpened: the window is shown and hidden repeatedly
		// (minimize to tray), and OnOpened runs on every show, which would stack handlers.
		PropertyChanged += OnWindowPropertyChanged;
		DialogHost.Closed += OnDialogClosed;
	}

	/// <summary>
	/// What had the focus before a dialog is often gone when it closes (a row action shown only under
	/// the pointer, a row replaced by the refresh after a save). The list takes it then, so its keys go on working.
	/// </summary>
	private void OnDialogClosed(object? sender, EventArgs e)
	{
		if (FocusManager?.GetFocusedElement() == null)
		{
			WorkEntriesList.Focus();
		}
	}

	/// <summary>
	/// Command-comma opens the settings, as it does in every macOS app.
	/// </summary>
	protected override void OnKeyDown(KeyEventArgs e)
	{
		base.OnKeyDown(e);

		if (!e.Handled
			&& PlatformDesign.Current == DesignPlatform.MacOS
			&& e.KeyModifiers == KeyModifiers.Meta
			&& e.Key == Key.OemComma
			&& DataContext is MainViewModel viewModel)
		{
			e.Handled = true;
			viewModel.OpenSettingsCommand.Execute(null);
		}
	}

	protected override void OnOpened(EventArgs e)
	{
		base.OnOpened(e);

		if (OperatingSystem.IsMacOS())
		{
			UnifiedTitleBar.Apply(this);
		}

		// Only resume timer if window is actually visible (skip when starting minimized)
		if (IsVisible)
		{
			(DataContext as MainViewModel)?.ResumeTimer();
		}
	}

	public void Initialize(MainViewModel viewModel, ITrayIconService trayIconService, ISettingsService settingsService)
	{
		DataContext = viewModel;
		_trayIconService = trayIconService;
		_settingsService = settingsService;

		// Swap loading indicator for main content
		LoadingPanel.IsVisible = false;
		Sidebar.IsVisible = true;
		ContentLayer.IsVisible = true;

		// Set application window icon
		Icon = AppIconProvider.GetIcon() ?? Icon;

		_trayIconService.Initialize();

		if (_settingsService.Settings.StartMinimized)
		{
			viewModel.PauseTimer();
			_trayIconService.Show();
			// The window was never shown, so no visibility change will take the app out of the Dock.
			DockIcon.SetVisible(false);
		}
	}

	private void OnWindowPropertyChanged(object? sender, global::Avalonia.AvaloniaPropertyChangedEventArgs e)
	{
		if (e.Property != IsVisibleProperty)
		{
			return;
		}

		// On macOS a hidden window still leaves the app in the Dock; it only belongs there while the
		// window is on screen (or minimized into the Dock, which keeps it visible).
		DockIcon.SetVisible(e.NewValue is true);

		if (e.NewValue is true)
		{
			(DataContext as MainViewModel)?.ResumeTimer();
		}
	}

	/// <summary>
	/// Sends the window to the tray. It is hidden rather than minimized, so it leaves no entry in the
	/// task bar — having one there with no window on screen is exactly what sending the app to the
	/// tray is meant to avoid. The application keeps running and tracking; only the display timer
	/// stops, and it resumes when the window is shown again.
	/// </summary>
	public void HideToTray()
	{
		(DataContext as MainViewModel)?.PauseTimer();
		Hide();
		_trayIconService?.Show();
	}

	/// <summary>
	/// Minimize-to-tray must only intercept user-initiated closes; cancelling a close with reason
	/// ApplicationShutdown/OSShutdown aborts the whole shutdown and blocks OS power-off on Linux
	/// (session manager keeps waiting for the app to exit).
	/// </summary>
	internal static bool ShouldMinimizeToTray(WindowCloseReason reason, CloseWindowBehavior behavior)
		=> reason == WindowCloseReason.WindowClosing && behavior == CloseWindowBehavior.MinimizeToTray;

	private void OnWindowClosing(object? sender, WindowClosingEventArgs e)
	{
		if (_settingsService != null
			&& ShouldMinimizeToTray(e.CloseReason, _settingsService.Settings.CloseWindowBehavior))
		{
			e.Cancel = true;
			HideToTray();
			return;
		}

		// Whoever waits for an open dialog gets its answer: not saved
		DialogHost.Close();

		(DataContext as IDisposable)?.Dispose();
		_trayIconService?.Dispose();

		// The lifetime runs in OnExplicitShutdown, so closing the last window no longer ends the
		// application — request it here. Only for user-initiated closes: ApplicationShutdown and
		// OSShutdown mean a shutdown is already running and re-entering it would double-dispose.
		// Posted rather than called inline: Shutdown() closes every window in the lifetime's list,
		// including this one, and Window.CloseCore has no re-entrancy guard. The user can close the
		// window while the application is still loading, before Initialize gets any services.
		if (e.CloseReason == WindowCloseReason.WindowClosing)
		{
			Dispatcher.UIThread.Post(new MainWindowAccessor().RequestShutdown);
		}
	}

	/// <summary>
	/// A double click on a row edits that row. Not one on a button in it, which has its own action,
	/// nor one on the empty space under the rows.
	/// </summary>
	private void OnEntryDoubleTapped(object? sender, TappedEventArgs e)
	{
		if (e.Source is not global::Avalonia.Visual source || source.FindAncestorOfType<Button>(includeSelf: true) != null)
		{
			return;
		}

		if (source.FindAncestorOfType<ListBoxItem>(includeSelf: true)?.DataContext is WorkEntryRowViewModel row
			&& DataContext is MainViewModel vm
			&& vm.EditWorkEntryCommand.CanExecute(row))
		{
			vm.EditWorkEntryCommand.Execute(row);
		}
	}

	/// <summary>
	/// The calendar that drops down from the toolbar shows the selected day each time it opens and
	/// hands a day back only when the user confirms one: a click on it, or Enter after walking
	/// through the days with the arrow keys. Closing it any other way changes nothing.
	/// </summary>
	private void OnCalendarLoaded(object? sender, RoutedEventArgs e)
	{
		if (sender is not Calendar calendar)
		{
			return;
		}

		if (DataContext is MainViewModel vm)
		{
			calendar.SelectedDate = vm.SelectedDate.Date;
			calendar.DisplayDate = vm.SelectedDate.Date;
		}

		if (ReferenceEquals(calendar, _toolbarCalendar))
		{
			return;
		}

		// The calendar handles its own keys and clicks, so the handlers listen on the way down
		_toolbarCalendar = calendar;
		calendar.AddHandler(PointerPressedEvent, (_, _) => _calendarUsesKeyboard = false, RoutingStrategies.Tunnel);
		calendar.AddHandler(KeyDownEvent, OnCalendarKeyDown, RoutingStrategies.Tunnel);
	}

	private void OnCalendarKeyDown(object? sender, KeyEventArgs e)
	{
		_calendarUsesKeyboard = true;
		if (e.Key == Key.Enter && sender is Calendar calendar)
		{
			e.Handled = true;
			ConfirmCalendarDate(calendar);
		}
	}

	/// <summary>
	/// The arrow keys select each day on the way, and so does showing the selected day when the
	/// calendar opens; only a day selected with the pointer is a choice.
	/// </summary>
	private void OnCalendarDatePicked(object? sender, SelectionChangedEventArgs e)
	{
		if (sender is Calendar { IsPointerOver: true } calendar && !_calendarUsesKeyboard)
		{
			ConfirmCalendarDate(calendar);
		}
	}

	private void ConfirmCalendarDate(Calendar calendar)
	{
		if (calendar.SelectedDate is { } date && DataContext is MainViewModel vm)
		{
			vm.SelectedDate = date;
		}

		CalendarButton.Flyout?.Hide();
	}
}
