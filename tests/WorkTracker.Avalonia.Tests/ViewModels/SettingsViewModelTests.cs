using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using WorkTracker.Application;
using WorkTracker.Avalonia.ViewModels;
using WorkTracker.Plugin.Abstractions;
using WorkTracker.Avalonia.Models;
using WorkTracker.Avalonia.Orchestrators;
using WorkTracker.Avalonia.Services;
using WorkTracker.Tests.Common.Helpers;

namespace WorkTracker.Avalonia.Tests.ViewModels;

public class SettingsViewModelTests
{
	private sealed class Harness
	{
		public Mock<ISettingsOrchestrator> Orchestrator { get; } = new();
		public Mock<ISettingsService> Settings { get; } = new();
		public Mock<IAutostartManager> Autostart { get; } = new();
		public Mock<ILocalizationService> Localization { get; } = new();
		public Mock<IAppearanceService> Appearance { get; } = new();
		public Mock<IHotkeyService> Hotkeys { get; } = new();
		public Mock<IUiDispatcher> UiDispatcher { get; } = new();
		public ApplicationSettings SettingsModel { get; } = new();

		/// <summary>
		/// The changes handed to <see cref="ISettingsOrchestrator.UpdateSettingsAsync"/>, in order.
		/// </summary>
		public List<Action<ApplicationSettings>> Changes { get; } = new();

		public Harness()
		{
			Settings.SetupGet(s => s.Settings).Returns(SettingsModel);
			Orchestrator.Setup(o => o.LoadPlugins()).Returns([]);
			SavesFail();
			UiDispatcher.Setup(d => d.Post(It.IsAny<Action>())).Callback((Action action) => action());
			Orchestrator
				.Setup(o => o.SetAutostartAsync(It.IsAny<bool>(), It.IsAny<CancellationToken>()))
				.Returns(Task.CompletedTask);
			Orchestrator
				.Setup(o => o.ApplyPluginAsync(It.IsAny<PluginSettingsEntry>(), It.IsAny<CancellationToken>()))
				.ReturnsAsync([]);
			Localization.Setup(l => l[It.IsAny<string>()]).Returns((string key) => key);
			Hotkeys.SetupGet(h => h.CanChange).Returns(true);
			Hotkeys.Setup(h => h.ShortcutText(It.IsAny<GlobalShortcutAction>())).Returns("Ctrl+Shift+W");
			Localization.Setup(l => l.GetFormattedString(It.IsAny<string>(), It.IsAny<object[]>()))
				.Returns((string key, object[] args) => $"{key}: {string.Join(", ", args)}");
		}

		/// <summary>
		/// What the one change made so far does to settings that start out at their defaults.
		/// </summary>
		public ApplicationSettings TheStoredChange()
		{
			var change = Changes.Should().ContainSingle().Subject;
			var stored = new ApplicationSettings();
			change(stored);
			return stored;
		}

		/// <summary>
		/// Makes the saves fail or succeed in turn; the ones after the last entry succeed. The changes
		/// are still recorded in <see cref="Changes"/>, and as the real settings do, a save that
		/// succeeds makes its change on the settings in use and says that they changed.
		/// </summary>
		public void SavesFail(params bool[] failures)
		{
			var calls = 0;
			Orchestrator
				.Setup(o => o.UpdateSettingsAsync(It.IsAny<Action<ApplicationSettings>>(), It.IsAny<CancellationToken>()))
				.Returns((Action<ApplicationSettings> change, CancellationToken _) =>
				{
					Changes.Add(change);
					if (calls < failures.Length && failures[calls++])
					{
						return Task.FromException(new InvalidOperationException("keyring unavailable"));
					}

					change(SettingsModel);
					Settings.Raise(s => s.SettingsChanged += null, Settings.Object, EventArgs.Empty);
					return Task.CompletedTask;
				});
		}

		/// <summary>
		/// A change of the settings made outside the window, such as by an AI assistant over MCP.
		/// </summary>
		public void ChangeElsewhere(Action<ApplicationSettings> change)
		{
			change(SettingsModel);
			Settings.Raise(s => s.SettingsChanged += null, Settings.Object, EventArgs.Empty);
		}

		public SettingsViewModel CreateViewModel()
		{
			return new SettingsViewModel(
				Orchestrator.Object,
				Settings.Object,
				NullLogger<SettingsViewModel>.Instance,
				Autostart.Object,
				Localization.Object,
				Appearance.Object,
				new Mock<IClipboardService>().Object,
				TimeProvider.System,
				Mock.Of<IFileManagerService>(),
				new DatabaseLocation("worktracker.db"),
				Hotkeys.Object,
				UiDispatcher.Object);
		}
	}

	private static FavoriteWorkItem Favorite(string name) => new() { Name = name };

	private static PluginSettingsEntry Plugin<TPlugin>(bool isEnabled)
		where TPlugin : class, IPlugin
	{
		var plugin = new Mock<TPlugin>();
		plugin.Setup(p => p.GetConfigurationFields()).Returns(new List<PluginConfigurationField>());

		return new PluginSettingsEntry(plugin.Object, isEnabled, new Dictionary<string, string>());
	}

	#region Global shortcuts

	[Fact]
	public void ChangeGlobalShortcut_ReleasesTheShortcutsAndWaitsForKeys()
	{
		var harness = new Harness();
		var vm = harness.CreateViewModel();

		vm.NewEntryShortcut.ChangeCommand.Execute(null);

		vm.NewEntryShortcut.IsRecording.Should().BeTrue();
		vm.NewEntryShortcut.Keys.Should().Be("PressShortcut");
		vm.NewEntryShortcut.Description.Should().Be("RecordShortcutHint");
		vm.RecordingShortcut.Should().BeSameAs(vm.NewEntryShortcut);
		harness.Hotkeys.Verify(h => h.Unregister(), Times.Once);
	}

