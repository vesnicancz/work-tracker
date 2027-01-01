using WorkTracker.Domain.Entities;
using WorkTracker.Domain.Services;
using WorkTracker.Avalonia.Helpers;
using WorkTracker.Avalonia.Models;
using WorkTracker.Avalonia.ViewModels;

namespace WorkTracker.Avalonia.Services;

/// <summary>
/// Service for showing dialogs in the application
/// Abstraction to keep ViewModels testable and independent of UI framework views
/// </summary>
public interface IDialogService
{
	/// <summary>
	/// Shows the work entry edit dialog for an existing entry
	/// </summary>
	/// <param name="workEntry">Work entry to edit</param>
	/// <returns>True if user confirmed, false if cancelled</returns>
	Task<bool> ShowEditWorkEntryDialogAsync(WorkEntry workEntry);

	/// <summary>
	/// Shows the work entry dialog for creating a new entry, optionally pre-filled with template values
	/// </summary>
	/// <param name="ticketId">Ticket ID to pre-fill</param>
	/// <param name="description">Description to pre-fill</param>
	/// <returns>True if user confirmed, false if cancelled</returns>
	Task<bool> ShowNewWorkEntryDialogAsync(string? ticketId = null, string? description = null, DateTime? date = null, DateTime? startTime = null, DateTime? endTime = null);

	/// <summary>
	/// Shows the submit worklog dialog
	/// </summary>
	/// <param name="date">Date to submit worklogs for</param>
	/// <param name="isWeek">True to submit weekly, false for daily</param>
	Task ShowSubmitWorklogDialogAsync(DateTime? date = null, bool isWeek = false);

	/// <summary>
	/// Shows a message over the main window, or in a window of its own when the main window is
	/// hidden. True when the user chose the main button.
	/// </summary>
	Task<bool> ShowAlertAsync(Alert alert);

	/// <summary>
	/// Asks whether to save an entry that overlaps others, over the form it is saved from if that is
	/// open. True when the user chose to adjust them and save.
	/// </summary>
	/// <param name="day">The overview of the entry's day, for the colours of the projects.</param>
	/// <param name="now">The end of an entry still running.</param>
	Task<bool> ShowOverlapResolutionAsync(OverlapNewEntry entry, OverlapResolutionPlan plan, DayOverview day, DateTime now);

	/// <summary>
	/// Shows the settings dialog and completes when it is closed. Its changes are stored as they are made.
	/// </summary>
	Task ShowSettingsDialogAsync();

	/// <summary>
	/// Shows the settings dialog on its About page; open settings turn to that page.
	/// </summary>
	Task ShowAboutAsync();

	/// <summary>
	/// Shows the settings dialog on its ticket rules, with the form of a new rule filled in for the user
	/// to finish; open settings turn to it.
	/// </summary>
	Task ShowNewTicketRuleAsync(string text, string ticketId);

	/// <summary>
	/// Raised when the settings close, whoever opened them: plugins may run or not run since.
	/// </summary>
	event EventHandler? SettingsClosed;

	/// <summary>
	/// Drops the work suggestions down from the toolbar of the main window, a tab per plugin
	/// </summary>
	/// <param name="selectedDate">Date to load suggestions for</param>
	/// <param name="projects">The projects of that day, which color the tickets as the entries list does</param>
	/// <returns>The picked suggestion, or null if they closed without one</returns>
	Task<WorkSuggestionViewModel?> ShowSuggestionsAsync(DateTime selectedDate, IReadOnlyList<DayOverviewCategory> projects);
}
