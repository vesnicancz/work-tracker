using System.Globalization;
using Avalonia.Data.Converters;

namespace WorkTracker.Avalonia.Converters;

/// <summary>
/// Keeps the parts of a line that " · " separates whole: the spaces inside a part become no-break
/// ones and a hyphen is joined to what follows it, so the text wraps only after a separator. There
/// a zero width space allows the break whatever the next part starts with: a line may not begin
/// with a full stop otherwise, and ".NET" does.
/// </summary>
public sealed class WholePartsConverter : IValueConverter
{
	private const string Separator = " · ";
	private const char NoBreakSpace = '\u00A0';
	private const string JoinedHyphen = "-\u2060";
	private const string BreakingSeparator = "\u00A0· \u200B";

	public static WholePartsConverter Instance { get; } = new();

	public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
		value is string text
			? string.Join(BreakingSeparator, text.Split(Separator).Select(Join))
			: value;

	public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
		throw new NotSupportedException();

	private static string Join(string part) => part.Replace(' ', NoBreakSpace).Replace("-", JoinedHyphen);
}
