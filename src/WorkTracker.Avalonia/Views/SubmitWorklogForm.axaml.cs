using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using WorkTracker.Avalonia.ViewModels;

namespace WorkTracker.Avalonia.Views;

/// <summary>
/// The content of the dialog that submits worklogs: a sheet in the main window on macOS, the
/// content of <see cref="SubmitWorklogWindow"/> on Windows and Linux.
/// </summary>
public partial class SubmitWorklogForm : UserControl
{
	// A single click on the selection header waits this long, so that a double click can replace it
	private readonly DispatcherTimer _clickTimer = new() { Interval = TimeSpan.FromMilliseconds(250) };

	private TopLevel? _topLevel;

	public SubmitWorklogForm()
	{
		InitializeComponent();
		_clickTimer.Tick += OnClickTimerTick;
		KeyDown += OnCellKeyDown;
	}

	/// <summary>
	/// Escape is heard by the whole window: with nothing focused, such as right after the window
	/// opens or once the button that had the focus is disabled, the key goes to the window itself.
	/// </summary>
	protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
	{
		base.OnAttachedToVisualTree(e);
		_topLevel = TopLevel.GetTopLevel(this);
		_topLevel?.AddHandler(KeyDownEvent, OnWindowKeyDown);
	}

	protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
	{
		base.OnDetachedFromVisualTree(e);
		_clickTimer.Stop();
		_topLevel?.RemoveHandler(KeyDownEvent, OnWindowKeyDown);
		_topLevel = null;
	}

	/// <summary>
	/// In a cell Enter keeps the edit and Escape drops it, both leaving the field for the checkbox of
	/// its row. Enter never submits, there is too much to check.
	/// </summary>
	private void OnCellKeyDown(object? sender, KeyEventArgs e)
	{
		if (e.Handled || e.Key is not (Key.Enter or Key.Escape) || e.Source is not TextBox editor || !editor.Classes.Contains("cellEditor"))
		{
			return;
		}

		e.Handled = true;
		var binding = BindingOperations.GetBindingExpressionBase(editor, TextBox.TextProperty);
		if (e.Key == Key.Enter)
		{
			binding?.UpdateSource();
		}
		else
		{
			binding?.UpdateTarget();
		}

		editor.FindAncestorOfType<Grid>()?.GetVisualDescendants().OfType<CheckBox>().FirstOrDefault()?.Focus(NavigationMethod.Tab);
	}

	/// <summary>
	/// Escape closes the dialog, except while a submission runs. A key that a control used, such as
	/// Escape closing an open list or leaving an edited cell, doesn't get here.
	/// </summary>
	private void OnWindowKeyDown(object? sender, KeyEventArgs e)
	{
		if (e.Handled || e.Key != Key.Escape || DataContext is not SubmitWorklogViewModel vm)
		{
			return;
		}

		// A key pressed in the calendar belongs to the calendar
		if (e.Source is global::Avalonia.Visual source && source.FindAncestorOfType<Calendar>(includeSelf: true) != null)
		{
			return;
		}

		e.Handled = true;
		if (vm.CancelCommand.CanExecute(null))
		{
			vm.CancelCommand.Execute(null);
		}
	}

	/// <summary>
	/// A click on the header of the checkboxes inverts the selection, a double click selects every row.
	/// </summary>
	private void SelectionHeader_PointerPressed(object? sender, PointerPressedEventArgs e)
	{
		if (DataContext is SubmitWorklogViewModel vm && e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
		{
			_clickTimer.Stop();
			if (e.ClickCount >= 2)
			{
				vm.SelectAllCommand.Execute(null);
			}
			else
			{
				_clickTimer.Start();
			}

			e.Handled = true;
		}
	}

	private void OnClickTimerTick(object? sender, EventArgs e)
	{
		_clickTimer.Stop();
		if (DataContext is SubmitWorklogViewModel vm)
		{
			vm.InvertSelectionCommand.Execute(null);
		}
	}
}