	[Fact]
	public void RecordGlobalShortcut_KeysRegistered_StoresThemForTheirAction()
	{
		var harness = new Harness();
		var vm = harness.CreateViewModel();
		harness.Hotkeys.Setup(h => h.TryChange(GlobalShortcutAction.ShowMainWindow, "Ctrl+Alt+K")).Returns(GlobalShortcutChange.Changed);

		vm.ShowWindowShortcut.ChangeCommand.Execute(null);

		vm.ShowWindowShortcut.Record("Ctrl+Alt+K");

		vm.ShowWindowShortcut.IsRecording.Should().BeFalse();
		vm.ShowWindowShortcut.Error.Should().BeNull();
		var stored = harness.TheStoredChange();
		stored.GlobalShortcutKeys(GlobalShortcutAction.ShowMainWindow).Should().Be("Ctrl+Alt+K");
		stored.GlobalShortcutKeys(GlobalShortcutAction.NewWorkEntry).Should().Be(ApplicationSettings.DefaultNewWorkEntryShortcut);
	}

	[Fact]
	public void RecordGlobalShortcut_None_StoresThatTheActionHasNoKeys()
	{
		var harness = new Harness();
		var vm = harness.CreateViewModel();
		harness.Hotkeys.Setup(h => h.TryChange(GlobalShortcutAction.NewWorkEntry, null)).Returns(GlobalShortcutChange.Changed);

		vm.NewEntryShortcut.ChangeCommand.Execute(null);

		vm.NewEntryShortcut.Record(null);

		vm.NewEntryShortcut.IsRecording.Should().BeFalse();
		var stored = harness.TheStoredChange();
		stored.GlobalShortcuts.Should().ContainKey(nameof(GlobalShortcutAction.NewWorkEntry)).WhoseValue.Should().BeNull();
		stored.GlobalShortcutKeys(GlobalShortcutAction.NewWorkEntry).Should().BeNull("the user took the default keys away");
	}

	[Fact]
	public void RecordGlobalShortcut_KeysTaken_SaysSoAndStoresNothing()
	{
		var harness = new Harness();
		var vm = harness.CreateViewModel();
		harness.Hotkeys.Setup(h => h.TryChange(It.IsAny<GlobalShortcutAction>(), It.IsAny<string?>())).Returns(GlobalShortcutChange.Taken);

		vm.NewEntryShortcut.ChangeCommand.Execute(null);

		vm.NewEntryShortcut.Record("Ctrl+Alt+K");

		vm.NewEntryShortcut.IsRecording.Should().BeFalse();
		vm.NewEntryShortcut.Error.Should().Be("GlobalShortcutTaken");
		harness.Changes.Should().BeEmpty();
	}

	[Theory]
	[InlineData(GlobalShortcutChange.NotAllowed, "GlobalShortcutNotAllowed")]
	[InlineData(GlobalShortcutChange.InUse, "GlobalShortcutInUse")]
	public void RecordGlobalShortcut_KeysRefused_KeepsWaiting(GlobalShortcutChange change, string error)
	{
		var harness = new Harness();
		var vm = harness.CreateViewModel();
		harness.Hotkeys.Setup(h => h.TryChange(It.IsAny<GlobalShortcutAction>(), It.IsAny<string?>())).Returns(change);

		vm.ShowWindowShortcut.ChangeCommand.Execute(null);

		vm.ShowWindowShortcut.Record("Ctrl+K");

		vm.ShowWindowShortcut.IsRecording.Should().BeTrue();
		vm.ShowWindowShortcut.Error.Should().Be(error);
		harness.Changes.Should().BeEmpty();
	}

	[Fact]
	public void CancelGlobalShortcut_RegistersTheShortcutItWas()
	{
		var harness = new Harness();
		var vm = harness.CreateViewModel();
		vm.NewEntryShortcut.ChangeCommand.Execute(null);

		vm.NewEntryShortcut.CancelCommand.Execute(null);

		vm.NewEntryShortcut.IsRecording.Should().BeFalse();
		vm.NewEntryShortcut.Keys.Should().Be("Ctrl+Shift+W");
		vm.RecordingShortcut.Should().BeNull();
		harness.Hotkeys.Verify(h => h.Register(), Times.Once);
	}

	/// <summary>
	/// The first one registers the shortcuts again before the second releases them, or the second
	/// would wait for keys while the shortcuts still do what they do.
	/// </summary>
	[Fact]
	public void ChangeGlobalShortcut_WhileAnotherWaits_TheOtherGivesUpFirst()
	{
		var harness = new Harness();
		var calls = new List<string>();
		harness.Hotkeys.Setup(h => h.Register()).Callback(() => calls.Add("Register"));
		harness.Hotkeys.Setup(h => h.Unregister()).Callback(() => calls.Add("Unregister"));
		var vm = harness.CreateViewModel();
		vm.NewEntryShortcut.ChangeCommand.Execute(null);

		vm.ShowWindowShortcut.ChangeCommand.Execute(null);

		vm.NewEntryShortcut.IsRecording.Should().BeFalse();
		vm.ShowWindowShortcut.IsRecording.Should().BeTrue();
		vm.RecordingShortcut.Should().BeSameAs(vm.ShowWindowShortcut);
		calls.Should().Equal("Unregister", "Register", "Unregister");
	}

	[Fact]
	public void OnWindowClosed_WhileWaiting_RegistersTheShortcutItWas()
	{
		var harness = new Harness();
		var vm = harness.CreateViewModel();
		vm.ShowWindowShortcut.ChangeCommand.Execute(null);

		vm.OnWindowClosed();

		vm.ShowWindowShortcut.IsRecording.Should().BeFalse();
		harness.Hotkeys.Verify(h => h.Register(), Times.Once);
	}

	[Fact]
	public void GlobalShortcuts_TheDesktopAssignsThem_CannotBeChanged()
	{
		var harness = new Harness();
		harness.Hotkeys.SetupGet(h => h.CanChange).Returns(false);
		harness.Hotkeys.Setup(h => h.ShortcutText(It.IsAny<GlobalShortcutAction>())).Returns((string?)null);
		var vm = harness.CreateViewModel();

		vm.NewEntryShortcut.ChangeCommand.Execute(null);
		vm.ShowWindowShortcut.ChangeCommand.Execute(null);

		vm.RecordingShortcut.Should().BeNull();
		vm.NewEntryShortcut.Keys.Should().Be("NoShortcut");
		vm.NewEntryShortcut.Description.Should().Be("NewEntryShortcutDescLinux");
		vm.ShowWindowShortcut.Description.Should().Be("ShowWindowShortcutDescLinux");
		harness.Hotkeys.Verify(h => h.Unregister(), Times.Never);
	}

