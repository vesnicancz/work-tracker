using System.Globalization;
using CommunityToolkit.Mvvm.Input;
using WorkTracker.Avalonia.Helpers;
using WorkTracker.Avalonia.Services;
using WorkTracker.Domain.Services;

namespace WorkTracker.Avalonia.ViewModels;

/// <summary>
/// Asks whether to save an entry that overlaps others, showing how they change: the time axis
/// before and after the save, and a row for every entry that gives way.
/// </summary>
public partial class OverlapResolutionViewModel : ViewModelBase
{
	public OverlapResolutionViewModel(
		OverlapNewEntry entry,
		OverlapResolutionPlan plan,
		Func<string?, int> categoryOf,
		DateTime now,
		ILocalizationService localization)
	{
		Preview = OverlapPreview.Build(entry, plan, categoryOf, now);
		NewEntryLabel = OverlapPreview.LabelOf(entry.TicketId, entry.Description);
		NewEntryIsTicket = !string.IsNullOrWhiteSpace(entry.TicketId);

		var range = FormatRange(entry.Start, entry.End, localization);
		IntroText = " " + (plan.Adjustments.Count == 1
			? localization.GetFormattedString("OverlapIntroOne", range)
			: localization.GetFormattedString("OverlapIntroMany", range, plan.Adjustments.Count));
		LegendText = localization.GetFormattedString("OverlapNewEntry", NewEntryLabel ?? string.Empty);
		Rows = plan.Adjustments.Select(adjustment => new OverlapAdjustmentRow(adjustment, categoryOf(adjustment.TicketId), localization)).ToList();
	}

	public OverlapPreview Preview { get; }

	/// <summary>
	/// The ticket of the new entry, or its description without one.
	/// </summary>
	public string? NewEntryLabel { get; }

	/// <summary>
	/// Whether <see cref="NewEntryLabel"/> is a ticket, written in the font of tickets.
	/// </summary>
	public bool NewEntryIsTicket { get; }

	/// <summary>
	/// What follows the label, from the space after it: when the new entry runs and how many
	/// entries it reaches into.
	/// </summary>
	public string IntroText { get; }

	public string LegendText { get; }

	public IReadOnlyList<OverlapAdjustmentRow> Rows { get; }

	public Action? CloseAction { get; set; }

	public bool DialogResult { get; private set; }

	[RelayCommand]
	private void Confirm()
	{
		DialogResult = true;
		CloseAction?.Invoke();
	}

	[RelayCommand]
	private void Cancel()
	{
		DialogResult = false;
		CloseAction?.Invoke();
	}

	internal static string FormatTime(DateTime time) => time.ToString("H:mm", CultureInfo.InvariantCulture);

	/// <summary>
	/// "9:00–10:30", or "9:00–now" for an entry still running.
	/// </summary>
	internal static string FormatRange(DateTime start, DateTime? end, ILocalizationService localization) =>
		$"{FormatTime(start)}–{(end is { } value ? FormatTime(value) : localization["OverlapRunning"])}";
}

/// <summary>
/// One entry that gives way to the new one: what it is, how it changes and the verb for it.
/// </summary>
public sealed class OverlapAdjustmentRow
{
	public OverlapAdjustmentRow(OverlapAdjustment adjustment, int categoryIndex, ILocalizationService localization)
	{
		CategoryIndex = categoryIndex;
		TicketId = string.IsNullOrWhiteSpace(adjustment.TicketId) ? null : adjustment.TicketId;
		Description = adjustment.Description;

		var originalRange = OverlapResolutionViewModel.FormatRange(adjustment.OriginalStart, adjustment.OriginalEnd, localization);
		var originalEnd = adjustment.OriginalEnd is { } end ? OverlapResolutionViewModel.FormatTime(end) : localization["OverlapRunning"];
		(Symbol, Detail, DetailEmphasis, Verb) = adjustment.Kind switch
		{
			OverlapAdjustmentKind.TrimEnd => ("trim",
				localization.GetFormattedString("OverlapTrimEnd", originalEnd),
				Time(adjustment.NewEnd),
				localization["OverlapVerbTrimEnd"]),
			OverlapAdjustmentKind.TrimStart => ("shift",
				localization.GetFormattedString("OverlapTrimStart", OverlapResolutionViewModel.FormatTime(adjustment.OriginalStart)),
				Time(adjustment.NewStart),
				localization["OverlapVerbTrimStart"]),
			OverlapAdjustmentKind.Delete => ("delete",
				localization.GetFormattedString("OverlapDelete", originalRange),
				null,
				localization["OverlapVerbDelete"]),
			_ => ("split",
				localization.GetFormattedString("OverlapSplit",
					OverlapResolutionViewModel.FormatRange(adjustment.OriginalStart, adjustment.NewEnd, localization),
					OverlapResolutionViewModel.FormatRange(adjustment.NewStart ?? adjustment.OriginalStart, adjustment.OriginalEnd, localization)),
				null,
				localization["OverlapVerbSplit"]),
		};
	}

	/// <summary>
	/// The icon of the change.
	/// </summary>
	public string Symbol { get; }

	public int CategoryIndex { get; }

	public string? TicketId { get; }

	public string? Description { get; }

	/// <summary>
	/// The description after the ticket, from the space between them.
	/// </summary>
	public string? DescriptionText => TicketId != null && !string.IsNullOrWhiteSpace(Description) ? " " + Description : Description;

	/// <summary>
	/// The change in words, as "end 11:10 → ".
	/// </summary>
	public string Detail { get; }

	/// <summary>
	/// The new time that ends <see cref="Detail"/>, written bold; null where the change has none.
	/// </summary>
	public string? DetailEmphasis { get; }

	public string Verb { get; }

	private static string? Time(DateTime? time) => time is { } value ? OverlapResolutionViewModel.FormatTime(value) : null;
}
