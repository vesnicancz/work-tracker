using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.VisualTree;
using WorkTracker.Avalonia.Helpers;
using Calendar = Avalonia.Controls.Calendar;

namespace WorkTracker.Avalonia.Controls;

/// <summary>
/// The name of a day over a column of a <see cref="Calendar"/>, abbreviated as the culture writes it
/// ("po", "út"). The calendar hands its titles the shortest names, which are single letters in Czech.
/// </summary>
public class CalendarDayTitle : TextBlock
{
	/// <summary>
	/// Whether the name starts with a capital letter ("Po"), as macOS writes it.
	/// </summary>
	public static readonly StyledProperty<bool> IsCapitalizedProperty =
		AvaloniaProperty.Register<CalendarDayTitle, bool>(nameof(IsCapitalized));

	protected override Type StyleKeyOverride => typeof(TextBlock);

	public bool IsCapitalized
	{
		get => GetValue(IsCapitalizedProperty);
		set => SetValue(IsCapitalizedProperty, value);
	}

	protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
	{
		base.OnAttachedToVisualTree(e);
		UpdateText();
	}

	protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
	{
		base.OnPropertyChanged(change);
		// The calendar sets the title again when the first day of the week changes
		if (change.Property == DataContextProperty || change.Property == Grid.ColumnProperty || change.Property == IsCapitalizedProperty)
		{
			UpdateText();
		}
	}

	private void UpdateText()
	{
		if (this.FindAncestorOfType<Calendar>() is not { } calendar)
		{
			return;
		}

		var culture = CultureInfo.CurrentCulture;
		var name = culture.DateTimeFormat.AbbreviatedDayNames[(Grid.GetColumn(this) + (int)calendar.FirstDayOfWeek) % 7];
		Text = IsCapitalized ? DisplayText.Capitalize(name, culture) : name;
	}
}