	[Fact]
	public void ShowWindowShortcut_SaysWhatItDoes()
	{
		var vm = new Harness().CreateViewModel();

		vm.ShowWindowShortcut.Description.Should().Be("ShowWindowShortcutDesc");
		vm.NewEntryShortcut.Description.Should().Be("NewEntryShortcutDesc");
	}

	#endregion

	#region Notification settings

	[Fact]
	public void PomodoroChange_WithNotificationsTurnedOff_StoresThemAsTurnedOff()
	{
		var harness = new Harness();
		harness.SettingsModel.Pomodoro.Enabled = false;
		harness.SettingsModel.Pomodoro.ShowPhaseNotifications = false;
		var vm = harness.CreateViewModel();

		vm.Pomodoro.Enabled = true;

		var stored = harness.TheStoredChange();
		stored.Pomodoro.Enabled.Should().BeTrue();
		stored.Pomodoro.ShowPhaseNotifications.Should().BeFalse();
	}

	[Fact]
	public void NotifyActionsOutsideWindow_Changed_IsStored()
	{
		var harness = new Harness();
		var vm = harness.CreateViewModel();

		vm.NotifyActionsOutsideWindow = false;

		harness.TheStoredChange().NotifyActionsOutsideWindow.Should().BeFalse();
	}

	[Fact]
	public void NotifyAutomaticChanges_Changed_IsStored()
	{
		var harness = new Harness();
		var vm = harness.CreateViewModel();

		vm.NotifyAutomaticChanges = false;

		harness.TheStoredChange().NotifyAutomaticChanges.Should().BeFalse();
	}

	#endregion Notification settings

	#region Language

	[Fact]
	public void Constructor_SeedsSelectedLanguageFromSettings()
	{
		var harness = new Harness();
		harness.SettingsModel.Language = "cs";

		var vm = harness.CreateViewModel();

		vm.Appearance.SelectedLanguage.Code.Should().Be("cs");
	}

	[Fact]
	public void Constructor_UnknownStoredLanguage_FallsBackToSystem()
	{
		var harness = new Harness();
		harness.SettingsModel.Language = "klingon";

		var vm = harness.CreateViewModel();

		vm.Appearance.SelectedLanguage.Code.Should().Be(LanguageCatalog.SystemLanguage);
	}

	[Fact]
	public void AvailableLanguages_AreSystemThenShippedLanguages()
	{
		var vm = new Harness().CreateViewModel();

		vm.Appearance.AvailableLanguages.Select(o => o.Code)
			.Should().Equal(LanguageCatalog.SystemLanguage, "cs", "en");
		vm.Appearance.AvailableLanguages.Select(o => o.DisplayName)
			.Should().Equal("LanguageSystem", "Čeština", "English");
	}

	[Fact]
	public void SelectedLanguage_Changed_AppliesImmediately()
	{
		var harness = new Harness();
		var vm = harness.CreateViewModel();

		vm.Appearance.SelectedLanguage = vm.Appearance.AvailableLanguages.First(o => o.Code == "en");

		harness.Localization.Verify(l => l.ApplyLanguage("en"), Times.Once);
	}

	[Fact]
	public void SelectedLanguage_Changed_IsStored()
	{
		var harness = new Harness();
		var vm = harness.CreateViewModel();

		vm.Appearance.SelectedLanguage = vm.Appearance.AvailableLanguages.First(o => o.Code == "en");

		harness.TheStoredChange().Language.Should().Be("en");
	}

	[Fact]
	public void SelectedLanguage_Changed_RefreshesTheVersionLine()
	{
		var vm = new Harness().CreateViewModel();
		using var monitor = vm.About.Monitor();

		vm.Appearance.SelectedLanguage = vm.Appearance.AvailableLanguages.First(o => o.Code == "en");

		monitor.Should().RaisePropertyChangeFor(x => x.VersionText);
	}

	#endregion

	#region Appearance

	[Fact]
	public void SelectedMode_Changed_AppliesImmediately()
	{
		var harness = new Harness();
		var vm = harness.CreateViewModel();

		vm.Appearance.SelectedMode = vm.Appearance.AvailableModes.Single(o => o.Value == AppearanceMode.Dark);

		harness.Appearance.Verify(a => a.Apply(AppearanceMode.Dark, AccentColorCatalog.System), Times.Once);
	}

	[Fact]
	public void SelectedAccentColor_Changed_AppliesImmediately()
	{
		var harness = new Harness();
		var vm = harness.CreateViewModel();

		vm.Appearance.SelectedAccentColor = vm.Appearance.AvailableAccentColors.Single(o => o.Value == "Purple");

		harness.Appearance.Verify(a => a.Apply(AppearanceMode.System, "Purple"), Times.Once);
	}

	[Fact]
	public void SelectedMode_Changed_IsStored()
	{
		var harness = new Harness();
		var vm = harness.CreateViewModel();

		vm.Appearance.SelectedMode = vm.Appearance.AvailableModes.Single(o => o.Value == AppearanceMode.Dark);

		harness.TheStoredChange().Appearance.Should().Be(AppearanceMode.Dark);
	}

	[Fact]
	public void SelectedAccentColor_Changed_IsStored()
	{
		var harness = new Harness();
		var vm = harness.CreateViewModel();

		vm.Appearance.SelectedAccentColor = vm.Appearance.AvailableAccentColors.Single(o => o.Value == "Orange");

		harness.TheStoredChange().AccentColor.Should().Be("Orange");
	}

	#endregion

