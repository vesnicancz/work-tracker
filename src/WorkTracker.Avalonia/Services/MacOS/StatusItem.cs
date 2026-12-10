using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Avalonia;
using Microsoft.Extensions.Logging;

namespace WorkTracker.Avalonia.Services.MacOS;

/// <summary>
/// An item in the menu bar: an <c>NSStatusItem</c> with a template image, a tooltip and a click.
/// <para>
/// Avalonia's <c>TrayIcon</c> on macOS can only open a native menu: it raises no click and does not
/// tell where its icon is. A panel under the icon needs both, so the item is created here through the
/// Objective-C runtime. Its button sends its action to a small Objective-C class registered once per
/// process, whose method calls back into <see cref="OnAction"/>.
/// </para>
/// <para>
/// AppKit allows all of this on the main thread only, which in the app is Avalonia's UI thread.
/// </para>
/// </summary>
[SupportedOSPlatform("macos")]
internal sealed class StatusItem : IDisposable
{
	private const string TargetClassName = "WorkTrackerStatusItemTarget";
	private const string ActionSelectorName = "statusItemClicked:";

	// NSVariableStatusItemLength: the item is as wide as its image.
	private const double VariableLength = -1;

	// The height of the image in the menu bar, in points; Avalonia's TrayIcon uses the same.
	private const double ImageHeight = 18;

	// NSCellImagePosition: the image alone, or the image before the title.
	private const long ImageOnly = 1;
	private const long ImageLeading = 7;

	// NSFontWeightRegular
	private const double FontWeightRegular = 0;

	// NSEventMaskLeftMouseDown | NSEventMaskRightMouseDown: the panel opens on the press, as the
	// system's own menu bar items do.
	private const ulong ActionMask = (1UL << 1) | (1UL << 3);

	[UnmanagedFunctionPointer(CallingConvention.Cdecl)]
	private delegate void ActionHandler(IntPtr self, IntPtr selector, IntPtr sender);

	// The runtime keeps only the raw function pointer, so the delegate must live as long as the process.
	private static readonly ActionHandler s_actionHandler = OnAction;
	private static readonly Lazy<IntPtr> s_targetClass = new(RegisterTargetClass);

	// Main thread only, like everything else here.
	private static readonly Dictionary<IntPtr, StatusItem> s_itemsByTarget = new();

	private readonly ILogger _logger;
	private IntPtr _item;
	private IntPtr _button;
	private IntPtr _target;

	/// <summary>
	/// Adds the item to the right end of the menu bar, still without an image.
	/// </summary>
	public StatusItem(ILogger logger)
	{
		_logger = logger;

		// Before the item exists, so a failure here leaves no empty item in the menu bar
		var targetClass = s_targetClass.Value;

		var pool = ObjC.objc_autoreleasePoolPush();
		try
		{
			var statusBar = ObjC.Send(ObjC.Class("NSStatusBar"), ObjC.Selector("systemStatusBar"));
			var item = ObjC.Send(statusBar, ObjC.Selector("statusItemWithLength:"), VariableLength);
			if (item == IntPtr.Zero)
			{
				throw new InvalidOperationException("The menu bar refused a new status item.");
			}

			// The status bar returns the item without handing over ownership; it disappears unless kept.
			_item = ObjC.Send(item, ObjC.Selector("retain"));
			_button = ObjC.Send(_item, ObjC.Selector("button"));

			_target = ObjC.Send(ObjC.Send(targetClass, ObjC.Selector("alloc")), ObjC.Selector("init"));
			s_itemsByTarget[_target] = this;

			// A control does not retain its target; this object does, until Dispose.
			ObjC.Send(_button, ObjC.Selector("setTarget:"), _target);
			ObjC.Send(_button, ObjC.Selector("setAction:"), ObjC.Selector(ActionSelectorName));
			ObjC.Send(_button, ObjC.Selector("sendActionOn:"), ActionMask);

			// Digits of one width, so a title that is a clock does not move its neighbours as it runs
			var fontSize = ObjC.SendDouble(ObjC.Send(_button, ObjC.Selector("font")), ObjC.Selector("pointSize"));
			var font = ObjC.Send(
				ObjC.Class("NSFont"), ObjC.Selector("monospacedDigitSystemFontOfSize:weight:"), fontSize, FontWeightRegular);
			ObjC.Send(_button, ObjC.Selector("setFont:"), font);
		}
		finally
		{
			ObjC.objc_autoreleasePoolPop(pool);
		}
	}

	/// <summary>Raised on the main thread when the item is clicked.</summary>
	public event Action? Clicked;

	/// <summary>
	/// Where the item is, in Avalonia's screen coordinates on macOS: points from the top left corner
	/// of the primary screen. Null while the item is not in the menu bar.
	/// </summary>
	public PixelRect? Frame
	{
		get
		{
			if (_button == IntPtr.Zero)
			{
				return null;
			}

			var pool = ObjC.objc_autoreleasePoolPush();
			try
			{
				var window = ObjC.Send(_button, ObjC.Selector("window"));
				var primaryScreen = ObjC.Send(ObjC.Send(ObjC.Class("NSScreen"), ObjC.Selector("screens")), ObjC.Selector("firstObject"));
				if (window == IntPtr.Zero || primaryScreen == IntPtr.Zero)
				{
					return null;
				}

				var frame = ObjC.SendRect(window, ObjC.Selector("frame"));
				var primary = ObjC.SendRect(primaryScreen, ObjC.Selector("frame"));
				if (frame.Width <= 0 || frame.Height <= 0)
				{
					return null;
				}

				return TrayFlyoutPlacement.FromCocoaScreen(frame.X, frame.Y, frame.Width, frame.Height, primary.Y + primary.Height);
			}
			finally
			{
				ObjC.objc_autoreleasePoolPop(pool);
			}
		}
	}

