using System.Text.Json;

namespace WorkTracker.Avalonia.Models;

/// <summary>
/// Whether the application is light, dark, or follows the operating system. Stored as a string, like
/// the language, so an unknown name in a hand-edited file cannot fail deserialization and take every
/// other setting down with it; it means <see cref="System"/>.
/// </summary>
public static class AppearanceMode
{
	public const string System = "System";
	public const string Light = "Light";
	public const string Dark = "Dark";

	public static readonly IReadOnlyList<string> All = [System, Light, Dark];

	// The light ones among the named themes that settings files written before the appearance mode
	// existed can still hold. Every other name was a dark theme.
	private static readonly string[] LegacyLightThemes = ["Cobalt", "Coral", "Light", "Modern Blue", "Sandstone"];

	public static string Normalize(string? mode) => All.FirstOrDefault(known => known == mode) ?? System;

	/// <summary>
	/// Reads the mode from the root of a settings file. A file from before the mode existed has a
	/// named theme instead, which translates to that theme's brightness, or to
	/// <see cref="System"/> when the theme followed the operating system.
	/// </summary>
	public static string Read(JsonElement settingsRoot)
	{
		if (settingsRoot.TryGetProperty(nameof(ApplicationSettings.Appearance), out var mode))
		{
			return Normalize(mode.ValueKind == JsonValueKind.String ? mode.GetString() : null);
		}

		if (settingsRoot.TryGetProperty("FollowSystemTheme", out var followSystem) && followSystem.ValueKind == JsonValueKind.True)
		{
			return System;
		}

		if (settingsRoot.TryGetProperty("Theme", out var theme) && theme.ValueKind == JsonValueKind.String)
		{
			return LegacyLightThemes.Contains(theme.GetString()) ? Light : Dark;
		}

		return System;
	}
}
