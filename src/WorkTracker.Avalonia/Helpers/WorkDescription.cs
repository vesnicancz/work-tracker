namespace WorkTracker.Avalonia.Helpers;

public static class WorkDescription
{
	/// <summary>
	/// The work as a message names it: the ticket and the description, whichever of them it has.
	/// </summary>
	public static string Describe(string? ticketId, string? description)
	{
		return string.Join(" – ", new[] { ticketId, description }.Where(part => !string.IsNullOrWhiteSpace(part)));
	}
}
