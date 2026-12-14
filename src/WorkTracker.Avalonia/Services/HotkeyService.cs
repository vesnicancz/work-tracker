using System.Runtime.InteropServices;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Threading;
using Microsoft.Extensions.Logging;
using WorkTracker.Avalonia.Models;
using WorkTracker.Avalonia.Services.Linux;
using WorkTracker.Avalonia.Services.MacOS;
using WorkTracker.Avalonia.Services;

namespace WorkTracker.Avalonia.Services;

/// <summary>
/// Global hotkey service for Avalonia. Registers the keys of the settings, Ctrl+Shift+W unless
/// the user chose others.
/// Windows: Win32 RegisterHotKey via native window handle.
/// Linux: the org.freedesktop.portal.GlobalShortcuts desktop portal, which covers Wayland (where a
/// client cannot grab keys itself) and X11 alike, as long as the desktop implements it.
/// macOS: Carbon RegisterEventHotKey, which needs no Accessibility permission.
/// </summary>
public sealed class HotkeyService : IHotkeyService
{
	/// <summary>Id the portal reports back in its Activated signal; must stay stable across releases.</summary>
	internal const string NewWorkEntryShortcutId = "new-work-entry";

	/// <summary>
	/// Ctrl+Shift+W in the freedesktop.org shortcuts syntax, matching the Windows binding. The key is
	/// named after its unshifted keysym, so it is a lowercase 'w' even though Shift is held. Only
	/// a suggestion: the desktop assigns the keys and lets the user change them in its settings.
	/// </summary>
	internal const string NewWorkEntryTrigger = "CTRL+SHIFT+w";

	private readonly ILogger<HotkeyService> _logger;
	private readonly ILocalizationService _localization;
	private readonly IDesktopIntegrationService _desktopIntegration;
	private readonly IMainWindowAccessor _mainWindowAccessor;
	private KeyGesture _gesture;
	private bool _isRegistered;

	public event EventHandler? HotkeyPressed;

	public event EventHandler? ShortcutChanged;

	public HotkeyService(
		ILogger<HotkeyService> logger,
		ILocalizationService localization,
		IDesktopIntegrationService desktopIntegration,
		IMainWindowAccessor mainWindowAccessor,
		ISettingsService settingsService)
	{
		_logger = logger;
		_localization = localization;
		_desktopIntegration = desktopIntegration;
		_mainWindowAccessor = mainWindowAccessor;
		_gesture = GlobalShortcut.TryParse(settingsService.Settings.GlobalShortcut) is { } gesture && GlobalShortcut.IsAllowed(gesture)
			? gesture
			: KeyGesture.Parse(ApplicationSettings.DefaultGlobalShortcut);
	}

	public string? ShortcutText => OperatingSystem.IsLinux()
		? _portal?.Triggers.GetValueOrDefault(NewWorkEntryShortcutId)
		: _isRegistered ? AppShortcuts.Format(_gesture, PlatformDesign.Current) : null;

	public string? Gesture => !OperatingSystem.IsLinux() && _isRegistered ? GlobalShortcut.ToText(_gesture) : null;

	public bool CanChange => !OperatingSystem.IsLinux();

	public GlobalShortcutChange TryChange(string gesture)
	{
		if (!CanChange || GlobalShortcut.TryParse(gesture) is not { } next || !GlobalShortcut.IsAllowed(next))
		{
			return GlobalShortcutChange.NotAllowed;
		}

		var previous = _gesture;
		Unregister();
		_gesture = next;
		Register();
		if (_isRegistered)
		{
			return GlobalShortcutChange.Changed;
		}

		_gesture = previous;
		Register();
		return GlobalShortcutChange.Taken;
	}

	/// <summary>
	/// On the UI thread, wherever the registration finished.
	/// </summary>
	private void RaiseShortcutChanged() => Dispatcher.UIThread.Post(() => ShortcutChanged?.Invoke(this, EventArgs.Empty));

	public void Register()
	{
		if (_isRegistered)
		{
			return;
		}

		if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
		{
			RegisterWindows();
		}
		else if (RuntimeInformation.IsOSPlatform(OSPlatform.Linux))
		{
			RegisterLinux();
		}
		else if (RuntimeInformation.IsOSPlatform(OSPlatform.OSX))
		{
			RegisterMacOS();
		}

		RaiseShortcutChanged();
	}

	public void Unregister()
	{
		if (RuntimeInformation.IsOSPlatform(OSPlatform.Linux))
		{
			UnregisterLinux();
			return;
		}

		if (!_isRegistered)
		{
			return;
		}

		if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
		{
			UnregisterWindows();
		}
		else if (RuntimeInformation.IsOSPlatform(OSPlatform.OSX))
		{
			UnregisterMacOS();
		}

		RaiseShortcutChanged();
	}

	public void Dispose()
	{
		Unregister();
	}

	#region Linux implementation

	/// <summary>
	/// Portal session, kept for the lifetime of the registration: the shortcut is bound to the D-Bus
	/// connection it was created on and disappears when that connection goes.
	/// </summary>
	private GlobalShortcutsPortal? _portal;

	/// <summary>
	/// Binding goes through D-Bus and may wait on a confirmation dialog, so it cannot happen inside
	/// this synchronous call. Kept so shutdown can wait for it rather than racing it.
	/// </summary>
	private Task? _linuxRegistration;

