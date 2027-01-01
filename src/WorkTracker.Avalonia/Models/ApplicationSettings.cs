using System.Text.Json;
using WorkTracker.Application.Settings;
using WorkTracker.Plugin.Abstractions;

namespace WorkTracker.Avalonia.Models;

/// <summary>
/// Application settings model.
/// <para>
/// Derives from <see cref="PluginSettings"/> so the plugin slice is declared once and stays
/// byte-compatible with what the CLI reads; the inherited properties serialize flat, exactly
/// as they did when they were declared here.
/// </para>
/// </summary>
public class ApplicationSettings : PluginSettings
{
	/// <summary>
	/// Last-selected submission mode in the Submit dialog. Persisted so the dialog
	/// remembers the user's preferred mode across sessions, and used as the fallback for a
	/// provider that has no entry in <see cref="SubmissionModeByProvider"/> yet.
	/// </summary>
	public WorklogSubmissionMode LastSubmissionMode { get; set; } = WorklogSubmissionMode.Timed;

	/// <summary>
	/// Plugin id of the upload provider last used in the Submit dialog, so the dialog reopens on
	/// the same provider. <c>null</c> when nothing has been submitted yet (or when the settings
	/// file predates this property), in which case the dialog falls back to
	/// <see cref="LastSubmissionMode"/> and the first compatible provider.
	/// </summary>
	public string? LastSubmissionProviderId { get; set; }

	/// <summary>
	/// Last-used submission mode per upload provider (pluginId -> mode). Selecting a provider in
	/// the Submit dialog restores the mode that was last used with it; providers missing here fall
	/// back to <see cref="LastSubmissionMode"/>, and an entry the provider no longer supports is
	/// ignored.
	/// </summary>
	public Dictionary<string, WorklogSubmissionMode> SubmissionModeByProvider { get; set; } = new();

	/// <summary>
	/// Plugin id of the source the suggestions last had open, so they open on the same source after a
	/// restart. The name is from the time the sources were groups to expand; it stays so the settings
	/// files already written keep their choice. <c>null</c> when the suggestions have never been opened
	/// (or when the settings file predates this property), in which case the first source opens; a
	/// plugin that is no longer installed is ignored the same way.
	/// </summary>
	public string? LastExpandedSuggestionPluginId { get; set; }

	/// <summary>
	/// Behavior when closing the main window
	/// </summary>
	public CloseWindowBehavior CloseWindowBehavior { get; set; } = DefaultCloseWindowBehavior(OperatingSystem.IsLinux());

	/// <summary>
	/// Many Linux desktops show no notification area, and a window hidden into one that is not there
	/// can't be brought back. Closing the window exits there until the user chooses otherwise.
	/// </summary>
	internal static CloseWindowBehavior DefaultCloseWindowBehavior(bool isLinux)
		=> isLinux ? CloseWindowBehavior.ExitApplication : CloseWindowBehavior.MinimizeToTray;

	/// <summary>
	/// What a click on the icon in the notification area or the menu bar opens. Linux has no
	/// panel, so there the click always shows or hides the window.
	/// </summary>
	public TrayIconClickBehavior TrayIconClickBehavior { get; set; } = TrayIconClickBehavior.OpenPanel;

	/// <summary>
	/// Whether the application should start automatically with Windows
	/// </summary>
	public bool StartWithWindows { get; set; }

	/// <summary>
	/// Whether the application should start minimized to tray
	/// </summary>
	public bool StartMinimized { get; set; }

	/// <summary>
	/// Whether to check GitHub for newer releases on startup
	/// </summary>
	public bool CheckForUpdates { get; set; } = true;

	/// <summary>
	/// The keys of the global shortcuts as <c>KeyGesture</c> text, by the name of their
	/// <see cref="GlobalShortcutAction"/>; <c>null</c> for an action whose keys the user took away.
	/// An action missing here has its default keys. The keys are names rather than the enum, so a
	/// file from a later version with another action still reads. On Linux the desktop assigns the
	/// keys instead. Keys that are not allowed fall back to the default.
	/// </summary>
	public Dictionary<string, string?> GlobalShortcuts { get; set; } = new();

	/// <summary>
	/// The keys of <paramref name="action"/> as the settings keep them, <c>null</c> for none.
	/// </summary>
	public string? GlobalShortcutKeys(GlobalShortcutAction action)
		=> GlobalShortcuts.TryGetValue(action.ToString(), out var keys) ? keys : DefaultGlobalShortcut(action);

