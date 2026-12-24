using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace WorkTracker.Avalonia.Controls;

/// <summary>
/// A plugin's tile: a rounded square in the plugin's color with its icon in white. Both come from the
/// plugin's metadata, so a value the application does not know (an icon outside the registry, a color
/// that is not "#RGB" or "#RRGGBB") falls back to the puzzle piece on grey instead of failing. The
/// sizes come from the platform's styles.
/// </summary>
public class PluginTile : Control
{
	/// <summary>
	/// The icon of a plugin without one the registry knows.
	/// </summary>
	public const string FallbackSymbol = "extension";

	/// <summary>
	/// The tile of a plugin without a readable color: the system grey of macOS, which reads as neutral
	/// on both looks and in both variants.
	/// </summary>
	public static readonly Color FallbackColor = Color.FromRgb(0x8E, 0x8E, 0x93);

	public static readonly StyledProperty<string?> IconNameProperty =
		AvaloniaProperty.Register<PluginTile, string?>(nameof(IconName));

	public static readonly StyledProperty<string?> IconColorProperty =
		AvaloniaProperty.Register<PluginTile, string?>(nameof(IconColor));

	public static readonly StyledProperty<double> IconSizeProperty =
		AvaloniaProperty.Register<PluginTile, double>(nameof(IconSize), 18);

	public static readonly StyledProperty<double> TileCornerRadiusProperty =
		AvaloniaProperty.Register<PluginTile, double>(nameof(TileCornerRadius), 6);

	static PluginTile()
	{
		AffectsRender<PluginTile>(IconNameProperty, IconColorProperty, IconSizeProperty, TileCornerRadiusProperty);
	}

	public string? IconName
	{
		get => GetValue(IconNameProperty);
		set => SetValue(IconNameProperty, value);
	}

	/// <summary>
	/// "#RGB" or "#RRGGBB", as the plugin's metadata gives it.
	/// </summary>
	public string? IconColor
	{
		get => GetValue(IconColorProperty);
		set => SetValue(IconColorProperty, value);
	}

	public double IconSize
	{
		get => GetValue(IconSizeProperty);
		set => SetValue(IconSizeProperty, value);
	}

	public double TileCornerRadius
	{
		get => GetValue(TileCornerRadiusProperty);
		set => SetValue(TileCornerRadiusProperty, value);
	}

	/// <summary>
	/// The icon drawn for <paramref name="iconName"/>: the name itself when the registry knows it.
	/// </summary>
	public static string ResolveSymbol(string? iconName) =>
		Icon.TryGetGeometry(iconName, out _) ? iconName! : FallbackSymbol;

	/// <summary>
	/// The color of the tile for <paramref name="iconColor"/>. Only opaque hex colors are taken: a
	/// named or translucent color could leave the white icon on nothing.
	/// </summary>
	public static Color ResolveColor(string? iconColor)
	{
		var hex = iconColor?.Trim();
		if (hex is not { Length: 4 or 7 } || hex[0] != '#'
			|| !uint.TryParse(hex.AsSpan(1), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var value))
		{
			return FallbackColor;
		}

		if (hex.Length == 4)
		{
			// Each digit doubled, as in CSS
			var r = (byte)(((value >> 8) & 0xF) * 0x11);
			var g = (byte)(((value >> 4) & 0xF) * 0x11);
			var b = (byte)((value & 0xF) * 0x11);
			return Color.FromRgb(r, g, b);
		}

		return Color.FromRgb((byte)(value >> 16), (byte)(value >> 8), (byte)value);
	}

	public override void Render(DrawingContext context)
	{
		var bounds = new Rect(Bounds.Size);
		context.DrawRectangle(new SolidColorBrush(ResolveColor(IconColor)), null, bounds, TileCornerRadius, TileCornerRadius);

		if (!Icon.TryGetGeometry(ResolveSymbol(IconName), out var geometry))
		{
			return;
		}

		var scale = IconSize / Icon.GridSize;
		var origin = new Vector((bounds.Width - IconSize) / 2, (bounds.Height - IconSize) / 2);
		using (context.PushTransform(Matrix.CreateScale(scale, scale) * Matrix.CreateTranslation(origin)))
		{
			Icon.Draw(context, geometry, Brushes.White, filled: false);
		}
	}
}
