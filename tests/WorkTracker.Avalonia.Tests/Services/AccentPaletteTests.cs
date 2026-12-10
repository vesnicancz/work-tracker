using Avalonia.Media;
using FluentAssertions;
using WorkTracker.Avalonia.Models;
using WorkTracker.Avalonia.Services;

namespace WorkTracker.Avalonia.Tests.Services;

public class AccentPaletteTests
{
	private static readonly Color WindowsLightSurface = Color.Parse("#F9F9FB");
	private static readonly Color WindowsDarkSurface = Color.Parse("#272A31");
	private static readonly Color MacLightSurface = Color.Parse("#FFFFFF");
	private static readonly Color MacDarkSurface = Color.Parse("#1E1E21");

	private static Color Surface(DesignPlatform platform, bool isDark) => (platform, isDark) switch
	{
		(DesignPlatform.MacOS, false) => MacLightSurface,
		(DesignPlatform.MacOS, true) => MacDarkSurface,
		(_, false) => WindowsLightSurface,
		_ => WindowsDarkSurface
	};

	public static TheoryData<string, DesignPlatform, bool> EveryCatalogColor()
	{
		var data = new TheoryData<string, DesignPlatform, bool>();
		foreach (var color in AccentColorCatalog.Colors)
		{
			foreach (var platform in new[] { DesignPlatform.Windows, DesignPlatform.MacOS })
			{
				foreach (var isDark in new[] { false, true })
				{
					data.Add(color.Name, platform, isDark);
				}
			}
		}

		return data;
	}

	[Theory]
	[MemberData(nameof(EveryCatalogColor))]
	public void Derive_AccentText_IsReadableOnTheSurface(string name, DesignPlatform platform, bool isDark)
	{
		var accent = Color.FromUInt32(0xFF000000 | AccentColorCatalog.FindRgb(name)!.Value);
		var surface = Surface(platform, isDark);

		var colors = AccentPalette.Derive(accent, isDark, platform, [surface]);

		AccentPalette.Contrast(colors.Text, surface).Should().BeGreaterThanOrEqualTo(4.5);
	}

	[Theory]
	[MemberData(nameof(EveryCatalogColor))]
	public void Derive_AccentText_IsReadableOnTheTintOverEverySurface(string name, DesignPlatform platform, bool isDark)
	{
		var accent = Color.FromUInt32(0xFF000000 | AccentColorCatalog.FindRgb(name)!.Value);
		var surface = Surface(platform, isDark);
		var card = AccentPalette.Composite(Color.Parse(isDark ? "#12FFFFFF" : "#F5F5F7"), surface);

		var colors = AccentPalette.Derive(accent, isDark, platform, [surface, card]);

		AccentPalette.Contrast(colors.Text, card).Should().BeGreaterThanOrEqualTo(4.5);
		AccentPalette.Contrast(colors.Text, AccentPalette.Composite(colors.Tint, surface)).Should().BeGreaterThanOrEqualTo(4.5);
		AccentPalette.Contrast(colors.Text, AccentPalette.Composite(colors.Tint, card)).Should().BeGreaterThanOrEqualTo(4.5);
	}

	[Theory]
	[InlineData(DesignPlatform.MacOS, false, 31)]
	[InlineData(DesignPlatform.MacOS, true, 56)]
	[InlineData(DesignPlatform.Windows, false, 26)]
	[InlineData(DesignPlatform.Windows, true, 41)]
	public void Derive_Tint_IsTheFillSeeThrough(DesignPlatform platform, bool isDark, byte alpha)
	{
		var colors = AccentPalette.Derive(Color.Parse("#0078D4"), isDark, platform, [Surface(platform, isDark)]);

		colors.Tint.Should().Be(Color.FromArgb(alpha, colors.Fill.R, colors.Fill.G, colors.Fill.B));
	}

	[Fact]
	public void Composite_HalfTransparentWhiteOverBlack_IsMidGray()
	{
		AccentPalette.Composite(Color.FromArgb(128, 255, 255, 255), Colors.Black).Should().Be(Color.FromRgb(128, 128, 128));
	}

	[Theory]
	[MemberData(nameof(EveryCatalogColor))]
	public void Derive_Foreground_IsBlackOrWhite_AndReadableOnTheFill(string name, DesignPlatform platform, bool isDark)
	{
		var accent = Color.FromUInt32(0xFF000000 | AccentColorCatalog.FindRgb(name)!.Value);

		var colors = AccentPalette.Derive(accent, isDark, platform, [Surface(platform, isDark)]);

		colors.Foreground.Should().BeOneOf(Colors.Black, Colors.White);
		AccentPalette.Contrast(colors.Foreground, colors.Fill).Should().BeGreaterThanOrEqualTo(2.2);
	}

	[Fact]
	public void Derive_LightFill_GetsBlackForeground()
	{
		var colors = AccentPalette.Derive(Color.Parse("#60CDFF"), true, DesignPlatform.MacOS, [MacDarkSurface]);

		colors.Foreground.Should().Be(Colors.Black);
	}

	[Fact]
	public void Derive_DarkFill_GetsWhiteForeground()
	{
		var colors = AccentPalette.Derive(Color.Parse("#005FB8"), false, DesignPlatform.MacOS, [MacLightSurface]);

		colors.Foreground.Should().Be(Colors.White);
	}

	[Fact]
	public void Derive_Windows_DarkensTheFillInTheLightVariant()
	{
		var accent = Color.Parse("#0078D4");

		var colors = AccentPalette.Derive(accent, false, DesignPlatform.Windows, [WindowsLightSurface]);

		colors.Fill.ToHsl().L.Should().BeLessThan(accent.ToHsl().L);
	}

	[Fact]
	public void Derive_Windows_LightensTheFillInTheDarkVariant()
	{
		var accent = Color.Parse("#0078D4");

		var colors = AccentPalette.Derive(accent, true, DesignPlatform.Windows, [WindowsDarkSurface]);

		colors.Fill.ToHsl().L.Should().BeGreaterThan(accent.ToHsl().L);
	}

	[Theory]
	[InlineData(false)]
	[InlineData(true)]
	public void Derive_MacOS_KeepsTheFillEqualToTheAccent(bool isDark)
	{
		var accent = Color.Parse("#007AFF");

		var colors = AccentPalette.Derive(accent, isDark, DesignPlatform.MacOS, [Surface(DesignPlatform.MacOS, isDark)]);

		colors.Fill.Should().Be(accent);
	}

	[Fact]
	public void Contrast_BlackOnWhite_Is21()
	{
		AccentPalette.Contrast(Colors.Black, Colors.White).Should().BeApproximately(21, 0.001);
	}
}
