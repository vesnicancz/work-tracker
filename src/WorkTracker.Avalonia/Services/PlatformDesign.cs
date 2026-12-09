using Avalonia.Markup.Xaml.Styling;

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
		// Linux has no look of its own: it takes the Windows tokens. Its window frame is its own,
		// though, so it does not take the Windows styles.
		var tokenFolder = Current == DesignPlatform.MacOS ? "MacOS" : "Windows";
		var tokens = new Uri($"{PlatformsPath}{tokenFolder}/Tokens.axaml");
		app.Resources.MergedDictionaries.Add(new ResourceInclude(tokens) { Source = tokens });

		var styles = new Uri($"{PlatformsPath}{Current}/Styles.axaml");
		app.Styles.Add(new StyleInclude(styles) { Source = styles });
	}
}
