using System.Text.Json;
using FluentAssertions;
using Microsoft.Extensions.Logging;
using Moq;
using WorkTracker.Application.Services;
using WorkTracker.Avalonia.Models;
using WorkTracker.Avalonia.Services;
using WorkTracker.Plugin.Abstractions;

namespace WorkTracker.Avalonia.Tests.Services;

public class SettingsServiceTests : IDisposable
{
	private readonly Mock<ILogger<SettingsService>> _mockLogger = new();
	private readonly Mock<ISecureStorage> _mockSecureStorage = new();
	private readonly string _settingsDir;

	public SettingsServiceTests()
	{
		_settingsDir = Path.Combine(Path.GetTempPath(), $"WorkTracker_Test_{Guid.NewGuid():N}");

		// Default: pass-through for Unprotect
		_mockSecureStorage.Setup(s => s.Unprotect(It.IsAny<string>())).Returns((string v) => v);
	}

	public void Dispose()
	{
		if (Directory.Exists(_settingsDir))
		{
			Directory.Delete(_settingsDir, recursive: true);
		}
	}

	private SettingsService CreateSut() =>
		new(_mockLogger.Object, _mockSecureStorage.Object, _settingsDir);

	private void WriteSettingsFile(ApplicationSettings settings)
	{
		Directory.CreateDirectory(_settingsDir);
		var json = JsonSerializer.Serialize(settings, new JsonSerializerOptions { WriteIndented = true });
		File.WriteAllText(Path.Combine(_settingsDir, "settings.json"), json);
	}

	private void WriteRawSettingsFile(string content)
	{
		Directory.CreateDirectory(_settingsDir);
		File.WriteAllText(Path.Combine(_settingsDir, "settings.json"), content);
	}

	#region Constructor / LoadSettings

	[Fact]
	public void Constructor_NoSettingsFile_ReturnsDefaults()
	{
		var sut = CreateSut();

		sut.Settings.Should().NotBeNull();
		sut.Settings.Appearance.Should().Be(AppearanceMode.System);
		sut.Settings.StartMinimized.Should().BeFalse();
		sut.Settings.StartWithWindows.Should().BeFalse();
	}

	[Fact]
	public void Constructor_ValidSettingsFile_LoadsCorrectly()
	{
		var settings = new ApplicationSettings
		{
			Appearance = AppearanceMode.Dark,
			StartMinimized = true,
			StartWithWindows = true
		};
		WriteSettingsFile(settings);

		var sut = CreateSut();

		sut.Settings.Appearance.Should().Be(AppearanceMode.Dark);
		sut.Settings.StartMinimized.Should().BeTrue();
		sut.Settings.StartWithWindows.Should().BeTrue();
	}

	[Theory]
	[InlineData("{{{invalid json!@#$", "corrupted")]
	[InlineData("", "empty")]
	[InlineData("null", "null")]
	public void Constructor_InvalidSettingsFile_ReturnsDefaults(string content, string _)
	{
		WriteRawSettingsFile(content);

		var sut = CreateSut();

		sut.Settings.Should().NotBeNull();
		sut.Settings.Appearance.Should().Be(AppearanceMode.System);
	}

	#endregion

	#region UpdateSettingsAsync + LoadSettings round-trip

	[Fact]
	public async Task SaveThenLoad_PreservesValues()
	{
		var sut = CreateSut();

		await sut.UpdateSettingsAsync(
			settings =>
			{
				settings.AccentColor = "Purple";
				settings.StartMinimized = true;
				settings.StartWithWindows = true;
			},
			TestContext.Current.CancellationToken);

		// Create a new instance to reload from file
		var sut2 = CreateSut();
		sut2.Settings.AccentColor.Should().Be("Purple");
		sut2.Settings.StartMinimized.Should().BeTrue();
	}

	[Fact]
	public async Task UpdateSettingsAsync_WithPluginConfigs_WritesJson()
	{
		var sut = CreateSut();

		await sut.UpdateSettingsAsync(
			settings => settings.PluginConfigurations["tempo"] = new Dictionary<string, string> { ["ApiUrl"] = "https://api.tempo.io" },
			TestContext.Current.CancellationToken);

		var json = File.ReadAllText(Path.Combine(_settingsDir, "settings.json"));
		json.Should().Contain("tempo");
		json.Should().Contain("https://api.tempo.io");
	}

	#endregion

	#region Async operations

	[Fact]
	public async Task SaveAsyncThenLoadAsync_RoundTrip()
	{
		var sut = CreateSut();

		await sut.UpdateSettingsAsync(settings => settings.AccentColor = "Pink", TestContext.Current.CancellationToken);

		var loaded = CreateSut().Settings;
		loaded.AccentColor.Should().Be("Pink");
	}

	#endregion

	#region Settings property caching

	[Fact]
	public void Settings_ReturnsCachedInstance()
	{
		var sut = CreateSut();

		var s1 = sut.Settings;
		var s2 = sut.Settings;
		s1.Should().BeSameAs(s2);
	}

	[Fact]
	public async Task UpdateSettingsAsync_UpdatesCache()
	{
		var sut = CreateSut();

		await sut.UpdateSettingsAsync(settings => settings.AccentColor = "Red", TestContext.Current.CancellationToken);

		sut.Settings.AccentColor.Should().Be("Red");
	}

	#endregion

	#region Secure storage integration

