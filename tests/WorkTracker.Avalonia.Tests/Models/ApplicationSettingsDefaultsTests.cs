using FluentAssertions;
using WorkTracker.Avalonia.Models;

namespace WorkTracker.Avalonia.Tests.Models;

public class ApplicationSettingsDefaultsTests
{
	[Theory]
	[InlineData(false, CloseWindowBehavior.MinimizeToTray)]
	[InlineData(true, CloseWindowBehavior.ExitApplication)]
	public void ClosingTheWindow_ExitsByDefault_OnlyOnLinux(bool isLinux, CloseWindowBehavior expected)
	{
		ApplicationSettings.DefaultCloseWindowBehavior(isLinux).Should().Be(expected);
	}

	[Fact]
	public void NewSettings_TakeTheDefaultOfTheRunningSystem()
	{
		new ApplicationSettings().CloseWindowBehavior
			.Should().Be(ApplicationSettings.DefaultCloseWindowBehavior(OperatingSystem.IsLinux()));
	}
}
