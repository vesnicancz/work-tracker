namespace WorkTracker.Avalonia.Models;

/// <summary>
/// What a click on the icon in the notification area or the menu bar opens
/// </summary>
public enum TrayIconClickBehavior
{
	/// <summary>
	/// The quick panel below or above the icon
	/// </summary>
	OpenPanel,

	/// <summary>
	/// The main window
	/// </summary>
	OpenWindow
}
