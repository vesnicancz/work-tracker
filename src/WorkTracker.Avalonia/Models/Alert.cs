namespace WorkTracker.Avalonia.Models;

/// <summary>
/// What a message is about, which sets its icon and its buttons.
/// </summary>
public enum AlertKind
{
	Information,
	Warning,
	Error,

	/// <summary>
	/// A question before something that can't be undone: the main button is red, and Cancel takes
	/// the focus, Enter and Escape.
	/// </summary>
	Destructive,
}

/// <summary>
/// A value the message points at, as the file that is missing: a label and the value in monospace.
/// </summary>
public sealed record AlertNotice(string Label, string Value);

/// <summary>
/// A message for the user: what happened in the title, what it means in the text.
/// </summary>
/// <param name="PrimaryButton">The main button, the only one without <paramref name="CancelButton"/>.</param>
/// <param name="Details">Technical details, folded under the text with a way to copy them.</param>
public sealed record Alert(
	string Title,
	string? Message,
	AlertKind Kind,
	string PrimaryButton,
	string? CancelButton = null,
	AlertNotice? Notice = null,
	string? Details = null);
