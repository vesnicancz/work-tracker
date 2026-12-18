using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using WorkTracker.Avalonia.Helpers;

namespace WorkTracker.Avalonia.Controls;

/// <summary>
/// The day at a glance, for where <see cref="DayTimeline"/> has no room: a narrow bar on the same axis with
/// the work done in the accent color, the running work in the success color, and a short mark where the
/// daily target was or is expected to be reached. No hours, labels or project colors.
/// </summary>
public class DayStrip : Control
{
	private const double BarHeight = 6;
	private const double MarkWidth = 2;
	private const double MarkHeight = 14;
	private const double MarkOpacity = 0.55;
	private const double SegmentGap = 2;
	private const double MinSegmentWidth = 2;

	public static readonly StyledProperty<DayOverview?> OverviewProperty =
		AvaloniaProperty.Register<DayStrip, DayOverview?>(nameof(Overview));

	public static readonly StyledProperty<IBrush?> TrackBrushProperty =
		AvaloniaProperty.Register<DayStrip, IBrush?>(nameof(TrackBrush));

	public static readonly StyledProperty<IBrush?> GoalBrushProperty =
		AvaloniaProperty.Register<DayStrip, IBrush?>(nameof(GoalBrush));

	static DayStrip()
	{
		AffectsRender<DayStrip>(OverviewProperty, TrackBrushProperty, GoalBrushProperty);
	}

	public DayStrip()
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

	public IBrush? TrackBrush
	{
		get => GetValue(TrackBrushProperty);
		set => SetValue(TrackBrushProperty, value);
	}

	/// <summary>
	/// The color of the mark of the target, drawn partly transparent.
	/// </summary>
	public IBrush? GoalBrush
	{
		get => GetValue(GoalBrushProperty);
		set => SetValue(GoalBrushProperty, value);
	}

	protected override Size MeasureOverride(Size availableSize) =>
		new(double.IsInfinity(availableSize.Width) ? 0 : availableSize.Width, MarkHeight);

	public override void Render(DrawingContext context)
	{
		var width = Bounds.Width;
		var bar = new Rect(0, (MarkHeight - BarHeight) / 2, width, BarHeight);
		var radius = BarHeight / 2;
		if (TrackBrush != null)
		{
			context.DrawRectangle(TrackBrush, null, bar, radius, radius);
		}

		var overview = Overview;
		if (overview == null || width <= 0)
		{
			return;
		}

		var done = ThemeBrush.Find(this, "Accent");
		var running = ThemeBrush.Find(this, "SuccessFill");
		// Square blocks, which only the rounded ends of the bar round off
		using (context.PushClip(new RoundedRect(bar, radius)))
		{
			foreach (var segment in overview.Segments)
			{
				if ((segment.IsRunning ? running : done) is not { } brush)
				{
					continue;
				}

				// Entries that follow one another stay apart by a gap, but a short one keeps a visible sliver
				var segmentWidth = Math.Max(segment.Length * width - SegmentGap, MinSegmentWidth);
				context.FillRectangle(brush, new Rect(segment.Start * width, bar.Top, segmentWidth, BarHeight));
			}
		}

		if (overview.Goal?.Position is { } goalPosition && GoalBrush != null)
		{
			var x = Math.Clamp(goalPosition * width, MarkWidth / 2, width - MarkWidth / 2);
			using (context.PushOpacity(MarkOpacity))
			{
				context.DrawRectangle(GoalBrush, null, new Rect(x - MarkWidth / 2, 0, MarkWidth, MarkHeight), 1, 1);
			}
		}
	}
}
