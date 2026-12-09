using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.VisualTree;
using WorkTracker.Avalonia.ViewModels;

namespace WorkTracker.Avalonia.Views;

/// <summary>
/// The form for a new or an edited work entry, shown in the dialog host of the main window.
/// </summary>
public partial class WorkEntryEditForm : UserControl
{
	public WorkEntryEditForm()
	{
		InitializeComponent();
		KeyDown += OnKeyDown;
	}

	/// <summary>
	/// Enter saves and Escape cancels, wherever in the form the focus is.
	/// </summary>
	private async void OnKeyDown(object? sender, KeyEventArgs e)
	{
		if (e.Handled || DataContext is not WorkEntryEditViewModel vm)
		{
			return;
		}

		// A key pressed in the popup of a date or time picker belongs to the picker, also when the
		// picker closes on it without marking it handled
		if (e.Source is global::Avalonia.Visual source
			&& (TopLevel.GetTopLevel(source) != TopLevel.GetTopLevel(this) || source.FindAncestorOfType<Calendar>(includeSelf: true) != null))
		{
			return;
		}

		if (e.Key != Key.Escape && e.Key != Key.Enter)
		{
			return;
		}

		// The keyboard can stay in the date field while its calendar is open (macOS). Escape and Enter
		// then close the calendar, and only the next one reaches the dialog.
		var openCalendars = this.GetVisualDescendants().OfType<CalendarDatePicker>().Where(picker => picker.IsDropDownOpen).ToList();
		if (openCalendars.Count > 0)
		{
			e.Handled = true;
			foreach (var picker in openCalendars)
			{
				picker.IsDropDownOpen = false;
			}

			return;
		}

		if (e.Key == Key.Escape)
		{
			e.Handled = true;
			vm.CancelCommand.Execute(null);
			return;
		}

		// Enter is a new line in the description
		if (e.Source is TextBox { AcceptsReturn: true } || this.GetVisualDescendants().OfType<Popup>().Any(p => p.IsOpen))
		{
			return;
		}

		if (vm.SaveCommand.CanExecute(null))
		{
			e.Handled = true;
			try
			{
				await vm.SaveCommand.ExecuteAsync(null);
			}
			catch (Exception ex)
			{
				System.Diagnostics.Debug.WriteLine($"Failed to execute save command: {ex}");
			}
		}
	}
}
