namespace WorkTracker.Avalonia.Services;

/// <summary>
/// Tells the user about something that did not happen in front of them, such as an action started outside
/// the main window or a change the application made on its own: a toast in the window when they are looking
/// at it, a system notification otherwise. A success or a piece of information takes the place of the previous
/// one, a failure stays until the user dismisses it.
/// Can be called from any thread and does not throw: a lost message must not fail the action it reports.
/// </summary>
public interface IActionFeedbackService
{
	Task ReportSuccessAsync(string message, CancellationToken cancellationToken);

	Task ReportInformationAsync(string message, CancellationToken cancellationToken);

	Task ReportFailureAsync(string message, CancellationToken cancellationToken);
}
