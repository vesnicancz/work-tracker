namespace WorkTracker.Avalonia.Services;

/// <summary>
/// Brings the application up to date when work entries change outside of it, typically through the CLI,
/// and when time has passed without its timers, because the computer slept.
/// </summary>
public interface IExternalWorkChangeMonitor
{
	/// <summary>
	/// Starts watching. Call after <see cref="IWorklogStateService.InitializeAsync"/>.
	/// </summary>
	void Start();
}
