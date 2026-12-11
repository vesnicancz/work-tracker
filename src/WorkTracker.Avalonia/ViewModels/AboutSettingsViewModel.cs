using CommunityToolkit.Mvvm.Input;
using WorkTracker.Avalonia.Helpers;
using WorkTracker.Avalonia.Services;

namespace WorkTracker.Avalonia.ViewModels;

/// <summary>
/// The About tab of the Settings window: the version of the application and of the system it runs
/// on, and copying both for a bug report.
/// </summary>
public class AboutSettingsViewModel : ViewModelBase
{
	private readonly AboutInfo _info;
	private readonly ILocalizationService _localization;
	private readonly ClipboardCopy _clipboard;

	public AboutSettingsViewModel(AboutInfo info, ILocalizationService localization, ClipboardCopy clipboard)
	{
		_info = info;
		_localization = localization;
		_clipboard = clipboard;

		// A copy while the last one still shows starts its time again, so the button stays enabled
		CopyVersionInfoCommand = new AsyncRelayCommand(
			() => _clipboard.CopyAsync(_info.CopyLine, VersionInfoCopy),
			AsyncRelayCommandOptions.AllowConcurrentExecutions);
	}

	public string VersionText => _localization.GetFormattedString("VersionFormat", _info.AppVersion);

	public string SystemText => _info.SystemLine;

	/// <summary>
	/// The version and the system on one line, for the look that shows them so.
	/// </summary>
	public string VersionAndSystemText => $"{VersionText} · {SystemText}";

	public Uri UserGuideUri => AboutInfo.UserGuideUri;

	/// <summary>
	/// What the copy button says after it was used.
	/// </summary>
	public CopyFeedback VersionInfoCopy { get; } = new();

	public IAsyncRelayCommand CopyVersionInfoCommand { get; }

	/// <summary>
	/// The version line is composed from resources, so a language switch has to refresh it.
	/// </summary>
	public void RefreshTexts()
	{
		OnPropertyChanged(nameof(VersionText));
		OnPropertyChanged(nameof(VersionAndSystemText));
	}
}
