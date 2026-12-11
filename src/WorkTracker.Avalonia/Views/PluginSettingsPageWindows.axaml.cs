using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using WorkTracker.Avalonia.ViewModels;

namespace WorkTracker.Avalonia.Views;

/// <summary>
/// The Plugins page as Windows Settings has it: the cards, and the page of one plugin. Going in puts
/// the focus on the plugin's switch, going back on the card that was opened.
/// </summary>
public partial class PluginSettingsPageWindows : UserControl
{
	private PluginSettingsViewModel? _viewModel;

	public PluginSettingsPageWindows()
	{
		InitializeComponent();
	}

	protected override void OnDataContextChanged(EventArgs e)
	{
		base.OnDataContextChanged(e);

		if (_viewModel is not null)
		{
			_viewModel.PropertyChanged -= OnViewModelPropertyChanged;
		}

		_viewModel = DataContext as PluginSettingsViewModel;
		if (_viewModel is not null)
		{
			_viewModel.PropertyChanged += OnViewModelPropertyChanged;
		}
	}

	private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
	{
		if (e.PropertyName != nameof(PluginSettingsViewModel.IsDetailOpen) || _viewModel is not { } viewModel)
		{
			return;
		}

		// After the layout, once the page that is coming shows
		var opened = viewModel.IsDetailOpen;
		var plugin = viewModel.SelectedItem;
		Dispatcher.UIThread.Post(() =>
		{
			if (opened)
			{
				DetailPage.Offset = default;
				DetailSwitch.Focus();
			}
			else
			{
				CardOf(plugin)?.Focus();
			}
		}, DispatcherPriority.Loaded);
	}

	private Button? CardOf(PluginViewModel? plugin) =>
		ListPage.GetVisualDescendants().OfType<Button>()
			.FirstOrDefault(button => button.Classes.Contains("pluginCard") && button.DataContext == plugin);
}
