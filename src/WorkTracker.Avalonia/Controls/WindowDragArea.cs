using Avalonia.Controls;
using Avalonia.Input;

namespace WorkTracker.Avalonia.Controls;

/// <summary>
/// A surface the window can be moved by, for the parts of a window that act as its title bar
/// without being <see cref="WindowTitleBar"/>: the toolbar beside the sidebar on macOS. It takes
/// presses only where a platform style gives it a background.
/// </summary>
public class WindowDragArea : Border
{
	protected override void OnPointerPressed(PointerPressedEventArgs e)
	{
		base.OnPointerPressed(e);

		if (e.GetCurrentPoint(this).Properties.IsLeftButtonPressed && TopLevel.GetTopLevel(this) is Window window)
		{
			window.BeginMoveDrag(e);
		}
	}
}
