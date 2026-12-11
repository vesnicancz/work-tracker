using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using WorkTracker.Avalonia.Orchestrators;
using WorkTracker.Plugin.Abstractions;

namespace WorkTracker.Avalonia.ViewModels;

/// <summary>
/// ViewModel for a plugin configuration
/// </summary>
public class PluginViewModel : ObservableObject
{
	private bool _isEnabled;
	private IReadOnlyList<PluginConnectionDetail> _connectionDetails = [];
	private IReadOnlyList<ConnectionDetailViewModel> _connectionDetailRows = [];
	private PluginSettingsEntry? _applied;
	private string? _applyError;

	public IPluginDescriptor Plugin { get; }
	public Dictionary<string, string> Configuration { get; } = new();
	public ObservableCollection<ConfigurationFieldViewModel> ConfigurationFields { get; } = new();

	public PluginViewModel(IPluginDescriptor plugin)
	{
		Plugin = plugin;

		// Initialize configuration with default values and create field view models
		foreach (var field in plugin.GetConfigurationFields())
		{
			if (!string.IsNullOrEmpty(field.DefaultValue))
			{
				Configuration[field.Key] = field.DefaultValue;
			}

			ConfigurationFields.Add(new ConfigurationFieldViewModel(field, this));
		}

		RefreshConnectionDetails();
	}

	/// <summary>
	/// Puts stored values over the defaults. A key without a field stays in the configuration, so saving
	/// doesn't drop it.
	/// </summary>
	public void ApplyConfiguration(IReadOnlyDictionary<string, string> configuration)
	{
		foreach (var (key, value) in configuration)
		{
			Configuration[key] = value;
		}

		foreach (var field in ConfigurationFields)
		{
			field.RefreshValue();
		}

		RefreshConnectionDetails();
	}

	/// <summary>
	/// Called by a field after its value changed.
	/// </summary>
	public void OnConfigurationEdited()
	{
		RefreshConnectionDetails();
		OnPropertyChanged(nameof(HasPendingChanges));
	}

	/// <summary>
	/// Records what is stored and running: the state loaded, or the one just applied.
	/// </summary>
	public void MarkApplied(PluginSettingsEntry entry)
	{
		_applied = entry;
		ApplyError = null;
		foreach (var field in ConfigurationFields)
		{
			field.MarkApplied(entry.Configuration);
		}

		OnPropertyChanged(nameof(HasPendingChanges));
	}

	/// <summary>
	/// The card differs from what is stored. Leaving the window drops the difference.
	/// </summary>
	public bool HasPendingChanges =>
		_applied is null
		|| _applied.IsEnabled != IsEnabled
		|| _applied.Configuration.Count != Configuration.Count
		|| _applied.Configuration.Any(pair => !Configuration.TryGetValue(pair.Key, out var value) || value != pair.Value);

	/// <summary>
	/// Why the last attempt to apply the card was refused or failed.
	/// </summary>
	public string? ApplyError
	{
		get => _applyError;
		set
		{
			if (SetProperty(ref _applyError, value))
			{
				OnPropertyChanged(nameof(HasApplyError));
			}
		}
	}

	public bool HasApplyError => !string.IsNullOrEmpty(_applyError);

	public void RefreshConnectionDetails()
	{
		if (Plugin is IConnectionDetailsProvider provider)
		{
			ConnectionDetails = provider.GetConnectionDetails(Configuration);
		}
	}

	/// <summary>
	/// What to enter in the program that connects to the plugin, for the configuration as edited.
	/// </summary>
	public IReadOnlyList<PluginConnectionDetail> ConnectionDetails
	{
		get => _connectionDetails;
		private set
		{
			if (!_connectionDetails.SequenceEqual(value))
			{
				_connectionDetails = value;
				_connectionDetailRows = value.Select(detail => new ConnectionDetailViewModel(detail)).ToList();
				OnPropertyChanged();
				OnPropertyChanged(nameof(ConnectionDetailRows));
				OnPropertyChanged(nameof(HasConnectionDetails));
				OnPropertyChanged(nameof(HasSecretConnectionDetail));
			}
		}
	}

	/// <summary>
	/// <see cref="ConnectionDetails"/> as rows with a copy button each.
	/// </summary>
	public IReadOnlyList<ConnectionDetailViewModel> ConnectionDetailRows => _connectionDetailRows;

	public bool HasConnectionDetails => ConnectionDetails.Count > 0;

	public bool HasSecretConnectionDetail => ConnectionDetails.Any(detail => detail.IsSecret);

	public PluginSettingsEntry ToEntry() => new(Plugin, IsEnabled, new Dictionary<string, string>(Configuration));

	/// <summary>
	/// The plugin turned off with the configuration that is stored, so the edited fields stay pending.
	/// </summary>
	public PluginSettingsEntry ToDisabledEntry() => new(Plugin, false, new Dictionary<string, string>(_applied?.Configuration ?? Configuration));

	public string Name => Plugin.Metadata.Name;
	public string Description => Plugin.Metadata.Description ?? string.Empty;
	public string Version => Plugin.Metadata.Version.ToString();
	public string Author => Plugin.Metadata.Author;
	public string? IconName => Plugin.Metadata.IconName;
	public string? IconColor => Plugin.Metadata.IconColor;
	public PluginKind Kind => PluginKinds.Of(Plugin);
	public bool SupportsTestConnection => Plugin is ITestablePlugin;
	public bool IsRemoteControl => Plugin is IRemoteControlPlugin;

	public bool IsEnabled
	{
		get => _isEnabled;
		set
		{
			if (SetProperty(ref _isEnabled, value))
			{
				OnPropertyChanged(nameof(HasPendingChanges));
			}
		}
	}
}
