using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace WorkTracker.Avalonia.Controls;

/// <summary>
/// The colored square of a day overview category in the legend, in the same color as the
/// category's segments on <see cref="DayTimeline"/>. With <see cref="Symbol"/> set, a tile with an icon.
/// </summary>
public class CategorySwatch : Control
{
	public static readonly StyledProperty<int> CategoryIndexProperty =
		AvaloniaProperty.Register<CategorySwatch, int>(nameof(CategoryIndex));

	public static readonly StyledProperty<double> RadiusProperty =
		AvaloniaProperty.Register<CategorySwatch, double>(nameof(Radius), 2);

	public static readonly StyledProperty<string?> SymbolProperty =
		AvaloniaProperty.Register<CategorySwatch, string?>(nameof(Symbol));

	public static readonly StyledProperty<double> SymbolSizeProperty =
		AvaloniaProperty.Register<CategorySwatch, double>(nameof(SymbolSize), 14);

	static CategorySwatch()
	{
		AffectsRender<CategorySwatch>(CategoryIndexProperty, RadiusProperty, SymbolProperty, SymbolSizeProperty);
	}

	public CategorySwatch()
	{
		// The accent brush is replaced in the application's resources when the user picks another
		ResourcesChanged += (_, _) => InvalidateVisual();
		ActualThemeVariantChanged += (_, _) => InvalidateVisual();
	}

	public int CategoryIndex
	{
		get => GetValue(CategoryIndexProperty);
		set => SetValue(CategoryIndexProperty, value);
	}

	public double Radius
	{
		get => GetValue(RadiusProperty);
		set => SetValue(RadiusProperty, value);
	}

	/// <summary>
	/// The icon in the middle, by its logical name, black or white by the color under it.
	/// </summary>
	public string? Symbol
	{
		get => GetValue(SymbolProperty);
		set => SetValue(SymbolProperty, value);
	}

	public double SymbolSize
	{
		get => GetValue(SymbolSizeProperty);
		set => SetValue(SymbolSizeProperty, value);
	}

	public override void Render(DrawingContext context)
	{
		var brush = ThemeBrush.Find(this, ThemeBrush.CategoryKey(CategoryIndex));
		if (brush == null)
		{
			return;
		}

		context.DrawRectangle(brush, null, new Rect(Bounds.Size), Radius, Radius);
		if (!Icon.TryGetGeometry(Symbol, out var geometry))
		{
			return;
		}

		var scale = SymbolSize / Icon.GridSize;
		var origin = new Vector((Bounds.Width - SymbolSize) / 2, (Bounds.Height - SymbolSize) / 2);
		using (context.PushTransform(Matrix.CreateScale(scale, scale) * Matrix.CreateTranslation(origin)))
		{
			Icon.Draw(context, geometry, ThemeBrush.LabelOn(brush), filled: false);
		}
	}
}