	[Fact]
	public void LoadSettings_WithProtectedValues_CallsUnprotect()
	{
		var settings = new ApplicationSettings
		{
			PluginConfigurations = new Dictionary<string, Dictionary<string, string>>
			{
				["tempo"] = new()
				{
					["ApiToken"] = "CS:tempo:ApiToken",
					["ApiUrl"] = "https://api.tempo.io"
				}
			}
		};
		WriteSettingsFile(settings);

		_mockSecureStorage.Setup(s => s.Unprotect("CS:tempo:ApiToken")).Returns("decrypted-token");
		_mockSecureStorage.Setup(s => s.Unprotect("https://api.tempo.io")).Returns("https://api.tempo.io");

		var sut = CreateSut();

		sut.Settings.PluginConfigurations["tempo"]["ApiToken"].Should().Be("decrypted-token");
		sut.Settings.PluginConfigurations["tempo"]["ApiUrl"].Should().Be("https://api.tempo.io");
	}

	[Fact]
	public void LoadSettings_NullPluginConfigurations_DoesNotThrow()
	{
		// Settings with null PluginConfigurations (not serialized)
		WriteRawSettingsFile("""{"Appearance": "Dark"}""");

		var act = () => CreateSut();
		act.Should().NotThrow();
	}

	#endregion

	#region Language

	[Fact]
	public void Constructor_NoSettingsFile_DefaultsToSystemLanguage()
	{
		var sut = CreateSut();

		sut.Settings.Language.Should().Be(LanguageCatalog.SystemLanguage);
	}

	[Fact]
	public async Task UpdateSettingsAsync_Language_RoundTrips()
	{
		var sut = CreateSut();

		await sut.UpdateSettingsAsync(settings => settings.Language = "cs", TestContext.Current.CancellationToken);

		CreateSut().Settings.Language.Should().Be("cs");
	}

	/// <summary>
	/// Language is a string, not an enum, precisely so an unrecognised value cannot throw during
	/// deserialization - which would send LoadSettings into its catch and discard the whole file.
	/// </summary>
	[Fact]
	public void Constructor_UnknownLanguage_KeepsRemainingSettings()
	{
		WriteRawSettingsFile("""{"Appearance": "Dark", "Language": "klingon"}""");

		var sut = CreateSut();

		sut.Settings.Appearance.Should().Be(AppearanceMode.Dark);
	}

	#endregion

	#region Timeline

	[Fact]
	public async Task UpdateSettingsAsync_Timeline_RoundTrips()
	{
		var sut = CreateSut();

		await sut.UpdateSettingsAsync(settings => settings.Timeline = new TimelineRange(6, 15), TestContext.Current.CancellationToken);

		CreateSut().Settings.Timeline.Should().Be(new TimelineRange(6, 15));
	}

	[Fact]
	public void Constructor_FileWithoutTimeline_UsesTheDefaultRange()
	{
		WriteRawSettingsFile("""{"Appearance": "Dark"}""");

		var sut = CreateSut();

		sut.Settings.Timeline.Should().Be(TimelineRange.Default);
		sut.Settings.Appearance.Should().Be(AppearanceMode.Dark);
	}

	[Theory]
	[InlineData("""{"StartHour": 18, "EndHour": 8}""")]
	[InlineData("""{"StartHour": 8, "EndHour": 30}""")]
	[InlineData("""{"StartHour": 6}""")]
	[InlineData("null")]
	public void Constructor_InvalidTimeline_FallsBackToTheDefaultRangeAndKeepsTheRest(string timeline)
	{
		WriteRawSettingsFile($$"""{"Appearance": "Dark", "Timeline": {{timeline}}}""");

		var sut = CreateSut();

		sut.Settings.Timeline.Should().Be(TimelineRange.Default);
		sut.Settings.Appearance.Should().Be(AppearanceMode.Dark);
	}

	#endregion

	#region Pomodoro

	[Fact]
	public void Constructor_PomodoroIntervalsOutOfRange_AreMovedIntoTheLimitsAndTheRestIsKept()
	{
		WriteRawSettingsFile(
			"""{"Pomodoro": {"Enabled": true, "WorkMinutes": 2000000000, "ShortBreakMinutes": 0, "LongBreakMinutes": 20, "PomodorosBeforeLongBreak": 1000000000}}""");

		var sut = CreateSut();

		sut.Settings.Pomodoro.Enabled.Should().BeTrue();
		sut.Settings.Pomodoro.WorkMinutes.Should().Be(PomodoroSettings.MaxMinutes);
		sut.Settings.Pomodoro.ShortBreakMinutes.Should().Be(PomodoroSettings.MinMinutes);
		sut.Settings.Pomodoro.LongBreakMinutes.Should().Be(20);
		sut.Settings.Pomodoro.PomodorosBeforeLongBreak.Should().Be(PomodoroSettings.MaxPomodoros);
	}

	[Fact]
	public void Constructor_NullInPlaceOfAnObject_UsesItsDefaultAndKeepsTheRest()
	{
		WriteRawSettingsFile(
			"""{"Appearance": "Dark", "Pomodoro": null, "FavoriteWorkItems": null, "TicketRules": null, "SubmissionModeByProvider": null}""");

		var sut = CreateSut();

		sut.Settings.Appearance.Should().Be(AppearanceMode.Dark);
		sut.Settings.Pomodoro.WorkMinutes.Should().Be(new PomodoroSettings().WorkMinutes);
		sut.Settings.FavoriteWorkItems.Should().BeEmpty();
		sut.Settings.TicketRules.Should().BeEmpty();
		sut.Settings.SubmissionModeByProvider.Should().BeEmpty();
	}

