using Avalonia.Media;
using Avalonia.Styling;
using FluentAssertions;
using WorkTracker.Avalonia.Models;
using WorkTracker.Avalonia.Services;

namespace WorkTracker.Avalonia.Tests.Services;

public class AppearanceServiceTests
{
	[Theory]
	[InlineData(AppearanceMode.Light, "Light")]
	[InlineData(AppearanceMode.Dark, "Dark")]
	[InlineData(AppearanceMode.System, "Default")]
	[InlineData("no such mode", "Default")]
	public Task Apply_RequestsTheVariantOfTheMode(string mode, string expectedVariant) => InRestoredApp((app, sut) =>
	{
		sut.Apply(mode, AccentColorCatalog.System);

		app.RequestedThemeVariant!.Key.Should().Be(expectedVariant);
	});

	[Theory]
	[InlineData(AppearanceMode.Light)]
	[InlineData(AppearanceMode.Dark)]
	public Task Apply_NamedAccent_GivesAccentTextReadableOnTheContentBackground(string mode) => InRestoredApp((app, sut) =>
	{
		sut.Apply(mode, "Orange");

		var surface = Brush(app, "AppBackground");
		AccentPalette.Contrast(Brush(app, "AccentText"), surface).Should().BeGreaterThanOrEqualTo(4.5);
		AccentPalette.Contrast(Brush(app, "AccentForeground"), Brush(app, "Accent")).Should().BeGreaterThanOrEqualTo(2.2);
	});

	[Theory]
	[InlineData(AppearanceMode.Light)]
	[InlineData(AppearanceMode.Dark)]
	public Task Apply_NamedAccent_GivesAccentTextReadableOnTheTintOverACard(string mode) => InRestoredApp((app, sut) =>
	{
		sut.Apply(mode, "Blue");

		var card = AccentPalette.Composite(Brush(app, "CardBackground"), Brush(app, "AppBackground"));
		AccentPalette.Contrast(Brush(app, "AccentText"), AccentPalette.Composite(Brush(app, "AccentTint"), card)).Should().BeGreaterThanOrEqualTo(4.5);
	});

	/// <summary>
	/// Tickets of the other projects take the colors of the day overview's palette, shifted until
	/// they read as text where accent text does.
	/// </summary>
	[Theory]
	[InlineData(AppearanceMode.Light)]
	[InlineData(AppearanceMode.Dark)]
	public Task Apply_GivesEveryProjectColorATextReadableOnTheContentAndTheTint(string mode) => InRestoredApp((app, sut) =>
	{
		sut.Apply(mode, "Blue");

		var surface = Brush(app, "AppBackground");
		var tintOverCard = AccentPalette.Composite(Brush(app, "AccentTint"), AccentPalette.Composite(Brush(app, "CardBackground"), surface));
		foreach (var slot in Enumerable.Range(2, 5))
		{
			var text = Brush(app, $"CategoryText{slot}");
			AccentPalette.Contrast(text, surface).Should().BeGreaterThanOrEqualTo(4.5, $"CategoryText{slot} on the content");
			AccentPalette.Contrast(text, tintOverCard).Should().BeGreaterThanOrEqualTo(4.5, $"CategoryText{slot} on the tint");
		}
	});

	[Fact]
	public Task Apply_AnotherAccent_ChangesTheAccentBrushesAndTheFluentAccent() => InRestoredApp((app, sut) =>
	{
		sut.Apply(AppearanceMode.Light, "Orange");
		var orange = Brush(app, "Accent");

		sut.Apply(AppearanceMode.Light, "Green");

		Brush(app, "Accent").Should().NotBe(orange);
		app.TryGetResource("SystemAccentColor", app.ActualThemeVariant, out var fluentAccent).Should().BeTrue();
		// Fluent shifts the shade per variant itself, so it gets the picked color as it is
		fluentAccent.Should().Be(Color.FromUInt32(0xFF000000 | AccentColorCatalog.FindRgb("Green")!.Value));
	});

	/// <summary>
	/// The Fluent theme fills a checked box and an accent button with the picked color and white on
	/// it, while the accent token is the shifted fill with its foreground; in dark they differ.
	/// </summary>
	[Theory]
	[InlineData(AppearanceMode.Light)]
	[InlineData(AppearanceMode.Dark)]
	public Task Apply_FluentChecksSwitchesAndAccentButtons_TakeTheAccentFillAndForeground(string mode) => InRestoredApp((app, sut) =>
	{
		Assert.SkipWhen(PlatformDesign.Current == DesignPlatform.MacOS, "macOS keeps the Fluent checks: its fill is the picked color");

		sut.Apply(mode, AccentColorCatalog.System);

		var fill = Brush(app, "Accent");
		var foreground = Brush(app, "AccentForeground");
		foreach (var key in new[] { "CheckBoxCheckBackgroundFillChecked", "RadioButtonOuterEllipseCheckedFill", "ToggleSwitchFillOn", "AccentButtonBackground" })
		{
			Brush(app, key).Should().Be(fill, key);
		}
		foreach (var key in new[] { "CheckBoxCheckGlyphForegroundChecked", "RadioButtonCheckGlyphFill", "ToggleSwitchKnobFillOn", "AccentButtonForeground" })
		{
			Brush(app, key).Should().Be(foreground, key);
		}
	});

	/// <summary>
	/// The accent is derived for one variant, so a switch of the variant alone has to derive it again.
	/// </summary>
	[Fact]
	public Task VariantChange_RederivesTheAccentForTheNewVariant() => InRestoredApp((app, sut) =>
	{
		sut.Apply(AppearanceMode.Light, "Graphite");

		app.RequestedThemeVariant = ThemeVariant.Dark;

		AccentPalette.Contrast(Brush(app, "AccentText"), Brush(app, "AppBackground")).Should().BeGreaterThanOrEqualTo(4.5);
	});

	private static Color Brush(global::Avalonia.Application app, string key)
	{
		app.TryGetResource(key, app.ActualThemeVariant, out var value).Should().BeTrue($"{key} should be defined");
		return value.Should().BeAssignableTo<ISolidColorBrush>().Subject.Color;
	}

	// The application is shared by every UI test, so it gets back the appearance it had.
	private static Task InRestoredApp(Action<global::Avalonia.Application, AppearanceService> body) => UiThread.Dispatch(() =>
	{
		var app = global::Avalonia.Application.Current!;
		var variant = app.RequestedThemeVariant;
		using var sut = new AppearanceService(app);
		try
		{
			body(app, sut);
		}
		finally
		{
			sut.Apply(AppearanceMode.System, AccentColorCatalog.System);
			app.RequestedThemeVariant = variant;
		}
	});
}
