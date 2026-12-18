using System.Windows.Input;
using CommunityToolkit.Mvvm.Input;
using WorkTracker.Avalonia.Models;
using WorkTracker.Avalonia.Services;

namespace WorkTracker.Avalonia.ViewModels;

/// <summary>
/// One global shortcut in the settings: its keys, and waiting for new ones.
/// </summary>
public sealed class GlobalShortcutSettingsViewModel : ViewModelBase
{
	private readonly IHotkeyService _hotkeys;
	private readonly ILocalizationService _localization;
	private readonly Action<string?> _store;
	private bool _isRecording;
	private string? _error;

	/// <param name="store">Stores the keys that became the shortcut, <c>null</c> for none.</param>
	public GlobalShortcutSettingsViewModel(
		GlobalShortcutAction action,
		IHotkeyService hotkeys,
		ILocalizationService localization,
		Action<string?> store)
	{
		Action = action;
		_hotkeys = hotkeys;
		_localization = localization;
		_store = store;
		ChangeCommand = new RelayCommand(StartRecording);
		CancelCommand = new RelayCommand(CancelRecording);
	}

	public GlobalShortcutAction Action { get; }

	/// <summary>
	/// Raised before the shortcut starts waiting for keys, while the others are still registered, so
	/// another one that waits can give up first and register its keys again before this releases all.
	/// </summary>
	public event EventHandler? RecordingStarting;

	/// <summary>
	/// The keys, or what is shown in their place.
	/// </summary>
	public string Keys => _isRecording
		? _localization["PressShortcut"]
		: _hotkeys.ShortcutText(Action) ?? _localization["NoShortcut"];

	/// <summary>
	/// On Linux the desktop assigns the keys, and they are changed in its settings.
	/// </summary>
	public bool CanChange => _hotkeys.CanChange;

	/// <summary>
	/// What the shortcut does; while it waits for keys, how to cancel or take them away.
	/// </summary>
	public string Description => _localization[(Action, _isRecording, CanChange) switch
	{
		(_, true, _) => "RecordShortcutHint",
		(GlobalShortcutAction.NewWorkEntry, _, true) => "NewEntryShortcutDesc",
		(GlobalShortcutAction.NewWorkEntry, _, false) => "NewEntryShortcutDescLinux",
		(_, _, true) => "ShowWindowShortcutDesc",
		_ => "ShowWindowShortcutDescLinux"
	}];

	public bool IsRecording
	{
		get => _isRecording;
		private set
		{
			if (SetProperty(ref _isRecording, value))
			{
				OnPropertyChanged(nameof(Keys));
				OnPropertyChanged(nameof(Description));
			}
		}
	}

	/// <summary>
	/// Why the keys pressed last did not become the shortcut.
	/// </summary>
	public string? Error
	{
		get => _error;
		private set => SetProperty(ref _error, value);
	}

	public ICommand ChangeCommand { get; }

	public ICommand CancelCommand { get; }

	/// <summary>
	/// Waits for the keys. The shortcuts are released meanwhile, so pressing one doesn't do what it
	/// does, and its keys can be chosen again.
	/// </summary>
	private void StartRecording()
	{
		if (!CanChange || IsRecording)
		{
			return;
		}

		RecordingStarting?.Invoke(this, EventArgs.Empty);
		Error = null;
		IsRecording = true;
		_hotkeys.Unregister();
	}

	/// <summary>
	/// Keeps the shortcut it was.
	/// </summary>
	public void CancelRecording()
	{
		if (!IsRecording)
		{
			return;
		}

		IsRecording = false;
		Error = null;
		_hotkeys.Register();
	}

	/// <summary>
	/// The keys pressed while waiting, as <c>KeyGesture</c> text, or <c>null</c> to take the shortcut
	/// away. Keys that are not allowed or that another shortcut has leave it waiting for others; keys
	/// another application has bring the previous shortcut back.
	/// </summary>
	public void Record(string? gesture)
	{
		if (!IsRecording)
		{
			return;
		}

		switch (_hotkeys.TryChange(Action, gesture))
		{
			case GlobalShortcutChange.Changed:
				IsRecording = false;
				Error = null;
				_store(gesture);
				break;
			case GlobalShortcutChange.Taken:
				IsRecording = false;
				Error = _localization["GlobalShortcutTaken"];
				break;
			case GlobalShortcutChange.InUse:
				Error = _localization["GlobalShortcutInUse"];
				break;
			default:
				Error = _localization["GlobalShortcutNotAllowed"];
				break;
		}
	}

	/// <summary>
	/// The registered keys changed, or the language did.
	/// </summary>
	public void RefreshTexts()
	{
		OnPropertyChanged(nameof(Keys));
		OnPropertyChanged(nameof(Description));
	}
}
