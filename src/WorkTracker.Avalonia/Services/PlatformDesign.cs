using Avalonia.Controls;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Media;

namespace WorkTracker.Avalonia.Services;

/// <summary>
/// The looks the application has. Each is a folder in <c>Resources/Platforms</c>.
/// </summary>
public enum DesignPlatform
{
	Windows,
	MacOS,
	Linux
}

/// <summary>
/// Loads the look of the platform the application runs on: its design tokens (colors, fonts,
/// metrics) and its styles. The views are shared and only refer to tokens, so this choice is what
/// makes the application look native on each system.
/// </summary>
public static class PlatformDesign
{
	private const string PlatformsPath = "avares://WorkTracker.Avalonia/Resources/Platforms/";

	public static DesignPlatform Current { get; } =
		OperatingSystem.IsMacOS() ? DesignPlatform.MacOS
		: OperatingSystem.IsWindows() ? DesignPlatform.Windows
		: DesignPlatform.Linux;

	public static void Load(global::Avalonia.Application app)
	{
		// Linux has no look of its own: it takes the Windows tokens and styles, and then its own
		// styles, which only change the window frame.
		var look = Current == DesignPlatform.MacOS ? "MacOS" : "Windows";
		var tokens = new Uri($"{PlatformsPath}{look}/Tokens.axaml");
		app.Resources.MergedDictionaries.Add(new ResourceInclude(tokens) { Source = tokens });

		AddStyles(app, look);
		if (Current == DesignPlatform.Linux)
		{
			AddStyles(app, "Linux");
		}

		if (Current == DesignPlatform.MacOS)
		{
			// Subpixel rendering goes through the system's font smoothing there, which thickens every
			// stroke: text looks a weight heavier, and the thin lines of the icon font with it.
			// A style can't set this, so every window and popup gets it as it loads.
			Control.LoadedEvent.AddClassHandler<TopLevel>((topLevel, _) =>
				TextOptions.SetTextRenderingMode(topLevel, TextRenderingMode.Antialias));
		}
	}

	private static void AddStyles(global::Avalonia.Application app, string folder)
	{
		var styles = new Uri($"{PlatformsPath}{folder}/Styles.axaml");
		app.Styles.Add(new StyleInclude(styles) { Source = styles });
	}
}
