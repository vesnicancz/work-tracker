using Avalonia;
using Avalonia.Controls;

namespace WorkTracker.Avalonia.Controls;

/// <summary>
/// The strip at the top of a window whose client area extends under the native title bar: the
/// window's title, and the place to grab the window by (its element role makes the system treat
/// it as the title bar). The caption buttons are the system's own.
/// Where the desktop environment draws the title bar itself (Linux), the platform styles hide it.
/// </summary>
public partial class WindowTitleBar : UserControl
{
	public static readonly StyledProperty<string?> TitleProperty =
		AvaloniaProperty.Register<WindowTitleBar, string?>(nameof(Title));

	public static readonly StyledProperty<bool> ShowIconProperty =
		AvaloniaProperty.Register<WindowTitleBar, bool>(nameof(ShowIcon));

	public WindowTitleBar()
	{
		InitializeComponent();
	}

	public string? Title
	{
		get => GetValue(TitleProperty);
		set => SetValue(TitleProperty, value);
	}

	/// <summary>
	/// Shows the application icon before the title.
	/// </summary>
	public bool ShowIcon
	{
		get => GetValue(ShowIconProperty);
		set => SetValue(ShowIconProperty, value);
	}
}
