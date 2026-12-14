namespace WorkTracker.Application;

/// <summary>
/// The database the application works with, as the configuration resolved it.
/// </summary>
/// <param name="DataSource">The SQLite data source: a file path, or a special one such as
/// <c>:memory:</c> or a <c>file:</c> URI.</param>
public sealed record DatabaseLocation(string DataSource)
{
	/// <summary>
	/// The database file, or null for a data source that is not a plain path.
	/// </summary>
	public string? FilePath =>
		DataSource.StartsWith(':') || DataSource.StartsWith("file:", StringComparison.OrdinalIgnoreCase)
			? null
			: DataSource;
}
