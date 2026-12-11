using Avalonia.Controls;
using Avalonia.Input;
using WorkTracker.Avalonia.Services;
using WorkTracker.Avalonia.ViewModels;

namespace WorkTracker.Avalonia.Views;

public partial class SettingsWindow : Window
{
	public SettingsWindow()
	{
		InitializeComponent();

		// Another page in the navigation closes the page of a plugin, so coming back shows the list
		Nav.SelectionChanged += (_, _) =>
		{
			if (!NavPlugins.IsSelected && DataContext is SettingsViewModel settings)
			{
				settings.Plugins.CloseDetail();
			}
		};

		if (OperatingSystem.IsMacOS())
		{
			MacOSMenuBar.AttachWindowMenus(this, LocalizationService.Instance);
		}
	}

	public void ShowAboutPage()
	{
		NavAbout.IsSelected = true;
	}

	/// <summary>
	/// Every change is stored when it is made, so there is nothing to confirm and Esc just closes.
	/// On the page of a plugin, Esc and Alt+Left go back to the list instead. A control that uses Esc
	/// itself, an open drop-down for one, handles it first. In a text box Esc does nothing: closing
	/// there would drop what is being typed into a plugin field or a favorite.
	/// </summary>
	protected override void OnKeyDown(KeyEventArgs e)
	{
		base.OnKeyDown(e);

		if (e.Handled)
		{
			return;
		}

		var escape = e.Key == Key.Escape && e.Source is not TextBox;
		var back = e.Key == Key.Left && e.KeyModifiers == KeyModifiers.Alt;
		if ((escape || back) && DataContext is SettingsViewModel settings && settings.Plugins.CloseDetail())
		{
			e.Handled = true;
		}
		else if (escape)
		{
			e.Handled = true;
			Close();
		}
	}
}
