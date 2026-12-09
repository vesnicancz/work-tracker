using Avalonia;

namespace WorkTracker.Avalonia.Services;

/// <summary>
/// Where the flyout of the notification area goes. The system does not tell where the icon is, so
/// the flyout goes to the corner of the screen's working area at the tray end of the taskbar.
/// </summary>
public static class TrayFlyoutPlacement
{
	/// <summary>
	/// The gap between the flyout and the taskbar, and the edge of the screen, in device-independent pixels.
	/// </summary>
	public const double Margin = 12;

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
