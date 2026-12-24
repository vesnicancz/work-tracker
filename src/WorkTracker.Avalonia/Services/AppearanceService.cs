using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Platform;
using Avalonia.Styling;
using Avalonia.Threading;
using WorkTracker.Avalonia.Controls;
using WorkTracker.Avalonia.Models;

namespace WorkTracker.Avalonia.Services;

/// <summary>
/// Switches the light/dark variant and keeps the accent brushes up to date. The variant is
/// Avalonia's own: the token files hold a light and a dark dictionary and the framework picks one,
/// following the operating system by itself in <see cref="AppearanceMode.System"/>. The accent
/// brushes depend on both the accent color and the variant, so they are computed here and written
/// over the tokens whenever either changes.
/// </summary>
public sealed class AppearanceService : IAppearanceService, IDisposable
{
	// What the operating system's accent falls back to where it reports none
	private static readonly Color DefaultWindowsAccent = Color.FromRgb(0x00, 0x78, 0xD4);
	private static readonly Color DefaultMacAccent = Color.FromRgb(0x00, 0x7A, 0xFF);

	private readonly global::Avalonia.Application _app;
	private string _accentColor = AccentColorCatalog.System;

	public AppearanceService(global::Avalonia.Application app)
	{
		_app = app;
		_app.ActualThemeVariantChanged += OnThemeVariantChanged;

		if (_app.PlatformSettings is { } platformSettings)
		{
			platformSettings.ColorValuesChanged += OnColorValuesChanged;
		}

		ApplyAccent();
	}

	/// <summary>
	/// Stops following the application: it outlives this service, and one that went on following it
	/// would write its own accent over the brushes at every change of the variant.
	/// </summary>
	public void Dispose()
	{
		_app.ActualThemeVariantChanged -= OnThemeVariantChanged;

		if (_app.PlatformSettings is { } platformSettings)
		{
			platformSettings.ColorValuesChanged -= OnColorValuesChanged;
		}
	}

	private void OnThemeVariantChanged(object? sender, EventArgs e) => ApplyAccent();

	// Raised off the UI thread on some platforms
	private void OnColorValuesChanged(object? sender, PlatformColorValues e) => Dispatcher.UIThread.Post(ApplyAccent);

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

		// Tickets take the color of their project as the day overview draws it: the accent for the
		// first project, the fills of the palette for the others, shifted until they read as text
		var textBackgrounds = AccentPalette.TextBackgrounds(surfaces, accent.Tint);
		for (var slot = ThemeBrush.FirstPaletteSlot; slot <= ThemeBrush.LastPaletteSlot; slot++)
		{
			if (FindColor($"CategoryFill{slot}", variant) is { } categoryFill)
			{
				resources[$"CategoryText{slot}"] = new SolidColorBrush(AccentPalette.ReadableText(categoryFill, isDark, textBackgrounds));
			}
		}

		// A focused text field: Windows turns its bottom edge into a line of the accent, 2 high, and
		// macOS lays a ring of the accent around it
		var inputBorder = FindColor("InputBorder", variant) ?? Colors.Transparent;
		resources["InputFocusBorder"] = BottomEdge(accent.Fill, inputBorder, 2);
		resources["InputFocusRing"] = new BoxShadows(new BoxShadow
		{
			Spread = 3,
			Color = Color.FromArgb((byte)Math.Round(0.45 * 255), accent.Fill.R, accent.Fill.G, accent.Fill.B)
		});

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

		if (PlatformDesign.Current != DesignPlatform.MacOS)
		{
			ApplyAccentToFluentChecks(resources, accent);
		}
	}

	/// <summary>
	/// Check boxes, radio buttons, switches and accent buttons take the shifted fill and its
	/// foreground, as in WinUI, not the picked color the Fluent theme gives them with white on it.
	/// Under the pointer and pressed the checks fade a little, like the fills of WinUI; the accent
	/// buttons do so by their own styles.
	/// </summary>
	private static void ApplyAccentToFluentChecks(IResourceDictionary resources, AccentColors accent)
	{
		var fill = new SolidColorBrush(accent.Fill);
		var hover = new SolidColorBrush(accent.Fill, 0.9);
		var pressed = new SolidColorBrush(accent.Fill, 0.8);
		var glyph = new SolidColorBrush(accent.Foreground);

		foreach (var (state, brush) in new[] { ("", fill), ("PointerOver", hover), ("Pressed", pressed) })
		{
			resources[$"CheckBoxCheckBackgroundFillChecked{state}"] = brush;
			resources[$"CheckBoxCheckBackgroundFillIndeterminate{state}"] = brush;
			resources[$"CheckBoxCheckBackgroundStrokeIndeterminate{state}"] = brush;
			resources[$"CheckBoxCheckGlyphForegroundChecked{state}"] = glyph;
			resources[$"CheckBoxCheckGlyphForegroundIndeterminate{state}"] = glyph;
			resources[$"RadioButtonOuterEllipseCheckedFill{state}"] = brush;
			resources[$"RadioButtonOuterEllipseCheckedStroke{state}"] = brush;
			resources[$"RadioButtonCheckGlyphFill{state}"] = glyph;
			resources[$"ToggleSwitchFillOn{state}"] = brush;
			resources[$"ToggleSwitchStrokeOn{state}"] = brush;
			resources[$"ToggleSwitchKnobFillOn{state}"] = glyph;
		}

		resources["CheckBoxCheckBackgroundStrokeCheckedPointerOver"] = hover;
		resources["CheckBoxCheckBackgroundStrokeCheckedPressed"] = pressed;
		resources["AccentButtonBackground"] = fill;
		resources["AccentButtonForeground"] = glyph;
	}

	/// <summary>
	/// A border brush whose bottom <paramref name="height"/> is <paramref name="edge"/> and the rest
	/// <paramref name="rest"/>, whatever the height of the control, as WinUI draws a text field.
	/// The gradient runs from the top and is turned upside down.
	/// </summary>
	private static LinearGradientBrush BottomEdge(Color edge, Color rest, double height) => new()
	{
		StartPoint = new RelativePoint(0, 0, RelativeUnit.Absolute),
		EndPoint = new RelativePoint(0, height, RelativeUnit.Absolute),
		Transform = new ScaleTransform(1, -1),
		TransformOrigin = RelativePoint.Center,
		GradientStops = { new GradientStop(edge, 1), new GradientStop(rest, 1) }
	};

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
