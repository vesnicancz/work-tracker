using WorkTracker.Avalonia.Models;

namespace WorkTracker.Avalonia.Services;

/// <summary>
/// Service for managing application settings
/// </summary>
public interface ISettingsService
{
	/// <summary>
	/// Save settings to storage asynchronously
	/// </summary>
	Task SaveSettingsAsync(ApplicationSettings settings, CancellationToken cancellationToken = default);

	/// <summary>
	/// Get current settings
	/// </summary>
	ApplicationSettings Settings { get; }

	/// <summary>
	/// Raised after the settings were saved. May come from any thread.
	/// </summary>
	event EventHandler? SettingsChanged;
}
