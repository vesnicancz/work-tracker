using System.Runtime.Versioning;
using Avalonia.Controls;
using Avalonia.Platform;

namespace WorkTracker.Avalonia.Services.MacOS;

/// <summary>
/// What the window of the menu bar panel needs from AppKit beyond what Avalonia sets up.
/// Call on the main thread.
/// </summary>
[SupportedOSPlatform("macos")]
internal static class MenuBarPanel
{
	// NSWindowCollectionBehaviorMoveToActiveSpace | NSWindowCollectionBehaviorFullScreenAuxiliary
	private const ulong CollectionBehavior = (1UL << 1) | (1UL << 8);

	/// <summary>
	/// Lets the panel open on the Space the user is on, also over an app in full screen, instead of
	/// taking them to the Space of the main window.
	/// </summary>
	public static void ShowOnActiveSpace(Window panel)
	{
		if (NativeWindow(panel) is { } handle)
		{
			ObjC.Send(handle, ObjC.Selector("setCollectionBehavior:"), CollectionBehavior);
		}
	}

	/// <summary>
	/// Hides the application, which hands the keyboard back to the one that was active before. Hiding
	/// the last window alone leaves the app active with nothing to type into.
	/// </summary>
	public static void HideApplication(Window panel)
	{
		if (NativeWindow(panel) is null)
		{
			return;
		}

		var application = ObjC.Send(ObjC.Class("NSApplication"), ObjC.Selector("sharedApplication"));
		ObjC.Send(application, ObjC.Selector("hide:"), IntPtr.Zero);
	}

	/// <summary>
	/// The panel's <c>NSWindow</c>, or null for a window that is not on screen through AppKit.
	/// </summary>
	private static IntPtr? NativeWindow(Window panel)
	{
		return panel.TryGetPlatformHandle() is IMacOSTopLevelPlatformHandle { NSWindow: var handle } && handle != IntPtr.Zero
			? handle
			: null;
	}
}
