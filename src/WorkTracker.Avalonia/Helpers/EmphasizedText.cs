namespace WorkTracker.Avalonia.Helpers;

/// <summary>
/// A text with one part in bold, such as "<b>18 min</b> left".
/// </summary>
public sealed record EmphasizedText(string Before, string Emphasis, string After)
{
	/// <summary>
	/// <paramref name="template"/> with <paramref name="emphasis"/> in place of its <c>{0}</c>; a template
	/// without one is followed by the emphasis.
	/// </summary>
	public static EmphasizedText Format(string template, string emphasis)
	{
		const string placeholder = "{0}";

		var index = template.IndexOf(placeholder, StringComparison.Ordinal);
		return index < 0
			? new EmphasizedText(template, emphasis, string.Empty)
			: new EmphasizedText(template[..index], emphasis, template[(index + placeholder.Length)..]);
	}
}
