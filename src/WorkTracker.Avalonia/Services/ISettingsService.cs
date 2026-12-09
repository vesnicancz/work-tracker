using WorkTracker.Avalonia.Models;

namespace WorkTracker.Avalonia.Services;

/// <summary>
/// Service for managing application settings
/// </summary>
public interface ISettingsService
{
	/// <summary>
	/// Makes <paramref name="change"/> on a copy of the current settings and saves it. Updates run one
	/// after another, each on the result of the one before.
	/// </summary>
	/// <returns>The settings as saved, now the current ones</returns>
	Task<ApplicationSettings> UpdateSettingsAsync(Action<ApplicationSettings> change, CancellationToken cancellationToken);

	/// <summary>
	/// Get current settings
	/// </summary>
	ApplicationSettings Settings { get; }

	/// <summary>
	/// Raised after the settings were saved. May come from any thread.
	/// </summary>
	event EventHandler? SettingsChanged;
}
