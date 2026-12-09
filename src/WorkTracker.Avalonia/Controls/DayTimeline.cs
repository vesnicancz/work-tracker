using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Media;
using WorkTracker.Avalonia.Helpers;

namespace WorkTracker.Avalonia.Controls;

/// <summary>
/// The time axis of the day overview: a track with one block per work entry in the color of its
/// category, a line at the current time, and the hours under it.
/// </summary>
public class DayTimeline : Control
{
	// How far the line at the current time reaches over the track, above and below
	private const double NowLineOverhang = 3;
	private const double LabelGap = 3;
	private const double SegmentGap = 2;

	public static readonly StyledProperty<DayOverview?> OverviewProperty =
		AvaloniaProperty.Register<DayTimeline, DayOverview?>(nameof(Overview));

	public static readonly StyledProperty<double> BarHeightProperty =
		AvaloniaProperty.Register<DayTimeline, double>(nameof(BarHeight), 20);

	public static readonly StyledProperty<double> LabelFontSizeProperty =
		AvaloniaProperty.Register<DayTimeline, double>(nameof(LabelFontSize), 11);

	public static readonly StyledProperty<IBrush?> TrackBrushProperty =
		AvaloniaProperty.Register<DayTimeline, IBrush?>(nameof(TrackBrush));

	public static readonly StyledProperty<IBrush?> NowBrushProperty =
		AvaloniaProperty.Register<DayTimeline, IBrush?>(nameof(NowBrush));

	public static readonly StyledProperty<IBrush?> LabelBrushProperty =
		AvaloniaProperty.Register<DayTimeline, IBrush?>(nameof(LabelBrush));

	static DayTimeline()
	{
		AffectsRender<DayTimeline>(OverviewProperty, TrackBrushProperty, NowBrushProperty, LabelBrushProperty,
			TextElement.FontFamilyProperty);
		AffectsMeasure<DayTimeline>(BarHeightProperty, LabelFontSizeProperty);
	}

	public DayTimeline()
	{
		// The accent brush is replaced in the application's resources when the user picks another
		ResourcesChanged += (_, _) => InvalidateVisual();
		ActualThemeVariantChanged += (_, _) => InvalidateVisual();
	}

	public DayOverview? Overview
	{
		get => GetValue(OverviewProperty);
		set => SetValue(OverviewProperty, value);
	}

	public double BarHeight
	{
		get => GetValue(BarHeightProperty);
		set => SetValue(BarHeightProperty, value);
	}

	public double LabelFontSize
	{
		get => GetValue(LabelFontSizeProperty);
		set => SetValue(LabelFontSizeProperty, value);
	}

	public IBrush? TrackBrush
	{
		get => GetValue(TrackBrushProperty);
		set => SetValue(TrackBrushProperty, value);
	}

	public IBrush? NowBrush
	{
		get => GetValue(NowBrushProperty);
		set => SetValue(NowBrushProperty, value);
	}

	public IBrush? LabelBrush
	{
		get => GetValue(LabelBrushProperty);
		set => SetValue(LabelBrushProperty, value);
	}

	protected override Size MeasureOverride(Size availableSize)
	{
		var height = NowLineOverhang + BarHeight + LabelGap + Math.Ceiling(LabelFontSize * 1.4);
		return new Size(double.IsInfinity(availableSize.Width) ? 0 : availableSize.Width, height);
	}

	public override void Render(DrawingContext context)
	{
		var width = Bounds.Width;
		var bar = new Rect(0, NowLineOverhang, width, BarHeight);
		var trackRadius = BarHeight / 5;
		if (TrackBrush != null)
		{
			context.DrawRectangle(TrackBrush, null, bar, trackRadius, trackRadius);
		}

		var overview = Overview;
		if (overview == null || width <= 0)
		{
			return;
		}

		var inset = Math.Round(BarHeight / 8);
		var segmentRadius = trackRadius - 1;
		foreach (var segment in overview.Segments)
		{
			var brush = ThemeBrush.Find(this, segment.IsRunning ? "SuccessFill" : ThemeBrush.CategoryKey(segment.CategoryIndex));
			if (brush == null)
			{
				continue;
			}

			// Entries that follow one another stay apart by a gap, but a short one keeps a visible sliver
			var segmentWidth = Math.Max(segment.Length * width - SegmentGap, 2);
			var block = new Rect(segment.Start * width, bar.Top + inset, segmentWidth, BarHeight - 2 * inset);
			context.DrawRectangle(brush, null, block, segmentRadius, segmentRadius);
		}

		if (overview.NowPosition is { } now && NowBrush != null)
		{
			var x = Math.Clamp(now * width, 1, width - 1);
			context.DrawRectangle(NowBrush, null, new Rect(x - 1, 0, 2, BarHeight + 2 * NowLineOverhang), 1, 1);
		}

		if (LabelBrush == null)
		{
			return;
		}

		var typeface = new Typeface(TextElement.GetFontFamily(this));
		var labelTop = bar.Bottom + LabelGap;
		foreach (var hour in overview.Hours)
		{
			var label = new FormattedText(hour.Hour.ToString(CultureInfo.InvariantCulture), CultureInfo.InvariantCulture,
				FlowDirection.LeftToRight, typeface, LabelFontSize, LabelBrush);
			// Centered under its hour, except at the ends, where it stays inside the track
			var x = Math.Clamp(hour.Position * width - label.Width / 2, 0, Math.Max(width - label.Width, 0));
			context.DrawText(label, new Point(x, labelTop));
		}
	}
}