	private void RegisterLinux()
	{
		var portal = new GlobalShortcutsPortal(_logger);
		portal.Activated += OnPortalActivated;
		_portal = portal;

		// Fire-and-forget: the app is perfectly usable while the desktop decides, and on a desktop
		// with no GlobalShortcuts backend TryBindAsync just reports that and returns false.
		_linuxRegistration = Task.Run(async () =>
		{
			// The desktop files the shortcut under our app id and takes the name it shows in the
			// system shortcut settings from the installed desktop entry — once, when the shortcut is
			// first bound. Bind before that entry exists and the user is left looking at
			// "io.github.vesnicancz.WorkTracker" for good, so let the installation finish first.
			try
			{
				await _desktopIntegration.EnsureInstalledAsync().ConfigureAwait(false);
			}
			catch (Exception ex)
			{
				_logger.LogDebug(ex, "Desktop integration did not finish before binding the shortcut");
			}

			var shortcut = new PortalShortcut(
				NewWorkEntryShortcutId,
				_localization.GetString("AddNewWorkEntry"),
				NewWorkEntryTrigger);

			if (await portal.TryBindAsync([shortcut]).ConfigureAwait(false))
			{
				_isRegistered = true;
				_logger.LogInformation("Registered global shortcut {Trigger} through the desktop portal", NewWorkEntryTrigger);
				RaiseShortcutChanged();
			}
		});
	}

	private void UnregisterLinux()
	{
		var portal = _portal;
		var registration = _linuxRegistration;

		_portal = null;
		_linuxRegistration = null;
		_isRegistered = false;

		if (portal == null)
		{
			return;
		}

		portal.Activated -= OnPortalActivated;

		try
		{
			// Unregister runs on the shutdown path with no dispatcher pumping, so blocking here is
			// safe; the bind is bounded by its own timeouts and cannot hold shutdown indefinitely.
			registration?.GetAwaiter().GetResult();
		}
		catch (Exception ex)
		{
			_logger.LogDebug(ex, "Binding the global shortcut did not finish before shutdown");
		}

		try
		{
			portal.DisposeAsync().AsTask().GetAwaiter().GetResult();
			_logger.LogInformation("Released the global shortcut");
		}
		catch (Exception ex)
		{
			_logger.LogWarning(ex, "Failed to release the global shortcut");
		}
	}

	private void OnPortalActivated(string shortcutId)
	{
		if (shortcutId == NewWorkEntryShortcutId)
		{
			HotkeyPressed?.Invoke(this, EventArgs.Empty);
		}
	}

	#endregion Linux implementation

	#region macOS implementation

	private CarbonHotKey? _macHotKey;

	private void RegisterMacOS()
	{
		if (GlobalShortcut.MacKeyCode(_gesture.Key) is not { } keyCode)
		{
			return;
		}

		var hotKey = new CarbonHotKey(_logger, (uint)HotkeyId);
		if (!hotKey.TryRegister(keyCode, GlobalShortcut.MacModifiers(_gesture.KeyModifiers)))
		{
			hotKey.Dispose();
			return;
		}

		hotKey.Pressed += OnMacHotKeyPressed;
		_macHotKey = hotKey;
		_isRegistered = true;
		_logger.LogInformation("Registered global hotkey {Gesture}", _gesture);
	}

	private void UnregisterMacOS()
	{
		if (_macHotKey != null)
		{
			_macHotKey.Pressed -= OnMacHotKeyPressed;
			_macHotKey.Dispose();
			_macHotKey = null;
		}

		_isRegistered = false;
		_logger.LogInformation("Unregistered global hotkey");
	}

	private void OnMacHotKeyPressed()
	{
		HotkeyPressed?.Invoke(this, EventArgs.Empty);
	}

	#endregion macOS implementation

	#region Windows implementation

	private const int HotkeyId = 9000;
	private const int WmHotkey = 0x0312;

	private IntPtr _windowHandle;

	[DllImport("user32.dll", SetLastError = true)]
	private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

	[DllImport("user32.dll", SetLastError = true)]
	private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

	private void RegisterWindows()
	{
		var mainWindow = _mainWindowAccessor.MainWindow;
		var handle = mainWindow?.TryGetPlatformHandle()?.Handle ?? IntPtr.Zero;
		if (mainWindow == null || handle == IntPtr.Zero)
		{
			_logger.LogWarning("Cannot register hotkey: main window handle not available");
			return;
		}

		if (GlobalShortcut.WindowsVirtualKey(_gesture.Key) is not { } virtualKey)
		{
			return;
		}

		if (!RegisterHotKey(handle, HotkeyId, GlobalShortcut.WindowsModifiers(_gesture.KeyModifiers), virtualKey))
		{
			// ERROR_HOTKEY_ALREADY_REGISTERED (1409) when another application has the keys
			var error = Marshal.GetLastWin32Error();
			_logger.LogWarning("Failed to register the {Gesture} hotkey (error {Error})", _gesture, error);
			return;
		}

		_windowHandle = handle;

		// Hook into Avalonia's Win32 message loop
		Win32Properties.AddWndProcHookCallback(mainWindow, WndProcHook);

		_isRegistered = true;
		_logger.LogInformation("Registered global hotkey {Gesture}", _gesture);
	}

	private void UnregisterWindows()
	{
		if (_windowHandle != IntPtr.Zero)
		{
			UnregisterHotKey(_windowHandle, HotkeyId);

			var mainWindow = _mainWindowAccessor.MainWindow;
			if (mainWindow != null)
			{
				Win32Properties.RemoveWndProcHookCallback(mainWindow, WndProcHook);
			}

			_windowHandle = IntPtr.Zero;
		}

		_isRegistered = false;
		_logger.LogInformation("Unregistered global hotkey");
	}

	private IntPtr WndProcHook(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam, ref bool handled)
	{
		if (msg == WmHotkey && wParam.ToInt32() == HotkeyId)
		{
			HotkeyPressed?.Invoke(this, EventArgs.Empty);
			handled = true;
		}

		return IntPtr.Zero;
	}

	#endregion
}