	[Fact]
	public void Constructor_LoadsCurrentSettings()
	{
		var harness = new Harness();
		harness.SettingsModel.CloseWindowBehavior = CloseWindowBehavior.ExitApplication;
		harness.SettingsModel.TrayIconClickBehavior = TrayIconClickBehavior.OpenWindow;
		harness.SettingsModel.DailyTargetHours = 7.5;
		harness.SettingsModel.ShowDailyTarget = false;
		harness.SettingsModel.StartMinimized = true;
		harness.SettingsModel.CheckForUpdates = false;
		harness.SettingsModel.NotifyActionsOutsideWindow = false;
		harness.SettingsModel.NotifyAutomaticChanges = false;
		harness.SettingsModel.Pomodoro.ShowPhaseNotifications = false;
		harness.SettingsModel.Appearance = AppearanceMode.Dark;
		harness.SettingsModel.Pomodoro.WorkMinutes = 50;
		harness.SettingsModel.FavoriteWorkItems.Add(Favorite("Standup"));
		harness.Autostart.SetupGet(a => a.IsEnabled).Returns(true);

		var vm = harness.CreateViewModel();

		vm.CloseWindowBehavior.Should().Be(CloseWindowBehavior.ExitApplication);
		vm.TrayIconClickBehavior.Should().Be(TrayIconClickBehavior.OpenWindow);
		vm.DailyTargetHours.Should().Be(7.5);
		vm.ShowDailyTarget.Should().BeFalse();
		vm.StartMinimized.Should().BeTrue();
		vm.CheckForUpdates.Should().BeFalse();
		vm.NotifyActionsOutsideWindow.Should().BeFalse();
		vm.NotifyAutomaticChanges.Should().BeFalse();
		vm.Pomodoro.ShowPhaseNotifications.Should().BeFalse();
		vm.StartWithWindows.Should().BeTrue();
		vm.Appearance.SelectedMode.Value.Should().Be(AppearanceMode.Dark);
		vm.Pomodoro.WorkMinutes.Should().Be(50);
		vm.Favorites.Items.Should().ContainSingle(f => f.Name == "Standup");
	}

	[Fact]
	public void CloseWindowBehavior_Changed_IsStored()
	{
		var harness = new Harness();
		harness.SettingsModel.CloseWindowBehavior = CloseWindowBehavior.MinimizeToTray;
		var vm = harness.CreateViewModel();

		vm.CloseWindowBehavior = CloseWindowBehavior.ExitApplication;

		harness.TheStoredChange().CloseWindowBehavior.Should().Be(CloseWindowBehavior.ExitApplication);
	}

	[Fact]
	public void TrayIconClickBehavior_Changed_IsStored()
	{
		var harness = new Harness();
		var vm = harness.CreateViewModel();

		vm.TrayIconClickBehavior = TrayIconClickBehavior.OpenWindow;

		harness.TheStoredChange().TrayIconClickBehavior.Should().Be(TrayIconClickBehavior.OpenWindow);
	}

	[Fact]
	public void DailyTargetHours_Changed_IsStored()
	{
		var harness = new Harness();
		var vm = harness.CreateViewModel();

		vm.DailyTargetHours = 6.5;

		harness.TheStoredChange().DailyTargetHours.Should().Be(6.5);
	}

	[Fact]
	public void ShowDailyTarget_Changed_IsStored()
	{
		var harness = new Harness();
		var vm = harness.CreateViewModel();

		vm.ShowDailyTarget = false;

		harness.TheStoredChange().ShowDailyTarget.Should().BeFalse();
	}

	[Theory]
	[InlineData(7.3, 7.5)]
	[InlineData(7.2, 7)]
	[InlineData(0, 0.5)]
	[InlineData(-3, 0.5)]
	[InlineData(30, 24)]
	public void DailyTargetHours_OutsideTheSteps_IsMovedToTheNearestAllowed(double typed, double expected)
	{
		var harness = new Harness();
		var vm = harness.CreateViewModel();

		vm.DailyTargetHours = typed;

		vm.DailyTargetHours.Should().Be(expected);
		harness.TheStoredChange().DailyTargetHours.Should().Be(expected);
	}

	[Fact]
	public void DailyTargetHours_MovedBackToTheCurrentValue_TellsTheViewAndStoresNothing()
	{
		var harness = new Harness();
		var vm = harness.CreateViewModel();
		var changed = new List<string?>();
		vm.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

		vm.DailyTargetHours = 8.1;

		vm.DailyTargetHours.Should().Be(8);
		changed.Should().Contain(nameof(SettingsViewModel.DailyTargetHours));
		harness.Changes.Should().BeEmpty();
	}

	[Fact]
	public void StartMinimized_Changed_IsStored()
	{
		var harness = new Harness();
		var vm = harness.CreateViewModel();

		vm.StartMinimized = true;

		harness.TheStoredChange().StartMinimized.Should().BeTrue();
	}

	[Fact]
	public void CheckForUpdates_Changed_IsStored()
	{
		var harness = new Harness();
		var vm = harness.CreateViewModel();

		vm.CheckForUpdates = false;

		harness.TheStoredChange().CheckForUpdates.Should().BeFalse();
	}

	[Fact]
	public void Setting_ToItsCurrentValue_StoresNothing()
	{
		var harness = new Harness();
		harness.SettingsModel.StartMinimized = true;
		harness.SettingsModel.CloseWindowBehavior = CloseWindowBehavior.MinimizeToTray;
		var vm = harness.CreateViewModel();

		vm.StartMinimized = true;
		vm.CloseWindowBehavior = CloseWindowBehavior.MinimizeToTray;
		vm.TrayIconClickBehavior = TrayIconClickBehavior.OpenPanel;
		vm.DailyTargetHours = 8;

		harness.Changes.Should().BeEmpty();
	}

	[Fact]
	public void PomodoroSetting_Changed_StoresAllPomodoroSettings()
	{
		var harness = new Harness();
		harness.SettingsModel.Pomodoro.ShortBreakMinutes = 7;
		var vm = harness.CreateViewModel();

		vm.Pomodoro.WorkMinutes = 45;

		var stored = harness.TheStoredChange();
		stored.Pomodoro.WorkMinutes.Should().Be(45);
		stored.Pomodoro.ShortBreakMinutes.Should().Be(7);
	}

	[Fact]
	public void StartWithWindows_Changed_GoesThroughTheAutostartCall()
	{
		var harness = new Harness();
		var vm = harness.CreateViewModel();

		vm.StartWithWindows = true;

		harness.Orchestrator.Verify(o => o.SetAutostartAsync(true, It.IsAny<CancellationToken>()), Times.Once);
		harness.Changes.Should().BeEmpty("the autostart call stores the value itself");
	}

	[Fact]
	public void ChangingOneSetting_StoresOnlyThatSetting()
	{
		var harness = new Harness();
		var vm = harness.CreateViewModel();

		vm.StartMinimized = true;

		var stored = new ApplicationSettings { CheckForUpdates = false, Language = "cs" };
		harness.Changes.Single()(stored);
		stored.CheckForUpdates.Should().BeFalse();
		stored.Language.Should().Be("cs");
		stored.StartMinimized.Should().BeTrue();
	}

