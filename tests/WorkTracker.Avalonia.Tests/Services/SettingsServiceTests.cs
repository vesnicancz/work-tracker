using System.Text.Json;
using FluentAssertions;
using Microsoft.Extensions.Logging;
using Moq;
using WorkTracker.Application.Services;
using WorkTracker.Avalonia.Models;
using WorkTracker.Avalonia.Services;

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
