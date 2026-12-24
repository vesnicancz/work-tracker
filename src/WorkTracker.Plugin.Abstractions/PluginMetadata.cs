namespace WorkTracker.Plugin.Abstractions;

/// <summary>
/// Plugin metadata containing information about the plugin
/// </summary>
public class PluginMetadata
{
	/// <summary>
	/// Unique identifier for the plugin
	/// </summary>
	public required string Id { get; init; }

	/// <summary>
	/// Display name of the plugin
	/// </summary>
	public required string Name { get; init; }

	/// <summary>
	/// Plugin version
	/// </summary>
	public required Version Version { get; init; }

	/// <summary>
	/// Plugin author
	/// </summary>
	public required string Author { get; init; }

	/// <summary>
	/// Plugin description
	/// </summary>
	public string? Description { get; init; }

	/// <summary>
	/// Plugin website or repository URL
	/// </summary>
	public string? Website { get; init; }

	/// <summary>
	/// Icon name hint for UI display: a logical icon name of the GUI (e.g. "calendar", "lightbulb",
	/// "bot"). An unknown name shows the default icon.
	/// </summary>
	public string? IconName { get; init; }

	/// <summary>
	/// Color of the tile the GUI draws the icon on, as "#RRGGBB" (or "#RGB"). The icon is white, so
	/// the color should be dark enough for it. A missing or unreadable value gives a grey tile.
	/// </summary>
	public string? IconColor { get; init; }

	/// <summary>
	/// Plugin tags/categories
	/// </summary>
	public IReadOnlyList<string> Tags { get; init; } = [];
}
