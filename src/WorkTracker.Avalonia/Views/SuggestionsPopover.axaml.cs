using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using WorkTracker.Avalonia.ViewModels;

namespace WorkTracker.Avalonia.Views;

/// <summary>
/// The work suggestions dropped down from the toolbar of the main window. The keys reach it on the
/// way down, so the arrows move the selection from the search field too: ↑/↓ move it, Enter picks,
/// ←/→ switch the source unless there is text in the field for the caret to move in, and Esc asks
/// to close. Typing anywhere else in a source with a search field goes into the field.
/// </summary>
public partial class SuggestionsPopover : UserControl
{
	// The arrow keeps clear of the rounded corners
	private const double ArrowInset = 14;

	// The card keeps this far from the bottom of the window
	private const double BottomGap = 12;

	private SuggestionsViewModel? _viewModel;
	private Control? _anchor;
	private Control? _host;

	public SuggestionsPopover()
	{
		InitializeComponent();
		AddHandler(KeyDownEvent, OnPreviewKeyDown, RoutingStrategies.Tunnel);
		AddHandler(TextInputEvent, OnPreviewTextInput, RoutingStrategies.Tunnel);
		SuggestionRows.AddHandler(PointerMovedEvent, OnRowPointerMoved, handledEventsToo: true);
		LayoutUpdated += (_, _) => Fit();
	}

	/// <summary>
	/// Raised when Esc asks to close the popover.
	/// </summary>
	public event EventHandler? CloseRequested;

	/// <summary>
	/// The control the arrow points at, at its centre.
	/// </summary>
	public void PointArrowAt(Control anchor)
	{
		_anchor = anchor;
		Fit();
	}

	/// <summary>
	/// Puts the focus where typing is expected: the search field of a source that has one, otherwise
	/// the rows. Before the first load there is neither, and the popover itself takes it.
	/// </summary>
	public void FocusInitial()
	{
		if (_viewModel?.SelectedGroup is { CanSearch: true })
		{
			SearchBox.Focus();
		}
		else if (_viewModel?.SelectedGroup is { HasItems: true })
		{
			SuggestionList.Focus();
		}
		else
		{
			Focus();
		}
	}

	/// <summary>
	/// The popup moves its host after the layout pass that sized it, so the arrow and the height
	/// follow the host as well as the layout.
	/// </summary>
	protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
	{
		base.OnAttachedToVisualTree(e);
		_host = this.FindAncestorOfType<OverlayPopupHost>();
		if (_host != null)
		{
			_host.PropertyChanged += OnHostPropertyChanged;
		}
	}

	protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
	{
		if (_host != null)
		{
			_host.PropertyChanged -= OnHostPropertyChanged;
			_host = null;
		}
		base.OnDetachedFromVisualTree(e);
	}

	private void OnHostPropertyChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
	{
		if (e.Property == BoundsProperty)
		{
			Fit();
		}
	}

	protected override void OnDataContextChanged(EventArgs e)
	{
		base.OnDataContextChanged(e);

		if (_viewModel != null)
		{
			_viewModel.PropertyChanged -= OnViewModelPropertyChanged;
		}

		_viewModel = DataContext as SuggestionsViewModel;
		if (_viewModel != null)
		{
			_viewModel.PropertyChanged += OnViewModelPropertyChanged;
		}
	}

	/// <summary>
	/// The first load gives the focus its place, and so does every switch of the source while the
	/// focus is in the popover: a source with a search field takes it there, one without into the rows.
	/// </summary>
	private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
	{
		if (e.PropertyName != nameof(SuggestionsViewModel.SelectedGroup) || _viewModel?.SelectedGroup == null)
		{
			return;
		}

		var wasHere = IsKeyboardFocusWithin;

		// After the bindings have shown the search field or the rows of the new source
		Dispatcher.UIThread.Post(() =>
		{
			// Closed in the meantime
			if (_viewModel?.SelectedGroup == null || !wasHere)
			{
				return;
			}

			FocusInitial();
		}, DispatcherPriority.Loaded);
	}