	/// <summary>
	/// A new entry has keys from the start; showing the window has none until the user picks some.
	/// </summary>
	public static string? DefaultGlobalShortcut(GlobalShortcutAction action)
		=> action == GlobalShortcutAction.NewWorkEntry ? DefaultNewWorkEntryShortcut : null;

	/// <summary>
	/// Control+Shift+W on every system. On macOS Command+Shift+W would be the more Mac-like choice,
	/// but it closes a window or all of them in Finder, Safari and most other apps, and a global
	/// shortcut would take it away from all of them.
	/// </summary>
	public const string DefaultNewWorkEntryShortcut = "Ctrl+Shift+W";

	/// <summary>
	/// A settings file from the time a new entry had the only global shortcut keeps its keys as
	/// <c>GlobalShortcut</c>; they become the keys of <see cref="GlobalShortcutAction.NewWorkEntry"/>
	/// unless <paramref name="shortcuts"/> already has some.
	/// </summary>
	internal static void ReadLegacyGlobalShortcut(JsonElement settingsRoot, Dictionary<string, string?> shortcuts)
	{
		var action = GlobalShortcutAction.NewWorkEntry.ToString();
		if (!shortcuts.ContainsKey(action)
			&& settingsRoot.TryGetProperty("GlobalShortcut", out var keys)
			&& keys.ValueKind == JsonValueKind.String)
		{
			shortcuts[action] = keys.GetString();
		}
	}

	/// <summary>
	/// Whether to confirm what the user started outside the main window: from the menu of the icon in the
	/// notification area or the menu bar, or from a remote controller such as Stream Deck or an AI assistant
	/// over MCP. Failures are reported regardless.
	/// </summary>
	public bool NotifyActionsOutsideWindow { get; set; } = true;

	/// <summary>
	/// Whether to tell the user about changes the application makes to the entries on its own: work ended
	/// where a meeting begins, tracking started or stopped by the Pomodoro. Failures are reported regardless.
	/// </summary>
	public bool NotifyAutomaticChanges { get; set; } = true;

	/// <summary>
	/// A settings file from before the notification settings were grouped by who started the action keeps
	/// the confirmation of remote actions as <c>ShowRemoteControlNotifications</c>, and the Pomodoro phase
	/// notifications as <c>ShowSystemNotifications</c>; the current names win when the file has them.
	/// </summary>
	internal static void ReadLegacyNotificationSettings(JsonElement settingsRoot, ApplicationSettings settings)
	{
		if (!settingsRoot.TryGetProperty(nameof(NotifyActionsOutsideWindow), out _)
			&& TryGetBoolean(settingsRoot, "ShowRemoteControlNotifications") is { } remote)
		{
			settings.NotifyActionsOutsideWindow = remote;
		}

		if (settingsRoot.TryGetProperty(nameof(Pomodoro), out var pomodoro)
			&& pomodoro.ValueKind == JsonValueKind.Object
			&& !pomodoro.TryGetProperty(nameof(PomodoroSettings.ShowPhaseNotifications), out _)
			&& TryGetBoolean(pomodoro, "ShowSystemNotifications") is { } phases)
		{
			(settings.Pomodoro ??= new()).ShowPhaseNotifications = phases;
		}
	}

	private static bool? TryGetBoolean(JsonElement element, string name)
	{
		return element.TryGetProperty(name, out var value) && value.ValueKind is JsonValueKind.True or JsonValueKind.False
			? value.GetBoolean()
			: null;
	}

	/// <summary>
	/// Favorite work items for quick access from tray menu
	/// </summary>
	public List<FavoriteWorkItem> FavoriteWorkItems { get; set; } = new();

	/// <summary>
	/// The rules that give a ticket to the suggestions without one. Their order means nothing: the most
	/// specific rule that matches wins.
	/// </summary>
	public List<TicketRule> TicketRules { get; set; } = new();

	/// <summary>
	/// Light, dark, or following the operating system: one of <see cref="AppearanceMode"/>.
	/// </summary>
	public string Appearance { get; set; } = AppearanceMode.System;

	/// <summary>
	/// Accent color: <see cref="AccentColorCatalog.System"/> to follow the operating system, or a
	/// name from <see cref="AccentColorCatalog"/>.
	/// </summary>
	public string AccentColor { get; set; } = AccentColorCatalog.System;

