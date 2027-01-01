using System.Runtime.CompilerServices;
using System.Windows.Input;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using WorkTracker.Avalonia.Services;
using WorkTracker.Avalonia.ViewModels;

namespace WorkTracker.Avalonia.Controls;

/// <summary>
/// Lets the user reorder the items of a <see cref="ListBox"/>: by dragging a row, with a line where
/// it will land, and from the keyboard with the platform's shortcut on the selected row (Alt+↑/↓,
/// on macOS ⌥⌘↑/↓). The list only asks for a move; <see cref="MoveCommandProperty"/> makes it, with
/// a <see cref="ListMove"/> whose <see cref="ListMove.To"/> is the index after the move.
/// </summary>
/// <remarks>
/// A press only starts a drag once the pointer has moved a few pixels, so a click selects as usual.
/// Esc or a lost capture ends the drag without a move.
/// </remarks>
public static class ListReorder
{
	public static readonly AttachedProperty<ICommand?> MoveCommandProperty =
		AvaloniaProperty.RegisterAttached<ListBox, ICommand?>("MoveCommand", typeof(ListReorder));

	/// <summary>
	/// How far the pointer moves before a press becomes a drag.
	/// </summary>
	private const double DragThreshold = 4;

	private static readonly ConditionalWeakTable<ListBox, Session> Sessions = new();

	static ListReorder()
	{
		MoveCommandProperty.Changed.AddClassHandler<ListBox>(OnMoveCommandChanged);
	}

	public static ICommand? GetMoveCommand(ListBox list) => list.GetValue(MoveCommandProperty);

	public static void SetMoveCommand(ListBox list, ICommand? value) => list.SetValue(MoveCommandProperty, value);

	/// <summary>
	/// The modifiers that, with ↑ or ↓, move the selected row.
	/// </summary>
	public static KeyModifiers MoveModifiers =>
		PlatformDesign.Current == DesignPlatform.MacOS ? KeyModifiers.Alt | KeyModifiers.Meta : KeyModifiers.Alt;

	private static void OnMoveCommandChanged(ListBox list, AvaloniaPropertyChangedEventArgs e)
	{
		if (e.NewValue != null && !Sessions.TryGetValue(list, out _))
		{
			Sessions.Add(list, new Session(list));
		}
	}

	/// <summary>
	/// The state of one list: a press that may become a drag, and the drag under way.
	/// </summary>
	private sealed class Session
	{
		private readonly ListBox _list;
		private Point _pressedAt;
		private int _pressedIndex = -1;
		private IPointer? _pointer;
		private bool _dragging;
		private int _insertAt = -1;
		private Border? _indicator;

		public Session(ListBox list)
		{
			_list = list;
			// Tunnel and handled too: the item marks the press handled when it selects itself
			_list.AddHandler(InputElement.PointerPressedEvent, OnPointerPressed, RoutingStrategies.Tunnel, handledEventsToo: true);
			_list.AddHandler(InputElement.PointerMovedEvent, OnPointerMoved, RoutingStrategies.Tunnel | RoutingStrategies.Bubble, handledEventsToo: true);
			_list.AddHandler(InputElement.PointerReleasedEvent, OnPointerReleased, RoutingStrategies.Tunnel, handledEventsToo: true);
			_list.AddHandler(InputElement.PointerCaptureLostEvent, OnCaptureLost, RoutingStrategies.Bubble, handledEventsToo: true);
			_list.AddHandler(InputElement.KeyDownEvent, OnKeyDown, RoutingStrategies.Tunnel);
			// The press remembers a row by its index, which is another item once the items change under it
			_list.Items.CollectionChanged += (_, _) => EndDrag();
		}

		private ICommand? Command => GetMoveCommand(_list);

		private void OnPointerPressed(object? sender, PointerPressedEventArgs e)
		{
			EndDrag();
			if (Command == null || !e.GetCurrentPoint(_list).Properties.IsLeftButtonPressed
				|| (e.Source as Visual)?.FindAncestorOfType<ListBoxItem>(includeSelf: true) is not { } item)
			{
				return;
			}

			_pressedIndex = _list.IndexFromContainer(item);
			_pressedAt = e.GetPosition(_list);
			_pointer = e.Pointer;
		}

