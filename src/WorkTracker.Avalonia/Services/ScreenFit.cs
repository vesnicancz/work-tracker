using Avalonia;
using Avalonia.Controls;

namespace WorkTracker.Avalonia.Services;

/// <summary>
/// Keeps a window within the working area of its screen. A window of a fixed size is taller than a
/// small screen at a large scaling (1920 by 1080 at 150 % leaves about 670 points above the
/// taskbar), so it would reach under the taskbar or past the edge.
/// </summary>
public static class ScreenFit
{
	/// <summary>
	/// Caps the window's size at the working area of its screen, less the frame the system draws
	/// around it, and moves it back inside the area where it reaches out. Call it once the window is
	/// open, when its screen and its frame are known.
	/// </summary>
	public static void KeepWithinWorkingArea(Window window)
	{
		if (window.Screens.ScreenFromWindow(window) is not { } screen)
		{
			return;
		}

		var client = window.ClientSize;
		var frame = window.FrameSize is { } frameSize
			? new Size(Math.Max(0, frameSize.Width - client.Width), Math.Max(0, frameSize.Height - client.Height))
			: default;
		var max = MaxClientSize(screen.WorkingArea, screen.Scaling, frame, new Size(window.MinWidth, window.MinHeight));
		window.MaxWidth = Math.Min(window.MaxWidth, max.Width);
		window.MaxHeight = Math.Min(window.MaxHeight, max.Height);

		var size = PixelSize.FromSize(
			new Size(Math.Min(client.Width, window.MaxWidth) + frame.Width, Math.Min(client.Height, window.MaxHeight) + frame.Height),
			screen.Scaling);
		window.Position = Place(window.Position, size, screen.WorkingArea);
	}

	/// <summary>
	/// The largest client size, in device-independent pixels, whose window with its
	/// <paramref name="frame"/> fits the <paramref name="workingArea"/>; never below the window's
	/// minimum.
	/// </summary>
	public static Size MaxClientSize(PixelRect workingArea, double scaling, Size frame, Size minimum) => new(
		Math.Max(minimum.Width, workingArea.Width / scaling - frame.Width),
		Math.Max(minimum.Height, workingArea.Height / scaling - frame.Height));

	/// <summary>
	/// Where a window of <paramref name="size"/> at <paramref name="position"/> goes: where it is if
	/// it lies inside the <paramref name="workingArea"/>, otherwise centred in the area along each
	/// direction it reaches out in, or at the area's start when it is larger.
	/// </summary>
	public static PixelPoint Place(PixelPoint position, PixelSize size, PixelRect workingArea)
	{
		var x = position.X < workingArea.X || position.X + size.Width > workingArea.Right
			? workingArea.X + Math.Max(0, (workingArea.Width - size.Width) / 2)
			: position.X;
		var y = position.Y < workingArea.Y || position.Y + size.Height > workingArea.Bottom
			? workingArea.Y + Math.Max(0, (workingArea.Height - size.Height) / 2)
			: position.Y;
		return new PixelPoint(x, y);
	}
}
