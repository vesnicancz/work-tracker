using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Avalonia;
using Microsoft.Extensions.Logging;

namespace WorkTracker.Avalonia.Services.MacOS;

/// <summary>
/// An item in the menu bar: an <c>NSStatusItem</c> with a template image, a tooltip and a click.
/// An overlay can add to the image what a template cannot carry: a color.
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
	private const string OverlayClassName = "WorkTrackerStatusItemOverlay";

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

	// NSEventModifierFlagOption
	private const ulong OptionKeyFlag = 1UL << 19;

	[UnmanagedFunctionPointer(CallingConvention.Cdecl)]
	private delegate void ActionHandler(IntPtr self, IntPtr selector, IntPtr sender);

	// The runtime keeps only the raw function pointer, so the delegate must live as long as the process.
	private static readonly ActionHandler s_actionHandler = OnAction;
	private static readonly Lazy<IntPtr> s_targetClass = new(RegisterTargetClass);

	[UnmanagedFunctionPointer(CallingConvention.Cdecl)]
	private delegate IntPtr HitTestHandler(IntPtr self, IntPtr selector, ObjC.NSPoint point);

	private static readonly HitTestHandler s_hitTestHandler = (_, _, _) => IntPtr.Zero;
	private static readonly Lazy<IntPtr> s_overlayClass = new(RegisterOverlayClass);

	// Main thread only, like everything else here.
	private static readonly Dictionary<IntPtr, StatusItem> s_itemsByTarget = new();

	private readonly ILogger _logger;
	private IntPtr _item;
	private IntPtr _button;
	private IntPtr _target;
	private IntPtr _overlay;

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

	/// <summary>
	/// Raised on the main thread when the item is clicked; true when the Option key was held.
	/// </summary>
	public event Action<bool>? Clicked;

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
		try
		{
			var image = CreateImage(png);
			if (image == IntPtr.Zero)
			{
				return;
			}

			ObjC.Send(image, ObjC.Selector("setTemplate:"), true);

			// The button keeps its own reference.
			ObjC.Send(_button, ObjC.Selector("setImage:"), image);
			ObjC.Send(image, ObjC.Selector("release"));
		}
		finally
		{
			ObjC.objc_autoreleasePoolPop(pool);
		}
	}

	/// <summary>
	/// Draws <paramref name="png"/> over the image in its own colors; null takes it away. It is as
	/// large as the image, so what it shows lands where it is drawn in the PNG.
	/// </summary>
	public void SetOverlay(byte[]? png)
	{
		if (png == null)
		{
			if (_overlay != IntPtr.Zero)
			{
				ObjC.Send(_overlay, ObjC.Selector("setHidden:"), true);
			}

			return;
		}

		var pool = ObjC.objc_autoreleasePoolPush();
		try
		{
			var image = CreateImage(png);
			if (image == IntPtr.Zero)
			{
				return;
			}

			if (_overlay == IntPtr.Zero)
			{
				_overlay = ObjC.Send(ObjC.Send(s_overlayClass.Value, ObjC.Selector("alloc")), ObjC.Selector("init"));
				ObjC.Send(_button, ObjC.Selector("addSubview:"), _overlay);
			}

			ObjC.Send(_overlay, ObjC.Selector("setImage:"), image);
			ObjC.Send(image, ObjC.Selector("release"));
			ObjC.Send(_overlay, ObjC.Selector("setHidden:"), false);
		}
		finally
		{
			ObjC.objc_autoreleasePoolPop(pool);
		}

		AlignOverlay();
	}

	/// <summary>
	/// Moves the overlay onto the image. A title next to the image moves it, and the status bar lays
	/// the button out on the run loop, so this is worth calling again once the run loop had its turn.
	/// </summary>
	public void AlignOverlay()
	{
		if (_overlay == IntPtr.Zero || _button == IntPtr.Zero)
		{
			return;
		}

		var bounds = ObjC.SendRect(_button, ObjC.Selector("bounds"));
		var imageRect = ObjC.SendRect(ObjC.Send(_button, ObjC.Selector("cell")), ObjC.Selector("imageRectForBounds:"), bounds);
		if (imageRect.Width > 0 && imageRect.Height > 0)
		{
			ObjC.Send(_overlay, ObjC.Selector("setFrame:"), imageRect);
		}
	}

	/// <summary>
	/// An image of the height the menu bar shows, owned by the caller; zero when
	/// <paramref name="png"/> cannot be decoded. Needs an autorelease pool around it.
	/// </summary>
	private IntPtr CreateImage(byte[] png)
	{
		var bytes = GCHandle.Alloc(png, GCHandleType.Pinned);
		try
		{
			var data = ObjC.Send(
				ObjC.Class("NSData"), ObjC.Selector("dataWithBytes:length:"), bytes.AddrOfPinnedObject(), (nuint)png.Length);
			var image = ObjC.Send(ObjC.Send(ObjC.Class("NSImage"), ObjC.Selector("alloc")), ObjC.Selector("initWithData:"), data);
			if (image == IntPtr.Zero)
			{
				_logger.LogWarning("The menu bar image could not be decoded");
				return IntPtr.Zero;
			}

			var size = ObjC.SendSize(image, ObjC.Selector("size"));
			var width = size.Height > 0 ? Math.Round(size.Width * ImageHeight / size.Height) : ImageHeight;
			ObjC.Send(image, ObjC.Selector("setSize:"), new ObjC.NSSize { Width = width, Height = ImageHeight });
			return image;
		}
		finally
		{
			bytes.Free();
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

		if (_overlay != IntPtr.Zero)
		{
			ObjC.Send(_overlay, ObjC.Selector("removeFromSuperview"));
			ObjC.Send(_overlay, ObjC.Selector("release"));
			_overlay = IntPtr.Zero;
		}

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

	/// <summary>
	/// An <c>NSImageView</c> subclass that a click passes through (<c>hitTest:</c> returns nil), so
	/// the button under it gets every click on its image.
	/// </summary>
	private static IntPtr RegisterOverlayClass()
	{
		var overlayClass = ObjC.objc_allocateClassPair(ObjC.Class("NSImageView"), OverlayClassName, 0);
		if (overlayClass == IntPtr.Zero)
		{
			// Registered already in this process
			return ObjC.Class(OverlayClassName);
		}

		if (!ObjC.class_addMethod(
				overlayClass, ObjC.Selector("hitTest:"), Marshal.GetFunctionPointerForDelegate(s_hitTestHandler), "@@:{CGPoint=dd}"))
		{
			throw new InvalidOperationException($"Could not add hitTest: to {OverlayClassName}.");
		}

		ObjC.objc_registerClassPair(overlayClass);
		return overlayClass;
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
			var modifiers = ObjC.SendULong(ObjC.Class("NSEvent"), ObjC.Selector("modifierFlags"));
			item.Clicked?.Invoke((modifiers & OptionKeyFlag) != 0);
		}
		catch (Exception ex)
		{
			item._logger.LogError(ex, "The menu bar click handler failed");
		}
	}
}