	/// <summary>
	/// UI language: <see cref="LanguageCatalog.SystemLanguage"/> to follow the OS, or a shipped
	/// language code ("cs", "en"). Stored as a string rather than an enum so a hand-edited or
	/// future value can never fail deserialization and take every other setting down with it;
	/// unknown values are normalized back to the system language when read.
	/// </summary>
	public string Language { get; set; } = LanguageCatalog.SystemLanguage;

	/// <summary>
	/// The hours the day timeline in the main window always shows. An invalid value is normalized
	/// back to <see cref="TimelineRange.Default"/> when read.
	/// </summary>
	public TimelineRange Timeline { get; set; } = TimelineRange.Default;

	/// <summary>
	/// How many hours of work a day the user aims for; the week aims for <see cref="WorkTarget.WorkDaysPerWeek"/>
	/// of them. An invalid value is normalized back to <see cref="WorkTarget.DefaultDailyHours"/> when read.
	/// </summary>
	public double DailyTargetHours { get; set; } = WorkTarget.DefaultDailyHours;

	/// <summary>
	/// Whether the day overview in the main window shows the day against <see cref="DailyTargetHours"/>.
	/// Remote controllers get the target either way.
	/// </summary>
	public bool ShowDailyTarget { get; set; } = true;

	/// <summary>
	/// Pomodoro timer settings
	/// </summary>
	public PomodoroSettings Pomodoro { get; set; } = new();

	/// <summary>
	/// Returns an independent copy of these settings.
	/// <para>
	/// Callers that persist a subset of the settings (the Settings dialog owns most, but not all,
	/// of them) start from this rather than from <c>new ApplicationSettings()</c>, so a property
	/// they do not know about keeps its stored value instead of silently resetting to its default.
	/// </para>
	/// <para>
	/// <b>Add every new property here.</b> <c>ApplicationSettingsCloneTests</c> fails the build if
	/// you forget.
	/// </para>
	/// </summary>
	public ApplicationSettings Clone() => new()
	{
		LastSubmissionMode = LastSubmissionMode,
		LastSubmissionProviderId = LastSubmissionProviderId,
		SubmissionModeByProvider = new Dictionary<string, WorklogSubmissionMode>(SubmissionModeByProvider),
		LastExpandedSuggestionPluginId = LastExpandedSuggestionPluginId,
		CloseWindowBehavior = CloseWindowBehavior,
		TrayIconClickBehavior = TrayIconClickBehavior,
		StartWithWindows = StartWithWindows,
		StartMinimized = StartMinimized,
		CheckForUpdates = CheckForUpdates,
		GlobalShortcuts = new Dictionary<string, string?>(GlobalShortcuts),
		NotifyActionsOutsideWindow = NotifyActionsOutsideWindow,
		NotifyAutomaticChanges = NotifyAutomaticChanges,
		PluginConfigurations = PluginConfigurations.ToDictionary(
			pair => pair.Key,
			pair => pair.Value is null ? new Dictionary<string, string>() : new Dictionary<string, string>(pair.Value)),
		EnabledPlugins = new Dictionary<string, bool>(EnabledPlugins),
		FavoriteWorkItems = FavoriteWorkItems.Select(item => new FavoriteWorkItem
		{
			Id = item.Id,
			Name = item.Name,
			TicketId = item.TicketId,
			Description = item.Description,
			ShowAsTemplate = item.ShowAsTemplate
		}).ToList(),
		TicketRules = TicketRules.ToList(),
		Appearance = Appearance,
		AccentColor = AccentColor,
		Language = Language,
		Timeline = Timeline,
		DailyTargetHours = DailyTargetHours,
		ShowDailyTarget = ShowDailyTarget,
		Pomodoro = new PomodoroSettings
		{
			Enabled = Pomodoro.Enabled,
			WorkMinutes = Pomodoro.WorkMinutes,
			ShortBreakMinutes = Pomodoro.ShortBreakMinutes,
			LongBreakMinutes = Pomodoro.LongBreakMinutes,
			PomodorosBeforeLongBreak = Pomodoro.PomodorosBeforeLongBreak,
			AutoStartWorkTracking = Pomodoro.AutoStartWorkTracking,
			AutoStopWorkTracking = Pomodoro.AutoStopWorkTracking,
			ShowPhaseNotifications = Pomodoro.ShowPhaseNotifications
		}
	};
}
