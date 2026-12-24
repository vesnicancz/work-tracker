using Avalonia.Controls;
using Avalonia.Input;
using System.Windows.Input;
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

	/// <summary>
	/// Shows the grey shapes of the content when the start takes a while; a quick one never shows them.
	/// </summary>
	private readonly DispatcherTimer _startupSkeletonTimer = new() { Interval = TimeSpan.FromMilliseconds(300) };

	public MainWindow()
	{
		InitializeComponent();

		_startupSkeletonTimer.Tick += (_, _) =>
		{
			_startupSkeletonTimer.Stop();
			StartupSidebar.IsVisible = true;
			StartupContent.IsVisible = true;
		};
		_startupSkeletonTimer.Start();

		Closing += OnWindowClosing;
		// Subscribed here rather than in OnOpened: the window is shown and hidden repeatedly
		// (minimize to tray), and OnOpened runs on every show, which would stack handlers.
		PropertyChanged += OnWindowPropertyChanged;
		DialogHost.Closed += OnDialogClosed;

		if (OperatingSystem.IsMacOS())
		{
			AttachMacMenus(LocalizationService.Instance);
		}
		else
		{
			// Before a text box can take keys such as Alt+Left
			AddHandler(KeyDownEvent, OnShortcutKeyDown, RoutingStrategies.Tunnel);
		}
	}

	/// <summary>
	/// The command a shortcut runs.
	/// </summary>
	internal static ICommand CommandOf(MainViewModel viewModel, AppShortcut shortcut) => shortcut switch
	{
		AppShortcut.NewEntry => viewModel.AddWorkEntryCommand,
		AppShortcut.StopWork => viewModel.StopWorkCommand,
		AppShortcut.Suggestions => viewModel.OpenSuggestionsCommand,
		AppShortcut.PreviousDay => viewModel.PreviousDayCommand,
		AppShortcut.NextDay => viewModel.NextDayCommand,
		AppShortcut.Today => viewModel.GoToTodayCommand,
		AppShortcut.SubmitWorklogs => viewModel.SubmitWorklogCommand,
		AppShortcut.Settings => viewModel.OpenSettingsCommand,
		_ => throw new ArgumentOutOfRangeException(nameof(shortcut), shortcut, null)
	};

	/// <summary>
	/// Runs the command of a shortcut, not while a dialog covers the window.
	/// </summary>
	private bool TryRun(AppShortcut shortcut)
	{
		if (DialogHost.IsOpen || DataContext is not MainViewModel viewModel)
		{
			return false;
		}

		var command = CommandOf(viewModel, shortcut);
		if (!command.CanExecute(null))
		{
			return false;
		}

		command.Execute(null);
		return true;
	}

	private void OnShortcutKeyDown(object? sender, KeyEventArgs e)
	{
		if (!e.Handled && AppShortcuts.Match(e, PlatformDesign.Current) is { } shortcut && TryRun(shortcut))
		{
			e.Handled = true;
		}
	}

	/// <summary>
	/// On macOS the commands and their keys are in the menus of the menu bar, which take the keys.
	/// </summary>
	private void AttachMacMenus(ILocalizationService localization)
	{
		NativeMenuItem CommandItem(string key, AppShortcut shortcut) =>
			MacOSMenuBar.ShortcutItem(localization, key, shortcut, () => TryRun(shortcut));

		var file = new NativeMenu();
		file.Items.Add(CommandItem("MenuNewEntry", AppShortcut.NewEntry));
		file.Items.Add(CommandItem("StopWork", AppShortcut.StopWork));
		file.Items.Add(new NativeMenuItemSeparator());
		file.Items.Add(CommandItem("MenuSubmitWorklogs", AppShortcut.SubmitWorklogs));

		var view = new NativeMenu();
		view.Items.Add(CommandItem("PreviousDay", AppShortcut.PreviousDay));
		view.Items.Add(CommandItem("NextDay", AppShortcut.NextDay));
		view.Items.Add(CommandItem("Today", AppShortcut.Today));
		view.Items.Add(new NativeMenuItemSeparator());
		view.Items.Add(CommandItem("Suggestions", AppShortcut.Suggestions));

		MacOSMenuBar.AttachWindowMenus(this, localization, file, view);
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

		// The window has a fixed size, which a small screen at a large scaling can't hold
		ScreenFit.KeepWithinWorkingArea(this);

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

		// Swap the shapes shown while starting for the content
		_startupSkeletonTimer.Stop();
		StartupSidebar.IsVisible = false;
		StartupContent.IsVisible = false;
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
	/// stops, and it resumes when the window is shown again. With a modal window open it stays: hiding
	/// would take that window along for good, with a running submission or unsaved changes in it.
	/// </summary>
	public void HideToTray()
	{
		if (ActivateOpenModal())
		{
			return;
		}

		(DataContext as MainViewModel)?.PauseTimer();
		SuggestionsPopup.Close();
		Hide();
		_trayIconService?.Show();
	}

	/// <summary>
	/// Brings forward the modal window open over this one (settings, sending worklogs, a question),
	/// if there is one.
	/// </summary>
	internal bool ActivateOpenModal()
	{
		if (OwnedWindows.FirstOrDefault(window => window.IsVisible) is not { } modal)
		{
			return false;
		}

		modal.Activate();
		return true;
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

		// A running submission keeps its sheet, and with it the window, open
		if (e.CloseReason == WindowCloseReason.WindowClosing
			&& DialogHost.Content is SubmitWorklogForm { DataContext: SubmitWorklogViewModel { IsSending: true } })
		{
			e.Cancel = true;
			return;
		}

		// Whoever waits for an open dialog gets its answer: not saved
		DialogHost.CloseAll();
		SuggestionsPopup.Close();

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

	internal bool IsSuggestionsOpen => SuggestionsPopup.IsOpen;

	/// <summary>
	/// Closes the suggestions without a pick, for a dialog that opens over them.
	/// </summary>
	internal void CloseSuggestions() => SuggestionsPopup.Close();

	/// <summary>
	/// Drops the suggestions down from the light-bulb button of the toolbar shown, with the button
	/// pressed while they are open. Ends when they close: with the picked suggestion, or <c>null</c>
	/// when they closed otherwise (Esc, a click outside, a dialog that opened) or were open already.
	/// </summary>
	internal async Task<WorkSuggestionViewModel?> ShowSuggestionsAsync(SuggestionsViewModel viewModel)
	{
		if (SuggestionsPopup.IsOpen)
		{
			return null;
		}

		var anchor = MacSuggestionsButton.IsEffectivelyVisible ? MacSuggestionsButton : SuggestionsButton;
		WorkSuggestionViewModel? picked = null;
		var closed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

		void OnPicked(WorkSuggestionViewModel suggestion)
		{
			picked = suggestion;
			SuggestionsPopup.Close();
		}

		void OnCloseRequested(object? sender, EventArgs e) => SuggestionsPopup.Close();

		void OnClosed(object? sender, EventArgs e) => closed.TrySetResult();

		viewModel.SuggestionSelected += OnPicked;
		SuggestionsPopover.CloseRequested += OnCloseRequested;
		SuggestionsPopup.Closed += OnClosed;
		SuggestionsPopover.DataContext = viewModel;
		SuggestionsPopup.PlacementTarget = anchor;
		SuggestionsPopover.PointArrowAt(anchor);
		anchor.Classes.Add("open");
		try
		{
			SuggestionsPopup.Open();
			SuggestionsPopover.FocusInitial();
			await closed.Task;
		}
		finally
		{
			viewModel.SuggestionSelected -= OnPicked;
			SuggestionsPopover.CloseRequested -= OnCloseRequested;
			SuggestionsPopup.Closed -= OnClosed;
			anchor.Classes.Remove("open");
			// Esc or a click outside hands the focus back to the button; a pick moves on to the form
			if (picked == null && IsVisible)
			{
				anchor.Focus();
			}
			SuggestionsPopover.DataContext = null;
		}

		return picked;
	}

	/// <summary>
	/// A Mac keyboard has no Delete key of the Windows kind: its backspace deletes the selected row,
	/// alone or with Command.
	/// </summary>
	internal static bool IsMacDeleteKey(Key key, KeyModifiers modifiers, DesignPlatform platform)
		=> platform == DesignPlatform.MacOS
			&& key == Key.Back
			&& modifiers is KeyModifiers.None or KeyModifiers.Meta;

	private void OnEntriesKeyDown(object? sender, KeyEventArgs e)
	{
		if (!e.Handled
			&& IsMacDeleteKey(e.Key, e.KeyModifiers, PlatformDesign.Current)
			&& DataContext is MainViewModel { SelectedWorkEntry: { } row } vm
			&& vm.DeleteWorkEntryCommand.CanExecute(row))
		{
			e.Handled = true;
			vm.DeleteWorkEntryCommand.Execute(row);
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
}
