using WorkTracker.Plugin.Abstractions;

namespace WorkTracker.Avalonia.Orchestrators;

/// <summary>
/// Represents a group of suggestions from a single plugin
/// </summary>
public class SuggestionGroup
{
	public required string PluginId { get; init; }
	public required string PluginName { get; init; }
	public bool SupportsSearch { get; init; }
	public required IReadOnlyList<WorkSuggestion> Items { get; init; }
	public string? Error { get; init; }

	/// <summary>
	/// Logical icon name from plugin metadata, as the icon control of the views knows it.
	/// </summary>
	public string? IconHint { get; init; }
}