	[Fact]
	public void AddAndSaveFavorite_AppendsItemAndSelectsIt()
	{
		var harness = new Harness();
		var vm = harness.CreateViewModel();

		vm.Favorites.AddCommand.Execute(null);
		vm.Favorites.IsAdding.Should().BeTrue();

		vm.Favorites.EditingName = "Daily standup";
		vm.Favorites.EditingTicket = "PROJ-1";
		vm.Favorites.SaveCommand.Execute(null);

		vm.Favorites.Items.Should().ContainSingle();
		vm.Favorites.SelectedItem!.Name.Should().Be("Daily standup");
		vm.Favorites.SelectedItem.TicketId.Should().Be("PROJ-1");
		vm.Favorites.IsAdding.Should().BeFalse();
	}

	[Fact]
	public void SaveFavorite_EditingExisting_UpdatesInPlace()
	{
		var harness = new Harness();
		harness.SettingsModel.FavoriteWorkItems.Add(Favorite("Old name"));
		var vm = harness.CreateViewModel();
		vm.Favorites.SelectedItem = vm.Favorites.Items[0];

		vm.Favorites.EditingName = "New name";
		vm.Favorites.SaveCommand.Execute(null);

		vm.Favorites.Items.Should().ContainSingle();
		vm.Favorites.Items[0].Name.Should().Be("New name");
	}

	[Fact]
	public void SaveFavoriteCommand_RequiresName()
	{
		var harness = new Harness();
		var vm = harness.CreateViewModel();
		vm.Favorites.AddCommand.Execute(null);

		vm.Favorites.SaveCommand.CanExecute(null).Should().BeFalse();

		vm.Favorites.EditingName = "Named";
		vm.Favorites.SaveCommand.CanExecute(null).Should().BeTrue();
	}

	[Fact]
	public void RemoveFavorite_SelectsNeighbour()
	{
		var harness = new Harness();
		harness.SettingsModel.FavoriteWorkItems.Add(Favorite("First"));
		harness.SettingsModel.FavoriteWorkItems.Add(Favorite("Second"));
		var vm = harness.CreateViewModel();
		vm.Favorites.SelectedItem = vm.Favorites.Items[0];

		vm.Favorites.RemoveCommand.Execute(null);

		vm.Favorites.Items.Should().ContainSingle(f => f.Name == "Second");
		vm.Favorites.SelectedItem!.Name.Should().Be("Second");
	}

	[Fact]
	public void MoveFavorite_RespectsBoundariesAndReorders()
	{
		var harness = new Harness();
		harness.SettingsModel.FavoriteWorkItems.Add(Favorite("First"));
		harness.SettingsModel.FavoriteWorkItems.Add(Favorite("Second"));
		var vm = harness.CreateViewModel();

		vm.Favorites.SelectedItem = vm.Favorites.Items[0];
		vm.Favorites.MoveUpCommand.CanExecute(null).Should().BeFalse("the item is already first");
		vm.Favorites.MoveDownCommand.CanExecute(null).Should().BeTrue();

		vm.Favorites.MoveDownCommand.Execute(null);

		vm.Favorites.Items.Select(f => f.Name).Should().ContainInOrder("Second", "First");
		vm.Favorites.MoveDownCommand.CanExecute(null).Should().BeFalse("the item is now last");
		vm.Favorites.MoveUpCommand.CanExecute(null).Should().BeTrue();
	}

	[Fact]
	public void TestConnectionCommand_WithoutPlugins_CannotExecute()
	{
		var harness = new Harness();
		var vm = harness.CreateViewModel();

		vm.Plugins.HasPlugins.Should().BeFalse();
		vm.Plugins.TestConnectionCommand.CanExecute(null).Should().BeFalse();
	}

	[Fact]
	public void SavingAnEditedFavorite_IsStoredAsAChangeAndLeavesTheSettingsInUseAlone()
	{
		var harness = new Harness();
		var inUse = Favorite("Old name");
		harness.SettingsModel.FavoriteWorkItems.Add(inUse);
		var vm = harness.CreateViewModel();
		vm.Favorites.SelectedItem = vm.Favorites.Items[0];

		vm.Favorites.EditingName = "New name";
		vm.Favorites.SaveCommand.Execute(null);

		vm.Favorites.Items[0].Name.Should().Be("New name");
		harness.TheStoredChange().FavoriteWorkItems.Should().ContainSingle().Which.Name.Should().Be("New name");
		inUse.Name.Should().Be("Old name", "the favorite reaches the settings only through the saved change, as another object");
	}

	[Fact]
	public void LoadedFavorites_KeepTheirIdSoSavingUpdatesRatherThanReplaces()
	{
		var harness = new Harness();
		var stored = Favorite("Standup");
		harness.SettingsModel.FavoriteWorkItems.Add(stored);

		var vm = harness.CreateViewModel();

		vm.Favorites.Items[0].Should().NotBeSameAs(stored);
		vm.Favorites.Items[0].Id.Should().Be(stored.Id);
	}

	#region Plugins

	[Fact]
	public void LoadedPlugin_HasStoredValuesOverItsDefaultsAndKeysWithoutAField()
	{
		var descriptor = MockPluginFactory.CreatePlugin("tempo", "Tempo",
			new PluginConfigurationField { Key = "Url", Label = "Url", DefaultValue = "https://default" },
			new PluginConfigurationField { Key = "Timeout", Label = "Timeout", DefaultValue = "30" });
		var harness = new Harness();
		harness.Orchestrator.Setup(o => o.LoadPlugins()).Returns(
		[
			new PluginSettingsEntry(descriptor.Object, true, new Dictionary<string, string> { ["Url"] = "https://stored", ["Hidden"] = "kept" })
		]);

		var plugin = harness.CreateViewModel().Plugins.Items.Single();

		plugin.IsEnabled.Should().BeTrue();
		plugin.ConfigurationFields.Single(f => f.Key == "Url").Value.Should().Be("https://stored");
		plugin.Configuration.Should().Contain("Timeout", "30").And.Contain("Hidden", "kept");
	}

