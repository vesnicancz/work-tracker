using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using WorkTracker.Avalonia.Helpers;
using WorkTracker.Avalonia.Services;
using WorkTracker.Avalonia.ViewModels;

namespace WorkTracker.Avalonia.Views;

public partial class SettingsWindow : Window
{
	public SettingsWindow()
	{
		InitializeComponent();

		Nav.SelectionChanged += (_, _) =>
		{
			if (DataContext is not SettingsViewModel settings)
			{
				return;
			}

			// The page with the shortcut is gone, and waiting on would take the keys typed on the new one
			settings.RecordingShortcut?.CancelRecording();

			// Another page in the navigation closes the page of a plugin, so coming back shows the list
			if (!NavPlugins.IsSelected)
			{
				settings.Plugins.CloseDetail();
			}
		};

		if (OperatingSystem.IsMacOS())
		{
			MacOSMenuBar.AttachWindowMenus(this, LocalizationService.Instance);
		}

		// Before any control, Esc included, while the global shortcut waits for its keys
		AddHandler(KeyDownEvent, OnRecordShortcutKeyDown, RoutingStrategies.Tunnel);
	}

	/// <summary>
	/// The window has a fixed size, which a small screen at a large scaling can't hold; on Linux
	/// the system's title bar comes on top of it.
	/// </summary>
	protected override void OnOpened(EventArgs e)
	{
		base.OnOpened(e);
		ScreenFit.KeepWithinWorkingArea(this);
	}

	protected override void OnClosed(EventArgs e)
	{
		base.OnClosed(e);
		(DataContext as SettingsViewModel)?.OnWindowClosed();
	}

	private static bool IsModifierKey(Key key) => key is Key.LeftCtrl or Key.RightCtrl or Key.LeftShift or Key.RightShift
		or Key.LeftAlt or Key.RightAlt or Key.LWin or Key.RWin;

	/// <summary>
	/// The keys pressed for the global shortcut waiting for them, once one besides the modifiers
	/// comes; Esc alone keeps the shortcut it was, Backspace or Delete alone takes it away.
	/// </summary>
	private void OnRecordShortcutKeyDown(object? sender, KeyEventArgs e)
	{
		if ((DataContext as SettingsViewModel)?.RecordingShortcut is not { } shortcut)
		{
			return;
		}

		e.Handled = true;
		if (IsModifierKey(e.Key))
		{
			return;
		}

		var alone = e.KeyModifiers == KeyModifiers.None;
		if (alone && e.Key == Key.Escape)
		{
			shortcut.CancelRecording();
		}
		else if (alone && e.Key is Key.Back or Key.Delete)
		{
			shortcut.Record(null);
		}
		else
		{
			shortcut.Record(GlobalShortcut.ToText(new KeyGesture(e.Key, e.KeyModifiers)));
		}
	}

	protected override void OnDataContextChanged(EventArgs e)
	{
		base.OnDataContextChanged(e);

		if (DataContext is SettingsViewModel settings)
		{
			// The page of the ticket rules goes with its item in the navigation, also while it is open
			settings.PropertyChanged += (_, args) =>
			{
				if (args.PropertyName == nameof(SettingsViewModel.ShowTicketRules) && !settings.ShowTicketRules && NavTicketRules.IsSelected)
				{
					NavPlugins.IsSelected = true;
				}
			};
			settings.About.LicensesRequested += (_, _) => ShowDialog(
				new ThirdPartyLicensesView { DataContext = new ThirdPartyLicensesViewModel(LocalizationService.Instance) });
			settings.About.AppLicenseRequested += (_, _) => ShowDialog(new AppLicenseView { DataContext = AboutInfo.LicenseText });
		}
	}

	private void ShowDialog(Control content)
	{
		if (!DialogHost.IsOpen)
		{
			_ = DialogHost.ShowAsync(content);
		}
	}

	public void ShowAboutPage()
	{
		NavAbout.IsSelected = true;
	}

	/// <summary>
	/// The form of a new ticket rule with a text and a ticket to start from. The text is selected: what
	/// it comes from, such as the description of a work entry, is often longer than the rule needs.
	/// </summary>
	public void ShowNewTicketRule(string text, string ticketId)
	{
		// Without a plugin that suggests work the page is hidden, and there is nothing to turn to
		if (DataContext is not SettingsViewModel { ShowTicketRules: true } settings)
		{
			return;
		}

		NavTicketRules.IsSelected = true;
		settings.TicketRules.StartNew(text, ticketId);
		Dispatcher.UIThread.Post(
			() =>
			{
				TicketRuleText.Focus();
				TicketRuleText.SelectAll();
			},
			DispatcherPriority.Loaded);
	}

	/// <summary>
	/// Command-W closes a window on macOS, wherever the focus is.
	/// </summary>
	internal static bool IsMacCloseKey(Key key, KeyModifiers modifiers, DesignPlatform platform)
		=> platform == DesignPlatform.MacOS && key == Key.W && modifiers == KeyModifiers.Meta;

	/// <summary>
	/// Esc closes the window on Windows and Linux; the settings of a macOS application close only with
	/// Command-W.
	/// </summary>
	internal static bool EscapeClosesWindow(DesignPlatform platform) => platform != DesignPlatform.MacOS;

	/// <summary>
	/// Every change is stored when it is made, so there is nothing to confirm and Esc just closes,
	/// except on macOS. On the page of a plugin, Esc and Alt+Left go back to the list instead. A control
	/// that uses Esc itself, an open drop-down for one, handles it first. In a text box Esc does nothing:
	/// closing there would drop what is being typed into a plugin field or a favorite.
	/// </summary>
	protected override void OnKeyDown(KeyEventArgs e)
	{
		base.OnKeyDown(e);

		if (e.Handled)
		{
			return;
		}

		// Esc closes the dialog, not the window behind it
		if (DialogHost.IsOpen)
		{
			if (e.Key == Key.Escape)
			{
				e.Handled = true;
				DialogHost.Close();
			}

			return;
		}

		if (IsMacCloseKey(e.Key, e.KeyModifiers, PlatformDesign.Current))
		{
			e.Handled = true;
			Close();
			return;
		}

		var escape = e.Key == Key.Escape && e.Source is not TextBox;
		var back = e.Key == Key.Left && e.KeyModifiers == KeyModifiers.Alt;
		if ((escape || back) && DataContext is SettingsViewModel settings && settings.Plugins.CloseDetail())
		{
			e.Handled = true;
		}
		else if (escape && EscapeClosesWindow(PlatformDesign.Current))
		{
			e.Handled = true;
			Close();
		}
	}
}
