using System.Collections.ObjectModel;
using System.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using WorkTracker.Avalonia.Orchestrators;
using WorkTracker.Avalonia.Services;

namespace WorkTracker.Avalonia.ViewModels;

public enum ConnectionTestState
{
	None,
	Testing,
	Succeeded,
	Failed
}

/// <summary>
/// The Plugins tab of the Settings window. Enabling a plugin applies it at once with the fields as
/// they are, because that is what it starts with; disabling it stores only that. Otherwise edited
/// fields wait for Apply, because every change of configuration restarts the plugin.
/// </summary>
/// <remarks>
/// The selected plugin is the one whose detail shows, and the one Test connection and Apply act on.
/// On macOS the detail is always beside the list; on Windows it is a page of its own that
/// <see cref="IsDetailOpen"/> says is open.
/// </remarks>
public class PluginSettingsViewModel : ViewModelBase
{
	private readonly ISettingsOrchestrator _orchestrator;
	private readonly ILocalizationService _localization;
	private readonly ClipboardCopy _clipboard;
	private readonly ILogger _logger;
	private PluginViewModel? _selectedItem;
	private bool _isDetailOpen;
	private ConnectionTestState _testState;
	private string? _testMessage;
	private PluginViewModel? _testedPlugin;
	private string? _testProgress;
	private bool _revertingSwitch;
	private readonly List<Task> _applying = [];
	private Task _lastApply = Task.CompletedTask;

	public PluginSettingsViewModel(ISettingsOrchestrator orchestrator, ILocalizationService localization, ClipboardCopy clipboard, ILogger logger)
	{
		_orchestrator = orchestrator;
		_localization = localization;
		_clipboard = clipboard;
		_logger = logger;

		ApplyCommand = new AsyncRelayCommand(ApplySelectedAsync, () => SelectedItem is { HasPendingChanges: true });
		TestConnectionCommand = new AsyncRelayCommand(TestConnectionAsync, () => SelectedItem is { SupportsTestConnection: true });
		OpenDetailCommand = new RelayCommand<PluginViewModel>(OpenDetail);
		CloseDetailCommand = new RelayCommand(() => CloseDetail());
		// A copy while the last one still shows starts its time again, so the buttons stay enabled
		CopyConnectionDetailCommand = new AsyncRelayCommand<ConnectionDetailViewModel>(
			row => row is null ? Task.CompletedTask : _clipboard.CopyAsync(row.Detail.Value, row.Copy),
			AsyncRelayCommandOptions.AllowConcurrentExecutions);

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
		}
		catch (Exception ex)
		{
			_logger.LogError(ex, "Failed to load plugins in SettingsViewModel");
		}

		Groups = Items
			.GroupBy(plugin => plugin.Kind)
			.OrderBy(group => group.Key)
			.Select(group => new PluginGroupViewModel(group.Key, GroupTitle(group.Key), group.ToList()))
			.ToList();
		Rows = Groups.SelectMany(group => group.Items.Cast<object>().Prepend(group)).ToList();

