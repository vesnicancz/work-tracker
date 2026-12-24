using System.Reflection;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Avalonia;
using Avalonia.Controls;
using Microsoft.Extensions.Logging.Abstractions;
using WorkTracker.Avalonia.Services;
using WorkTracker.Avalonia.Services.MacOS;

namespace WorkTracker.Avalonia.MacOSProbe;

/// <summary>
/// Puts the app's item in the menu bar and checks every native call it makes, on the main thread
/// AppKit requires. Started with "menu", it checks the menu of the application instead; Avalonia has
/// to be the first to create the NSApplication, so not in the same process. Prints each step, then PASS with exit code 0, or what failed with exit code 1.
/// Exit code 2 means it was started off macOS.
/// </summary>
internal static class Program
{
	private const string ObjCLibrary = "/usr/lib/libobjc.A.dylib";

	[DllImport(ObjCLibrary, EntryPoint = "objc_msgSend")]
	[return: MarshalAs(UnmanagedType.I1)]
	private static extern bool SendBool(IntPtr receiver, IntPtr selector);

	private static int Main(string[] args)
	{
		if (!OperatingSystem.IsMacOS())
		{
			Console.Error.WriteLine("The probe runs on macOS only.");
			return 2;
		}

		var pool = ObjC.objc_autoreleasePoolPush();
		try
		{
			if (args is ["menu"])
			{
				RunApplicationMenu();
			}
			else
			{
				Run();
			}

			Console.WriteLine("PASS");
			return 0;
		}
		catch (ProbeFailure failure)
		{
			Console.Error.WriteLine($"FAIL: {failure.Message}");
			return 1;
		}
		catch (Exception ex)
		{
			Console.Error.WriteLine($"ERROR: {ex}");
			return 1;
		}
		finally
		{
			ObjC.objc_autoreleasePoolPop(pool);
		}
	}

	/// <summary>
	/// Sets the application up on the real macOS platform of Avalonia, without starting it: no window,
	/// settings or database. Avalonia adds Quit to the menu it exports, so Quit under our items means
	/// ours is the one in the menu bar.
	/// </summary>
	private static void RunApplicationMenu()
	{
		AppBuilder.Configure<App>().UsePlatformDetect().SetupWithoutStarting();

		var menu = NativeMenu.GetMenu(global::Avalonia.Application.Current!);
		var headers = menu?.Items.OfType<NativeMenuItem>().Where(item => item is not NativeMenuItemSeparator).Select(item => item.Header).ToList() ?? [];
		Console.WriteLine($"application menu: {string.Join(" | ", headers)}");
		Check("the menu starts with About WorkTracker", headers.FirstOrDefault() == LocalizationService.Instance["MenuAbout"]);
		Check("Settings follow", headers.ElementAtOrDefault(1) == LocalizationService.Instance["MenuSettings"]);
		Check("Avalonia exported this menu and added Quit", headers.LastOrDefault() == "Quit");
	}

	[SupportedOSPlatform("macos")]
	private static void Run()
	{
		Check("runs on the main thread", SendBool(ObjC.Class("NSThread"), ObjC.Selector("isMainThread")));

		// In the app Avalonia has loaded AppKit by the time the item is created; here nothing else does
		NativeLibrary.Load("/System/Library/Frameworks/AppKit.framework/AppKit");

		var application = ObjC.Send(ObjC.Class("NSApplication"), ObjC.Selector("sharedApplication"));
		Check("NSApplication exists", application != IntPtr.Zero);
		ObjC.Send(application, ObjC.Selector("finishLaunching"));

		// As the app runs while it lives in the menu bar: no Dock icon
		DockIcon.SetVisible(false);

		using var item = new StatusItem(NullLogger.Instance);
		Check("the item has a button", Button(item) != IntPtr.Zero);

		item.SetImage(AppIconProvider.GetTrayTemplatePng(false) ?? throw new ProbeFailure("the idle template image is missing"));
		var idleImage = ObjC.Send(Button(item), ObjC.Selector("image"));
		Check("the button shows the idle image", idleImage != IntPtr.Zero);
		Check("the image is a template", SendBool(idleImage, ObjC.Selector("isTemplate")));
		var size = ObjC.SendSize(idleImage, ObjC.Selector("size"));
		Check($"the image is 18 points tall (is {size.Width}x{size.Height})", Math.Abs(size.Height - 18) < 0.01 && size.Width > 0);

		item.SetImage(AppIconProvider.GetTrayTemplatePng(true) ?? throw new ProbeFailure("the working template image is missing"));
		var workingImage = ObjC.Send(Button(item), ObjC.Selector("image"));
		Check("the button switches to the working image", workingImage != IntPtr.Zero && workingImage != idleImage);

		const string toolTip = "WorkTracker – probe";
		item.SetToolTip(toolTip);
		var actualToolTip = Marshal.PtrToStringUTF8(
			ObjC.Send(ObjC.Send(Button(item), ObjC.Selector("toolTip")), ObjC.Selector("UTF8String")));
		Check($"the tooltip reads back (is '{actualToolTip}')", actualToolTip == toolTip);

		Check("the button's font exists", ObjC.Send(Button(item), ObjC.Selector("font")) != IntPtr.Zero);
		item.SetTitle("0:42");
		Check($"the title reads back (is '{Title(item)}')", Title(item) == "0:42");
		RunLoop(seconds: 1);
		var widthWithTitle = item.Frame?.Width ?? 0;

		item.SetOverlay(AppIconProvider.GetTrayDotPng() ?? throw new ProbeFailure("the dot image is missing"));
		var overlay = Overlay(item);
		Check("the overlay is a subview of the button", overlay != IntPtr.Zero && ObjC.Send(overlay, ObjC.Selector("superview")) == Button(item));
		CheckOverlayCoversTheImage(item, "next to a title");
		Check("a click passes through the overlay", ObjC.Send(overlay, ObjC.Selector("hitTest:"), 1.0, 1.0) == IntPtr.Zero);
		item.SetTitle(string.Empty);
		Check($"an empty title reads back (is '{Title(item)}')", Title(item) == string.Empty);

		// The status bar lays the item out on the run loop
		RunLoop(seconds: 1);
		item.AlignOverlay();
		CheckOverlayCoversTheImage(item, "without a title");
		item.SetOverlay(null);
		Check("taking the overlay away hides it", SendBool(overlay, ObjC.Selector("isHidden")));
		var frame = item.Frame;
		Check($"the title makes the item wider ({widthWithTitle} against {frame?.Width})", widthWithTitle > (frame?.Width ?? 0));
		Console.WriteLine($"frame: {frame}");
		Check("the item has a frame", frame is { Width: > 0, Height: > 0 });
		Check("the item sits in the menu bar at the top of the primary screen", frame is { Y: >= 0 and < 50 });

		var target = ObjC.Send(Button(item), ObjC.Selector("target"));
		var action = ObjC.Send(Button(item), ObjC.Selector("action"));
		Check("the button has a target", target != IntPtr.Zero);
		Check("the button's action is statusItemClicked:", action == ObjC.Selector("statusItemClicked:"));

		var clicks = 0;
		var optionHeld = true;
		item.Clicked += option =>
		{
			clicks++;
			optionHeld = option;
		};
		ObjC.Send(target, action, Button(item));
		Check($"sending the action raises Clicked once (raised {clicks} times)", clicks == 1);
		Check("with no key held the click is not an Option click", !optionHeld);

		// How a hidden item looks from outside is not documented; the probe only reports it
		item.SetVisible(false);
		RunLoop(seconds: 0.3);
		Console.WriteLine($"hidden: window visible = {SendBool(ObjC.Send(Button(item), ObjC.Selector("window")), ObjC.Selector("isVisible"))}");
		item.SetVisible(true);
		RunLoop(seconds: 0.3);
		Check("the item is back in the menu bar after hiding", item.Frame is { Width: > 0, Height: > 0 });

		item.Dispose();
		Check("dispose lets go of the button", Button(item) == IntPtr.Zero && item.Frame == null);
		Check("dispose lets go of the overlay", Overlay(item) == IntPtr.Zero);
		item.Dispose();
		Check("a second dispose does nothing", true);
	}

