using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace WorkTracker.Avalonia.Controls;

/// <summary>
/// Looks brushes up by resource key for controls that draw themselves, where the key is only
/// known at run time and a <c>DynamicResource</c> in XAML cannot name it.
/// </summary>
internal static class ThemeBrush
{
	/// <summary>
	/// The key of the fill of a day overview category: the accent for the project with the most
	/// time, a fixed palette for the others, and gray for entries without a ticket (index -1).
	/// </summary>
	public static string CategoryKey(int categoryIndex)
	{
		const int paletteSize = 5;

		return categoryIndex switch
		{
			< 0 => "CategoryNoneFill",
			0 => "Accent",
			_ => $"CategoryFill{2 + (categoryIndex - 1) % paletteSize}"
		};
	}

	public static IBrush? Find(StyledElement element, string key) =>
		element.TryFindResource(key, element.ActualThemeVariant, out var value) ? value as IBrush : null;
}