	[Fact]
	public async Task TestConnection_TestsWhatIsInTheFormAndShowsTheResult()
	{
		var harness = new Harness();
		var descriptor = MockPluginFactory.CreatePlugin("luxafor", "Luxafor");
		harness.Orchestrator.Setup(o => o.LoadPlugins()).Returns([new PluginSettingsEntry(descriptor.Object, false, new Dictionary<string, string>())]);
		PluginSettingsEntry? tested = null;
		harness.Orchestrator
			.Setup(o => o.TestConnectionAsync(It.IsAny<PluginSettingsEntry>(), It.IsAny<IProgress<string>?>(), It.IsAny<CancellationToken>()))
			.Callback((PluginSettingsEntry entry, IProgress<string>? _, CancellationToken _) => tested = entry)
			.ReturnsAsync(ConnectionTestResult.Success);
		var vm = harness.CreateViewModel();

		vm.Plugins.Items[0].Configuration["Color"] = "Unsaved";
		await vm.Plugins.TestConnectionCommand.ExecuteAsync(null);

		tested!.Configuration.Should().Contain("Color", "Unsaved");
		vm.Plugins.HasTestSucceeded.Should().BeTrue();
	}

	#endregion

	#region Favorites

	[Fact]
	public void FavoritesChange_IsStoredAsACopyOfTheOneFavorite()
	{
		var harness = new Harness();
		var vm = harness.CreateViewModel();

		vm.Favorites.AddCommand.Execute(null);
		vm.Favorites.EditingName = "Daily standup";
		vm.Favorites.EditingTicket = "PROJ-1";
		vm.Favorites.SaveCommand.Execute(null);

		var stored = harness.TheStoredChange();
		var item = stored.FavoriteWorkItems.Should().ContainSingle().Subject;
		item.Name.Should().Be("Daily standup");
		item.TicketId.Should().Be("PROJ-1");
		item.Should().NotBeSameAs(vm.Favorites.Items[0]);
	}

	[Fact]
	public void RemovingTheLastFavorite_StoresAnEmptyList()
	{
		var harness = new Harness();
		harness.SettingsModel.FavoriteWorkItems.Add(Favorite("Only"));
		var vm = harness.CreateViewModel();
		vm.Favorites.SelectedItem = vm.Favorites.Items[0];

		vm.Favorites.RemoveCommand.Execute(null);

		harness.Changes.Should().ContainSingle();
		harness.SettingsModel.FavoriteWorkItems.Should().BeEmpty();
	}

	[Fact]
	public void FavoritesChange_IsMadeOnTheStoredList_AndKeepsAFavoriteAddedElsewhere()
	{
		var harness = new Harness();
		harness.SettingsModel.FavoriteWorkItems.Add(Favorite("First"));
		var vm = harness.CreateViewModel();
		vm.Favorites.SelectedItem = vm.Favorites.Items[0];
		vm.Favorites.EditingName = "First renamed";
		harness.UiDispatcher.Setup(d => d.Post(It.IsAny<Action>()));
		harness.ChangeElsewhere(stored => stored.FavoriteWorkItems.Add(Favorite("Added elsewhere")));

		vm.Favorites.SaveCommand.Execute(null);

		harness.SettingsModel.FavoriteWorkItems.Select(f => f.Name).Should().Equal("First renamed", "Added elsewhere");
		vm.Favorites.Items.Select(f => f.Name).Should().Equal(["First renamed", "Added elsewhere"], "the save shows what is stored now");
	}

	[Fact]
	public void FavoritesChangedElsewhere_ShowInTheOpenWindow()
	{
		var harness = new Harness();
		harness.SettingsModel.FavoriteWorkItems.Add(Favorite("First"));
		var vm = harness.CreateViewModel();

		harness.ChangeElsewhere(stored => stored.FavoriteWorkItems.Add(Favorite("Added elsewhere")));

		vm.Favorites.Items.Select(f => f.Name).Should().Equal("First", "Added elsewhere");
		harness.Changes.Should().BeEmpty();
	}

	[Fact]
	public void FavoritesChangedElsewhere_WhileAChangeMadeHereIsNotStored_WaitForItsSave()
	{
		var harness = new Harness();
		harness.SavesFail(true);
		var vm = harness.CreateViewModel();
		vm.Favorites.AddCommand.Execute(null);
		vm.Favorites.EditingName = "Added here";
		vm.Favorites.SaveCommand.Execute(null);

		harness.ChangeElsewhere(stored => stored.FavoriteWorkItems.Add(Favorite("Added elsewhere")));

		vm.Favorites.Items.Select(f => f.Name).Should().Equal(["Added here"], "what is stored lacks the favorite whose save failed");

		vm.StartMinimized = true;

		harness.SettingsModel.FavoriteWorkItems.Select(f => f.Name).Should().Equal("Added elsewhere", "Added here");
		vm.Favorites.Items.Select(f => f.Name).Should().Equal("Added elsewhere", "Added here");
	}

	[Fact]
	public void FavoritesChangedElsewhere_ShowOnTheUiThread_AndNotInAWindowClosedMeanwhile()
	{
		var harness = new Harness();
		var posted = new List<Action>();
		harness.UiDispatcher.Setup(d => d.Post(It.IsAny<Action>())).Callback((Action action) => posted.Add(action));
		var vm = harness.CreateViewModel();
		var closed = harness.CreateViewModel();

		harness.ChangeElsewhere(stored => stored.FavoriteWorkItems.Add(Favorite("Added elsewhere")));

		vm.Favorites.Items.Should().BeEmpty("the settings can change on any thread");

		closed.OnWindowClosed();
		posted.ForEach(action => action());

		vm.Favorites.Items.Select(f => f.Name).Should().Equal("Added elsewhere");
		closed.Favorites.Items.Should().BeEmpty();
	}

	[Fact]
	public void OnWindowClosed_StopsFollowingTheSettings()
	{
		var harness = new Harness();
		var vm = harness.CreateViewModel();

		vm.OnWindowClosed();
		harness.ChangeElsewhere(stored => stored.FavoriteWorkItems.Add(Favorite("Added elsewhere")));

		vm.Favorites.Items.Should().BeEmpty();
	}

	[Fact]
	public void SelectingOrCancellingAFavorite_StoresNothing()
	{
		var harness = new Harness();
		harness.SettingsModel.FavoriteWorkItems.Add(Favorite("First"));
		var vm = harness.CreateViewModel();

		vm.Favorites.SelectedItem = vm.Favorites.Items[0];
		vm.Favorites.AddCommand.Execute(null);
		vm.Favorites.CancelEditCommand.Execute(null);

		harness.Changes.Should().BeEmpty();
	}

	#endregion

	#region Ticket rules