		// The order of the groups, so the first plugin listed is the one selected
		SelectedItem = Groups.SelectMany(group => group.Items).FirstOrDefault();
	}

	public ObservableCollection<PluginViewModel> Items { get; } = new();

	/// <summary>
	/// The plugins under the heading of their kind, groups without a plugin left out.
	/// </summary>
	public IReadOnlyList<PluginGroupViewModel> Groups { get; }

	/// <summary>
	/// The groups as one list: the heading of each, then its plugins.
	/// </summary>
	public IReadOnlyList<object> Rows { get; }

	public bool HasPlugins => Items.Count > 0;

	public bool HasEnabledRemoteControlPlugin => Items.Any(p => p.IsRemoteControl && p.IsEnabled);

	public PluginViewModel? SelectedItem
	{
		get => _selectedItem;
		set
		{
			if (SetProperty(ref _selectedItem, value))
			{
				// A test still running shows again with its plugin, a finished one is gone
				if (value is not null && value == _testedPlugin)
				{
					ShowTestResult(ConnectionTestState.Testing, _testProgress);
				}
				else
				{
					ShowTestResult(ConnectionTestState.None, null);
				}

				TestConnectionCommand.NotifyCanExecuteChanged();
				ApplyCommand.NotifyCanExecuteChanged();
			}
		}
	}

	/// <summary>
	/// The detail of the selected plugin shows as a page of its own (Windows).
	/// </summary>
	public bool IsDetailOpen
	{
		get => _isDetailOpen;
		private set => SetProperty(ref _isDetailOpen, value);
	}

	public IRelayCommand<PluginViewModel> OpenDetailCommand { get; }

	public IRelayCommand CloseDetailCommand { get; }

	/// <summary>
	/// Goes back to the list. The edits of the plugin stay until the window closes.
	/// </summary>
	/// <returns>False when no detail was open.</returns>
	public bool CloseDetail()
	{
		if (!IsDetailOpen)
		{
			return false;
		}

		IsDetailOpen = false;
		return true;
	}

	private void OpenDetail(PluginViewModel? plugin)
	{
		if (plugin is null)
		{
			return;
		}

		SelectedItem = plugin;
		IsDetailOpen = true;
	}

	public ConnectionTestState TestState
	{
		get => _testState;
		private set
		{
			if (SetProperty(ref _testState, value))
			{
				OnPropertyChanged(nameof(IsTestingConnection));
				OnPropertyChanged(nameof(HasTestResult));
				OnPropertyChanged(nameof(HasTestSucceeded));
				OnPropertyChanged(nameof(HasTestFailed));
			}
		}
	}

	/// <summary>
	/// While testing, what the plugin reports it is doing; after a failure, why.
	/// </summary>
	public string? TestMessage
	{
		get => _testMessage;
		private set
		{
			if (SetProperty(ref _testMessage, value))
			{
				OnPropertyChanged(nameof(HasTestMessage));
			}
		}
	}

	public bool HasTestMessage => !string.IsNullOrEmpty(_testMessage);

	public bool IsTestingConnection => _testState == ConnectionTestState.Testing;

	public bool HasTestResult => _testState is ConnectionTestState.Succeeded or ConnectionTestState.Failed;

	public bool HasTestSucceeded => _testState == ConnectionTestState.Succeeded;

	public bool HasTestFailed => _testState == ConnectionTestState.Failed;

	public IAsyncRelayCommand TestConnectionCommand { get; }

	/// <summary>
	/// Stores the selected plugin and starts, restarts or stops it.
	/// </summary>
	public IAsyncRelayCommand ApplyCommand { get; }

	/// <summary>
	/// Copies a connection detail, secret ones included; the row says how it went.
	/// </summary>
	public IAsyncRelayCommand<ConnectionDetailViewModel> CopyConnectionDetailCommand { get; }

	/// <summary>
	/// The headings are composed from resources, so a language switch has to refresh them.
	/// </summary>
	public void RefreshTexts()
	{
		foreach (var group in Groups)
		{
			group.Title = GroupTitle(group.Kind);
		}
	}

	private string GroupTitle(PluginKind kind) => _localization[$"PluginKind{kind}"];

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
		var applying = ApplyCoreAsync(plugin, switched, _lastApply);
		_lastApply = applying;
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

	private async Task ApplyCoreAsync(PluginViewModel plugin, bool switched, Task previous)
	{
		// What is sent, not what the plugin holds once the call returns: the user can keep editing meanwhile
		var entry = plugin.ToEntry();

		// One at a time, in the order asked for: each starts from what the one before it stored
		await previous;

		if (switched && !entry.IsEnabled)
		{
			entry = plugin.ToDisabledEntry();
		}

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

		// The command runs one test at a time, also when another plugin is selected meanwhile. What
		// the plugin reports is kept, so it shows again when its plugin is selected again.
		_testedPlugin = plugin;
		_testProgress = null;
		ShowTestResult(ConnectionTestState.Testing, null);

		ConnectionTestResult result;
		try
		{
			var progress = new Progress<string>(message =>
			{
				if (plugin != _testedPlugin)
				{
					return;
				}

				_testProgress = message;
				if (plugin == SelectedItem)
				{
					TestMessage = message;
				}
			});
			result = await _orchestrator.TestConnectionAsync(plugin.ToEntry(), progress, CancellationToken.None);
		}
		catch (Exception ex)
		{
			_logger.LogError(ex, "Error testing connection for {PluginId}", plugin.Plugin.Metadata.Id);
			result = ConnectionTestResult.Failure(ex.Message);
		}
		finally
		{
			_testedPlugin = null;
			_testProgress = null;
		}

		// The result is shown with the selected plugin, so a test of one no longer selected shows nothing
		if (plugin == SelectedItem)
		{
			ShowTestResult(result.IsSuccess ? ConnectionTestState.Succeeded : ConnectionTestState.Failed, result.Error);
		}
	}

	private void ShowTestResult(ConnectionTestState state, string? message)
	{
		TestMessage = message;
		TestState = state;
	}
}
