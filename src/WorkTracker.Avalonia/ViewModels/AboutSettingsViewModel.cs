using CommunityToolkit.Mvvm.Input;
using WorkTracker.Avalonia.Helpers;
using WorkTracker.Avalonia.Services;

namespace WorkTracker.Avalonia.ViewModels;

/// <summary>
/// The About tab of the Settings window: the version of the application and of the system it runs
/// on and copying both for a bug report, where the data lies, and links to the project.
/// </summary>
public class AboutSettingsViewModel : ViewModelBase
{
	private readonly AboutInfo _info;
	private readonly ILocalizationService _localization;
	private readonly ClipboardCopy _clipboard;
	private readonly IFileManagerService _fileManager;

	public AboutSettingsViewModel(AboutInfo info, DataLocations locations, ILocalizationService localization, ClipboardCopy clipboard,
		IFileManagerService fileManager)
	{
		_info = info;
		_localization = localization;
		_clipboard = clipboard;
		_fileManager = fileManager;
		Locations = locations;

		// A copy while the last one still shows starts its time again, so the button stays enabled
		CopyVersionInfoCommand = new AsyncRelayCommand(
			() => _clipboard.CopyAsync(_info.CopyLine, VersionInfoCopy),
			AsyncRelayCommandOptions.AllowConcurrentExecutions);
		RevealCommand = new RelayCommand<DataLocation>(location =>
		{
			if (location is not null)
			{
				_fileManager.Reveal(location.Path);
			}
		});
		ShowLicensesCommand = new RelayCommand(() => LicensesRequested?.Invoke(this, EventArgs.Empty));
		ShowAppLicenseCommand = new RelayCommand(() => AppLicenseRequested?.Invoke(this, EventArgs.Empty));
	}

	/// <summary>
	/// The page asks the window to show the license of WorkTracker in a dialog.
	/// </summary>
	public event EventHandler? AppLicenseRequested;

	/// <summary>
	/// The page asks the window to show the licenses of the third-party components in a dialog.
	/// </summary>
	public event EventHandler? LicensesRequested;

	public string VersionText => _localization.GetFormattedString("VersionFormat", _info.AppVersion);

	public string SystemText => _info.SystemLine;

	public DataLocations Locations { get; }

	/// <summary>
	/// The database by its path and its size, read when the page is made. Null when it is not a file.
	/// </summary>
	public string? DatabaseText
	{
		get
		{
			if (Locations.Database is not { } database)
			{
				return null;
			}

			var file = new FileInfo(database.Path);
			return file.Exists
				? $"{database.Display} · {DataLocations.FormatSize(file.Length, _localization.CurrentCulture)}"
				: database.Display;
		}
	}

	public Uri UserGuideUri => AboutInfo.UserGuideUri;

	public Uri ReleaseNotesUri => _info.ReleaseNotesUri;

	public string ReleaseNotesText => _localization.GetFormattedString("ReleaseNotesDescription", _info.AppVersion);

	public Uri ReportBugUri => _info.ReportBugUri;

	public Uri RepositoryUri => AboutInfo.RepositoryUri;

	public string RepositoryName => AboutInfo.RepositoryName;

	/// <summary>
	/// What the copy button says after it was used.
	/// </summary>
	public CopyFeedback VersionInfoCopy { get; } = new();

	public IAsyncRelayCommand CopyVersionInfoCommand { get; }

	/// <summary>
	/// Shows a <see cref="DataLocation"/> in the file manager.
	/// </summary>
	public IRelayCommand<DataLocation> RevealCommand { get; }

	public IRelayCommand ShowLicensesCommand { get; }

	public IRelayCommand ShowAppLicenseCommand { get; }

	/// <summary>
	/// The texts composed from resources, so a language switch has to refresh them.
	/// </summary>
	public void RefreshTexts()
	{
		OnPropertyChanged(nameof(VersionText));
		OnPropertyChanged(nameof(ReleaseNotesText));
		OnPropertyChanged(nameof(DatabaseText));
	}
}
