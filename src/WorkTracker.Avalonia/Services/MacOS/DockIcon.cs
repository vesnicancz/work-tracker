namespace WorkTracker.Avalonia.Services.MacOS;

/// <summary>
/// Shows or hides the app's Dock icon by switching the activation policy of <c>NSApplication</c>.
/// <para>
/// On macOS the Dock icon belongs to the application, not to a window, so hiding the main window to
/// the tray leaves it there. The accessory policy is what menu bar apps run with: no Dock icon, no
/// entry in the Command-Tab switcher, but windows still open and take focus, so a dialog brought up
/// by the global hotkey works the same. Avalonia only offers the choice once, at startup
/// (<c>MacOSPlatformOptions.ShowInDock</c>), hence the direct call into the Objective-C runtime.
/// </para>
/// <para>
/// Call on the main thread. A no-op on other platforms; a failure leaves the icon as it was.
/// </para>
/// </summary>
internal static class DockIcon
{
	// NSApplicationActivationPolicy (NSRunningApplication.h).
	private const long ActivationPolicyRegular = 0;
	private const long ActivationPolicyAccessory = 1;

	public static void SetVisible(bool visible)
	{
		if (!OperatingSystem.IsMacOS())
		{
			return;
		}

		try
		{
			var application = ObjC.Send(ObjC.Class("NSApplication"), ObjC.Selector("sharedApplication"));
			if (application == IntPtr.Zero)
			{
				return;
			}

			ObjC.SendBool(
				application,
				ObjC.Selector("setActivationPolicy:"),
				visible ? ActivationPolicyRegular : ActivationPolicyAccessory);
		}
		catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException)
		{
			// The app works with the icon left in the Dock.
		}
	}
}
