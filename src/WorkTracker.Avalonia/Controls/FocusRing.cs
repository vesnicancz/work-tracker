using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;

namespace WorkTracker.Avalonia.Controls;

/// <summary>
/// The keyboard focus ring of macOS: a ring around the focused control that follows its corners.
/// Avalonia draws it as the focus adorner, laid over the control's bounds, so its margin and
/// thickness put it outside, and its corners are the control's widened by the thickness. A
/// template can put it around one of its parts, the box of a check box for one, with
/// <c>TemplatedControl.IsTemplateFocusTarget</c>.
/// </summary>
public class FocusRing : Border
{
	static FocusRing()
	{
		// The adorner layer clips an adorner to the control it adorns, which would cut the ring off
		AdornerLayer.IsClipEnabledProperty.OverrideDefaultValue<FocusRing>(false);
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
		var width = BorderThickness.Left;
		CornerRadius = new CornerRadius(radius.TopLeft + width, radius.TopRight + width, radius.BottomRight + width, radius.BottomLeft + width);
	}
}