	[Fact]
	public void TicketRulesChange_IsStoredAsTheOneRule()
	{
		var harness = new Harness();
		var vm = harness.CreateViewModel();

		vm.TicketRules.AddCommand.Execute(null);
		vm.TicketRules.EditingText = "Standup";
		vm.TicketRules.EditingTicket = "ARCH-42";
		vm.TicketRules.SaveCommand.Execute(null);

		harness.TheStoredChange().TicketRules.Should().Equal(
			new TicketRule { Match = TicketRuleMatch.Contains, Text = "Standup", TicketId = "ARCH-42" });
	}

	[Fact]
	public void TicketRulesChange_IsMadeOnTheStoredList_AndKeepsARuleAddedElsewhere()
	{
		var harness = new Harness();
		var vm = harness.CreateViewModel();
		harness.UiDispatcher.Setup(d => d.Post(It.IsAny<Action>()));
		harness.ChangeElsewhere(stored => stored.TicketRules.Add(new TicketRule { Text = "Added elsewhere", TicketId = "MO-1" }));

		vm.TicketRules.AddCommand.Execute(null);
		vm.TicketRules.EditingText = "Standup";
		vm.TicketRules.EditingTicket = "ARCH-42";
		vm.TicketRules.SaveCommand.Execute(null);

		harness.SettingsModel.TicketRules.Select(rule => rule.Text).Should().Equal("Added elsewhere", "Standup");
		vm.TicketRules.Items.Select(rule => rule.Text).Should().Equal(["Added elsewhere", "Standup"], "the save shows what is stored now");
	}

	[Fact]
	public void TicketRulesChangedElsewhere_ShowInTheOpenWindow()
	{
		var harness = new Harness();
		var vm = harness.CreateViewModel();

		harness.ChangeElsewhere(stored => stored.TicketRules.Add(new TicketRule { Text = "Added elsewhere", TicketId = "MO-1" }));

		vm.TicketRules.Items.Should().ContainSingle().Which.Text.Should().Be("Added elsewhere");
	}

	[Fact]
	public void SavesThatOverlap_MakeEachChangeOnce()
	{
		var harness = new Harness();
		var first = new TaskCompletionSource();
		var saves = 0;
		harness.Orchestrator
			.Setup(o => o.UpdateSettingsAsync(It.IsAny<Action<ApplicationSettings>>(), It.IsAny<CancellationToken>()))
			.Returns((Action<ApplicationSettings> change, CancellationToken _) =>
			{
				harness.Changes.Add(change);
				change(harness.SettingsModel);
				return saves++ == 0 ? first.Task : Task.CompletedTask;
			});
		harness.SettingsModel.FavoriteWorkItems.AddRange([Favorite("First"), Favorite("Second"), Favorite("Third")]);
		var vm = harness.CreateViewModel();
		vm.Favorites.SelectedItem = vm.Favorites.Items[0];

		vm.Favorites.MoveDownCommand.Execute(null);
		vm.Favorites.MoveDownCommand.Execute(null);
		harness.Changes.Should().ContainSingle("the second save waits for the first");

		first.SetResult();

		harness.Changes.Should().HaveCount(2);
		harness.SettingsModel.FavoriteWorkItems.Select(f => f.Name).Should().Equal("Second", "Third", "First");
	}

	[Fact]
	public async Task ShowTicketRules_FollowsWhetherAPluginSuggestsWork()
	{
		var harness = new Harness();
		harness.Orchestrator.Setup(o => o.LoadPlugins()).Returns([Plugin<IWorkSuggestionPlugin>(isEnabled: false)]);
		var vm = harness.CreateViewModel();
		var notified = new List<string?>();
		vm.PropertyChanged += (_, e) => notified.Add(e.PropertyName);

		vm.ShowTicketRules.Should().BeFalse();

		harness.Orchestrator.SetupGet(o => o.HasSuggestionPlugins).Returns(true);
		vm.Plugins.Items[0].IsEnabled = true;
		await vm.Plugins.WhenAppliedAsync();

		notified.Should().Contain(nameof(SettingsViewModel.ShowTicketRules));
		vm.ShowTicketRules.Should().BeTrue();
	}

	#endregion

	#region Timeline

	[Fact]
	public void Timeline_OffersStartsFromMidnightAndEndsUpToMidnight_AndShowsTheStoredRange()
	{
		var harness = new Harness();
		harness.SettingsModel.Timeline = new TimelineRange(6, 15);

		var vm = harness.CreateViewModel();

		vm.Timeline.StartHours.Select(option => option.Hour).Should().Equal(Enumerable.Range(0, 24));
		vm.Timeline.EndHours.Select(option => option.Hour).Should().Equal(Enumerable.Range(1, 24));
		vm.Timeline.Start.Hour.Should().Be(6);
		vm.Timeline.End.Hour.Should().Be(15);
		vm.Timeline.EndHours[^1].DisplayName.Should().Be("24:00");
	}

	[Fact]
	public void TimelineStart_IsStored()
	{
		var harness = new Harness();
		var vm = harness.CreateViewModel();

		vm.Timeline.Start = vm.Timeline.StartHours[7];

		harness.TheStoredChange().Timeline.Should().Be(new TimelineRange(7, 18));
	}

	[Theory]
	[InlineData(18, 19)]
	[InlineData(20, 21)]
	[InlineData(23, 24)]
	public void TimelineStart_AtOrAfterTheEnd_MovesTheEndAnHourLater(int start, int expectedEnd)
	{
		var harness = new Harness();
		var vm = harness.CreateViewModel();
		var changed = new List<string?>();
		vm.Timeline.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

		vm.Timeline.Start = vm.Timeline.StartHours[start];

		vm.Timeline.End.Hour.Should().Be(expectedEnd);
		changed.Should().Contain(nameof(TimelineSettingsViewModel.End));
		harness.TheStoredChange().Timeline.Should().Be(new TimelineRange(start, expectedEnd));
	}

	[Theory]
	[InlineData(8, 7)]
	[InlineData(3, 2)]
	[InlineData(1, 0)]
	public void TimelineEnd_AtOrBeforeTheStart_MovesTheStartAnHourEarlier(int end, int expectedStart)
	{
		var harness = new Harness();
		var vm = harness.CreateViewModel();
		var changed = new List<string?>();
		vm.Timeline.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

		vm.Timeline.End = vm.Timeline.EndHours[end - 1];

		vm.Timeline.Start.Hour.Should().Be(expectedStart);
		changed.Should().Contain(nameof(TimelineSettingsViewModel.Start));
		harness.TheStoredChange().Timeline.Should().Be(new TimelineRange(expectedStart, end));
	}

