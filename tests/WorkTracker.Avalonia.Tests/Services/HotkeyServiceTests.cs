using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using WorkTracker.Avalonia.Models;
using WorkTracker.Avalonia.Services;

namespace WorkTracker.Avalonia.Tests.Services;

public class HotkeyServiceTests
{
	/// <summary>
	/// The trigger is handed to the desktop in the freedesktop.org shortcuts syntax: modifiers out
	/// of CTRL/ALT/SHIFT/NUM/LOGO in upper case, then a key named after its xkbcommon keysym. The
	/// keysym for the W key is a lowercase 'w' regardless of Shift, and an upper-case 'W' would
	/// either bind the wrong key or be rejected.
	/// </summary>
	[Fact]
	public void NewWorkEntryTrigger_UsesTheShortcutsSpecSyntax()
	{
		HotkeyService.NewWorkEntryTrigger.Should().Be("CTRL+SHIFT+w");
	}

	/// <summary>
	/// The desktop files a bound shortcut under this id and remembers it across restarts, so
	/// changing it would silently orphan every user's existing binding.
	/// </summary>
	[Fact]
	public void NewWorkEntryShortcutId_IsStable()
	{
		HotkeyService.NewWorkEntryShortcutId.Should().Be("new-work-entry");
	}

	[Fact]
	public void ShortcutIds_AreStable()
	{
		HotkeyService.ShortcutId(GlobalShortcutAction.NewWorkEntry).Should().Be("new-work-entry");
		HotkeyService.ShortcutId(GlobalShortcutAction.ShowMainWindow).Should().Be("show-main-window");
	}

	/// <summary>
	/// Keys another action has are refused before anything is registered. On Linux the desktop
	/// assigns the keys, and nothing is changed here.
	/// </summary>
	[Fact]
	public void TryChange_KeysOfTheOtherAction_AreInUse()
	{
		Assert.SkipWhen(OperatingSystem.IsLinux(), "On Linux the desktop assigns the keys");
		var settings = new ApplicationSettings();
		settings.GlobalShortcuts[nameof(GlobalShortcutAction.ShowMainWindow)] = "Ctrl+Alt+K";
		using var service = Create(settings);

		service.TryChange(GlobalShortcutAction.NewWorkEntry, "Ctrl+Alt+K").Should().Be(GlobalShortcutChange.InUse);
		service.TryChange(GlobalShortcutAction.ShowMainWindow, "Ctrl+Shift+W").Should().Be(GlobalShortcutChange.InUse);
	}

	/// <summary>
	/// The keys the user took away must not come back with the next start.
	/// </summary>
	[Fact]
	public void StoredGesture_KeysTakenAway_StayAway()
	{
		var settings = new ApplicationSettings();
		settings.GlobalShortcuts[nameof(GlobalShortcutAction.NewWorkEntry)] = null;

		Assert.Null(HotkeyService.StoredGesture(settings, GlobalShortcutAction.NewWorkEntry));
	}

	[Theory]
	[InlineData("Ctrl+Alt+K", "Ctrl+Alt+K")]
	[InlineData("W", ApplicationSettings.DefaultNewWorkEntryShortcut)]
	[InlineData("no keys", ApplicationSettings.DefaultNewWorkEntryShortcut)]
	public void StoredGesture_KeysThatAreNotAllowed_GiveWayToTheDefault(string stored, string expected)
	{
		var settings = new ApplicationSettings();
		settings.GlobalShortcuts[nameof(GlobalShortcutAction.NewWorkEntry)] = stored;

		Assert.Equal(GlobalShortcut.TryParse(expected), HotkeyService.StoredGesture(settings, GlobalShortcutAction.NewWorkEntry));
	}

	[Fact]
	public void StoredGesture_NothingStored_IsTheDefault()
	{
		var settings = new ApplicationSettings();

		Assert.Equal(
			GlobalShortcut.TryParse(ApplicationSettings.DefaultNewWorkEntryShortcut),
			HotkeyService.StoredGesture(settings, GlobalShortcutAction.NewWorkEntry));
		Assert.Null(HotkeyService.StoredGesture(settings, GlobalShortcutAction.ShowMainWindow));
	}

	private static HotkeyService Create(ApplicationSettings settings)
	{
		var settingsService = new Mock<ISettingsService>();
		settingsService.SetupGet(s => s.Settings).Returns(settings);
		return new HotkeyService(
			NullLogger<HotkeyService>.Instance,
			Mock.Of<ILocalizationService>(),
			Mock.Of<IDesktopIntegrationService>(),
			Mock.Of<IMainWindowAccessor>(),
			settingsService.Object);
	}
}
