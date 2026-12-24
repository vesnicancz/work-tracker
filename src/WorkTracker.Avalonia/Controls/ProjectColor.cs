using Avalonia;
using Avalonia.Controls;

namespace WorkTracker.Avalonia.Controls;

/// <summary>
/// Gives a ticket the color of its project on <see cref="DayTimeline"/>: the attached rank (the
/// project's <see cref="Helpers.DayOverviewCategory.Index"/>, -1 without one) becomes the class
/// <c>project1</c> to <c>project6</c>, which the styles paint with AccentText and CategoryText2 to
/// CategoryText6.
/// </summary>
public static class ProjectColor
{
	private const string ClassPrefix = "project";

	public static readonly AttachedProperty<int> RankProperty =
		AvaloniaProperty.RegisterAttached<StyledElement, int>("Rank", typeof(ProjectColor), -1);

	static ProjectColor()
	{
		RankProperty.Changed.AddClassHandler<StyledElement>((element, e) =>
		{
			if (ThemeBrush.CategorySlot(e.GetOldValue<int>()) is { } oldSlot)
			{
				element.Classes.Remove(ClassPrefix + oldSlot);
			}

			if (ThemeBrush.CategorySlot(e.GetNewValue<int>()) is { } newSlot)
			{
				element.Classes.Add(ClassPrefix + newSlot);
			}
		});
	}

	public static int GetRank(StyledElement element) => element.GetValue(RankProperty);

	public static void SetRank(StyledElement element, int value) => element.SetValue(RankProperty, value);
}
