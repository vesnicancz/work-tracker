using Avalonia.Controls;
using Avalonia.Layout;
using WorkTracker.Avalonia.Services;

namespace WorkTracker.Avalonia.Controls;

/// <summary>
/// The row of buttons that ends a dialog. Its buttons are written from the main action to the one
/// that closes the dialog, which is how Windows shows them; macOS puts the main action last, so the
/// row is turned around there. The buttons themselves change places, so the Tab order follows.
/// </summary>
public class DialogButtonPanel : StackPanel
{
	public DialogButtonPanel()
	{
		Orientation = Orientation.Horizontal;
	}

	internal static bool PutsMainActionLast(DesignPlatform platform) => platform == DesignPlatform.MacOS;

	protected override void OnInitialized()
	{
		base.OnInitialized();

		if (PutsMainActionLast(PlatformDesign.Current))
		{
			var buttons = Children.Reverse().ToList();
			Children.Clear();
			Children.AddRange(buttons);
		}
	}
}