	[Fact]
	public async Task TicketRules_RoundTrip_AlsoOneOfAKindFromALaterVersion()
	{
		WriteRawSettingsFile(
			"""{"TicketRules": [{"Match": 1, "Text": "New Core status", "TicketId": "ARCH-42"}, null, {"Match": 2, "Text": "^Standup", "TicketId": "MO-3139"}]}""");
		var sut = CreateSut();

		await sut.UpdateSettingsAsync(
			settings => settings.TicketRules = [.. settings.TicketRules, new TicketRule { Text = "Drivers", TicketId = "ITO-55" }],
			TestContext.Current.CancellationToken);

		CreateSut().Settings.TicketRules.Should().Equal(
			new TicketRule { Match = TicketRuleMatch.Exact, Text = "New Core status", TicketId = "ARCH-42" },
			new TicketRule { Match = (TicketRuleMatch)2, Text = "^Standup", TicketId = "MO-3139" },
			new TicketRule { Match = TicketRuleMatch.Contains, Text = "Drivers", TicketId = "ITO-55" });
	}

	[Fact]
	public async Task Constructor_NullAmongTheFavorites_IsLeftOut()
	{
		WriteRawSettingsFile("""{"FavoriteWorkItems": [{"Name": "Standup"}, null, {"Name": "Support"}]}""");
		var sut = CreateSut();

		sut.Settings.FavoriteWorkItems.Select(favorite => favorite.Name).Should().Equal("Standup", "Support");

		await sut.UpdateSettingsAsync(settings => settings.StartMinimized = true, TestContext.Current.CancellationToken);

		CreateSut().Settings.FavoriteWorkItems.Select(favorite => favorite.Name).Should().Equal("Standup", "Support");
	}

	[Fact]
	public void Constructor_TheSameTicketRuleTwice_IsKeptOnce()
	{
		WriteRawSettingsFile(
			"""{"TicketRules": [{"Match": 0, "Text": "Standup", "TicketId": "ARCH-42"}, {"Match": 1, "Text": "Standup", "TicketId": "ARCH-42"}, {"Match": 0, "Text": "Standup", "TicketId": "ARCH-42"}]}""");

		CreateSut().Settings.TicketRules.Should().Equal(
			new TicketRule { Match = TicketRuleMatch.Contains, Text = "Standup", TicketId = "ARCH-42" },
			new TicketRule { Match = TicketRuleMatch.Exact, Text = "Standup", TicketId = "ARCH-42" });
	}

	#endregion

	#region Tray icon click

	[Fact]
	public async Task UpdateSettingsAsync_TrayIconClickBehavior_RoundTrips()
	{
		var sut = CreateSut();

		await sut.UpdateSettingsAsync(
			settings => settings.TrayIconClickBehavior = TrayIconClickBehavior.OpenWindow, TestContext.Current.CancellationToken);

		CreateSut().Settings.TrayIconClickBehavior.Should().Be(TrayIconClickBehavior.OpenWindow);
	}

	[Fact]
	public void Constructor_FileWithoutTrayIconClickBehavior_OpensThePanel()
	{
		WriteRawSettingsFile("""{"CloseWindowBehavior": 1}""");

		var sut = CreateSut();

		sut.Settings.TrayIconClickBehavior.Should().Be(TrayIconClickBehavior.OpenPanel);
		sut.Settings.CloseWindowBehavior.Should().Be(CloseWindowBehavior.ExitApplication);
	}

	#endregion

	#region Daily target

	[Fact]
	public async Task UpdateSettingsAsync_DailyTarget_RoundTrips()
	{
		var sut = CreateSut();

		await sut.UpdateSettingsAsync(settings => settings.DailyTargetHours = 7.5, TestContext.Current.CancellationToken);

		CreateSut().Settings.DailyTargetHours.Should().Be(7.5);
	}

	[Fact]
	public void Constructor_FileWithoutDailyTarget_UsesEightHours()
	{
		WriteRawSettingsFile("""{"Appearance": "Dark"}""");

		var sut = CreateSut();

		sut.Settings.DailyTargetHours.Should().Be(8);
		sut.Settings.Appearance.Should().Be(AppearanceMode.Dark);
	}

	[Fact]
	public async Task UpdateSettingsAsync_ShowDailyTarget_RoundTrips()
	{
		var sut = CreateSut();
		sut.Settings.ShowDailyTarget.Should().BeTrue();

		await sut.UpdateSettingsAsync(settings => settings.ShowDailyTarget = false, TestContext.Current.CancellationToken);

		CreateSut().Settings.ShowDailyTarget.Should().BeFalse();
	}

	[Fact]
	public void Constructor_FileWithoutShowDailyTarget_ShowsTheTarget()
	{
		WriteRawSettingsFile("""{"Appearance": "Dark", "DailyTargetHours": 7.5}""");

		var sut = CreateSut();

		sut.Settings.ShowDailyTarget.Should().BeTrue();
		sut.Settings.DailyTargetHours.Should().Be(7.5);
	}

	[Theory]
	[InlineData("0")]
	[InlineData("-2")]
	[InlineData("24.5")]
	[InlineData("7.3")]
	public void Constructor_InvalidDailyTarget_FallsBackToEightHoursAndKeepsTheRest(string hours)
	{
		WriteRawSettingsFile($$"""{"Appearance": "Dark", "DailyTargetHours": {{hours}}}""");

		var sut = CreateSut();

		sut.Settings.DailyTargetHours.Should().Be(8);
		sut.Settings.Appearance.Should().Be(AppearanceMode.Dark);
	}

	#endregion

