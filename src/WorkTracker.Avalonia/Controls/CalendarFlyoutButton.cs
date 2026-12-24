using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Interactivity;

namespace WorkTracker.Avalonia.Controls;

/// <summary>
/// A button that drops down a calendar. The calendar shows <see cref="SelectedDate"/> each time it
/// opens and hands a day back only when the user confirms one: a click on it, or Enter after walking
/// through the days with the arrow keys. Closing it any other way changes nothing.
/// </summary>
public class CalendarFlyoutButton : Button
{
	public static readonly StyledProperty<DateTime> SelectedDateProperty =
		AvaloniaProperty.Register<CalendarFlyoutButton, DateTime>(nameof(SelectedDate), defaultBindingMode: BindingMode.TwoWay);

	public static readonly StyledProperty<PlacementMode> PlacementProperty =
		AvaloniaProperty.Register<CalendarFlyoutButton, PlacementMode>(nameof(Placement), PlacementMode.BottomEdgeAlignedLeft);

	private readonly Calendar _calendar = new() { IsWeekNumberVisible = true };
	private bool _usesKeyboard;

	public CalendarFlyoutButton()
	{
		var flyout = new Flyout { Content = _calendar };
		flyout.FlyoutPresenterClasses.Add("calendar");
		flyout.Opening += (_, _) =>
		{
			flyout.Placement = Placement;
			_calendar.SelectedDate = SelectedDate.Date;
			_calendar.DisplayDate = SelectedDate.Date;
		};
		Flyout = flyout;

		// The calendar handles its own keys and clicks, so the handlers listen on the way down
		_calendar.AddHandler(PointerPressedEvent, (_, _) => _usesKeyboard = false, RoutingStrategies.Tunnel);
		_calendar.AddHandler(KeyDownEvent, OnCalendarKeyDown, RoutingStrategies.Tunnel);
		_calendar.SelectedDatesChanged += OnCalendarDatePicked;
	}

	/// <summary>
	/// Styled and templated as a plain button.
	/// </summary>
	protected override Type StyleKeyOverride => typeof(Button);

	public DateTime SelectedDate
	{
		get => GetValue(SelectedDateProperty);
		set => SetValue(SelectedDateProperty, value);
	}

	/// <summary>
	/// Where the calendar drops down, relative to the button.
	/// </summary>
	public PlacementMode Placement
	{
		get => GetValue(PlacementProperty);
		set => SetValue(PlacementProperty, value);
	}

	private void OnCalendarKeyDown(object? sender, KeyEventArgs e)
	{
		_usesKeyboard = true;
		if (e.Key == Key.Enter)
		{
			e.Handled = true;
			Confirm();
		}
	}

	/// <summary>
	/// The arrow keys select each day on the way, and so does showing the selected day when the
	/// calendar opens; only a day selected with the pointer is a choice.
	/// </summary>
	private void OnCalendarDatePicked(object? sender, SelectionChangedEventArgs e)
	{
		if (_calendar.IsPointerOver && !_usesKeyboard)
		{
			Confirm();
		}
	}

	private void Confirm()
	{
		if (_calendar.SelectedDate is { } date)
		{
			SelectedDate = date;
		}

		Flyout?.Hide();
	}
}
