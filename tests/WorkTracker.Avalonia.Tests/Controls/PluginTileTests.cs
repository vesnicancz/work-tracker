using Avalonia.Media;
using FluentAssertions;
using WorkTracker.Avalonia.Controls;

namespace WorkTracker.Avalonia.Tests.Controls;

public class PluginTileTests
{
	[Theory]
	[InlineData("#0B6BD3", 0x0B, 0x6B, 0xD3)]
	[InlineData(" #e5484d ", 0xE5, 0x48, 0x4D)]
	[InlineData("#F80", 0xFF, 0x88, 0x00)]
	public void ResolveColor_TakesAnOpaqueHexColor(string color, byte r, byte g, byte b)
	{
		PluginTile.ResolveColor(color).Should().Be(Color.FromRgb(r, g, b));
	}

	[Theory]
	[InlineData(null)]
	[InlineData("")]
	[InlineData("red")]
	[InlineData("0B6BD3")]
	[InlineData("#80FF0000")]
	[InlineData("#GGGGGG")]
	[InlineData("#12345")]
	public void ResolveColor_OtherwiseIsGray(string? color)
	{
		PluginTile.ResolveColor(color).Should().Be(PluginTile.FallbackColor);
	}

	[Fact]
	public Task ResolveSymbol_KnownName_IsTheName() => UiThread.Dispatch(() =>
	{
		PluginTile.ResolveSymbol("clock-arrow-up").Should().Be("clock-arrow-up");
	});

	[Theory]
	[InlineData(null)]
	[InlineData("")]
	[InlineData("no-such-icon")]
	public Task ResolveSymbol_UnknownName_IsThePuzzlePiece(string? name) => UiThread.Dispatch(() =>
	{
		PluginTile.ResolveSymbol(name).Should().Be(PluginTile.FallbackSymbol);
		Icon.TryGetGeometry(PluginTile.FallbackSymbol, out _).Should().BeTrue();
	});
}
