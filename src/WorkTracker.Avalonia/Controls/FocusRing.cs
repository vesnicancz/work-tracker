using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Media;

namespace WorkTracker.Avalonia.Controls;

/// <summary>
/// The keyboard focus ring: a ring around the focused control that follows its corners, drawn in
/// the style of each platform. Avalonia draws it as the focus adorner, laid over the control's
/// bounds, so a negative margin puts it outside, and its corners are the control's widened by that
/// margin. With <see cref="InnerBrush"/> a thin second stroke runs inside the first, as on Windows.
/// A template can put the ring around one of its parts, the box of a check box for one, with
/// <c>TemplatedControl.IsTemplateFocusTarget</c>.
/// </summary>
public class FocusRing : Border
{
	public static readonly StyledProperty<IBrush?> InnerBrushProperty =
		AvaloniaProperty.Register<FocusRing, IBrush?>(nameof(InnerBrush));

	static FocusRing()
	{
		// The adorner layer clips an adorner to the control it adorns, which would cut the ring off
		AdornerLayer.IsClipEnabledProperty.OverrideDefaultValue<FocusRing>(false);
	}

	public IBrush? InnerBrush
	{
		get => GetValue(InnerBrushProperty);
		set => SetValue(InnerBrushProperty, value);
	}

	protected override Type StyleKeyOverride => typeof(FocusRing);

	protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
	{
		base.OnAttachedToVisualTree(e);

		var radius = AdornerLayer.GetAdornedElement(this) switch
		{
			TemplatedControl control => control.CornerRadius,
			Border part => part.CornerRadius,
			_ => default
		};
		CornerRadius = Widen(radius, Math.Max(-Margin.Left, 0));

		if (InnerBrush != null)
		{
			var inner = new Border
			{
				BorderThickness = new Thickness(1),
				CornerRadius = Widen(CornerRadius, -BorderThickness.Left)
			};
			// Follows the brush when the light or dark variant changes while the control has the focus
			inner[!BorderBrushProperty] = this[!InnerBrushProperty];
			Child = inner;
		}
	}

	private static CornerRadius Widen(CornerRadius radius, double by) => new(
		Math.Max(radius.TopLeft + by, 0),
		Math.Max(radius.TopRight + by, 0),
		Math.Max(radius.BottomRight + by, 0),
		Math.Max(radius.BottomLeft + by, 0));
}
