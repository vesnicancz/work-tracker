using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;
using WorkTracker.Avalonia.Models;

namespace WorkTracker.Avalonia.Services;

/// <summary>
/// Switches the light/dark variant and keeps the accent brushes up to date. The variant is
/// Avalonia's own: the token files hold a light and a dark dictionary and the framework picks one,
/// following the operating system by itself in <see cref="AppearanceMode.System"/>. The accent
/// brushes depend on both the accent color and the variant, so they are computed here and written
/// over the tokens whenever either changes.
/// </summary>
public sealed class AppearanceService : IAppearanceService
{
	// What the operating system's accent falls back to where it reports none
	private static readonly Color DefaultWindowsAccent = Color.FromRgb(0x00, 0x78, 0xD4);
	private static readonly Color DefaultMacAccent = Color.FromRgb(0x00, 0x7A, 0xFF);

	private readonly global::Avalonia.Application _app;
	private string _accentColor = AccentColorCatalog.System;

	public AppearanceService(global::Avalonia.Application app)
	{
		_app = app;
		_app.ActualThemeVariantChanged += (_, _) => ApplyAccent();

		if (_app.PlatformSettings is { } platformSettings)
		{
			// Raised off the UI thread on some platforms
			platformSettings.ColorValuesChanged += (_, _) => Dispatcher.UIThread.Post(ApplyAccent);
		}

		ApplyAccent();
	}

	public void Apply(string mode, string accentColor)
	{
		_accentColor = AccentColorCatalog.Normalize(accentColor);

		var variantBefore = _app.ActualThemeVariant;
		_app.RequestedThemeVariant = AppearanceMode.Normalize(mode) switch
		{
			AppearanceMode.Light => ThemeVariant.Light,
			AppearanceMode.Dark => ThemeVariant.Dark,
			_ => ThemeVariant.Default
		};

		// A change of the variant has already repainted the accent, through ActualThemeVariantChanged
		if (_app.ActualThemeVariant == variantBefore)
		{
			ApplyAccent();
		}
	}

	private void ApplyAccent()
	{
		var variant = _app.ActualThemeVariant;
		var isDark = variant == ThemeVariant.Dark;
		var content = FindColor("AppBackground", variant) ?? (isDark ? Colors.Black : Colors.White);
		// Accent text shows on the content, on its alternate rows and on its cards
		Color[] surfaces =
		[
			content,
			.. new[] { "RowAlternateBackground", "CardBackground" }
				.Select(key => FindColor(key, variant))
				.OfType<Color>()
				.Select(color => AccentPalette.Composite(color, content))
		];

		var picked = ResolveAccent();
		var accent = AccentPalette.Derive(picked, isDark, PlatformDesign.Current, surfaces);

		var resources = _app.Resources;
		resources["Accent"] = new SolidColorBrush(accent.Fill);
		resources["AccentForeground"] = new SolidColorBrush(accent.Foreground);
		resources["AccentText"] = new SolidColorBrush(accent.Text);
		resources["AccentTint"] = new SolidColorBrush(accent.Tint);

		// The Fluent theme paints its own controls (check boxes, sliders, focus, selection) from these.
		// It picks a lighter shade in the dark variant and a darker one in the light variant by
		// itself, so the shades start from the picked color, not from the already shifted fill.
		resources["SystemAccentColor"] = picked;
		resources["SystemAccentColorLight1"] = AccentPalette.ShiftLightness(picked, 0.09);
		resources["SystemAccentColorLight2"] = AccentPalette.ShiftLightness(picked, 0.18);
		resources["SystemAccentColorLight3"] = AccentPalette.ShiftLightness(picked, 0.27);
		resources["SystemAccentColorDark1"] = AccentPalette.ShiftLightness(picked, -0.055);
		resources["SystemAccentColorDark2"] = AccentPalette.ShiftLightness(picked, -0.11);
		resources["SystemAccentColorDark3"] = AccentPalette.ShiftLightness(picked, -0.165);
	}

	private Color? FindColor(string key, ThemeVariant variant) =>
		_app.TryGetResource(key, variant, out var resource) && resource is ISolidColorBrush brush ? brush.Color : null;

	private Color ResolveAccent()
	{
		if (AccentColorCatalog.FindRgb(_accentColor) is { } rgb)
		{
			return Color.FromUInt32(0xFF000000 | rgb);
		}

		if (_app.PlatformSettings?.GetColorValues().AccentColor1 is { A: > 0 } systemAccent)
		{
			return systemAccent;
		}

		return PlatformDesign.Current == DesignPlatform.MacOS ? DefaultMacAccent : DefaultWindowsAccent;
	}
}
