namespace WorkTracker.Avalonia.Models;

/// <summary>
/// One accent color the user can pick: the name stored in the settings and its color as RRGGBB.
/// </summary>
public sealed record AccentColorInfo(string Name, uint Rgb);

/// <summary>
/// The accent colors on offer. <see cref="System"/> takes the accent color of the operating system;
/// the named ones are the same on every platform.
/// </summary>
public static class AccentColorCatalog
{
	public const string System = "System";

	public static readonly IReadOnlyList<AccentColorInfo> Colors =
	[
		new("Blue", 0x007AFF),
		new("Purple", 0xA550A7),
		new("Pink", 0xF74F9E),
		new("Red", 0xE0383E),
		new("Orange", 0xF7821B),
		new("Green", 0x62BA46),
		new("Graphite", 0x8C8C8C)
	];

	public static readonly IReadOnlyList<string> AllNames = [System, .. Colors.Select(color => color.Name)];

	/// <summary>
	/// An unknown name, say from a hand-edited settings file, means <see cref="System"/>.
	/// </summary>
	public static string Normalize(string? name) => AllNames.FirstOrDefault(known => known == name) ?? System;

	/// <summary>
	/// The color of a named accent, or null for <see cref="System"/> and for unknown names.
	/// </summary>
	public static uint? FindRgb(string? name) => Colors.FirstOrDefault(color => color.Name == name)?.Rgb;
}
