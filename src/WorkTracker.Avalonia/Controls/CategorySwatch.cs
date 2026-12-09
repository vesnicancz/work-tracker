using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace WorkTracker.Avalonia.Controls;

/// <summary>
/// The colored square of a day overview category in the legend, in the same color as the
/// category's segments on <see cref="DayTimeline"/>.
/// </summary>
public class CategorySwatch : Control
{
	public static readonly StyledProperty<int> CategoryIndexProperty =
		AvaloniaProperty.Register<CategorySwatch, int>(nameof(CategoryIndex));

	static CategorySwatch()
	{
		AffectsRender<CategorySwatch>(CategoryIndexProperty);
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

	public override void Render(DrawingContext context)
	{
		var brush = ThemeBrush.Find(this, ThemeBrush.CategoryKey(CategoryIndex));
		if (brush != null)
		{
			context.DrawRectangle(brush, null, new Rect(Bounds.Size), 2, 2);
		}
	}
}