		private void OnPointerMoved(object? sender, PointerEventArgs e)
		{
			if (_pressedIndex < 0 || e.Pointer != _pointer)
			{
				return;
			}

			var position = e.GetPosition(_list);
			if (!_dragging)
			{
				var moved = position - _pressedAt;
				if (Math.Abs(moved.X) < DragThreshold && Math.Abs(moved.Y) < DragThreshold)
				{
					return;
				}

				_dragging = true;
				e.Pointer.Capture(_list);
			}

			ShowInsertionAt(position.Y);
			e.Handled = true;
		}

		private void OnPointerReleased(object? sender, PointerReleasedEventArgs e)
		{
			if (!_dragging)
			{
				_pressedIndex = -1;
				return;
			}

			var from = _pressedIndex;
			var insertAt = _insertAt;
			EndDrag();
			e.Handled = true;

			// Landing below its own place, the item leaves a gap above: the index after the move is one less
			var to = insertAt > from ? insertAt - 1 : insertAt;
			var move = new ListMove(from, to);
			if (from >= 0 && insertAt >= 0 && to != from && Command is { } command && command.CanExecute(move))
			{
				command.Execute(move);
			}
		}

		/// <summary>
		/// Only the list's own capture counts: the drag takes over the one the pressed row had.
		/// </summary>
		private void OnCaptureLost(object? sender, PointerCaptureLostEventArgs e)
		{
			if (_dragging && ReferenceEquals(e.Source, _list))
			{
				EndDrag();
			}
		}

		private void OnKeyDown(object? sender, KeyEventArgs e)
		{
			if (e.Key == Key.Escape && _dragging)
			{
				EndDrag();
				e.Handled = true;
				return;
			}

			if (e.Key is not (Key.Up or Key.Down) || e.KeyModifiers != MoveModifiers || Command is not { } command)
			{
				return;
			}

			var from = _list.SelectedIndex;
			if (from < 0)
			{
				return;
			}

			var move = new ListMove(from, e.Key == Key.Up ? from - 1 : from + 1);
			if (command.CanExecute(move))
			{
				command.Execute(move);
				// The selection stays on the moved row, which may now be out of view. Moving the item
				// can take the focus from its row, and the next press must reach the list again.
				_list.ScrollIntoView(move.To);
				_list.ContainerFromIndex(move.To)?.Focus(NavigationMethod.Directional);
			}

			// Also at the first or last row, so the list does not take the keys as a plain ↑/↓
			e.Handled = true;
		}

		/// <summary>
		/// Where a row dropped at <paramref name="y"/> (in the list's coordinates) lands: before the
		/// first row whose middle is below it, or after the last one. Positions come from the rows
		/// themselves, so they hold however the list or the page around it is scrolled.
		/// </summary>
		private void ShowInsertionAt(double y)
		{
			var count = _list.ItemCount;
			double? lineAt = null;
			var insertAt = count;
			for (var index = 0; index < count; index++)
			{
				if (_list.ContainerFromIndex(index) is not { } row || row.TranslatePoint(default, _list) is not { } top)
				{
					continue;
				}

				if (y < top.Y + row.Bounds.Height / 2)
				{
					insertAt = index;
					lineAt = top.Y;
					break;
				}

				lineAt = top.Y + row.Bounds.Height;
			}

			_insertAt = insertAt;
			// Above or below its own row the item would stay where it is, so no line offers that
			if (insertAt == _pressedIndex || insertAt == _pressedIndex + 1)
			{
				RemoveIndicator();
				return;
			}

			if (lineAt is not { } line || AdornerLayer.GetAdornerLayer(_list) is not { } layer)
			{
				return;
			}

			if (_indicator == null)
			{
				_indicator = new Border { Classes = { "dropIndicator" }, IsHitTestVisible = false };
				AdornerLayer.SetAdornedElement(_indicator, _list);
				layer.Children.Add(_indicator);
			}

			_indicator.Margin = new Thickness(0, line - _indicator.Height / 2, 0, 0);
		}

		private void RemoveIndicator()
		{
			if (_indicator != null)
			{
				(_indicator.Parent as AdornerLayer)?.Children.Remove(_indicator);
				_indicator = null;
			}
		}

		private void EndDrag()
		{
			var wasDragging = _dragging;
			_dragging = false;
			_pressedIndex = -1;
			_insertAt = -1;
			RemoveIndicator();

			if (wasDragging && _pointer?.Captured == _list)
			{
				_pointer.Capture(null);
			}

			_pointer = null;
		}
	}
}