	#endregion

	#region Saving

	[Fact]
	public void WhenStoringFails_ReportsWhy()
	{
		var harness = new Harness();
		harness.Orchestrator
			.Setup(o => o.UpdateSettingsAsync(It.IsAny<Action<ApplicationSettings>>(), It.IsAny<CancellationToken>()))
			.ThrowsAsync(new InvalidOperationException("No credential store has been selected."));
		var vm = harness.CreateViewModel();

		vm.StartMinimized = true;

		vm.HasSaveError.Should().BeTrue();
		vm.SaveError.Should().Contain("SettingsSaveFailed").And.Contain("No credential store has been selected.");
	}

	[Fact]
	public void WhenStoringTheAutostartFails_ReportsWhy()
	{
		var harness = new Harness();
		harness.Orchestrator
			.Setup(o => o.SetAutostartAsync(It.IsAny<bool>(), It.IsAny<CancellationToken>()))
			.ThrowsAsync(new InvalidOperationException("registry locked"));
		var vm = harness.CreateViewModel();

		vm.StartWithWindows = true;

		vm.SaveError.Should().Contain("registry locked");
	}

	[Fact]
	public void WhenStoringTheAutostartFails_TheSwitchGoesBackAndItIsNotRetried()
	{
		var harness = new Harness();
		harness.Orchestrator
			.Setup(o => o.SetAutostartAsync(It.IsAny<bool>(), It.IsAny<CancellationToken>()))
			.ThrowsAsync(new InvalidOperationException("registry locked"));
		var vm = harness.CreateViewModel();
		var changed = new List<string?>();
		vm.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

		vm.StartWithWindows = true;

		vm.StartWithWindows.Should().BeFalse();
		changed.Should().Contain(nameof(SettingsViewModel.StartWithWindows));
		vm.SaveError.Should().Contain("registry locked");

		vm.StartMinimized = true;

		harness.Orchestrator.Verify(o => o.SetAutostartAsync(It.IsAny<bool>(), It.IsAny<CancellationToken>()), Times.Once);
		harness.Changes.Should().ContainSingle();
	}

	[Fact]
	public void AfterAFailedSave_TheNextChangeIsSentTogetherWithTheFailedOne()
	{
		var harness = new Harness();
		harness.SavesFail(true);
		var vm = harness.CreateViewModel();

		vm.StartMinimized = true;
		vm.CheckForUpdates = false;

		harness.Changes.Should().HaveCount(2);
		var sent = new ApplicationSettings { StartMinimized = false, CheckForUpdates = true };
		harness.Changes[1](sent);
		sent.StartMinimized.Should().BeTrue("the failed change goes again");
		sent.CheckForUpdates.Should().BeFalse();
		vm.HasSaveError.Should().BeFalse("everything shown is stored now");
	}

	[Fact]
	public void AfterASuccessfulRetry_TheFailedChangeIsNotSentAgain()
	{
		var harness = new Harness();
		harness.SavesFail(true);
		var vm = harness.CreateViewModel();
		vm.StartMinimized = true;
		vm.CheckForUpdates = false;

		vm.NotifyActionsOutsideWindow = false;

		harness.Changes.Should().HaveCount(3);
		var sent = new ApplicationSettings { StartMinimized = false, CheckForUpdates = true, NotifyActionsOutsideWindow = true };
		harness.Changes[2](sent);
		sent.NotifyActionsOutsideWindow.Should().BeFalse();
		sent.StartMinimized.Should().BeFalse();
		sent.CheckForUpdates.Should().BeTrue();
	}

	[Fact]
	public void WhileTheFailedChangeStillFails_TheMessageStaysAndEveryChangeKeepsComingBack()
	{
		var harness = new Harness();
		harness.SavesFail(true, true);
		var vm = harness.CreateViewModel();

		vm.StartMinimized = true;
		vm.CheckForUpdates = false;

		vm.HasSaveError.Should().BeTrue();
		var second = new ApplicationSettings { StartMinimized = false, CheckForUpdates = true };
		harness.Changes[1](second);
		second.StartMinimized.Should().BeTrue();
		second.CheckForUpdates.Should().BeFalse();

		vm.NotifyActionsOutsideWindow = false;

		var third = new ApplicationSettings { StartMinimized = false, CheckForUpdates = true, NotifyActionsOutsideWindow = true };
		harness.Changes[2](third);
		third.StartMinimized.Should().BeTrue();
		third.CheckForUpdates.Should().BeFalse();
		third.NotifyActionsOutsideWindow.Should().BeFalse();
		vm.HasSaveError.Should().BeFalse("the third save went through");
	}

	[Fact]
	public void AfterAFailedSave_TheNextSuccessfulOneClearsTheMessage()
	{
		var harness = new Harness();
		harness.Orchestrator
			.SetupSequence(o => o.UpdateSettingsAsync(It.IsAny<Action<ApplicationSettings>>(), It.IsAny<CancellationToken>()))
			.ThrowsAsync(new InvalidOperationException("keyring unavailable"))
			.Returns(Task.CompletedTask);
		var vm = harness.CreateViewModel();
		using var monitor = vm.Monitor();

		vm.StartMinimized = true;
		vm.HasSaveError.Should().BeTrue();

		vm.CheckForUpdates = false;

		vm.HasSaveError.Should().BeFalse();
		vm.SaveError.Should().BeNull();
		monitor.Should().RaisePropertyChangeFor(x => x.HasSaveError);
	}

	[Fact]
	public void WhileASaveIsRunning_TheMessageOfTheLastOneStays()
	{
		var harness = new Harness();
		var pending = new TaskCompletionSource();
		harness.Orchestrator
			.SetupSequence(o => o.UpdateSettingsAsync(It.IsAny<Action<ApplicationSettings>>(), It.IsAny<CancellationToken>()))
			.ThrowsAsync(new InvalidOperationException("keyring unavailable"))
			.Returns(pending.Task);
		var vm = harness.CreateViewModel();
		vm.StartMinimized = true;

		vm.CheckForUpdates = false;

		vm.HasSaveError.Should().BeTrue("the second save has not succeeded yet");

		pending.SetResult();
		vm.HasSaveError.Should().BeFalse();
	}

	#endregion
}