	private void OnPreviewKeyDown(object? sender, KeyEventArgs e)
	{
		if (_viewModel == null || e.KeyModifiers != KeyModifiers.None)
		{
			return;
		}

		switch (e.Key)
		{
			case Key.Down:
			case Key.Up:
				_viewModel.MoveSelection(e.Key == Key.Down ? 1 : -1);
				BringSelectionIntoView();
				e.Handled = true;
				break;
			case Key.Enter:
				// Refresh, Retry and the clear button keep their own Enter
				if (e.Source is not Button)
				{
					_viewModel.SelectCommand.Execute(null);
					e.Handled = true;
				}
				break;
			case Key.Left:
			case Key.Right:
				if (!SearchBox.IsFocused || string.IsNullOrEmpty(SearchBox.Text))
				{
					_viewModel.SelectAdjacentGroup(e.Key == Key.Right ? 1 : -1);
					e.Handled = true;
				}
				break;
			case Key.Escape:
				CloseRequested?.Invoke(this, EventArgs.Empty);
				e.Handled = true;
				break;
		}
	}

	/// <summary>
	/// Text typed outside the search field of a source that has one goes into the field, after what
	/// is there, and the field keeps the focus. Leading spaces are left alone: a row or a button may
	/// take Space as a press.
	/// </summary>
	private void OnPreviewTextInput(object? sender, TextInputEventArgs e)
	{
		if (SearchBox.IsFocused || _viewModel?.SelectedGroup is not { CanSearch: true } || string.IsNullOrEmpty(e.Text))
		{
			return;
		}

		var text = SearchBox.Text ?? string.Empty;
		if ((text.Length == 0 && string.IsNullOrWhiteSpace(e.Text)) || e.Text.Any(char.IsControl))
		{
			return;
		}

		SearchBox.Text = text + e.Text;
		SearchBox.CaretIndex = SearchBox.Text.Length;
		SearchBox.Focus();
		e.Handled = true;
	}

	private void BringSelectionIntoView()
	{
		if (_viewModel?.SelectedGroup?.SelectedItem is { } selected)
		{
			SuggestionRows.ContainerFromItem(selected)?.BringIntoView();
		}
	}

	/// <summary>
	/// The row under the pointer is the selected one, so a click and Enter agree.
	/// </summary>
	private void OnRowPointerMoved(object? sender, PointerEventArgs e)
	{
		var row = (e.Source as Visual)?.FindAncestorOfType<Button>(includeSelf: true);
		if (row?.DataContext is WorkSuggestionViewModel suggestion && _viewModel?.SelectedGroup is { } group && group.SelectedItem != suggestion)
		{
			group.SelectedItem = suggestion;
		}
	}

	private void OnClearSearch(object? sender, RoutedEventArgs e)
	{
		SearchBox.Text = string.Empty;
		SearchBox.Focus();
	}

	private void Fit()
	{
		LimitHeight();
		PlaceArrow();
	}

	/// <summary>
	/// The popover stays below the button, so on a low window the card takes the room down to the
	/// bottom of the window and the rows scroll in what is left of it.
	/// </summary>
	private void LimitHeight()
	{
		if (_host == null || TopLevel.GetTopLevel(this) is not { } topLevel)
		{
			return;
		}

		var room = Math.Max(0, topLevel.Bounds.Height - LayoutPosition(Chrome).Y - BottomGap);
		if (double.IsInfinity(Chrome.MaxHeight) || Math.Abs(Chrome.MaxHeight - room) > 0.5)
		{
			Chrome.MaxHeight = room;
		}
	}

	/// <summary>
	/// Points the arrow at the centre of the anchor, also when the popover had to move aside to stay
	/// in the window, but never into the rounded corners.
	/// </summary>
	private void PlaceArrow()
	{
		if (_anchor == null || _host == null || !Arrow.IsVisible || Chrome.Bounds.Width <= 0)
		{
			return;
		}

		// The popover lies in the window's overlay layer, in the same visual tree as the anchor
		var centre = LayoutPosition(_anchor).X + _anchor.Bounds.Width / 2 - LayoutPosition(Chrome).X;
		var left = Math.Clamp(centre - Arrow.Bounds.Width / 2, ArrowInset, Math.Max(ArrowInset, Chrome.Bounds.Width - ArrowInset - Arrow.Bounds.Width));
		var margin = Arrow.Margin;
		var target = Chrome.Bounds.X + left;
		if (Math.Abs(margin.Left - target) > 0.5)
		{
			Arrow.Margin = new Thickness(target, margin.Top, margin.Right, margin.Bottom);
		}
	}

	/// <summary>
	/// Where the layout put the control in the window. Translating a point through the visual tree
	/// gave a stale position just after the popup host had moved.
	/// </summary>
	private static Point LayoutPosition(Visual visual)
	{
		var position = default(Point);
		for (var current = visual; current != null && current is not TopLevel; current = current.GetVisualParent())
		{
			position += current.Bounds.Position;
		}

		return position;
	}
}
