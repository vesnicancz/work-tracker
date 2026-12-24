using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Media;
using WorkTracker.Avalonia.Helpers;

namespace WorkTracker.Avalonia.Controls;

/// <summary>
/// One row of the time axis in the overlap dialog: the entries as bars in the colours of their
/// projects, with the ticket inside. With <see cref="Hours"/> set instead, the hours under the rows.
/// </summary>
public class OverlapTimeline : Control
{
	private const double SegmentGap = 2;
	private const double LabelPadding = 6;
	private const double OutlineThickness = 2;

	public static readonly StyledProperty<IReadOnlyList<OverlapBar>?> BarsProperty =
		AvaloniaProperty.Register<OverlapTimeline, IReadOnlyList<OverlapBar>?>(nameof(Bars));

	public static readonly StyledProperty<IReadOnlyList<DayOverviewHour>?> HoursProperty =
		AvaloniaProperty.Register<OverlapTimeline, IReadOnlyList<DayOverviewHour>?>(nameof(Hours));

	public static readonly StyledProperty<double> RowHeightProperty =
		AvaloniaProperty.Register<OverlapTimeline, double>(nameof(RowHeight), 20);

	public static readonly StyledProperty<double> BarInsetProperty =
		AvaloniaProperty.Register<OverlapTimeline, double>(nameof(BarInset), 4);

	public static readonly StyledProperty<double> LabelFontSizeProperty =
		AvaloniaProperty.Register<OverlapTimeline, double>(nameof(LabelFontSize), 10);

	public static readonly StyledProperty<IBrush?> TrackBrushProperty =
		AvaloniaProperty.Register<OverlapTimeline, IBrush?>(nameof(TrackBrush));

	public static readonly StyledProperty<IBrush?> LabelBrushProperty =
		AvaloniaProperty.Register<OverlapTimeline, IBrush?>(nameof(LabelBrush));

	static OverlapTimeline()
	{
		AffectsRender<OverlapTimeline>(BarsProperty, HoursProperty, BarInsetProperty, TrackBrushProperty, LabelBrushProperty, TextElement.FontFamilyProperty);
		AffectsMeasure<OverlapTimeline>(RowHeightProperty, LabelFontSizeProperty, HoursProperty);
	}

	public OverlapTimeline()
	{
		// The accent brush is replaced in the application's resources when the user picks another
		ResourcesChanged += (_, _) => InvalidateVisual();
		ActualThemeVariantChanged += (_, _) => InvalidateVisual();
	}

	public IReadOnlyList<OverlapBar>? Bars
	{
		get => GetValue(BarsProperty);
		set => SetValue(BarsProperty, value);
	}

	public IReadOnlyList<DayOverviewHour>? Hours
	{
		get => GetValue(HoursProperty);
		set => SetValue(HoursProperty, value);
	}

	public double RowHeight
	{
		get => GetValue(RowHeightProperty);
		set => SetValue(RowHeightProperty, value);
	}

	/// <summary>
	/// The space between the track and the bars of the entries, above and below; the outline of the
	/// new entry takes it too, so it stands around the bars it reaches into.
	/// </summary>
	public double BarInset
	{
		get => GetValue(BarInsetProperty);
		set => SetValue(BarInsetProperty, value);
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

	/// <summary>
	/// The text of the hours; inside the bars it is black or white, by the color of the bar.
	/// </summary>
	public IBrush? LabelBrush
	{
		get => GetValue(LabelBrushProperty);
		set => SetValue(LabelBrushProperty, value);
	}

	protected override Size MeasureOverride(Size availableSize)
	{
		var height = Hours != null ? Math.Ceiling(LabelFontSize * 1.4) : RowHeight;
		return new Size(double.IsInfinity(availableSize.Width) ? 0 : availableSize.Width, height);
	}

	public override void Render(DrawingContext context)
	{
		var width = Bounds.Width;
		if (width <= 0)
		{
			return;
		}

		var fontFamily = TextElement.GetFontFamily(this);
		if (Hours is { } hours)
		{
			RenderHours(context, hours, width, new Typeface(fontFamily));
			return;
		}

		var row = new Rect(0, 0, width, RowHeight);
		var trackRadius = Math.Round(RowHeight / 5);
		if (TrackBrush != null)
		{
			context.DrawRectangle(TrackBrush, null, row, trackRadius, trackRadius);
		}

		var inset = Math.Clamp(BarInset, 0, RowHeight / 2 - 1);
		var barHeight = RowHeight - 2 * inset;
		var radius = Math.Round(barHeight / 5);

		var typeface = new Typeface(fontFamily, FontStyle.Normal, FontWeight.Bold);
		foreach (var bar in Bars ?? [])
		{
			var key = bar.Kind == OverlapBarKind.Entry ? ThemeBrush.CategoryKey(bar.CategoryIndex) : "NewEntryFill";
			if (ThemeBrush.Find(this, key) is not { } brush)
			{
				continue;
			}

			var x = bar.Start * width;
			var barWidth = Math.Max(bar.Length * width - SegmentGap, 2);
			if (bar.Kind == OverlapBarKind.NewOutline)
			{
				// Only where the new entry will be: around the entries it reaches into, not hiding them
				var half = OutlineThickness / 2;
				var pen = new Pen(brush, OutlineThickness, new DashStyle([2, 1.5], 0));
				var outline = new Rect(x, 0, barWidth, RowHeight).Deflate(half);
				context.DrawRectangle(null, pen, outline, trackRadius - half, trackRadius - half);
				continue;
			}

			var block = new Rect(x, inset, barWidth, barHeight);

			context.DrawRectangle(brush, null, block, radius, radius);
			if (bar.Label is { } text)
			{
				var label = new FormattedText(text, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, typeface, LabelFontSize, ThemeBrush.LabelOn(brush))
				{
					MaxTextWidth = Math.Max(block.Width - 2 * LabelPadding, 0),
					MaxLineCount = 1,
					Trimming = TextTrimming.CharacterEllipsis,
				};
				if (label.MaxTextWidth > 0)
				{
					context.DrawText(label, new Point(block.X + LabelPadding, block.Y + (barHeight - label.Height) / 2));
				}
			}
		}
	}

	private void RenderHours(DrawingContext context, IReadOnlyList<DayOverviewHour> hours, double width, Typeface typeface)
	{
		if (LabelBrush == null)
		{
			return;
		}

		foreach (var hour in hours)
		{
			var label = new FormattedText(hour.Hour.ToString(CultureInfo.InvariantCulture), CultureInfo.InvariantCulture,
				FlowDirection.LeftToRight, typeface, LabelFontSize, LabelBrush);
			// Centered under its hour, except at the ends, where it stays inside the track
			var x = Math.Clamp(hour.Position * width - label.Width / 2, 0, Math.Max(width - label.Width, 0));
			context.DrawText(label, new Point(x, 0));
		}
	}
}
