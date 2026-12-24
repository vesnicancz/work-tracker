using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Platform;
using WorkTracker.Avalonia.Services;
using WorkTracker.Avalonia.Services.MacOS;
using WorkTracker.Avalonia.ViewModels;

namespace WorkTracker.Avalonia.Views;

/// <summary>
/// The panel a click on the tray icon opens: on Windows by the taskbar's tray end, on macOS right
/// below the item in the menu bar. It closes when it loses the focus, on Escape and on a second click.
/// Its data context is the main view model.
/// </summary>
public partial class TrayFlyoutWindow : Window
{
	/// <summary>
	/// A click on the icon while the flyout is open takes the focus away first, which already closes
	/// it. The click that follows must not open it again.
	/// </summary>
	private const long ReopenGuardMilliseconds = 500;

	private long _closedAt = long.MinValue / 2;
	private Screen? _screen;

	// Whether the panel hangs below an item of the menu bar, and the item's place. Without the place
	// the panel goes to the right end of the menu bar.
	private bool _belowMenuBar;
	private PixelRect? _menuBarItem;

	public TrayFlyoutWindow()
	{
		InitializeComponent();
		Deactivated += (_, _) => Dismiss();
		SizeChanged += (_, _) => PlaceAtTray();
		AddHandler(KeyDownEvent, OnPreviewKeyDown, RoutingStrategies.Tunnel);
	}

	/// <summary>
	/// The window lives as long as the application and is only ever hidden: a close the user asks
	/// for (Alt+F4) dismisses it.
	/// </summary>
	protected override void OnClosing(WindowClosingEventArgs e)
	{
		if (e.CloseReason == WindowCloseReason.WindowClosing && !e.IsProgrammatic)
		{
			e.Cancel = true;
			DismissAndHandBackFocus();
		}

		base.OnClosing(e);
	}

	/// <summary>
	/// Opens the flyout, or closes it when it is open.
	/// </summary>
	public void Toggle()
	{
		if (!CloseOrWait())
		{
			Open();
		}
	}

	/// <summary>
	/// Opens the panel below <paramref name="menuBarItem"/>, or closes it when it is open.
	/// </summary>
	public void ToggleBelow(PixelRect? menuBarItem)
	{
		if (!CloseOrWait())
		{
			OpenBelow(menuBarItem);
		}
	}

	/// <summary>
	/// Shows the flyout at the tray end of the taskbar of the screen with the pointer.
	/// </summary>
	public void Open()
	{
		_belowMenuBar = false;
		_screen = (CursorPosition() is { } cursor ? Screens.ScreenFromPoint(cursor) : null) ?? Screens.Primary;
		ShowPlaced();
	}

	/// <summary>
	/// Shows the panel below <paramref name="menuBarItem"/>, in Avalonia's screen coordinates.
	/// </summary>
	public void OpenBelow(PixelRect? menuBarItem)
	{
		_belowMenuBar = true;
		_menuBarItem = menuBarItem;
		_screen = (menuBarItem is { } item ? Screens.ScreenFromPoint(item.Center) : null) ?? Screens.Primary;
		ShowPlaced();
	}

	/// <summary>
	/// Closes an open panel, and holds back the click right after a close. True when the click is used up.
	/// </summary>
	private bool CloseOrWait()
	{
		if (IsVisible)
		{
			DismissAndHandBackFocus();
			return true;
		}

		return Environment.TickCount64 - _closedAt < ReopenGuardMilliseconds;
	}

	/// <summary>
	/// Shows the panel with its lists brought up to date, the clock running and the focus in the
	/// quick start field.
	/// </summary>
	private void ShowPlaced()
	{
		if (DataContext is MainViewModel viewModel)
		{
			viewModel.ResumeTimer();
			_ = viewModel.RefreshRecentWorkAsync();
		}

		PlaceAtTray();
		Show();
		if (OperatingSystem.IsMacOS())
		{
			MenuBarPanel.ShowOnActiveSpace(this);
		}

		Activate();
		TrayContent.FocusWorkInput();
	}

	/// <summary>
	/// Closes the flyout. The window stays, to be shown again.
	/// </summary>
	public void Dismiss()
	{
		if (!IsVisible)
		{
			return;
		}

		_closedAt = Environment.TickCount64;
		Hide();

		// The clock keeps running only for a main window on screen
		if (DataContext is MainViewModel viewModel && new MainWindowAccessor().MainWindow is not { IsVisible: true })
		{
			viewModel.PauseTimer();
		}
	}

	/// <summary>
	/// Closes the panel on the user's wish with nothing to follow it. On macOS, with the main window
	/// away, the app would stay active without a window, so it hides and the app used before gets the
	/// keyboard back.
	/// </summary>
	private void DismissAndHandBackFocus()
	{
		if (!IsVisible)
		{
			return;
		}

		Dismiss();

		if (OperatingSystem.IsMacOS() && new MainWindowAccessor().MainWindow is not { IsVisible: true })
		{
			MenuBarPanel.HideApplication(this);
		}
	}

	private void OnPreviewKeyDown(object? sender, KeyEventArgs e)
	{
		if (e.Key == Key.Escape)
		{
			e.Handled = true;
			DismissAndHandBackFocus();
		}
	}

	/// <summary>
	/// Puts the flyout at the tray end of the taskbar on the screen it was opened on, the one with
	/// the pointer then, or below the item in the menu bar, and keeps it within that screen. Again
	/// whenever its height changes, so it grows away from the taskbar.
	/// </summary>
	private void PlaceAtTray()
	{
		if (_screen is not { } screen)
		{
			return;
		}

		// Without the item's place the panel goes to the right end of the menu bar
		var menuBarItem = _menuBarItem ?? new PixelRect(screen.WorkingArea.Right, screen.WorkingArea.Y, 0, 0);

		// Below the menu bar the room starts at the panel's top, which a menu bar that hides itself
		// leaves inside the working area
		var room = _belowMenuBar
			? screen.WorkingArea.Bottom - TrayFlyoutPlacement.PlaceBelow(menuBarItem, screen.WorkingArea, Width).Y - TrayFlyoutPlacement.Margin
			: screen.WorkingArea.Height / screen.Scaling - 2 * TrayFlyoutPlacement.Margin;
		MaxHeight = Math.Max(0, room);
		var height = ClientSize.Height;
		if (!IsVisible)
		{
			TrayContent.Measure(new Size(Width, MaxHeight));
			height = TrayContent.DesiredSize.Height;
		}

		var size = new Size(Width, height);
		if (_belowMenuBar)
		{
			Position = TrayFlyoutPlacement.PlaceBelow(menuBarItem, screen.WorkingArea, Width);
		}
		else
		{
			Position = TrayFlyoutPlacement.Place(screen.Bounds, screen.WorkingArea, size, screen.Scaling);
		}
	}

	private static PixelPoint? CursorPosition()
	{
		return OperatingSystem.IsWindows() && GetCursorPos(out var point) ? new PixelPoint(point.X, point.Y) : null;
	}

	[StructLayout(LayoutKind.Sequential)]
	private struct NativePoint
	{
		public int X;
		public int Y;
	}

	[DllImport("user32.dll")]
	[return: MarshalAs(UnmanagedType.Bool)]
	private static extern bool GetCursorPos(out NativePoint point);
}
