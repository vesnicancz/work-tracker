using WorkTracker.Plugin.Abstractions;

namespace WorkTracker.Avalonia.Services;

public static class PluginFailureNotifications
{
	/// <summary>
	/// Tells the user which plugins could not be started. Without it they would only find out when
	/// the plugin's feature silently does nothing or fails later. Not a toast alone: plugins start in the
	/// background, also when the application starts with its window hidden.
	/// </summary>
	public static Task ReportPluginFailuresAsync(this IActionFeedbackService feedback, ILocalizationService localization, IReadOnlyList<PluginMetadata> failed, CancellationToken cancellationToken)
	{
		return failed.Count == 0
			? Task.CompletedTask
			: feedback.ReportFailureAsync(localization.GetFormattedString("PluginInitializationFailed", string.Join(", ", failed.Select(p => p.Name))), cancellationToken);
	}
}
