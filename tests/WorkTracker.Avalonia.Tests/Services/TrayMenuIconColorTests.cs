using Avalonia.Media;
using FluentAssertions;
using WorkTracker.Avalonia.Services;

namespace WorkTracker.Avalonia.Tests.Services;

public class TrayMenuIconColorTests
{
	private static readonly Color Grey = Color.FromRgb(0x80, 0x80, 0x80);

	[Theory]
	[InlineData("plus")]
	[InlineData("stop")]
	[InlineData("star")]
	[InlineData("template")]
	[InlineData("power")]
	public void MenuIconColor_ItemsThatAct_HaveTheirOwnColor(string symbol)
	{
		TrayIconService.MenuIconColor(symbol).Should().NotBe(Grey);
	}

	[Theory]
	[InlineData("window")]
	[InlineData("tray")]
	public void MenuIconColor_OtherItems_AreGrey(string symbol)
	{
		TrayIconService.MenuIconColor(symbol).Should().Be(Grey);
	}

	[Fact]
	public void MenuIconColor_StopAndExit_Differ()
	{
		TrayIconService.MenuIconColor("stop").Should().NotBe(TrayIconService.MenuIconColor("power"));
	}
}