	#region Appearance

	[Fact]
	public void Constructor_FileFromBeforeTheAppearanceMode_ReadsTheBrightnessOfItsTheme()
	{
		WriteRawSettingsFile("""{"Theme": "Abyss"}""");

		CreateSut().Settings.Appearance.Should().Be(AppearanceMode.Dark);
	}

	[Fact]
	public void Constructor_FileFromBeforeTheAppearanceMode_KeepsALightTheme()
	{
		WriteRawSettingsFile("""{"Theme": "Light"}""");

		CreateSut().Settings.Appearance.Should().Be(AppearanceMode.Light);
	}

	[Fact]
	public void Constructor_FileFromBeforeTheAppearanceMode_FollowingTheSystem_ReadsSystem()
	{
		WriteRawSettingsFile("""{"Theme": "Abyss", "FollowSystemTheme": true}""");

		CreateSut().Settings.Appearance.Should().Be(AppearanceMode.System);
	}

	/// <summary>
	/// A whole file as the version with named themes wrote it, every value off its default, so a
	/// property the conversion dropped or reset would show.
	/// </summary>
	[Theory]
	[InlineData(false, AppearanceMode.Dark)]
	[InlineData(true, AppearanceMode.System)]
	public async Task Constructor_CompleteFileFromBeforeTheAppearanceMode_KeepsEverythingElse(bool followSystemTheme, string expectedAppearance)
	{
		var favoriteId = Guid.NewGuid();
		WriteRawSettingsFile($$"""
			{
			  "LastSubmissionMode": 2,
			  "LastSubmissionProviderId": "tempo",
			  "SubmissionModeByProvider": {
			    "tempo": 2,
			    "goran": 1
			  },
			  "LastExpandedSuggestionPluginId": "jira",
			  "CloseWindowBehavior": 1,
			  "StartWithWindows": true,
			  "StartMinimized": true,
			  "CheckForUpdates": false,
			  "ShowRemoteControlNotifications": false,
			  "FavoriteWorkItems": [
			    {
			      "Id": "{{favoriteId}}",
			      "Name": "Standup",
			      "TicketId": "PROJ-1",
			      "Description": "Daily standup",
			      "ShowAsTemplate": true
			    }
			  ],
			  "Theme": "Abyss",
			  "FollowSystemTheme": {{(followSystemTheme ? "true" : "false")}},
			  "LightTheme": "Sandstone",
			  "DarkTheme": "Midnight",
			  "Language": "cs",
			  "Pomodoro": {
			    "Enabled": true,
			    "WorkMinutes": 50,
			    "ShortBreakMinutes": 10,
			    "LongBreakMinutes": 30,
			    "PomodorosBeforeLongBreak": 3,
			    "AutoStartWorkTracking": true,
			    "AutoStopWorkTracking": true,
			    "ShowSystemNotifications": false
			  },
			  "PluginConfigurations": {
			    "tempo": {
			      "ApiUrl": "https://api.tempo.io"
			    }
			  },
			  "EnabledPlugins": {
			    "tempo": true,
			    "jira": false
			  }
			}
			""");
		var expected = new ApplicationSettings
		{
			LastSubmissionMode = WorklogSubmissionMode.Aggregated,
			LastSubmissionProviderId = "tempo",
			SubmissionModeByProvider = new() { ["tempo"] = WorklogSubmissionMode.Aggregated, ["goran"] = WorklogSubmissionMode.Timed },
			LastExpandedSuggestionPluginId = "jira",
			CloseWindowBehavior = CloseWindowBehavior.ExitApplication,
			StartWithWindows = true,
			StartMinimized = true,
			CheckForUpdates = false,
			NotifyActionsOutsideWindow = false,
			FavoriteWorkItems =
			[
				new FavoriteWorkItem { Id = favoriteId, Name = "Standup", TicketId = "PROJ-1", Description = "Daily standup", ShowAsTemplate = true }
			],
			Appearance = expectedAppearance,
			AccentColor = AccentColorCatalog.System,
			Language = "cs",
			Pomodoro = new PomodoroSettings
			{
				Enabled = true,
				WorkMinutes = 50,
				ShortBreakMinutes = 10,
				LongBreakMinutes = 30,
				PomodorosBeforeLongBreak = 3,
				AutoStartWorkTracking = true,
				AutoStopWorkTracking = true,
				ShowPhaseNotifications = false
			},
			PluginConfigurations = new() { ["tempo"] = new() { ["ApiUrl"] = "https://api.tempo.io" } },
			EnabledPlugins = new() { ["tempo"] = true, ["jira"] = false }
		};

		var sut = CreateSut();
		sut.Settings.Should().BeEquivalentTo(expected);

		// Saved in the new form and read back, still nothing is lost
		await sut.UpdateSettingsAsync(_ => { }, TestContext.Current.CancellationToken);
		CreateSut().Settings.Should().BeEquivalentTo(expected);
	}

	[Fact]
	public async Task UpdateSettingsAsync_WritesAppearanceAndNoLongerTheTheme()
	{
		WriteRawSettingsFile("""{"Theme": "Abyss"}""");
		var sut = CreateSut();

		await sut.UpdateSettingsAsync(_ => { }, TestContext.Current.CancellationToken);

		var json = await File.ReadAllTextAsync(Path.Combine(_settingsDir, "settings.json"), TestContext.Current.CancellationToken);
		json.Should().Contain("\"Appearance\": \"Dark\"");
		json.Should().NotContain("\"Theme\"");
		json.Should().NotContain("FollowSystemTheme");
	}

