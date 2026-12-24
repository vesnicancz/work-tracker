using System.Text.Json;

namespace WorkTracker.Avalonia.Models;

/// <summary>
/// What has to be known before the first window and before the DI container exists, so that the
/// window shows up in the right appearance and in the right language. Read directly from settings.json.
/// </summary>
public sealed record EarlySettings(string Appearance, string AccentColor, bool StartMinimized, string Language)
{
	private static readonly EarlySettings Defaults = new(
		AppearanceMode.System,
		AccentColorCatalog.System,
		false,
		LanguageCatalog.SystemLanguage);

	/// <summary>
	/// Never throws: a missing or broken file gives the defaults.
	/// </summary>
	public static EarlySettings Read(string settingsPath)
	{
		try
		{
			if (!File.Exists(settingsPath))
			{
				return Defaults;
			}

			using var stream = File.OpenRead(settingsPath);
			using var doc = JsonDocument.Parse(stream);
			var root = doc.RootElement;

			var appearance = AppearanceMode.Read(root);
			var accentColor = root.TryGetProperty("AccentColor", out var accent) && accent.ValueKind == JsonValueKind.String
				? AccentColorCatalog.Normalize(accent.GetString())
				: Defaults.AccentColor;
			var startMinimized = root.TryGetProperty("StartMinimized", out var s) && s.GetBoolean();
			// ValueKind guard: a non-string Language (hand-edited, or written by another tool) would
			// throw from GetString and drop this whole method into its catch, losing the appearance too.
			var language = root.TryGetProperty("Language", out var lang) && lang.ValueKind == JsonValueKind.String
				? lang.GetString() ?? Defaults.Language
				: Defaults.Language;

			return new EarlySettings(appearance, accentColor, startMinimized, language);
		}
		catch
		{
			return Defaults;
		}
	}
}
