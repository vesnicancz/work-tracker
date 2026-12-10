using System.Globalization;
using WorkTracker.Avalonia.Services;

namespace WorkTracker.Avalonia.Helpers;

/// <summary>
/// Small rules of the texts shown: forms that follow a number, and capitals.
/// </summary>
public static class DisplayText
{
	// Whether the Czech word of each number below twenty starts so that "ze" goes before it
	// (dva, tři, čtyři, šest, sedm, dvanáct, třináct, čtrnáct, šestnáct, sedmnáct)
	private static readonly bool[] ZeBelowTwenty =
		[false, false, true, true, true, false, true, true, false, false, false, false, true, true, true, false, true, true, false, false];

	// The same for the tens (dvacet, třicet, čtyřicet, šedesát, sedmdesát)
	private static readonly bool[] ZeTens = [false, false, true, true, true, false, true, true, false, false];

	/// <summary>
	/// The resource <c>{key}One</c>, <c>{key}Few</c> or <c>{key}Many</c> for <paramref name="count"/>, by the
	/// Czech rule: one, two to four, and the rest. A language with fewer forms repeats one of them.
	/// The count is <c>{0}</c> in the text, <paramref name="arguments"/> follow it.
	/// </summary>
	public static string FormatCount(ILocalizationService localization, string key, int count, params object[] arguments)
	{
		var form = count switch
		{
			1 => "One",
			>= 2 and <= 4 => "Few",
			_ => "Many"
		};
		return localization.GetFormattedString(key + form, [count, .. arguments]);
	}

	/// <summary>
	/// Whether Czech puts "ze" rather than "z" before <paramref name="number"/> read aloud: "ze sedmi", "z jedenácti".
	/// </summary>
	public static bool TakesZe(int number)
	{
		ArgumentOutOfRangeException.ThrowIfNegative(number);

		return number switch
		{
			< 20 => ZeBelowTwenty[number],
			< 100 => ZeTens[number / 10],
			< 200 => true,
			< 1000 => ZeBelowTwenty[number / 100],
			< 2000 => false,
			_ => TakesZe(number / 1000)
		};
	}

	/// <summary>
	/// <paramref name="text"/> with its first letter in upper case: a day name that a language writes in lower case starts a caption.
	/// </summary>
	public static string Capitalize(string text, CultureInfo culture)
	{
		return text.Length == 0 ? text : char.ToUpper(text[0], culture) + text[1..];
	}
}