	#endregion

	#region Notifications

	[Fact]
	public void Constructor_FileFromBeforeTheNotificationsByWhoActed_KeepsWhatWasTurnedOff()
	{
		WriteRawSettingsFile("""{"ShowRemoteControlNotifications": false, "Pomodoro": {"ShowSystemNotifications": false}}""");

		var settings = CreateSut().Settings;

		settings.NotifyActionsOutsideWindow.Should().BeFalse();
		settings.Pomodoro.ShowPhaseNotifications.Should().BeFalse();
		settings.NotifyAutomaticChanges.Should().BeTrue();
	}

	[Fact]
	public void Constructor_FileWithBothNamesOfTheNotifications_ReadsTheCurrentOnes()
	{
		WriteRawSettingsFile("""{"ShowRemoteControlNotifications": false, "NotifyActionsOutsideWindow": true, "Pomodoro": {"ShowSystemNotifications": false, "ShowPhaseNotifications": true}}""");

		var settings = CreateSut().Settings;

		settings.NotifyActionsOutsideWindow.Should().BeTrue();
		settings.Pomodoro.ShowPhaseNotifications.Should().BeTrue();
	}

	[Fact]
	public async Task UpdateSettingsAsync_FileFromBeforeTheNotificationsByWhoActed_WritesOnlyTheCurrentNames()
	{
		WriteRawSettingsFile("""{"ShowRemoteControlNotifications": false, "Pomodoro": {"ShowSystemNotifications": false}}""");
		var sut = CreateSut();

		await sut.UpdateSettingsAsync(_ => { }, TestContext.Current.CancellationToken);

		var json = await File.ReadAllTextAsync(Path.Combine(_settingsDir, "settings.json"), TestContext.Current.CancellationToken);
		json.Should().Contain("\"NotifyActionsOutsideWindow\": false");
		json.Should().Contain("\"ShowPhaseNotifications\": false");
		json.Should().NotContain("ShowRemoteControlNotifications");
		json.Should().NotContain("ShowSystemNotifications");
	}

	#endregion

	#region Global shortcuts

	[Fact]
	public void Constructor_FileFromBeforeTheShortcutsByAction_KeepsTheKeysOfANewEntry()
	{
		WriteRawSettingsFile("""{"GlobalShortcut": "Ctrl+Alt+K"}""");

		var settings = CreateSut().Settings;

		settings.GlobalShortcutKeys(GlobalShortcutAction.NewWorkEntry).Should().Be("Ctrl+Alt+K");
		settings.GlobalShortcutKeys(GlobalShortcutAction.ShowMainWindow).Should().BeNull();
	}

	[Fact]
	public void Constructor_NoShortcutsStored_HasTheDefaults()
	{
		WriteRawSettingsFile("""{"StartMinimized": true}""");

		var settings = CreateSut().Settings;

		settings.GlobalShortcutKeys(GlobalShortcutAction.NewWorkEntry).Should().Be(ApplicationSettings.DefaultNewWorkEntryShortcut);
		settings.GlobalShortcutKeys(GlobalShortcutAction.ShowMainWindow).Should().BeNull();
	}

	[Fact]
	public void Constructor_ShortcutsByAction_WinOverTheOldKey()
	{
		WriteRawSettingsFile("""{"GlobalShortcut": "Ctrl+Alt+K", "GlobalShortcuts": {"NewWorkEntry": null}}""");

		CreateSut().Settings.GlobalShortcutKeys(GlobalShortcutAction.NewWorkEntry).Should().BeNull("the user took the keys away");
	}

	/// <summary>
	/// A file from a later version may name an action this one doesn't know; the rest still reads.
	/// </summary>
	[Fact]
	public void Constructor_ShortcutOfAnUnknownAction_KeepsTheOtherSettings()
	{
		WriteRawSettingsFile("""{"StartMinimized": true, "GlobalShortcuts": {"ToggleWork": "Ctrl+Alt+T", "ShowMainWindow": "Ctrl+Alt+O"}}""");

		var settings = CreateSut().Settings;

		settings.StartMinimized.Should().BeTrue();
		settings.GlobalShortcutKeys(GlobalShortcutAction.ShowMainWindow).Should().Be("Ctrl+Alt+O");
	}

	[Fact]
	public async Task UpdateSettingsAsync_WritesTheShortcutsByActionAndNoLongerTheOldKey()
	{
		WriteRawSettingsFile("""{"GlobalShortcut": "Ctrl+Alt+K"}""");
		var sut = CreateSut();

		await sut.UpdateSettingsAsync(_ => { }, TestContext.Current.CancellationToken);

		var json = await File.ReadAllTextAsync(Path.Combine(_settingsDir, "settings.json"), TestContext.Current.CancellationToken);
		json.Should().Contain("\"GlobalShortcuts\"");
		json.Should().NotContain("\"GlobalShortcut\"");
		CreateSut().Settings.GlobalShortcutKeys(GlobalShortcutAction.NewWorkEntry).Should().Be("Ctrl+Alt+K");
	}

	#endregion

	#region Plugin state preservation

	private static ApplicationSettings SettingsWithPlugins(params (string Id, string Token, bool Enabled)[] plugins)
	{
		var settings = new ApplicationSettings();
		foreach (var (id, token, enabled) in plugins)
		{
			settings.PluginConfigurations[id] = new Dictionary<string, string> { ["ApiToken"] = token };
			settings.EnabledPlugins[id] = enabled;
		}

		return settings;
	}

