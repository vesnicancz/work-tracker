using System.Collections.ObjectModel;
using System.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using WorkTracker.Avalonia.Orchestrators;
using WorkTracker.Avalonia.Services;

namespace WorkTracker.Avalonia.ViewModels;

/// <summary>
/// The Plugins tab of the Settings window. Enabling or disabling a plugin applies its card at once;
/// edited fields wait for Apply, because every change of configuration restarts the plugin.
/// </summary>
public class PluginSettingsViewModel : ViewModelBase
{
	private readonly ISettingsOrchestrator _orchestrator;
	private readonly ILocalizationService _localization;
	private readonly ILogger _logger;
	private PluginViewModel? _selectedItem;
	private string? _testConnectionResult;
	private bool _isTestingConnection;
	private bool _revertingSwitch;
	private readonly List<Task> _applying = [];

	public PluginSettingsViewModel(ISettingsOrchestrator orchestrator, ILocalizationService localization, ILogger logger)
	{
		_orchestrator = orchestrator;
		_localization = localization;
		_logger = logger;

		ApplyCommand = new AsyncRelayCommand(ApplySelectedAsync, () => SelectedItem is { HasPendingChanges: true });

		TestConnectionCommand = new AsyncRelayCommand(TestConnectionAsync, () => SelectedItem != null && !IsTestingConnection);

		try
		{
			foreach (var entry in _orchestrator.LoadPlugins())
			{
				var plugin = new PluginViewModel(entry.Plugin) { IsEnabled = entry.IsEnabled };
				plugin.ApplyConfiguration(entry.Configuration);
				plugin.MarkApplied(plugin.ToEntry());
				plugin.PropertyChanged += OnPluginPropertyChanged;
				Items.Add(plugin);
			}

			if (Items.Any())
			{
				SelectedItem = Items.First();
			}
		}
		catch (Exception ex)
		{
			_logger.LogError(ex, "Failed to load plugins in SettingsViewModel");
		}
	}

	public ObservableCollection<PluginViewModel> Items { get; } = new();

	public bool HasPlugins => Items.Count > 0;

	public bool HasEnabledRemoteControlPlugin => Items.Any(p => p.IsRemoteControl && p.IsEnabled);

	public PluginViewModel? SelectedItem
	{
		get => _selectedItem;
		set
		{
			if (SetProperty(ref _selectedItem, value))
			{
				TestConnectionResult = null;
				TestConnectionCommand.NotifyCanExecuteChanged();
				ApplyCommand.NotifyCanExecuteChanged();
			}
		}
	}

	public string? TestConnectionResult
	{
		get => _testConnectionResult;
		set => SetProperty(ref _testConnectionResult, value);
	}

	public bool IsTestingConnection
	{
		get => _isTestingConnection;
		set
		{
			if (SetProperty(ref _isTestingConnection, value))
			{
				TestConnectionCommand.NotifyCanExecuteChanged();
			}
		}
	}

	public IAsyncRelayCommand TestConnectionCommand { get; }

	/// <summary>
	/// Stores the selected plugin's card and starts, restarts or stops the plugin.
	/// </summary>
	public IAsyncRelayCommand ApplyCommand { get; }

	private void OnPluginPropertyChanged(object? sender, PropertyChangedEventArgs e)
	{
		if (sender is not PluginViewModel plugin)
		{
			return;
		}

		if (e.PropertyName == nameof(PluginViewModel.IsEnabled))
		{
			OnPropertyChanged(nameof(HasEnabledRemoteControlPlugin));
			if (!_revertingSwitch)
			{
				_ = ApplyAsync(plugin, switched: true);
			}
		}
		else if (e.PropertyName == nameof(PluginViewModel.HasPendingChanges) && plugin == SelectedItem)
		{
			ApplyCommand.NotifyCanExecuteChanged();
		}
	}

	private Task ApplySelectedAsync()
	{
		return SelectedItem is { } plugin ? ApplyAsync(plugin, switched: false) : Task.CompletedTask;
	}

	/// <summary>
	/// Completes when no plugin is being applied any more. Closing the window does not wait for it.
	/// </summary>
	public async Task WhenAppliedAsync()
	{
		while (_applying.Count > 0)
		{
			await Task.WhenAll(_applying.ToList());
		}
	}

	private async Task ApplyAsync(PluginViewModel plugin, bool switched)
	{
		var applying = ApplyCoreAsync(plugin, switched);
		_applying.Add(applying);
		try
		{
			await applying;
		}
		finally
		{
			_applying.Remove(applying);
		}
	}

	private async Task ApplyCoreAsync(PluginViewModel plugin, bool switched)
	{
		// What is sent, not what the card holds once the call returns: the user can keep editing meanwhile
		var entry = plugin.ToEntry();

		try
		{
			var errors = await _orchestrator.ApplyPluginAsync(entry, CancellationToken.None);
			if (errors.Count == 0)
			{
				plugin.MarkApplied(entry);
			}
			else
			{
				plugin.ApplyError = _localization.GetFormattedString("PluginConfigurationInvalid", string.Join(Environment.NewLine, errors));
				RevertSwitch(plugin, entry, switched);
			}
		}
		catch (Exception ex)
		{
			_logger.LogError(ex, "Failed to apply the settings of plugin {PluginId}", plugin.Plugin.Metadata.Id);
			plugin.ApplyError = _localization.GetFormattedString("SettingsSaveFailed", ex.Message);
			RevertSwitch(plugin, entry, switched);
		}
	}

	/// <summary>
	/// The switch shows whether the plugin is enabled, so one that could not be applied goes back.
	/// The fields keep what the user typed.
	/// </summary>
	private void RevertSwitch(PluginViewModel plugin, PluginSettingsEntry entry, bool switched)
	{
		if (!switched || plugin.IsEnabled != entry.IsEnabled)
		{
			return;
		}

		_revertingSwitch = true;
		try
		{
			plugin.IsEnabled = !entry.IsEnabled;
		}
		finally
		{
			_revertingSwitch = false;
		}
	}

	private async Task TestConnectionAsync()
	{
		if (SelectedItem is not { } plugin)
		{
			return;
		}

		var pluginId = plugin.Plugin.Metadata.Id;
		IsTestingConnection = true;
		TestConnectionResult = null;

		try
		{
			var progress = new Progress<string>(message => ShowTestConnectionResult(plugin, message));
			ShowTestConnectionResult(plugin, await _orchestrator.TestConnectionAsync(plugin.ToEntry(), progress, CancellationToken.None));
		}
		catch (Exception ex)
		{
			ShowTestConnectionResult(plugin, $"✗ Error: {ex.Message}");
			_logger.LogError(ex, "Error testing connection for {PluginId}", pluginId);
		}
		finally
		{
			IsTestingConnection = false;
		}
	}

	/// <summary>
	/// The result is shown on the selected card, so a test of a plugin that is no longer selected
	/// shows nothing.
	/// </summary>
	private void ShowTestConnectionResult(PluginViewModel plugin, string? result)
	{
		if (plugin == SelectedItem)
		{
			TestConnectionResult = result;
		}
	}
}
