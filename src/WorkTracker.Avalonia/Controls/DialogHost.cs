using Avalonia;
using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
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
/// controls behind. A dialog can open over another one, which comes back when it closes.
/// </summary>
public class DialogHost : ContentControl
{
	private readonly Stack<(object? Content, TaskCompletionSource Closed, IInputElement? Focus)> _below = new();
	private TaskCompletionSource? _closed;
	private IInputElement? _focusBefore;
	private TopLevel? _topLevel;

	/// <summary>
	/// Marks the button Return presses in a dialog also with the focus on another button, as the
	/// default button of a macOS dialog does; Space presses the focused one. Only the macOS buttons of
	/// a dialog are marked: on Windows Enter presses the focused button.
	/// </summary>
	public static readonly AttachedProperty<bool> IsDefaultProperty =
		AvaloniaProperty.RegisterAttached<DialogHost, Button, bool>("IsDefault");

	public DialogHost()
	{
		AddHandler(KeyDownEvent, (_, e) => PressDefaultButton(this, e), RoutingStrategies.Tunnel);
	}

	public bool IsOpen => _closed != null;

	public static bool GetIsDefault(Button button) => button.GetValue(IsDefaultProperty);

	public static void SetIsDefault(Button button, bool value) => button.SetValue(IsDefaultProperty, value);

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

	/// <summary>
	/// Shows <paramref name="content"/> over the dialog already open, which waits under it and comes
	/// back, focus and all, once this one closes; without one, as <see cref="ShowAsync"/>.
	/// </summary>
	public Task ShowOverAsync(Control content)
	{
		if (_closed is not { } below)
		{
			return ShowAsync(content);
		}

		_below.Push((Content, below, _topLevel?.FocusManager?.GetFocusedElement()));
		_closed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		Content = content;
		Dispatcher.UIThread.Post(FocusContent, DispatcherPriority.Loaded);
		return _closed.Task;
	}

	/// <summary>
	/// The dialog lies over the window and never makes it larger: a window as tall as its content
	/// (Settings on macOS) keeps the height of its page.
	/// </summary>
	protected override Size MeasureOverride(Size availableSize)
	{
		base.MeasureOverride(availableSize);
		return default;
	}

	/// <summary>
	/// Measured again in the room the window gives it, so that a dialog taller than that can shrink and
	/// scroll its content.
	/// </summary>
	protected override Size ArrangeOverride(Size finalSize)
	{
		base.MeasureOverride(finalSize);
		return base.ArrangeOverride(finalSize);
	}

	/// <summary>
	/// Closes the dialog on top; one it was opened over comes back.
	/// </summary>
	public void Close()
	{
		if (_closed is not { } closed)
		{
			return;
		}

		if (_below.TryPop(out var below))
		{
			_closed = below.Closed;
			Content = below.Content;
			closed.SetResult();
			if (below.Focus is { } focus)
			{
				Dispatcher.UIThread.Post(() => focus.Focus(), DispatcherPriority.Loaded);
			}
			else
			{
				Dispatcher.UIThread.Post(FocusContent, DispatcherPriority.Loaded);
			}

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

	/// <summary>
	/// Closes every open dialog, the ones under the top one too.
	/// </summary>
	public void CloseAll()
	{
		while (IsOpen)
		{
			Close();
		}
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
	/// Return on a button presses the default button of <paramref name="dialog"/> instead, if it shows
	/// one; it has to come before the focused button takes the key. Anywhere else the dialog decides
	/// what Return does.
	/// </summary>
	internal static void PressDefaultButton(Visual dialog, KeyEventArgs e)
	{
		if (e.Handled || e.Key != Key.Enter || e.KeyModifiers != KeyModifiers.None || e.Source is not Button focused || GetIsDefault(focused))
		{
			return;
		}

		var button = dialog.GetVisualDescendants().OfType<Button>().FirstOrDefault(candidate => GetIsDefault(candidate) && candidate.IsEffectivelyVisible);
		if (button == null)
		{
			return;
		}

		e.Handled = true;
		if (button.IsEffectivelyEnabled && ControlAutomationPeer.CreatePeerForElement(button) is IInvokeProvider invoke)
		{
			invoke.Invoke();
		}
	}

	/// <summary>
	/// Moves the keyboard into the dialog unless the focus is already inside: to the dialog itself
	/// when it takes focus, otherwise to its first field. A text field gets it as by Tab, which
	/// selects its text; anything else without the keyboard focus frame, which the dialog opening
	/// is no reason to show.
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
		first?.Focus(first is TextBox ? NavigationMethod.Tab : NavigationMethod.Unspecified);
	}
}
