using Avalonia.Input;
using FluentAssertions;
using WorkTracker.Avalonia.Services;

namespace WorkTracker.Avalonia.Tests.Services;

public class AppShortcutsTests
{
	[Theory]
	[InlineData(DesignPlatform.MacOS)]
	[InlineData(DesignPlatform.Windows)]
	[InlineData(DesignPlatform.Linux)]
	public void GestureOf_GivesEveryCommandKeysOfItsOwn(DesignPlatform platform)
	{
		var gestures = Enum.GetValues<AppShortcut>().Select(shortcut => AppShortcuts.GestureOf(shortcut, platform)).ToList();

		gestures.Should().OnlyHaveUniqueItems();
	}

	/// <summary>
	/// Command-period alone cancels on macOS, so stopping the work takes Shift as well.
	/// </summary>
	[Fact]
	public void StopWork_OnMacOS_IsShiftCommandPeriod()
	{
		AppShortcuts.Format(AppShortcut.StopWork, DesignPlatform.MacOS).Should().Be("⇧⌘.");
	}

	[Theory]
	[InlineData(AppShortcut.NewEntry, DesignPlatform.MacOS, "⌘N")]
	[InlineData(AppShortcut.PreviousDay, DesignPlatform.MacOS, "⌘[")]
	[InlineData(AppShortcut.SubmitWorklogs, DesignPlatform.MacOS, "⇧⌘S")]
	[InlineData(AppShortcut.NewEntry, DesignPlatform.Windows, "Ctrl+N")]
	[InlineData(AppShortcut.StopWork, DesignPlatform.Windows, "Ctrl+.")]
	[InlineData(AppShortcut.PreviousDay, DesignPlatform.Windows, "Alt+←")]
	[InlineData(AppShortcut.SubmitWorklogs, DesignPlatform.Linux, "Ctrl+Shift+S")]
	[InlineData(AppShortcut.Settings, DesignPlatform.Windows, "Ctrl+,")]
	public void Format_WritesTheKeysAsTheSystemDoes(AppShortcut shortcut, DesignPlatform platform, string expected)
	{
		AppShortcuts.Format(shortcut, platform).Should().Be(expected);
	}

	[Fact]
	public void Format_OnMacOS_OrdersTheModifiersAsTheSystem()
	{
		var gesture = new KeyGesture(Key.K, KeyModifiers.Meta | KeyModifiers.Shift | KeyModifiers.Alt | KeyModifiers.Control);

		AppShortcuts.Format(gesture, DesignPlatform.MacOS).Should().Be("⌃⌥⇧⌘K");
	}
}
