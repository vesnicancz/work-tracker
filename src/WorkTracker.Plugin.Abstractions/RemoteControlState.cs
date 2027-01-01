namespace WorkTracker.Plugin.Abstractions;

/// <summary>
/// What an <see cref="IRemoteControlPlugin"/> can show about the application.
/// </summary>
/// <param name="ActiveWork">The work being tracked, or <c>null</c> when nothing is.</param>
/// <param name="ScheduledWork">
/// The entry with a fixed start and end, such as a meeting, whose time covers this moment. <c>null</c>
/// while work is being tracked and when there is no such entry.
/// </param>
/// <param name="LastWork">
/// The most recently finished work, offered for resuming. <c>null</c> while work is being tracked and when there
/// is none within the age limit the plugin asked for.
/// </param>
/// <param name="WorkedTime">The time worked today and this week.</param>
/// <param name="Pomodoro">The Pomodoro timer.</param>
public sealed record RemoteControlState(
	RemoteWorkEntry? ActiveWork,
	RemoteScheduledWork? ScheduledWork,
	RemoteWorkEntry? LastWork,
	RemoteWorkedTime WorkedTime,
	RemotePomodoroState Pomodoro);

/// <summary>
/// A work entry with a fixed time. At least one of <paramref name="TicketId"/> and <paramref name="Description"/> is set.
/// </summary>
/// <param name="Id">Identifies the entry for as long as it exists.</param>
public sealed record RemoteScheduledWork(int Id, string? TicketId, string? Description, DateTimeOffset StartTime, DateTimeOffset EndTime);

/// <summary>
/// The time worked today and this week, which starts on Monday, up to the moment the state was read.
/// An entry planned for later counts only from its start.
/// </summary>
/// <param name="Today">The time worked since midnight.</param>
/// <param name="Week">The time worked since Monday midnight.</param>
/// <param name="IsRunning">Whether the time keeps growing: work is being tracked, or scheduled work is in progress.</param>
/// <param name="DailyTarget">How much work a day the user aims for.</param>
/// <param name="WeeklyTarget">How much work a week the user aims for.</param>
public sealed record RemoteWorkedTime(TimeSpan Today, TimeSpan Week, bool IsRunning, TimeSpan DailyTarget, TimeSpan WeeklyTarget);

public enum RemoteWorkedTimePeriod
{
	Day,

	/// <summary>Monday to Sunday.</summary>
	Week
}

/// <summary>
/// The time worked from the start of <paramref name="FirstDay"/> to the end of <paramref name="LastDay"/>,
/// or to this moment when that is sooner.
/// </summary>
/// <param name="Target">How much work the user aims for in the day or the week.</param>
public sealed record RemoteWorkedTimeSummary(DateOnly FirstDay, DateOnly LastDay, TimeSpan Worked, TimeSpan Target);

/// <param name="Items">The suggestions of all plugins that answered.</param>
/// <param name="FailedSources">The plugins that could not provide their suggestions.</param>
public sealed record RemoteSuggestions(IReadOnlyList<RemoteSuggestion> Items, IReadOnlyList<RemoteFailedSource> FailedSources);

/// <param name="Name">The name of the plugin.</param>
/// <param name="Error">Why it failed, in the language of the application.</param>
public sealed record RemoteFailedSource(string Name, string Error);

/// <summary>
/// A suggested work item. Times are set for sources with a time slot, such as a calendar.
/// </summary>
public sealed record RemoteSuggestion(string Title, string? TicketId, DateTimeOffset? StartTime, DateTimeOffset? EndTime, string Source);

/// <summary>
/// A work item the user keeps at hand.
/// </summary>
/// <param name="Id">Identifies the favorite for as long as it exists.</param>
/// <param name="Name">What to show for it.</param>
/// <param name="TicketId">The ticket to work on.</param>
/// <param name="Description">The description of the work.</param>
/// <param name="ShowAsTemplate">Whether it fills in the new entry dialog rather than starting work right away.</param>
public sealed record RemoteFavorite(Guid Id, string Name, string? TicketId, string? Description, bool ShowAsTemplate);

/// <summary>
/// What to change on a favorite. A <c>null</c> leaves the value as it is, an empty ticket or description removes it.
/// </summary>
/// <param name="Position">The new place among the favorites, 1 for the first. A place past the end is the end.</param>
public sealed record RemoteFavoriteChanges(string? Name = null, string? TicketId = null, string? Description = null, bool? ShowAsTemplate = null, int? Position = null);

/// <summary>
/// How the text of a <see cref="RemoteTicketRule"/> is compared with the title of a suggestion.
/// </summary>
public enum RemoteTicketRuleMatch
{
	/// <summary>The title contains the text.</summary>
	Contains,

	/// <summary>The title is the text.</summary>
	Exact
}

/// <summary>
/// Gives <paramref name="TicketId"/> to the suggestions that come without a ticket, such as calendar events,
/// and whose title matches <paramref name="Text"/>, compared without regard to case or the spaces around it.
/// The rules have no order: the most specific one that matches wins. There is one rule at most for a
/// <paramref name="Match"/> and a <paramref name="Text"/>, and the two identify it.
/// </summary>
public sealed record RemoteTicketRule(RemoteTicketRuleMatch Match, string Text, string TicketId);

/// <summary>
/// The Pomodoro timer. <paramref name="TimeRemaining"/> is the value at the moment the state was read.
/// </summary>
public sealed record RemotePomodoroState(
	StatusIndicatorState Phase,
	TimeSpan TimeRemaining,
	int CompletedPomodoros,
	int PomodorosBeforeLongBreak);