	/// <summary>
	/// The regression that cost a real configuration: a development build with an empty plugins
	/// directory loaded the settings, saved them back with no plugins in them, and wiped every
	/// plugin's configuration and enabled state.
	/// </summary>
	[Fact]
	public async Task UpdateSettingsAsync_NoPluginsInRequest_KeepsStoredPluginState()
	{
		WriteSettingsFile(SettingsWithPlugins(("tempo.worklog", "CS:tempo.worklog:ApiToken", true)));
		var sut = CreateSut();

		await sut.UpdateSettingsAsync(
			settings =>
			{
				settings.PluginConfigurations = new Dictionary<string, Dictionary<string, string>>();
				settings.EnabledPlugins = new Dictionary<string, bool>();
			},
			TestContext.Current.CancellationToken);

		var onDisk = JsonSerializer.Deserialize<ApplicationSettings>(
			await File.ReadAllTextAsync(Path.Combine(_settingsDir, "settings.json"), TestContext.Current.CancellationToken))!;
		onDisk.PluginConfigurations.Should().ContainKey("tempo.worklog");
		onDisk.PluginConfigurations["tempo.worklog"]["ApiToken"].Should().Be("CS:tempo.worklog:ApiToken");
		onDisk.EnabledPlugins["tempo.worklog"].Should().BeTrue();
	}

	[Fact]
	public async Task UpdateSettingsAsync_PluginInRequest_OverwritesStoredState()
	{
		WriteSettingsFile(SettingsWithPlugins(
			("tempo.worklog", "CS:tempo.worklog:ApiToken", true),
			("gorang3.worklog", "CS:gorang3.worklog:ApiToken", true)));
		var sut = CreateSut();

		// Only Tempo was loaded this time, and the user disabled it.
		await sut.UpdateSettingsAsync(
			settings =>
			{
				settings.PluginConfigurations = new Dictionary<string, Dictionary<string, string>>
				{
					["tempo.worklog"] = new() { ["ApiToken"] = "CS:tempo.worklog:ApiToken" },
				};
				settings.EnabledPlugins = new Dictionary<string, bool> { ["tempo.worklog"] = false };
			},
			TestContext.Current.CancellationToken);

		var onDisk = JsonSerializer.Deserialize<ApplicationSettings>(
			await File.ReadAllTextAsync(Path.Combine(_settingsDir, "settings.json"), TestContext.Current.CancellationToken))!;
		onDisk.EnabledPlugins["tempo.worklog"].Should().BeFalse();
		onDisk.EnabledPlugins["gorang3.worklog"].Should().BeTrue();
	}

	/// <summary>
	/// A plugin the caller never saw must go back to disk in the form it was read in - not the
	/// decrypted one the service hands out in memory.
	/// </summary>
	[Fact]
	public async Task UpdateSettingsAsync_PreservedPluginConfiguration_StaysProtected()
	{
		_mockSecureStorage.Setup(s => s.Unprotect("CS:tempo.worklog:ApiToken")).Returns("plaintext-token");
		WriteSettingsFile(SettingsWithPlugins(("tempo.worklog", "CS:tempo.worklog:ApiToken", true)));
		var sut = CreateSut();

		sut.Settings.PluginConfigurations["tempo.worklog"]["ApiToken"].Should().Be("plaintext-token");

		await sut.UpdateSettingsAsync(
			settings =>
			{
				settings.PluginConfigurations = new Dictionary<string, Dictionary<string, string>>();
				settings.EnabledPlugins = new Dictionary<string, bool>();
			},
			TestContext.Current.CancellationToken);

		var raw = await File.ReadAllTextAsync(Path.Combine(_settingsDir, "settings.json"), TestContext.Current.CancellationToken);
		raw.Should().Contain("CS:tempo.worklog:ApiToken");
		raw.Should().NotContain("plaintext-token");
	}

	[Fact]
	public async Task UpdateSettingsAsync_PluginWithNullConfiguration_StillSaves()
	{
		WriteRawSettingsFile("""{ "PluginConfigurations": { "tempo.worklog": null } }""");
		var sut = CreateSut();

		await sut.UpdateSettingsAsync(_ => { }, TestContext.Current.CancellationToken);

		File.Exists(Path.Combine(_settingsDir, "settings.json.bak")).Should().BeTrue();
	}

	[Fact]
	public async Task UpdateSettingsAsync_ExistingFile_KeepsPreviousContentsAsBackup()
	{
		WriteSettingsFile(SettingsWithPlugins(("tempo.worklog", "CS:tempo.worklog:ApiToken", true)));
		var sut = CreateSut();

		await sut.UpdateSettingsAsync(settings => settings.Appearance = AppearanceMode.Dark, TestContext.Current.CancellationToken);

		var backupPath = Path.Combine(_settingsDir, "settings.json.bak");
		File.Exists(backupPath).Should().BeTrue();
		JsonSerializer.Deserialize<ApplicationSettings>(await File.ReadAllTextAsync(backupPath, TestContext.Current.CancellationToken))!
			.Appearance.Should().NotBe(AppearanceMode.Dark);
		File.Exists(Path.Combine(_settingsDir, "settings.json.tmp")).Should().BeFalse();
	}

