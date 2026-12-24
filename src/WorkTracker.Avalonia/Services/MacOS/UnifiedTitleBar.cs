using System.Runtime.Versioning;
using Avalonia.Controls;
using Avalonia.Platform;

namespace WorkTracker.Avalonia.Services.MacOS;

/// <summary>
/// Gives a window the tall title bar of a window with a unified toolbar, in which the system centres
/// the traffic lights itself. Avalonia only tells the content how tall the title bar should be; the
/// buttons stay where a plain title bar has them. An empty toolbar in the unified style is what makes
/// AppKit lay the title bar out at that height. Call on the main thread.
/// </summary>
[SupportedOSPlatform("macos")]
internal static class UnifiedTitleBar
{
	// NSWindowToolbarStyleUnified
	private const long ToolbarStyleUnified = 3;

	// NSTitlebarSeparatorStyleNone: no line under the title bar, which lies over the window's own content
	private const long TitlebarSeparatorStyleNone = 1;

	public static void Apply(Window window)
	{
		if (window.TryGetPlatformHandle() is not IMacOSTopLevelPlatformHandle { NSWindow: var handle } || handle == IntPtr.Zero)
		{
			return;
		}

		if (ObjC.Send(handle, ObjC.Selector("toolbar")) != IntPtr.Zero)
		{
			return;
		}

		var toolbar = ObjC.Send(ObjC.Send(ObjC.Class("NSToolbar"), ObjC.Selector("alloc")), ObjC.Selector("init"));

		// The window keeps its own reference.
		ObjC.Send(handle, ObjC.Selector("setToolbar:"), toolbar);
		ObjC.Send(toolbar, ObjC.Selector("release"));

		ObjC.SendInteger(handle, ObjC.Selector("setToolbarStyle:"), ToolbarStyleUnified);
		ObjC.SendInteger(handle, ObjC.Selector("setTitlebarSeparatorStyle:"), TitlebarSeparatorStyleNone);
	}
}
