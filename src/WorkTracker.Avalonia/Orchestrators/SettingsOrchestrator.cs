using Microsoft.Extensions.Logging;
using WorkTracker.Application.Plugins;
using WorkTracker.Application.Services;
using WorkTracker.Plugin.Abstractions;
using WorkTracker.Avalonia.Models;
using WorkTracker.Avalonia.Services;

namespace WorkTracker.Avalonia.Orchestrators;

public class SettingsOrchestrator : ISettingsOrchestrator
{
	private readonly ISettingsService _settingsService;
	private readonly IPluginManager _pluginManager;
	private readonly ISecureStorage _secureStorage;
	private readonly IPluginConfigurationSource _configurationSource;
	private readonly IAutostartManager _autostartManager;
	private readonly ITrayIconService _trayIconService;
	private readonly IRemoteControlCoordinator _remoteControlCoordinator;
	private readonly IWorkSuggestionCache _suggestionCache;
	private readonly IActionFeedbackService _actionFeedback;
	private readonly ILocalizationService _localization;
	private readonly ILogger<SettingsOrchestrator> _logger;

	public SettingsOrchestrator(
		ISettingsService settingsService,
		IPluginManager pluginManager,
		ISecureStorage secureStorage,
		IPluginConfigurationSource configurationSource,
		IAutostartManager autostartManager,
		ITrayIconService trayIconService,
		IRemoteControlCoordinator remoteControlCoordinator,
		IWorkSuggestionCache suggestionCache,
		IActionFeedbackService actionFeedback,
		ILocalizationService localization,
		ILogger<SettingsOrchestrator> logger)
	{
		_remoteControlCoordinator = remoteControlCoordinator;
		_suggestionCache = suggestionCache;
		_actionFeedback = actionFeedback;
		_localization = localization;
		_settingsService = settingsService;
		_pluginManager = pluginManager;
		_secureStorage = secureStorage;
		_configurationSource = configurationSource;
		_autostartManager = autostartManager;
		_trayIconService = trayIconService;
		_logger = logger;
	}

	public List<PluginSettingsEntry> LoadPlugins()
	{
		var settings = _settingsService.Settings;
		var configurations = _configurationSource.Resolve(settings.PluginConfigurations);

		return _pluginManager.LoadedPlugins.Values
			.OrderBy(p => p.Metadata.Name)
			.Select(plugin => new PluginSettingsEntry(
				plugin,
				// Disabled by default — user must explicitly enable in Settings
				settings.EnabledPlugins.GetValueOrDefault(plugin.Metadata.Id),
				configurations.GetValueOrDefault(plugin.Metadata.Id) ?? []))
			.ToList();
	}

	public async Task UpdateSettingsAsync(Action<ApplicationSettings> change, CancellationToken cancellationToken)
	{
		var favoritesReplaced = false;
		var ticketRulesReplaced = false;

		await _settingsService.UpdateSettingsAsync(
			stored =>
			{
				var favorites = stored.FavoriteWorkItems;
				var ticketRules = stored.TicketRules;
				change(stored);
				favoritesReplaced = !ReferenceEquals(favorites, stored.FavoriteWorkItems);
				ticketRulesReplaced = !ReferenceEquals(ticketRules, stored.TicketRules);
				stored.Appearance = AppearanceMode.Normalize(stored.Appearance);
				stored.AccentColor = AccentColorCatalog.Normalize(stored.AccentColor);
				// Normalize on the way in so only a valid code is ever written back to disk.
				stored.Language = LanguageCatalog.Normalize(stored.Language);
			},
			cancellationToken);

		if (favoritesReplaced)
		{
			_trayIconService.RefreshFavoritesMenu();
		}

		if (ticketRulesReplaced)
		{
			// What is cached got its tickets from the rules as they were before
			_suggestionCache.Invalidate();
		}
	}

	public bool HasSuggestionPlugins => _pluginManager.WorkSuggestionPlugins.Any();

	public async Task SetAutostartAsync(bool enabled, CancellationToken cancellationToken)
	{
		await UpdateSettingsAsync(settings => settings.StartWithWindows = enabled, cancellationToken);
		_autostartManager.SetAutostart(enabled);
	}

	public async Task<IReadOnlyList<string>> ApplyPluginAsync(PluginSettingsEntry plugin, CancellationToken cancellationToken)
	{
		var pluginId = plugin.Plugin.Metadata.Id;

		// Only an enabled plugin: a disabled one is never initialized, so a half-filled
		// configuration can be kept on it.
		if (plugin.IsEnabled)
		{
			var validation = await plugin.Plugin.ValidateConfigurationAsync(new Dictionary<string, string>(plugin.Configuration), cancellationToken);
			if (!validation.IsValid)
			{
				return validation.Errors.ToList();
			}
		}

		// The other plugins come along from the stored settings, decrypted; SettingsService puts the
		// protected form back for every value that did not change.
		try
		{
			await _settingsService.UpdateSettingsAsync(
				stored =>
				{
					var configuration = new Dictionary<string, string>(plugin.Configuration);
					ProtectSensitiveFields(plugin.Plugin, configuration);
					stored.PluginConfigurations[pluginId] = configuration;
					stored.EnabledPlugins[pluginId] = plugin.IsEnabled;
				},
				cancellationToken);
		}
		catch
		{
			RestoreStoredSecrets(plugin.Plugin);
			throw;
		}

		// The settings as they are now, not as this call saved them: when two plugins are applied at
		// once, whichever gets here last must not start the plugins from the older of the two saves.
		var settings = _settingsService.Settings;
		_pluginManager.SetEnabledPlugins(settings.EnabledPlugins.Where(pair => pair.Value).Select(pair => pair.Key));

		// Starts or restarts this plugin; the others keep their configuration and are left alone
		var failedPlugins = await _pluginManager.InitializePluginsAsync(_configurationSource.Resolve(settings.PluginConfigurations), cancellationToken);
		await _actionFeedback.ReportPluginFailuresAsync(_localization, failedPlugins, cancellationToken);

		// What is cached came from the plugins as they were before
		_suggestionCache.Invalidate();

		// Connect a remote control plugin that was just enabled, disconnect one just disabled
		await _remoteControlCoordinator.SyncAsync(cancellationToken);

		_logger.LogInformation("Settings of plugin {PluginId} applied", pluginId);
		return [];
	}

