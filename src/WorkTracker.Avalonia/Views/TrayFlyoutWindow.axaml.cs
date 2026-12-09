using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Platform;
using WorkTracker.Avalonia.Services;
using WorkTracker.Avalonia.ViewModels;

namespace WorkTracker.Avalonia.Views;

/// <summary>
/// The flyout the left click on the icon in the notification area opens on Windows, by the
/// taskbar's tray end. It closes when it loses the focus, on Escape and on a second click.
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
			Dismiss();
		}

		base.OnClosing(e);
	}

	/// <summary>
	/// Opens the flyout, or closes it when it is open.
	/// </summary>
	public void Toggle()
	{
		if (IsVisible)
		{
			Dismiss();
			return;
		}

		if (Environment.TickCount64 - _closedAt < ReopenGuardMilliseconds)
		{
			return;
		}

		Open();
	}

	/// <summary>
	/// Shows the flyout with its lists brought up to date, the clock running and the focus in the
	/// quick start field.
	/// </summary>
	public void Open()
	{
		if (DataContext is MainViewModel viewModel)
		{
			viewModel.ResumeTimer();
			_ = viewModel.RefreshRecentWorkAsync();
		}

		_screen = (CursorPosition() is { } cursor ? Screens.ScreenFromPoint(cursor) : null) ?? Screens.Primary;
		PlaceAtTray();
		Show();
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

	private void OnPreviewKeyDown(object? sender, KeyEventArgs e)
	{
		if (e.Key == Key.Escape)
		{
			e.Handled = true;
			Dismiss();
		}
	}

	/// <summary>
	/// Puts the flyout at the tray end of the taskbar on the screen it was opened on, the one with
	/// the pointer then, and keeps it within that screen. Again whenever its height changes, so it
	/// grows away from the taskbar.
	/// </summary>
	private void PlaceAtTray()
	{
		if (_screen is not { } screen)
		{
			return;
		}

		MaxHeight = Math.Max(0, screen.WorkingArea.Height / screen.Scaling - 2 * TrayFlyoutPlacement.Margin);
		var height = ClientSize.Height;
		if (!IsVisible)
		{
			TrayContent.Measure(new Size(Width, MaxHeight));
			height = TrayContent.DesiredSize.Height;
		}

		Position = TrayFlyoutPlacement.Place(screen.Bounds, screen.WorkingArea, new Size(Width, height), screen.Scaling);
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
