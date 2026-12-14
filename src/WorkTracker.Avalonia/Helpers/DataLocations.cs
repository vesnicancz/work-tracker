using System.Globalization;
using WorkTracker.Application;
using WorkTracker.Avalonia.Services;

namespace WorkTracker.Avalonia.Helpers;

/// <summary>
/// A file or folder of the application's data: where it is, and how the About page writes it.
/// </summary>
public sealed record DataLocation(string Path, string Display);

/// <summary>
/// Where the application keeps its data, as the About page shows it: the data folder, the
/// database and the logs.
/// </summary>
/// <param name="Database">Null when the data source is not a file.</param>
public sealed record DataLocations(DataLocation DataFolder, DataLocation? Database, DataLocation Logs)
{
	/// <summary>
	/// The locations of the running application.
	/// </summary>
	public static DataLocations Current(DatabaseLocation database) => Create(
		WorkTrackerPaths.AppDataDirectory,
		database.FilePath,
		Path.GetDirectoryName(WorkTrackerPaths.LogFilePath)!,
		PlatformDesign.Current,
		Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
		Environment.GetFolderPath(Environment.SpecialFolder.UserProfile));

	/// <summary>
	/// On Windows the data folder is written from <c>%LOCALAPPDATA%</c> and what lies in it by its
	/// name there, as the Windows look draws them; elsewhere the home folder is <c>~</c> and every
	/// path is whole, for the page to shorten in the middle.
	/// </summary>
	public static DataLocations Create(string dataFolder, string? databaseFile, string logsFolder, DesignPlatform platform,
		string localApplicationData, string home)
	{
		var comparison = platform == DesignPlatform.Windows ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;

		string Shorten(string path)
		{
			if (platform == DesignPlatform.Windows)
			{
				return Replace(path, localApplicationData, "%LOCALAPPDATA%", comparison);
			}

			return Replace(path, home, "~", comparison);
		}

		DataLocation Inside(string path)
		{
			if (platform == DesignPlatform.Windows && RelativeTo(path, dataFolder, comparison) is { } relative)
			{
				return new DataLocation(path, relative);
			}

			return new DataLocation(path, Shorten(path));
		}

		return new DataLocations(
			new DataLocation(dataFolder, Shorten(dataFolder)),
			databaseFile is null ? null : Inside(databaseFile),
			Inside(logsFolder));
	}

	/// <summary>
	/// The size of a file as Explorer and Finder round it: kB below a megabyte, then one decimal.
	/// </summary>
	public static string FormatSize(long bytes, CultureInfo culture)
	{
		const double Kilo = 1024;
		if (bytes < Kilo * Kilo)
		{
			return string.Format(culture, "{0:0} kB", Math.Max(1, Math.Ceiling(bytes / Kilo)));
		}

		if (bytes < Kilo * Kilo * Kilo)
		{
			return string.Format(culture, "{0:0.0} MB", bytes / (Kilo * Kilo));
		}

		return string.Format(culture, "{0:0.0} GB", bytes / (Kilo * Kilo * Kilo));
	}

	private static string Replace(string path, string root, string name, StringComparison comparison) =>
		RelativeTo(path, root, comparison) is null
			? path
			: name + path[System.IO.Path.TrimEndingDirectorySeparator(root).Length..];

	/// <summary>
	/// The path under <paramref name="root"/>, empty for the root itself, or null outside it.
	/// </summary>
	private static string? RelativeTo(string path, string root, StringComparison comparison)
	{
		var trimmedRoot = System.IO.Path.TrimEndingDirectorySeparator(root);
		if (trimmedRoot.Length == 0 || !path.StartsWith(trimmedRoot, comparison))
		{
			return null;
		}

		var rest = path[trimmedRoot.Length..];
		if (rest.Length == 0)
		{
			return string.Empty;
		}

		return rest[0] is '/' or '\\' ? rest[1..] : null;
	}
}
