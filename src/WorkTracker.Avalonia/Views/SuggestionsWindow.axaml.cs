using System.Collections.Specialized;
using Avalonia.Controls;
using WorkTracker.Avalonia.ViewModels;

namespace WorkTracker.Avalonia.Views;

public partial class SuggestionsWindow : Window
{
	public WorkSuggestionViewModel? SelectedSuggestion { get; private set; }

	public SuggestionsWindow()
	{
		InitializeComponent();
	}

	public void BindViewModel(SuggestionsViewModel viewModel)
	{
		DataContext = viewModel;
		viewModel.SuggestionSelected += suggestion =>
		{
			SelectedSuggestion = suggestion;
			Close();
		};

		viewModel.Groups.CollectionChanged += OnGroupsChanged;
	}

	protected override void OnOpened(EventArgs e)
	{
		base.OnOpened(e);
		UpdateItemsMaxHeight();
	}

	protected override void OnClosed(EventArgs e)
	{
		if (DataContext is SuggestionsViewModel vm)
		{
			vm.Groups.CollectionChanged -= OnGroupsChanged;
		}
		base.OnClosed(e);
	}

	private void OnGroupsChanged(object? sender, NotifyCollectionChangedEventArgs e)
	{
		UpdateItemsMaxHeight();
	}

	private void UpdateItemsMaxHeight()
	{
		var clientHeight = ClientSize.Height;
		if (clientHeight <= 0)
		{
			return;
		}

		var groupCount = (DataContext as SuggestionsViewModel)?.Groups.Count ?? 1;
		// The title bar takes room in the client area only where the window draws it itself
		var titleBarHeight = TitleBar.IsVisible ? TitleBar.Bounds.Height : 0;
		var refreshRowHeight = RefreshButton.Bounds.Height + RefreshButton.Margin.Top;
		var chrome = titleBarHeight + refreshRowHeight + 16 + 2 + 24 + 28 + 34 + 40 + 16;
		var collapsedCards = (groupCount - 1) * 48;
		var available = clientHeight - chrome - collapsedCards;

		Resources["ItemsScrollMaxHeight"] = Math.Max(available, 100);
	}
}
