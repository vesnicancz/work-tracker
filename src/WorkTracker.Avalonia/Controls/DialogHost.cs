using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Controls.Primitives;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace WorkTracker.Avalonia.Controls;

/// <summary>
/// Shows one dialog at a time inside its window, over a dimmed layer that keeps the pointer away
/// from what is behind. How the dialog sits in the window (a card in the middle, a sheet at the top)
/// is up to the styles of the platform. The keyboard is kept in the dialog as well: focus that lands
/// on anything else in the window while a dialog is open goes back to it, so keys cannot reach the
/// controls behind.
/// </summary>
public class DialogHost : ContentControl
{
	private TaskCompletionSource? _closed;
	private IInputElement? _focusBefore;
	private TopLevel? _topLevel;

	public bool IsOpen => _closed != null;

	/// <summary>
	/// Raised after a dialog closed and the focus went back to where it was before, if that is still there.
	/// </summary>
	public event EventHandler? Closed;

	/// <summary>
	/// Shows <paramref name="content"/> and completes once <see cref="Close"/> is called.
	/// </summary>
	public Task ShowAsync(Control content)
	{
		if (_closed != null)
		{
			throw new InvalidOperationException("Another dialog is already open in this host.");
		}

		_closed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		_topLevel = TopLevel.GetTopLevel(this);
		_focusBefore = _topLevel?.FocusManager?.GetFocusedElement();
		_topLevel?.AddHandler(GotFocusEvent, OnWindowGotFocus, RoutingStrategies.Bubble, handledEventsToo: true);
		Content = content;
		IsVisible = true;

		// The content has no template applied until the next layout pass
		Dispatcher.UIThread.Post(FocusContent, DispatcherPriority.Loaded);
		return _closed.Task;
	}

	public void Close()
	{
		if (_closed is not { } closed)
		{
			return;
		}

		_closed = null;
		_topLevel?.RemoveHandler(GotFocusEvent, OnWindowGotFocus);
		_topLevel = null;
		Content = null;
		IsVisible = false;
		_focusBefore?.Focus();
		_focusBefore = null;
		Closed?.Invoke(this, EventArgs.Empty);
		closed.SetResult();
	}

	private void OnWindowGotFocus(object? sender, FocusChangedEventArgs e)
	{
		if (Content is Control content && e.Source is Visual source && !IsInside(content, source))
		{
			// Not from inside the focus change that raised this; it still runs before the next key
			Dispatcher.UIThread.Post(FocusContent);
		}
	}

	/// <summary>
	/// Whether <paramref name="source"/> is in the dialog or in a popup one of its controls opened.
	/// A popup sits in a window or a layer of its own, and belongs to its control only as a logical child.
	/// </summary>
	private static bool IsInside(Control content, Visual source)
	{
		for (Visual? visual = source; visual != null; visual = visual is PopupRoot or OverlayPopupHost ? ((StyledElement)visual).Parent as Visual : visual.GetVisualParent())
		{
			if (visual == content)
			{
				return true;
			}
		}

		return false;
	}

	/// <summary>
	/// Moves the keyboard into the dialog unless the focus is already inside: to the dialog itself
	/// when it takes focus, otherwise to its first field.
	/// </summary>
	public void FocusContent()
	{
		if (Content is not Control content || content.IsKeyboardFocusWithin)
		{
			return;
		}

		var first = content.GetSelfAndVisualDescendants()
			.OfType<InputElement>()
			.FirstOrDefault(element => element.Focusable && element.IsEffectivelyVisible && element.IsEffectivelyEnabled);
		first?.Focus(NavigationMethod.Tab);
	}
}
