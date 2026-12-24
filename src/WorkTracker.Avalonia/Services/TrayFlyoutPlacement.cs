using Avalonia;

namespace WorkTracker.Avalonia.Services;

/// <summary>
/// Where the panel of the tray icon goes. On Windows the system does not tell where the icon is, so
/// the flyout goes to the corner of the screen's working area at the tray end of the taskbar. On
/// macOS the panel hangs below its item in the menu bar.
/// </summary>
public static class TrayFlyoutPlacement
{
	/// <summary>
	/// The gap between the flyout and the taskbar, and the edge of the screen, in device-independent pixels.
	/// </summary>
	public const double Margin = 12;

	/// <summary>
	/// The gap between the menu bar and the panel below it, in device-independent pixels.
	/// </summary>
	public const double MenuBarGap = 4;

	/// <summary>
	/// The top left corner of a panel <paramref name="panelWidth"/> wide below an item of the menu
	/// bar: centred on the item, but kept <see cref="Margin"/> inside the sides of the screen.
	/// Everything is in points, which is what Avalonia's screens on macOS count in.
	/// </summary>
	/// <param name="item">The item in the menu bar.</param>
	/// <param name="workingArea">The screen without the menu bar and the Dock.</param>
	public static PixelPoint PlaceBelow(PixelRect item, PixelRect workingArea, double panelWidth)
	{
		var width = (int)Math.Ceiling(panelWidth);

		var x = item.X + (item.Width - width) / 2;
		x = Math.Min(x, workingArea.Right - (int)Margin - width);
		x = Math.Max(x, workingArea.X + (int)Margin);

		// A menu bar that hides itself is part of the working area; the item's bottom is still its edge
		var y = Math.Max(item.Bottom, workingArea.Y) + (int)MenuBarGap;

		return new PixelPoint(x, y);
	}

	/// <summary>
	/// Turns a rectangle in Cocoa's screen coordinates, which start at the bottom left corner of the
	/// primary screen and grow upwards, into the coordinates Avalonia uses on macOS: from the top left
	/// corner of the primary screen, growing downwards. Both are in points; Avalonia's screens there
	/// have a scaling of 1.
	/// </summary>
	/// <param name="primaryScreenTop">The top edge of the primary screen in Cocoa's coordinates, its height.</param>
	public static PixelRect FromCocoaScreen(double x, double y, double width, double height, double primaryScreenTop)
	{
		return new PixelRect(
			(int)Math.Round(x),
			(int)Math.Round(primaryScreenTop - y - height),
			(int)Math.Round(width),
			(int)Math.Round(height));
	}

	/// <summary>
	/// The top left corner of a flyout of <paramref name="size"/> on a screen. The taskbar lies where
	/// the working area leaves part of the screen out; its tray end is on the right, or at the bottom
	/// of a taskbar standing on the left or right edge. A taskbar that hides itself leaves nothing out,
	/// and then the flyout goes to the bottom right, where the taskbar usually is.
	/// </summary>
	/// <param name="bounds">The screen, in pixels.</param>
	/// <param name="workingArea">The screen without the taskbar, in pixels.</param>
	/// <param name="size">The flyout, in device-independent pixels.</param>
	/// <param name="scaling">The pixels per device-independent pixel on the screen.</param>
	public static PixelPoint Place(PixelRect bounds, PixelRect workingArea, Size size, double scaling)
	{
		var margin = (int)Math.Round(Margin * scaling);
		var width = (int)Math.Ceiling(size.Width * scaling);
		var height = (int)Math.Ceiling(size.Height * scaling);

		var taskbarOnTop = workingArea.Y > bounds.Y;
		var taskbarOnLeft = workingArea.X > bounds.X;

		var x = taskbarOnLeft ? workingArea.X + margin : workingArea.Right - margin - width;
		var y = taskbarOnTop ? workingArea.Y + margin : workingArea.Bottom - margin - height;

		// A flyout taller or wider than the screen keeps its top left corner on it
		return new PixelPoint(Math.Max(x, workingArea.X), Math.Max(y, workingArea.Y));
	}
}
