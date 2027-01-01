using WorkTracker.Avalonia.Models;

namespace WorkTracker.Avalonia.Orchestrators;

/// <summary>
/// What the Settings window does to the application. There is no Save for the whole window: a change
/// is stored and takes effect when it is made, a plugin's when the user applies it.
/// </summary>
public interface ISettingsOrchestrator
{
	List<PluginSettingsEntry> LoadPlugins();

	/// <summary>
	/// Makes <paramref name="change"/> on the stored settings, saves them and carries out what follows
	/// from it (the favorites in the tray menu, the tickets of the suggestions). Calls are applied one
	/// after another.
	/// </summary>
	Task UpdateSettingsAsync(Action<ApplicationSettings> change, CancellationToken cancellationToken);

	/// <summary>
	/// Whether a plugin that suggests work runs. Only then do the ticket rules have anything to work on.
	/// </summary>
	bool HasSuggestionPlugins { get; }

	/// <summary>
	/// Stores whether the application starts with the system and registers or unregisters it there.
	/// Not a plain setting: what the window shows is the system's state, which can differ from the stored one.
	/// </summary>
	Task SetAutostartAsync(bool enabled, CancellationToken cancellationToken);

	/// <summary>
	/// Saves whether one plugin is enabled and its configuration, and starts, restarts or stops it.
	/// An enabled plugin is validated first.
	/// </summary>
	/// <returns>One line per problem in the configuration; nothing was saved then. Empty on success.</returns>
	Task<IReadOnlyList<string>> ApplyPluginAsync(PluginSettingsEntry plugin, CancellationToken cancellationToken);

	/// <summary>
	/// Tries the configuration as edited on an instance of its own, so the running plugin is not touched.
	/// </summary>
	/// <param name="progress">What the plugin is doing meanwhile, such as the code to sign in with.</param>
	Task<ConnectionTestResult> TestConnectionAsync(PluginSettingsEntry plugin, IProgress<string>? progress, CancellationToken cancellationToken);
}
