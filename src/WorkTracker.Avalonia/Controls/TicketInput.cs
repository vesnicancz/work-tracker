using Avalonia;
using Avalonia.Controls;
using WorkTracker.Domain.Entities;

namespace WorkTracker.Avalonia.Controls;

/// <summary>
/// Writes the project code of a ticket in upper case while it is typed, the way the entry saves it
/// (<see cref="WorkEntry.NormalizeTicketId"/>). The caret and the selection stay where they were.
/// </summary>
public static class TicketInput
{
	public static readonly AttachedProperty<bool> UpperCaseProjectProperty =
		AvaloniaProperty.RegisterAttached<TextBox, bool>("UpperCaseProject", typeof(TicketInput));

	static TicketInput()
	{
		UpperCaseProjectProperty.Changed.AddClassHandler<TextBox>((textBox, e) =>
		{
			if (e.GetNewValue<bool>())
			{
				textBox.TextChanged += OnTextChanged;
			}
			else
			{
				textBox.TextChanged -= OnTextChanged;
			}
		});
	}

	public static bool GetUpperCaseProject(TextBox textBox) => textBox.GetValue(UpperCaseProjectProperty);

	public static void SetUpperCaseProject(TextBox textBox, bool value) => textBox.SetValue(UpperCaseProjectProperty, value);

	private static void OnTextChanged(object? sender, TextChangedEventArgs e)
	{
		if (sender is not TextBox textBox)
		{
			return;
		}

		var normalized = WorkEntry.NormalizeTicketId(textBox.Text);
		if (normalized == textBox.Text)
		{
			return;
		}

		// Upper case keeps the length, so the same positions still point at the same characters
		var selectionStart = textBox.SelectionStart;
		var selectionEnd = textBox.SelectionEnd;
		var caretIndex = textBox.CaretIndex;
		textBox.Text = normalized;
		textBox.SelectionStart = selectionStart;
		textBox.SelectionEnd = selectionEnd;
		textBox.CaretIndex = caretIndex;
	}
}
