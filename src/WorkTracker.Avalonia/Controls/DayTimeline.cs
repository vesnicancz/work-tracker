using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Media;
using WorkTracker.Avalonia.Helpers;

namespace WorkTracker.Avalonia.Controls;

/// <summary>
/// The time axis of the day overview: a track with one block per work entry in the color of its
/// category, a line at the current time, and the hours under it. With a daily target, a line where
/// it was or is expected to be reached, labelled above the track, the work past it in the overtime
/// color, and the work still expected outlined.
/// </summary>
public class DayTimeline : Control
{
	// How far the lines at the current time and at the target reach over the track, above and below
	private const double NowLineOverhang = 3;
	private const double GoalLineOverhang = 6;
	private const double GoalLabelFontSize = 10;
	private const double ExpectedOutlineThickness = 1.5;
	private const double LabelGap = 3;
	private const double HeaderGap = 8;
	private const double SegmentGap = 2;

	public static readonly StyledProperty<DayOverview?> OverviewProperty =
		AvaloniaProperty.Register<DayTimeline, DayOverview?>(nameof(Overview));

	/// <summary>
	/// The room above the track, where the label of the target sits on its line.
	/// </summary>
	public static readonly StyledProperty<double> HeaderHeightProperty =
		AvaloniaProperty.Register<DayTimeline, double>(nameof(HeaderHeight), 18);

	/// <summary>
	/// How much of the room above the track, from the left, something else takes, such as a legend.
	/// The label of the target is left out when it would reach into it.
	/// </summary>
	public static readonly StyledProperty<double> HeaderInsetProperty =
		AvaloniaProperty.Register<DayTimeline, double>(nameof(HeaderInset));

	public static readonly StyledProperty<string?> GoalLabelProperty =
		AvaloniaProperty.Register<DayTimeline, string?>(nameof(GoalLabel));

	public static readonly StyledProperty<IBrush?> GoalBrushProperty =
		AvaloniaProperty.Register<DayTimeline, IBrush?>(nameof(GoalBrush));

	public static readonly StyledProperty<IBrush?> GoalLabelBrushProperty =
		AvaloniaProperty.Register<DayTimeline, IBrush?>(nameof(GoalLabelBrush));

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
			GoalLabelProperty, GoalBrushProperty, GoalLabelBrushProperty, HeaderInsetProperty, TextElement.FontFamilyProperty);
		AffectsMeasure<DayTimeline>(BarHeightProperty, LabelFontSizeProperty, HeaderHeightProperty);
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

	public double HeaderHeight
	{
		get => GetValue(HeaderHeightProperty);
		set => SetValue(HeaderHeightProperty, value);
	}

	public double HeaderInset
	{
		get => GetValue(HeaderInsetProperty);
		set => SetValue(HeaderInsetProperty, value);
	}

	public string? GoalLabel
	{
		get => GetValue(GoalLabelProperty);
		set => SetValue(GoalLabelProperty, value);
	}

	public IBrush? GoalBrush
	{
		get => GetValue(GoalBrushProperty);
		set => SetValue(GoalBrushProperty, value);
	}

	public IBrush? GoalLabelBrush
	{
		get => GetValue(GoalLabelBrushProperty);
		set => SetValue(GoalLabelBrushProperty, value);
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
		var height = HeaderHeight + GoalLineOverhang + BarHeight + LabelGap + Math.Ceiling(LabelFontSize * 1.4);
		return new Size(double.IsInfinity(availableSize.Width) ? 0 : availableSize.Width, height);
	}

	public override void Render(DrawingContext context)
	{
		var width = Bounds.Width;
		var bar = new Rect(0, HeaderHeight + GoalLineOverhang, width, BarHeight);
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
			var key = segment switch
			{
				{ IsOvertime: true } => "OvertimeFill",
				{ IsRunning: true } => "SuccessFill",
				_ => ThemeBrush.CategoryKey(segment.CategoryIndex)
			};
			var brush = ThemeBrush.Find(this, key);
			if (brush == null)
			{
				continue;
			}

			// Entries that follow one another stay apart by a gap, but a short one keeps a visible sliver
			var segmentWidth = Math.Max(segment.Length * width - SegmentGap, 2);
			var block = new Rect(segment.Start * width, bar.Top + inset, segmentWidth, BarHeight - 2 * inset);
			context.DrawRectangle(brush, null, block, segmentRadius, segmentRadius);
		}

		var goalX = overview.Goal?.Position is { } goalPosition ? Math.Clamp(goalPosition * width, 1, width - 1) : (double?)null;
		if (goalX is { } goalLineX && GoalBrush != null)
		{
			// The work still expected, from now to the target: dashed along the top and bottom of a block
			if (overview.Goal is { IsEstimate: true } && overview.NowPosition is { } nowPosition && nowPosition * width < goalLineX)
			{
				var half = ExpectedOutlineThickness / 2;
				var pen = new Pen(GoalBrush, ExpectedOutlineThickness, new DashStyle([2, 2], 0));
				var fromX = nowPosition * width;
				foreach (var y in new[] { bar.Top + inset + half, bar.Bottom - inset - half })
				{
					context.DrawLine(pen, new Point(fromX, y), new Point(goalLineX, y));
				}
			}

			context.DrawRectangle(GoalBrush, null,
				new Rect(goalLineX - 1, bar.Top - GoalLineOverhang, 2, BarHeight + 2 * GoalLineOverhang), 1, 1);
		}

		if (overview.NowPosition is { } now && NowBrush != null)
		{
			var x = Math.Clamp(now * width, 1, width - 1);
			context.DrawRectangle(NowBrush, null, new Rect(x - 1, bar.Top - NowLineOverhang, 2, BarHeight + 2 * NowLineOverhang), 1, 1);
		}

		var fontFamily = TextElement.GetFontFamily(this);
		if (goalX is { } labelX && GoalLabel is { Length: > 0 } goalLabel && GoalLabelBrush != null)
		{
			var label = new FormattedText(goalLabel, CultureInfo.CurrentCulture, FlowDirection.LeftToRight,
				new Typeface(fontFamily, FontStyle.Normal, FontWeight.Bold), GoalLabelFontSize, GoalLabelBrush);
			// Centered on its line, which it sits on, but inside the track and clear of what shares the room
			var x = Math.Clamp(labelX - label.Width / 2, 0, Math.Max(width - label.Width, 0));
			if (HeaderInset <= 0 || x >= HeaderInset + HeaderGap)
			{
				context.DrawText(label, new Point(x, HeaderHeight - label.Height));
			}
		}

		if (LabelBrush == null)
		{
			return;
		}

		var typeface = new Typeface(fontFamily);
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
