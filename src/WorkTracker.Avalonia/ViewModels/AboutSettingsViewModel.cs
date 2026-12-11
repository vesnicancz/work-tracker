using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using WorkTracker.Avalonia.Helpers;
using WorkTracker.Avalonia.Services;

namespace WorkTracker.Avalonia.ViewModels;

/// <summary>
/// The About tab of the Settings window: the version of the application and of the system it runs
/// on, and copying both for a bug report.
/// </summary>
public class AboutSettingsViewModel : ViewModelBase
{
	/// <summary>
	/// How long the copy button says that it copied.
	/// </summary>
	public static readonly TimeSpan CopiedFeedbackDuration = TimeSpan.FromSeconds(2);

	private readonly AboutInfo _info;
	private readonly ILocalizationService _localization;
	private readonly IClipboardService _clipboard;
	private readonly TimeProvider _timeProvider;
	private readonly ILogger _logger;
	private bool _isVersionInfoCopied;
	private CancellationTokenSource? _feedback;

	public AboutSettingsViewModel(
		AboutInfo info,
		ILocalizationService localization,
		IClipboardService clipboard,
		TimeProvider timeProvider,
		ILogger logger)
	{
		_info = info;
		_localization = localization;
		_clipboard = clipboard;
		_timeProvider = timeProvider;
		_logger = logger;

		// A copy while the last one still shows starts its time again, so the button stays enabled
		CopyVersionInfoCommand = new AsyncRelayCommand(CopyVersionInfoAsync, AsyncRelayCommandOptions.AllowConcurrentExecutions);
	}

	public string VersionText => _localization.GetFormattedString("VersionFormat", _info.AppVersion);

	public string SystemText => _info.SystemLine;

	public Uri UserGuideUri => AboutInfo.UserGuideUri;

	/// <summary>
	/// True for <see cref="CopiedFeedbackDuration"/> after the version info was copied.
	/// </summary>
	public bool IsVersionInfoCopied
	{
		get => _isVersionInfoCopied;
		private set => SetProperty(ref _isVersionInfoCopied, value);
	}

	public IAsyncRelayCommand CopyVersionInfoCommand { get; }

	/// <summary>
	/// The version line is composed from resources, so a language switch has to refresh it.
	/// </summary>
	public void RefreshTexts()
	{
		OnPropertyChanged(nameof(VersionText));
	}

	private async Task CopyVersionInfoAsync()
	{
		try
		{
			await _clipboard.SetTextAsync(_info.CopyLine);
		}
		catch (Exception ex)
		{
			// Another program can hold the clipboard; the button then simply does not confirm
			_logger.LogWarning(ex, "Failed to copy the version info");
			return;
		}

		_feedback?.Cancel();
		var feedback = new CancellationTokenSource();
		_feedback = feedback;
		IsVersionInfoCopied = true;

		try
		{
			await Task.Delay(CopiedFeedbackDuration, _timeProvider, feedback.Token);
			IsVersionInfoCopied = false;
		}
		catch (OperationCanceledException)
		{
			// A later copy shows its own confirmation
		}
		finally
		{
			if (_feedback == feedback)
			{
				_feedback = null;
			}

			feedback.Dispose();
		}
	}
}
