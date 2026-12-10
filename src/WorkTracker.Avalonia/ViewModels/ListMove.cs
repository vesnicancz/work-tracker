namespace WorkTracker.Avalonia.ViewModels;

/// <summary>
/// An item of a list moved from one index to another; <see cref="To"/> is its index after the move.
/// </summary>
public sealed record ListMove(int From, int To);
