using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using WorkTracker.Avalonia.Helpers;
using WorkTracker.Avalonia.Services;

namespace WorkTracker.Avalonia.Controls;

/// <summary>
/// One Pomodoro cycle as a bar: a segment per phase, as wide as its share of the cycle, with a gap
/// between them. The brushes, the gap and the rounding come from the platform's styles.
/// </summary>
public class PomodoroCycleBar : Control
{
	public static readonly StyledProperty<PomodoroCyclePreview?> CycleProperty =
		AvaloniaProperty.Register<PomodoroCycleBar, PomodoroCyclePreview?>(nameof(Cycle));

	public static readonly StyledProperty<IBrush?> WorkBrushProperty =
		AvaloniaProperty.Register<PomodoroCycleBar, IBrush?>(nameof(WorkBrush));

	public static readonly StyledProperty<IBrush?> ShortBreakBrushProperty =
		AvaloniaProperty.Register<PomodoroCycleBar, IBrush?>(nameof(ShortBreakBrush));

	public static readonly StyledProperty<IBrush?> LongBreakBrushProperty =
		AvaloniaProperty.Register<PomodoroCycleBar, IBrush?>(nameof(LongBreakBrush));

	public static readonly StyledProperty<double> GapProperty =
		AvaloniaProperty.Register<PomodoroCycleBar, double>(nameof(Gap), 2);

	public static readonly StyledProperty<double> SegmentCornerRadiusProperty =
		AvaloniaProperty.Register<PomodoroCycleBar, double>(nameof(SegmentCornerRadius), 3);

	static PomodoroCycleBar()
	{
		AffectsRender<PomodoroCycleBar>(CycleProperty, WorkBrushProperty, ShortBreakBrushProperty, LongBreakBrushProperty,
			GapProperty, SegmentCornerRadiusProperty);
	}

	public PomodoroCyclePreview? Cycle
	{
		get => GetValue(CycleProperty);
		set => SetValue(CycleProperty, value);
	}

	public IBrush? WorkBrush
	{
		get => GetValue(WorkBrushProperty);
		set => SetValue(WorkBrushProperty, value);
	}

	public IBrush? ShortBreakBrush
	{
		get => GetValue(ShortBreakBrushProperty);
		set => SetValue(ShortBreakBrushProperty, value);
	}

	public IBrush? LongBreakBrush
	{
		get => GetValue(LongBreakBrushProperty);
		set => SetValue(LongBreakBrushProperty, value);
	}

	public double Gap
	{
		get => GetValue(GapProperty);
		set => SetValue(GapProperty, value);
	}

	public double SegmentCornerRadius
	{
		get => GetValue(SegmentCornerRadiusProperty);
		set => SetValue(SegmentCornerRadiusProperty, value);
	}

	public override void Render(DrawingContext context)
	{
		if (Cycle is not { Segments.Count: > 0 } cycle || cycle.Total <= TimeSpan.Zero)
		{
			return;
		}

		var segments = cycle.Segments;
		// Too many phases for the gaps: they go, so every phase still shows
		var gap = Bounds.Width - Gap * (segments.Count - 1) > 0 ? Gap : 0;
		var width = Bounds.Width - gap * (segments.Count - 1);
		if (width <= 0)
		{
			return;
		}

		var x = 0.0;
		foreach (var segment in segments)
		{
			var segmentWidth = width * segment.Minutes / cycle.Total.TotalMinutes;
			var brush = segment.Phase switch
			{
				PomodoroPhase.Work => WorkBrush,
				PomodoroPhase.ShortBreak => ShortBreakBrush,
				_ => LongBreakBrush
			};
			var radius = Math.Min(SegmentCornerRadius, Math.Min(segmentWidth, Bounds.Height) / 2);
			context.DrawRectangle(brush, null, new RoundedRect(new Rect(x, 0, segmentWidth, Bounds.Height), radius));
			x += segmentWidth + gap;
		}
	}
}
