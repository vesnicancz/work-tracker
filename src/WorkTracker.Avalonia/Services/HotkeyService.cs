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
/// Global hotkey service for Avalonia. Registers the keys of the settings for each
/// <see cref="GlobalShortcutAction"/>: Ctrl+Shift+W for a new entry and none for the window, unless
/// the user chose others.
/// Windows: Win32 RegisterHotKey via native window handle.
/// Linux: the org.freedesktop.portal.GlobalShortcuts desktop portal, which covers Wayland (where a
/// client cannot grab keys itself) and X11 alike, as long as the desktop implements it.
/// macOS: Carbon RegisterEventHotKey, which needs no Accessibility permission.
/// </summary>
public sealed class HotkeyService : IHotkeyService
{
	/// <summary>Ids the portal reports back in its Activated signal; must stay stable across releases.</summary>
	internal const string NewWorkEntryShortcutId = "new-work-entry";

	internal const string ShowMainWindowShortcutId = "show-main-window";

	/// <summary>
	/// Ctrl+Shift+W in the freedesktop.org shortcuts syntax, matching the Windows binding. The key is
	/// named after its unshifted keysym, so it is a lowercase 'w' even though Shift is held. Only
	/// a suggestion: the desktop assigns the keys and lets the user change them in its settings.
	/// </summary>
	internal const string NewWorkEntryTrigger = "CTRL+SHIFT+w";

	private static readonly GlobalShortcutAction[] s_actions = Enum.GetValues<GlobalShortcutAction>();

	private readonly ILogger<HotkeyService> _logger;
	private readonly ILocalizationService _localization;
	private readonly IDesktopIntegrationService _desktopIntegration;
	private readonly IMainWindowAccessor _mainWindowAccessor;
	private readonly Dictionary<GlobalShortcutAction, KeyGesture?> _gestures = new();
	private readonly HashSet<GlobalShortcutAction> _registered = new();

