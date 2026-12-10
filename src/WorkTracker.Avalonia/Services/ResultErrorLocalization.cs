using WorkTracker.Application.Common;

namespace WorkTracker.Avalonia.Services;

public static class ResultErrorLocalization
{
	/// <summary>
	/// The failure in the language of the application. A failure without a code, such as an unexpected
	/// exception, only has its original text.
	/// </summary>
	public static string LocalizeError(this ILocalizationService localization, Result result)
	{
		return result.ErrorDetail is { } error
			? localization.LocalizeError(error)
			: result.Error;
	}

	/// <summary>
	/// Why a worklog was not submitted, in the language of the application when the reason has a code.
	/// </summary>
	public static string LocalizeError(this ILocalizationService localization, SubmissionError error)
	{
		return error.ErrorDetail is { } detail
			? localization.LocalizeError(detail)
			: error.ErrorMessage;
	}

	public static string LocalizeError(this ILocalizationService localization, ResultError error)
	{
		return localization.GetFormattedString($"Error{error.Code}", error.Args);
	}
}
