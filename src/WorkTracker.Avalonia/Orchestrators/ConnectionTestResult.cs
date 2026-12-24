namespace WorkTracker.Avalonia.Orchestrators;

/// <summary>
/// How a plugin's connection test went. <see cref="Error"/> says why it failed, in the words of the
/// plugin or of the check that stopped it.
/// </summary>
public sealed record ConnectionTestResult(bool IsSuccess, string? Error)
{
	public static ConnectionTestResult Success { get; } = new(true, null);

	public static ConnectionTestResult Failure(string error) => new(false, error);
}