	[Theory]
	[InlineData("{ \"StartMinimized\": true, broken")]
	[InlineData("null")]
	public async Task UpdateSettingsAsync_FileThatCouldNotBeRead_IsKeptThroughLaterSaves(string content)
	{
		WriteRawSettingsFile(content);
		var lastReadable = Path.Combine(_settingsDir, "settings.json.bak");
		await File.WriteAllTextAsync(lastReadable, "last readable", TestContext.Current.CancellationToken);
		var sut = CreateSut();

		await sut.UpdateSettingsAsync(settings => settings.StartMinimized = true, TestContext.Current.CancellationToken);

		Assert.Equal("last readable", await File.ReadAllTextAsync(lastReadable, TestContext.Current.CancellationToken));

		await sut.UpdateSettingsAsync(settings => settings.StartMinimized = false, TestContext.Current.CancellationToken);

		var kept = Assert.Single(Directory.GetFiles(_settingsDir, "settings.json.unreadable-*.bak"));
		Assert.Equal(content, await File.ReadAllTextAsync(kept, TestContext.Current.CancellationToken));
		Assert.False(CreateSut().Settings.StartMinimized);
	}

	#endregion

	#region UpdateSettingsAsync

	[Fact]
	public async Task UpdateSettingsAsync_SavesTheChangeAndItBecomesTheSettingsInUse()
	{
		var sut = CreateSut();
		var before = sut.Settings;

		var returned = await sut.UpdateSettingsAsync(settings => settings.StartMinimized = true, TestContext.Current.CancellationToken);

		returned.StartMinimized.Should().BeTrue();
		sut.Settings.Should().BeSameAs(returned).And.NotBeSameAs(before);
		before.StartMinimized.Should().BeFalse("the change is made on a copy");
		CreateSut().Settings.StartMinimized.Should().BeTrue();
	}

	[Fact]
	public async Task UpdateSettingsAsync_RaisesSettingsChanged()
	{
		var sut = CreateSut();
		var raised = 0;
		sut.SettingsChanged += (_, _) => raised++;

		await sut.UpdateSettingsAsync(settings => settings.StartMinimized = true, TestContext.Current.CancellationToken);

		raised.Should().Be(1);
	}

	[Fact]
	public async Task UpdateSettingsAsync_TwoUpdatesStartedTogether_BothSurvive()
	{
		var sut = CreateSut();

		await Task.WhenAll(
			sut.UpdateSettingsAsync(settings => settings.StartMinimized = true, TestContext.Current.CancellationToken),
			sut.UpdateSettingsAsync(settings => settings.AccentColor = "Purple", TestContext.Current.CancellationToken));

		sut.Settings.StartMinimized.Should().BeTrue();
		sut.Settings.AccentColor.Should().Be("Purple");

		var reloaded = CreateSut().Settings;
		reloaded.StartMinimized.Should().BeTrue();
		reloaded.AccentColor.Should().Be("Purple");
	}

	[Fact]
	public async Task UpdateSettingsAsync_ThrowingChange_LeavesTheSettingsAndTheFileAlone()
	{
		var sut = CreateSut();
		await sut.UpdateSettingsAsync(settings => settings.AccentColor = "Purple", TestContext.Current.CancellationToken);
		var before = sut.Settings;
		var raised = 0;
		sut.SettingsChanged += (_, _) => raised++;

		var act = () => sut.UpdateSettingsAsync(
			settings =>
			{
				settings.StartMinimized = true;
				throw new InvalidOperationException("rejected");
			},
			TestContext.Current.CancellationToken);

		await act.Should().ThrowAsync<InvalidOperationException>().WithMessage("rejected");
		sut.Settings.Should().BeSameAs(before);
		sut.Settings.StartMinimized.Should().BeFalse();
		raised.Should().Be(0);
		CreateSut().Settings.StartMinimized.Should().BeFalse();

		// The write lock was released, so the next update goes through.
		await sut.UpdateSettingsAsync(settings => settings.CheckForUpdates = false, TestContext.Current.CancellationToken);
		sut.Settings.CheckForUpdates.Should().BeFalse();
	}

	/// <summary>
	/// An update starts from the settings in use, which hold decrypted values. A plugin it says
	/// nothing about must still reach the file in the protected form.
	/// </summary>
	[Fact]
	public async Task UpdateSettingsAsync_UnrelatedChange_KeepsStoredPluginSecretsProtected()
	{
		_mockSecureStorage.Setup(s => s.Unprotect("CS:tempo.worklog:ApiToken")).Returns("plaintext-token");
		WriteSettingsFile(SettingsWithPlugins(("tempo.worklog", "CS:tempo.worklog:ApiToken", true)));
		var sut = CreateSut();

		await sut.UpdateSettingsAsync(settings => settings.StartMinimized = true, TestContext.Current.CancellationToken);
		await sut.UpdateSettingsAsync(settings => settings.CheckForUpdates = false, TestContext.Current.CancellationToken);

		var raw = await File.ReadAllTextAsync(Path.Combine(_settingsDir, "settings.json"), TestContext.Current.CancellationToken);
		raw.Should().Contain("CS:tempo.worklog:ApiToken");
		raw.Should().NotContain("plaintext-token");

		var backup = await File.ReadAllTextAsync(Path.Combine(_settingsDir, "settings.json.bak"), TestContext.Current.CancellationToken);
		backup.Should().NotContain("plaintext-token");

		sut.Settings.PluginConfigurations["tempo.worklog"]["ApiToken"].Should().Be("plaintext-token");
		sut.Settings.EnabledPlugins["tempo.worklog"].Should().BeTrue();
	}

