namespace WorkTracker.Avalonia.ViewModels;

/// <param name="Index">The rank of the project by duration, -1 for the entries without a ticket.</param>
public sealed record DayCategoryItem(string Name, string DurationText, int Index);