	[SupportedOSPlatform("macos")]
	private static string? Title(StatusItem item)
	{
		return Marshal.PtrToStringUTF8(ObjC.Send(ObjC.Send(Button(item), ObjC.Selector("title")), ObjC.Selector("UTF8String")));
	}

	/// <summary>
	/// The item's <c>NSStatusBarButton</c>, which the item keeps to itself.
	/// </summary>
	[SupportedOSPlatform("macos")]
	private static IntPtr Button(StatusItem item)
	{
		var field = typeof(StatusItem).GetField("_button", BindingFlags.Instance | BindingFlags.NonPublic)
			?? throw new ProbeFailure("StatusItem no longer keeps its button in _button");
		return (IntPtr)field.GetValue(item)!;
	}

	/// <summary>
	/// The view that draws the colored dot over the image, zero until there is one.
	/// </summary>
	[SupportedOSPlatform("macos")]
	private static IntPtr Overlay(StatusItem item)
	{
		var field = typeof(StatusItem).GetField("_overlay", BindingFlags.Instance | BindingFlags.NonPublic)
			?? throw new ProbeFailure("StatusItem no longer keeps its overlay in _overlay");
		return (IntPtr)field.GetValue(item)!;
	}

	/// <summary>
	/// The overlay has the size of the image and lies inside the button.
	/// </summary>
	[SupportedOSPlatform("macos")]
	private static void CheckOverlayCoversTheImage(StatusItem item, string when)
	{
		var overlay = ObjC.SendRect(Overlay(item), ObjC.Selector("frame"));
		var bounds = ObjC.SendRect(Button(item), ObjC.Selector("bounds"));
		var image = ObjC.SendSize(ObjC.Send(Button(item), ObjC.Selector("image")), ObjC.Selector("size"));
		Console.WriteLine(
			$"overlay {when}: {overlay.X},{overlay.Y} {overlay.Width}x{overlay.Height} in a button of {bounds.Width}x{bounds.Height}");
		Check(
			$"the overlay {when} is as large as the image ({overlay.Width}x{overlay.Height} against {image.Width}x{image.Height})",
			Math.Abs(overlay.Width - image.Width) < 0.5 && Math.Abs(overlay.Height - image.Height) < 0.5);
		Check(
			$"the overlay {when} lies inside the button",
			overlay.X >= 0 && overlay.Y >= 0 && overlay.X + overlay.Width <= bounds.Width + 0.5 && overlay.Y + overlay.Height <= bounds.Height + 0.5);
	}

	[SupportedOSPlatform("macos")]
	private static void RunLoop(double seconds)
	{
		var runLoop = ObjC.Send(ObjC.Class("NSRunLoop"), ObjC.Selector("currentRunLoop"));
		var until = ObjC.Send(ObjC.Class("NSDate"), ObjC.Selector("dateWithTimeIntervalSinceNow:"), seconds);
		ObjC.Send(runLoop, ObjC.Selector("runUntilDate:"), until);
	}

	private static void Check(string step, bool passed)
	{
		if (!passed)
		{
			throw new ProbeFailure(step);
		}

		Console.WriteLine($"ok: {step}");
	}

	private sealed class ProbeFailure(string message) : Exception(message);
}
