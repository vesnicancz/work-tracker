using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using WorkTracker.Avalonia.Services;

namespace WorkTracker.Avalonia.Controls;

/// <summary>
/// Looks brushes up by resource key for controls that draw themselves, where the key is only
/// known at run time and a <c>DynamicResource</c> in XAML cannot name it.
/// </summary>
internal static class ThemeBrush
{
	/// <summary>
	/// The slots of the fixed palette, CategoryFill2 to CategoryFill6; the accent is slot 1.
	/// </summary>
	public const int FirstPaletteSlot = 2;
	public const int LastPaletteSlot = 6;

	/// <summary>
	/// The slot of the color of a day overview category: 1 (the accent) for the project with the
	/// most time, the fixed palette in turn for the others, and <c>null</c> for entries without a
	/// ticket (index -1).
	/// </summary>
	public static int? CategorySlot(int categoryIndex) => categoryIndex switch
	{
		< 0 => null,
		0 => 1,
		_ => FirstPaletteSlot + (categoryIndex - 1) % (LastPaletteSlot - FirstPaletteSlot + 1)
	};

	/// <summary>
	/// The key of the fill of a day overview category, gray for entries without a ticket.
	/// </summary>
	public static string CategoryKey(int categoryIndex) => CategorySlot(categoryIndex) switch
	{
		null => "CategoryNoneFill",
		1 => "Accent",
		var slot => $"CategoryFill{slot}"
	};

	public static IBrush? Find(StyledElement element, string key) =>
		element.TryFindResource(key, element.ActualThemeVariant, out var value) ? value as IBrush : null;

	/// <summary>
	/// The brush of small text and icons on <paramref name="fill"/>, black or white. Taken when drawing,
	/// because the fill changes with the variant and the accent.
	/// </summary>
	public static IBrush LabelOn(IBrush fill) =>
		fill is ISolidColorBrush { Color: var color } && AccentPalette.LabelOn(color) == Colors.Black ? Brushes.Black : Brushes.White;
}