	/// <summary>
	/// The credential store hands the placeholder back when it can't be read. The token in use must
	/// not end up in the file because of that.
	/// </summary>
	[Fact]
	public async Task UpdateSettingsAsync_StoreFailsDuringAnUnrelatedChange_KeepsThePlaceholderInTheFile()
	{
		const string placeholder = "CS:tempo.worklog:ApiToken";
		_mockSecureStorage.Setup(s => s.Unprotect(placeholder)).Returns("plaintext-token");
		WriteSettingsFile(SettingsWithPlugins(("tempo.worklog", placeholder, true)));
		var sut = CreateSut();
		_mockSecureStorage.Setup(s => s.Unprotect(placeholder)).Returns(placeholder);

		await sut.UpdateSettingsAsync(settings => settings.StartMinimized = true, TestContext.Current.CancellationToken);

		Assert.Equal(placeholder, await ReadStoredTokenAsync());
		Assert.Equal("plaintext-token", sut.Settings.PluginConfigurations["tempo.worklog"]["ApiToken"]);
	}

	[Fact]
	public async Task UpdateSettingsAsync_UnrelatedChange_DoesNotReadTheStore()
	{
		const string placeholder = "CS:tempo.worklog:ApiToken";
		_mockSecureStorage.Setup(s => s.Unprotect(placeholder)).Returns("plaintext-token");
		WriteSettingsFile(SettingsWithPlugins(("tempo.worklog", placeholder, true)));
		var sut = CreateSut();
		_mockSecureStorage.Invocations.Clear();

		await sut.UpdateSettingsAsync(settings => settings.StartMinimized = true, TestContext.Current.CancellationToken);

		_mockSecureStorage.Verify(s => s.Unprotect(placeholder), Times.Never);
	}

	/// <summary>
	/// A new secret goes to the store under the same placeholder, so only the store knows it changed.
	/// </summary>
	[Fact]
	public async Task UpdateSettingsAsync_NewSecretUnderTheSamePlaceholder_IsInUseAfterTheSave()
	{
		const string placeholder = "CS:tempo.worklog:ApiToken";
		_mockSecureStorage.Setup(s => s.Unprotect(placeholder)).Returns("old-token");
		WriteSettingsFile(SettingsWithPlugins(("tempo.worklog", placeholder, true)));
		var sut = CreateSut();
		_mockSecureStorage.Setup(s => s.Unprotect(placeholder)).Returns("new-token");

		await sut.UpdateSettingsAsync(
			settings => settings.PluginConfigurations["tempo.worklog"]["ApiToken"] = placeholder,
			TestContext.Current.CancellationToken);

		Assert.Equal("new-token", sut.Settings.PluginConfigurations["tempo.worklog"]["ApiToken"]);

		await sut.UpdateSettingsAsync(settings => settings.StartMinimized = true, TestContext.Current.CancellationToken);

		Assert.Equal(placeholder, await ReadStoredTokenAsync());
		Assert.Equal("new-token", sut.Settings.PluginConfigurations["tempo.worklog"]["ApiToken"]);
	}

	[Fact]
	public async Task UpdateSettingsAsync_StoreFailedAtLoad_KeepsThePlaceholderAndReadsTheSecretLater()
	{
		const string placeholder = "CS:tempo.worklog:ApiToken";
		WriteSettingsFile(SettingsWithPlugins(("tempo.worklog", placeholder, true)));
		var sut = CreateSut();
		Assert.Equal(placeholder, sut.Settings.PluginConfigurations["tempo.worklog"]["ApiToken"]);
		_mockSecureStorage.Setup(s => s.Unprotect(placeholder)).Returns("plaintext-token");

		await sut.UpdateSettingsAsync(settings => settings.StartMinimized = true, TestContext.Current.CancellationToken);

		Assert.Equal(placeholder, await ReadStoredTokenAsync());
		Assert.Equal("plaintext-token", sut.Settings.PluginConfigurations["tempo.worklog"]["ApiToken"]);
	}

	private async Task<string> ReadStoredTokenAsync()
	{
		var json = await File.ReadAllTextAsync(Path.Combine(_settingsDir, "settings.json"), TestContext.Current.CancellationToken);
		return JsonSerializer.Deserialize<ApplicationSettings>(json)!.PluginConfigurations["tempo.worklog"]["ApiToken"];
	}

	[Fact]
	public async Task UpdateSettingsAsync_ChangedPluginValue_IsWrittenAsGiven()
	{
		_mockSecureStorage.Setup(s => s.Unprotect("CS:tempo.worklog:ApiToken")).Returns("plaintext-token");
		WriteSettingsFile(SettingsWithPlugins(
			("tempo.worklog", "CS:tempo.worklog:ApiToken", true),
			("gorang3.worklog", "CS:gorang3.worklog:ApiToken", true)));
		var sut = CreateSut();

		await sut.UpdateSettingsAsync(
			settings => settings.PluginConfigurations["tempo.worklog"]["ApiToken"] = "CS:tempo.worklog:ApiToken2",
			TestContext.Current.CancellationToken);

		var onDisk = JsonSerializer.Deserialize<ApplicationSettings>(
			await File.ReadAllTextAsync(Path.Combine(_settingsDir, "settings.json"), TestContext.Current.CancellationToken))!;
		onDisk.PluginConfigurations["tempo.worklog"]["ApiToken"].Should().Be("CS:tempo.worklog:ApiToken2");
		onDisk.PluginConfigurations["gorang3.worklog"]["ApiToken"].Should().Be("CS:gorang3.worklog:ApiToken");
	}

	#endregion

	#region Environment-specific path

	[Fact]
	public void Constructor_CreatesEnvironmentSpecificDirectory()
	{
		CreateSut();

		Directory.Exists(_settingsDir).Should().BeTrue();
	}

	#endregion
}
