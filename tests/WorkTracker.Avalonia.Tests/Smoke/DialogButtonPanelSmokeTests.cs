using Avalonia.Controls;
using FluentAssertions;
using WorkTracker.Avalonia.Controls;
using WorkTracker.Avalonia.Services;

namespace WorkTracker.Avalonia.Tests.Smoke;

public class DialogButtonPanelSmokeTests
{
	[Theory]
	[InlineData(DesignPlatform.Windows, false)]
	[InlineData(DesignPlatform.Linux, false)]
	[InlineData(DesignPlatform.MacOS, true)]
	public void PutsMainActionLast_OnlyOnMacOS(DesignPlatform platform, bool expected)
	{
		DialogButtonPanel.PutsMainActionLast(platform).Should().Be(expected);
	}

	[Fact]
	public Task Buttons_StandInTheOrderOfTheRunningPlatform() => UiThread.Dispatch(() =>
	{
		var main = new Button();
		var close = new Button();
		var panel = new DialogButtonPanel { Children = { main, close } };
		var window = new Window { Content = panel };
		window.Show();

		try
		{
			Control[] expected = DialogButtonPanel.PutsMainActionLast(PlatformDesign.Current) ? [close, main] : [main, close];
			panel.Children.Should().Equal(expected);
		}
		finally
		{
			window.Close();
		}
	});
}
