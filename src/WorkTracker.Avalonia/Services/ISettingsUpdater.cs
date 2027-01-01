using WorkTracker.Avalonia.Models;

namespace WorkTracker.Avalonia.Services;

/// <summary>
/// Changes the settings the user sets, for the Settings window and for the remote controllers alike.
/// </summary>
public interface ISettingsUpdater
{
	/// <summary>
	/// Makes <paramref name="change"/> on the stored settings, saves them and carries out what follows
	/// from it: changed favorites show in the tray menu, changed ticket rules drop the cached suggestions.
	/// Calls are applied one after another.
	/// </summary>
	Task UpdateSettingsAsync(Action<ApplicationSettings> change, CancellationToken cancellationToken);
}