	public event EventHandler<GlobalShortcutAction>? HotkeyPressed;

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
		foreach (var action in s_actions)
		{
			_gestures[action] = StoredGesture(settingsService.Settings, action);
		}
	}

	/// <summary>
	/// The keys the settings give <paramref name="action"/>. Only keys that are not allowed give way
	/// to the default: none at all are the choice of a user who took them away.
	/// </summary>
	internal static KeyGesture? StoredGesture(ApplicationSettings settings, GlobalShortcutAction action)
		=> settings.GlobalShortcutKeys(action) is { } keys
			? Allowed(keys) ?? Allowed(ApplicationSettings.DefaultGlobalShortcut(action))
			: null;

	private static KeyGesture? Allowed(string? text)
		=> GlobalShortcut.TryParse(text) is { } gesture && GlobalShortcut.IsAllowed(gesture) ? gesture : null;

	/// <summary>The id the desktop portal knows the shortcut of <paramref name="action"/> by.</summary>
	internal static string ShortcutId(GlobalShortcutAction action) => action switch
	{
		GlobalShortcutAction.NewWorkEntry => NewWorkEntryShortcutId,
		GlobalShortcutAction.ShowMainWindow => ShowMainWindowShortcutId,
		_ => throw new ArgumentOutOfRangeException(nameof(action), action, null)
	};

	public string? ShortcutText(GlobalShortcutAction action) => OperatingSystem.IsLinux()
		? _portal?.Triggers.GetValueOrDefault(ShortcutId(action))
		: _registered.Contains(action) ? AppShortcuts.Format(_gestures[action]!, PlatformDesign.Current) : null;

	public string? Gesture(GlobalShortcutAction action)
		=> !OperatingSystem.IsLinux() && _registered.Contains(action) ? GlobalShortcut.ToText(_gestures[action]!) : null;

	public bool CanChange => !OperatingSystem.IsLinux();

	public GlobalShortcutChange TryChange(GlobalShortcutAction action, string? gesture)
	{
		if (!CanChange)
		{
			return GlobalShortcutChange.NotAllowed;
		}

		KeyGesture? next = null;
		if (gesture != null)
		{
			if (Allowed(gesture) is not { } allowed)
			{
				return GlobalShortcutChange.NotAllowed;
			}

			if (s_actions.Any(other => other != action && allowed.Equals(_gestures[other])))
			{
				return GlobalShortcutChange.InUse;
			}

			next = allowed;
		}

		var previous = _gestures[action];
		Unregister();
		_gestures[action] = next;
		Register();
		if (next == null || _registered.Contains(action))
		{
			return GlobalShortcutChange.Changed;
		}

		_gestures[action] = previous;
		Register();
		return GlobalShortcutChange.Taken;
	}

	/// <summary>
	/// On the UI thread, wherever the registration finished.
	/// </summary>
	private void RaiseShortcutChanged() => Dispatcher.UIThread.Post(() => ShortcutChanged?.Invoke(this, EventArgs.Empty));

	private void RaisePressed(GlobalShortcutAction action) => HotkeyPressed?.Invoke(this, action);

	public void Register()
	{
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

		if (_registered.Count == 0)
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

	/// <summary>The actions that have keys and are not registered yet.</summary>
	private IEnumerable<(GlobalShortcutAction Action, KeyGesture Gesture)> Unregistered()
	{
		foreach (var action in s_actions)
		{
			if (!_registered.Contains(action) && _gestures[action] is { } gesture)
			{
				yield return (action, gesture);
			}
		}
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
		// One session binds every shortcut; a second one would ask the desktop again
		if (_portal != null)
		{
			return;
		}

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

			// Showing the window suggests no keys, as elsewhere: the user assigns them in the desktop
			PortalShortcut[] shortcuts =
			[
				new(NewWorkEntryShortcutId, _localization.GetString("AddNewWorkEntry"), NewWorkEntryTrigger),
				new(ShowMainWindowShortcutId, _localization.GetString("OpenWorkTracker"), null),
			];

			if (await portal.TryBindAsync(shortcuts).ConfigureAwait(false))
			{
				_logger.LogInformation("Registered the global shortcuts through the desktop portal");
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
			_logger.LogDebug(ex, "Binding the global shortcuts did not finish before shutdown");
		}

		try
		{
			portal.DisposeAsync().AsTask().GetAwaiter().GetResult();
			_logger.LogInformation("Released the global shortcuts");
		}
		catch (Exception ex)
		{
			_logger.LogWarning(ex, "Failed to release the global shortcuts");
		}
	}

	private void OnPortalActivated(string shortcutId)
	{
		foreach (var action in s_actions)
		{
			if (ShortcutId(action) == shortcutId)
			{
				RaisePressed(action);
			}
		}
	}

	#endregion Linux implementation

	#region macOS implementation

	private readonly Dictionary<GlobalShortcutAction, CarbonHotKey> _macHotKeys = new();

	private void RegisterMacOS()
	{
		foreach (var (action, gesture) in Unregistered().ToList())
		{
			if (GlobalShortcut.MacKeyCode(gesture.Key) is not { } keyCode)
			{
				continue;
			}

			var hotKey = new CarbonHotKey(_logger, (uint)HotkeyId(action));
			if (!hotKey.TryRegister(keyCode, GlobalShortcut.MacModifiers(gesture.KeyModifiers)))
			{
				hotKey.Dispose();
				continue;
			}

			hotKey.Pressed += () => RaisePressed(action);
			_macHotKeys[action] = hotKey;
			_registered.Add(action);
			_logger.LogInformation("Registered global hotkey {Gesture} for {Action}", gesture, action);
		}
	}

	private void UnregisterMacOS()
	{
		foreach (var hotKey in _macHotKeys.Values)
		{
			hotKey.Dispose();
		}

		_macHotKeys.Clear();
		_registered.Clear();
		_logger.LogInformation("Unregistered the global hotkeys");
	}

	#endregion macOS implementation

	#region Windows implementation

	private const int WmHotkey = 0x0312;

	private IntPtr _windowHandle;

	/// <summary>The id of the hotkey of <paramref name="action"/>, on Windows and on macOS.</summary>
	private static int HotkeyId(GlobalShortcutAction action) => 9000 + (int)action;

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
			_logger.LogWarning("Cannot register hotkeys: main window handle not available");
			return;
		}

		foreach (var (action, gesture) in Unregistered().ToList())
		{
			if (GlobalShortcut.WindowsVirtualKey(gesture.Key) is not { } virtualKey)
			{
				continue;
			}

			if (!RegisterHotKey(handle, HotkeyId(action), GlobalShortcut.WindowsModifiers(gesture.KeyModifiers), virtualKey))
			{
				// ERROR_HOTKEY_ALREADY_REGISTERED (1409) when another application has the keys
				var error = Marshal.GetLastWin32Error();
				_logger.LogWarning("Failed to register the {Gesture} hotkey for {Action} (error {Error})", gesture, action, error);
				continue;
			}

			_registered.Add(action);
			_logger.LogInformation("Registered global hotkey {Gesture} for {Action}", gesture, action);
		}

		if (_registered.Count > 0 && _windowHandle == IntPtr.Zero)
		{
			_windowHandle = handle;

			// Hook into Avalonia's Win32 message loop
			Win32Properties.AddWndProcHookCallback(mainWindow, WndProcHook);
		}
	}

	private void UnregisterWindows()
	{
		if (_windowHandle != IntPtr.Zero)
		{
			foreach (var action in _registered)
			{
				UnregisterHotKey(_windowHandle, HotkeyId(action));
			}

			var mainWindow = _mainWindowAccessor.MainWindow;
			if (mainWindow != null)
			{
				Win32Properties.RemoveWndProcHookCallback(mainWindow, WndProcHook);
			}

			_windowHandle = IntPtr.Zero;
		}

		_registered.Clear();
		_logger.LogInformation("Unregistered the global hotkeys");
	}

	private IntPtr WndProcHook(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam, ref bool handled)
	{
		if (msg != WmHotkey)
		{
			return IntPtr.Zero;
		}

		foreach (var action in s_actions)
		{
			if (wParam.ToInt32() == HotkeyId(action) && _registered.Contains(action))
			{
				RaisePressed(action);
				handled = true;
			}
		}

		return IntPtr.Zero;
	}

	#endregion
}