	/// <summary>
	/// Shows <paramref name="png"/> as a template image: only its shape counts, and the system draws
	/// it in the colors of the menu bar.
	/// </summary>
	public void SetImage(byte[] png)
	{
		var pool = ObjC.objc_autoreleasePoolPush();
		var bytes = GCHandle.Alloc(png, GCHandleType.Pinned);
		try
		{
			var data = ObjC.Send(
				ObjC.Class("NSData"), ObjC.Selector("dataWithBytes:length:"), bytes.AddrOfPinnedObject(), (nuint)png.Length);
			var image = ObjC.Send(ObjC.Send(ObjC.Class("NSImage"), ObjC.Selector("alloc")), ObjC.Selector("initWithData:"), data);
			if (image == IntPtr.Zero)
			{
				_logger.LogWarning("The menu bar image could not be decoded");
				return;
			}

			var size = ObjC.SendSize(image, ObjC.Selector("size"));
			var width = size.Height > 0 ? Math.Round(size.Width * ImageHeight / size.Height) : ImageHeight;
			ObjC.Send(image, ObjC.Selector("setSize:"), new ObjC.NSSize { Width = width, Height = ImageHeight });
			ObjC.Send(image, ObjC.Selector("setTemplate:"), true);

			// The button keeps its own reference.
			ObjC.Send(_button, ObjC.Selector("setImage:"), image);
			ObjC.Send(image, ObjC.Selector("release"));
		}
		finally
		{
			bytes.Free();
			ObjC.objc_autoreleasePoolPop(pool);
		}
	}

	public void SetToolTip(string text)
	{
		var toolTip = ObjC.Send(ObjC.Send(ObjC.Class("NSString"), ObjC.Selector("alloc")), ObjC.Selector("initWithUTF8String:"), text);
		ObjC.Send(_button, ObjC.Selector("setToolTip:"), toolTip);
		ObjC.Send(toolTip, ObjC.Selector("release"));
	}

	/// <summary>
	/// Shows <paramref name="title"/> after the image; an empty one leaves the image alone.
	/// </summary>
	public void SetTitle(string title)
	{
		var text = ObjC.Send(ObjC.Send(ObjC.Class("NSString"), ObjC.Selector("alloc")), ObjC.Selector("initWithUTF8String:"), title);
		ObjC.Send(_button, ObjC.Selector("setTitle:"), text);
		ObjC.Send(text, ObjC.Selector("release"));
		ObjC.SendInteger(_button, ObjC.Selector("setImagePosition:"), title.Length == 0 ? ImageOnly : ImageLeading);
	}

	/// <summary>
	/// Draws the item as pressed, the way the menu bar shows an item whose menu is open. The button
	/// drops the highlight by itself when the mouse button that pressed it goes up.
	/// </summary>
	public void SetHighlighted(bool highlighted)
	{
		if (_button != IntPtr.Zero)
		{
			ObjC.Send(_button, ObjC.Selector("highlight:"), highlighted);
		}
	}

	public void SetVisible(bool visible)
	{
		ObjC.Send(_item, ObjC.Selector("setVisible:"), visible);
	}

	/// <summary>
	/// Takes the item out of the menu bar.
	/// </summary>
	public void Dispose()
	{
		if (_item == IntPtr.Zero)
		{
			return;
		}

		s_itemsByTarget.Remove(_target);
		ObjC.Send(_button, ObjC.Selector("setTarget:"), IntPtr.Zero);

		var pool = ObjC.objc_autoreleasePoolPush();
		try
		{
			var statusBar = ObjC.Send(ObjC.Class("NSStatusBar"), ObjC.Selector("systemStatusBar"));
			ObjC.Send(statusBar, ObjC.Selector("removeStatusItem:"), _item);
		}
		finally
		{
			ObjC.objc_autoreleasePoolPop(pool);
		}

		ObjC.Send(_item, ObjC.Selector("release"));
		ObjC.Send(_target, ObjC.Selector("release"));
		_item = IntPtr.Zero;
		_button = IntPtr.Zero;
		_target = IntPtr.Zero;
	}

	/// <summary>
	/// An <c>NSObject</c> subclass with one method, <c>statusItemClicked:</c> (<c>v@:@</c>: returns
	/// void, takes self, the selector and the sender).
	/// </summary>
	private static IntPtr RegisterTargetClass()
	{
		var targetClass = ObjC.objc_allocateClassPair(ObjC.Class("NSObject"), TargetClassName, 0);
		if (targetClass == IntPtr.Zero)
		{
			// Registered already in this process
			return ObjC.Class(TargetClassName);
		}

		if (!ObjC.class_addMethod(
				targetClass, ObjC.Selector(ActionSelectorName), Marshal.GetFunctionPointerForDelegate(s_actionHandler), "v@:@"))
		{
			throw new InvalidOperationException($"Could not add {ActionSelectorName} to {TargetClassName}.");
		}

		ObjC.objc_registerClassPair(targetClass);
		return targetClass;
	}

	private static void OnAction(IntPtr self, IntPtr selector, IntPtr sender)
	{
		if (!s_itemsByTarget.TryGetValue(self, out var item))
		{
			return;
		}

		// An exception must not unwind into AppKit's native frames, which would take the process down.
		try
		{
			item.Clicked?.Invoke();
		}
		catch (Exception ex)
		{
			item._logger.LogError(ex, "The menu bar click handler failed");
		}
	}
}