	public async Task<ConnectionTestResult> TestConnectionAsync(PluginSettingsEntry plugin, IProgress<string>? progress, CancellationToken cancellationToken)
	{
		if (plugin.Plugin is not ITestablePlugin)
		{
			return ConnectionTestResult.Failure("Test connection not available for this plugin type");
		}

		_logger.LogInformation("Testing connection for plugin {PluginId}", plugin.Plugin.Metadata.Id);

		// Initialization below fails on an invalid configuration too, but only says that it failed.
		// Checking first lets the result name the field that is wrong.
		var validation = await plugin.Plugin.ValidateConfigurationAsync(new Dictionary<string, string>(plugin.Configuration), cancellationToken);
		if (!validation.IsValid)
		{
			return ConnectionTestResult.Failure(string.Join(Environment.NewLine, validation.Errors));
		}

		var tempConfig = new Dictionary<string, string>(plugin.Configuration);

		// A status indicator drives a device that only one instance can hold. It goes dark for the test
		// and comes back on its saved configuration, in the phase of a running Pomodoro.
		await using var suspended = plugin.Plugin is IStatusIndicatorPlugin
			? await _pluginManager.SuspendPluginAsync(plugin.Plugin.Metadata.Id, cancellationToken)
			: null;

		// The test runs on its own instance. The unsaved values never reach the running plugin, and an
		// upload that is under way can't end up on an account that was only being tried.
		IPlugin detached;
		try
		{
			detached = _pluginManager.CreateDetachedInstance(plugin.Plugin);
		}
		catch (Exception ex)
		{
			_logger.LogWarning(ex, "Could not create an instance of plugin {PluginId} for a connection test", plugin.Plugin.Metadata.Id);
			return ConnectionTestResult.Failure(ex.Message);
		}

		try
		{
			return await InitializeAndTestAsync(detached, tempConfig, progress, cancellationToken);
		}
		finally
		{
			await ShutDownDetachedAsync(detached);
		}
	}

	private async Task<ConnectionTestResult> InitializeAndTestAsync(IPlugin instance, Dictionary<string, string> configuration, IProgress<string>? progress, CancellationToken cancellationToken)
	{
		bool initialized;
		try
		{
			initialized = await instance.InitializeAsync(configuration, cancellationToken);
		}
		catch (Exception ex)
		{
			_logger.LogWarning(ex, "Initialization failed for plugin {PluginId} during connection test", instance.Metadata.Id);
			return ConnectionTestResult.Failure(ex.Message);
		}

		if (!initialized)
		{
			_logger.LogWarning("Initialization failed for plugin {PluginId} during connection test", instance.Metadata.Id);
			return ConnectionTestResult.Failure(_localization["PluginTestInitializationFailed"]);
		}

		var result = await ((ITestablePlugin)instance).TestConnectionAsync(progress, cancellationToken);

		if (result.IsSuccess)
		{
			_logger.LogInformation("Connection test successful for {PluginId}", instance.Metadata.Id);

			// The test can be what signed the user in, and a cached "not signed in" would outlive it
			_suggestionCache.Invalidate();

			return ConnectionTestResult.Success;
		}

		_logger.LogWarning("Connection test failed for {PluginId}: {Error}", instance.Metadata.Id, result.Error);
		return ConnectionTestResult.Failure(result.Error ?? string.Empty);
	}

	/// <summary>
	/// Runs in a finally block, so a failure is logged and must not replace the test's result.
	/// </summary>
	private async Task ShutDownDetachedAsync(IPlugin plugin)
	{
		try
		{
			await plugin.ShutdownAsync();
		}
		catch (Exception ex)
		{
			_logger.LogWarning(ex, "Failed to shut down the instance of plugin {PluginId} used for a connection test", plugin.Metadata.Id);
		}
	}

	/// <summary>
	/// The secrets go to the credential store before the settings file is written, and the file only
	/// names them. When the file can't be written, the store gets back the secrets of the settings
	/// still in use, so a restart doesn't run the plugin with values that were never saved.
	/// </summary>
	private void RestoreStoredSecrets(IPluginDescriptor plugin)
	{
		try
		{
			var stored = _settingsService.Settings.PluginConfigurations.GetValueOrDefault(plugin.Metadata.Id) ?? [];
			ProtectSensitiveFields(plugin, new Dictionary<string, string>(stored));
		}
		catch (Exception ex)
		{
			_logger.LogError(ex, "Could not restore the stored secrets of plugin {PluginId}", plugin.Metadata.Id);
		}
	}

	private void ProtectSensitiveFields(IPluginDescriptor plugin, Dictionary<string, string> config)
	{
		var pluginId = plugin.Metadata.Id;
		var passwordKeys = plugin.GetConfigurationFields()
			.Where(f => f.Type == PluginConfigurationFieldType.Password)
			.Select(f => f.Key)
			.ToHashSet();

		foreach (var key in passwordKeys)
		{
			if (config.TryGetValue(key, out var value) && !string.IsNullOrEmpty(value))
			{
				config[key] = _secureStorage.Protect(value, pluginId, key);
			}
			else
			{
				_secureStorage.Remove(pluginId, key);
			}
		}
	}
}
