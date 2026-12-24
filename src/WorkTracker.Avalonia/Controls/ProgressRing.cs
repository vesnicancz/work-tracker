using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace WorkTracker.Avalonia.Controls;

/// <summary>
/// A ring that fills clockwise from the top as <see cref="Value"/> goes from 0 to 1.
/// </summary>
public class ProgressRing : Control
{
	public static readonly StyledProperty<double> ValueProperty =
		AvaloniaProperty.Register<ProgressRing, double>(nameof(Value));

	public static readonly StyledProperty<double> ThicknessProperty =
		AvaloniaProperty.Register<ProgressRing, double>(nameof(Thickness), 3);

	public static readonly StyledProperty<IBrush?> StrokeProperty =
		AvaloniaProperty.Register<ProgressRing, IBrush?>(nameof(Stroke));

	public static readonly StyledProperty<IBrush?> TrackBrushProperty =
		AvaloniaProperty.Register<ProgressRing, IBrush?>(nameof(TrackBrush));

	static ProgressRing()
	{
		AffectsRender<ProgressRing>(ValueProperty, ThicknessProperty, StrokeProperty, TrackBrushProperty);
	}

	public double Value
	{
		get => GetValue(ValueProperty);
		set => SetValue(ValueProperty, value);
	}

	public double Thickness
	{
		get => GetValue(ThicknessProperty);
		set => SetValue(ThicknessProperty, value);
	}

	public IBrush? Stroke
	{
		get => GetValue(StrokeProperty);
		set => SetValue(StrokeProperty, value);
	}

	public IBrush? TrackBrush
	{
		get => GetValue(TrackBrushProperty);
		set => SetValue(TrackBrushProperty, value);
	}

	public override void Render(DrawingContext context)
	{
		var size = Math.Min(Bounds.Width, Bounds.Height);
		var radius = (size - Thickness) / 2;
		if (radius <= 0)
		{
			return;
		}

		var center = new Point(Bounds.Width / 2, Bounds.Height / 2);
		if (TrackBrush != null)
		{
			context.DrawEllipse(null, new Pen(TrackBrush, Thickness), center, radius, radius);
		}

		var value = Math.Clamp(Value, 0, 1);
		if (Stroke == null || value <= 0)
		{
			return;
		}

		var pen = new Pen(Stroke, Thickness, lineCap: PenLineCap.Round);
		if (value >= 1)
		{
			context.DrawEllipse(null, pen, center, radius, radius);
			return;
		}

		var angle = value * 2 * Math.PI;
		var start = new Point(center.X, center.Y - radius);
		var end = new Point(center.X + radius * Math.Sin(angle), center.Y - radius * Math.Cos(angle));

		var arc = new StreamGeometry();
		using (var geometry = arc.Open())
		{
			geometry.BeginFigure(start, false);
			geometry.ArcTo(end, new Size(radius, radius), 0, value > 0.5, SweepDirection.Clockwise);
			geometry.EndFigure(false);
		}

		context.DrawGeometry(null, pen, arc);
	}
}
