using Avalonia;
using Avalonia.Controls;

namespace WorkTracker.Avalonia.Controls;

/// <summary>
/// Lays its children out in a row, each at its own width while they all fit. When they don't, the
/// widest give up width first: the narrow ones keep theirs and the wide ones share what is left
/// equally, so a child that trims its text shows as much of it as the row allows.
/// </summary>
public class ShrinkToFitPanel : Panel
{
	public static readonly StyledProperty<double> SpacingProperty =
		AvaloniaProperty.Register<ShrinkToFitPanel, double>(nameof(Spacing));

	private double[] _widths = [];

	static ShrinkToFitPanel()
	{
		AffectsMeasure<ShrinkToFitPanel>(SpacingProperty);
	}

	public double Spacing
	{
		get => GetValue(SpacingProperty);
		set => SetValue(SpacingProperty, value);
	}

	protected override Size MeasureOverride(Size availableSize)
	{
		var children = Children.Where(child => child.IsVisible).ToList();
		var spacing = Spacing * Math.Max(0, children.Count - 1);

		foreach (var child in children)
		{
			child.Measure(new Size(double.PositiveInfinity, availableSize.Height));
		}

		_widths = Share(children.Select(child => child.DesiredSize.Width).ToArray(), availableSize.Width - spacing);

		var height = 0.0;
		for (var i = 0; i < children.Count; i++)
		{
			children[i].Measure(new Size(_widths[i], availableSize.Height));
			height = Math.Max(height, children[i].DesiredSize.Height);
		}

		return new Size(_widths.Sum() + spacing, height);
	}

	protected override Size ArrangeOverride(Size finalSize)
	{
		var children = Children.Where(child => child.IsVisible).ToList();
		var x = 0.0;
		for (var i = 0; i < children.Count && i < _widths.Length; i++)
		{
			children[i].Arrange(new Rect(x, 0, _widths[i], finalSize.Height));
			x += _widths[i] + Spacing;
		}

		return finalSize;
	}

	/// <summary>
	/// The widths that fit in <paramref name="room"/>: the wanted ones when they fit, otherwise the
	/// narrow ones as wanted and an equal share of the rest for the others.
	/// </summary>
	internal static double[] Share(double[] wanted, double room)
	{
		if (double.IsInfinity(room) || wanted.Sum() <= room)
		{
			return wanted;
		}

		var widths = new double[wanted.Length];
		var left = Math.Max(0, room);
		var order = Enumerable.Range(0, wanted.Length).OrderBy(i => wanted[i]).ToList();
		for (var k = 0; k < order.Count; k++)
		{
			var share = left / (order.Count - k);
			var i = order[k];
			widths[i] = Math.Min(wanted[i], share);
			left -= widths[i];
		}

		return widths;
	}
}
