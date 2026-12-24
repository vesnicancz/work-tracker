using System.Globalization;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using WorkTracker.Application.DTOs;
using WorkTracker.Application.Services;
using WorkTracker.Avalonia.ViewModels;
using WorkTracker.Plugin.Abstractions;
using WorkTracker.Avalonia.Models;
using WorkTracker.Avalonia.Orchestrators;
using WorkTracker.Avalonia.Services;

namespace WorkTracker.Avalonia.Tests.ViewModels;

/// <summary>
/// Builds a <see cref="SubmitWorklogViewModel"/> over mocked collaborators. Shared with the
/// headless dialog smoke tests, which bind the real view to it.
/// </summary>
public sealed class SubmitWorklogViewModelHarness
{
	public static readonly DateTime LocalNow = new(2026, 1, 15, 12, 0, 0);

	public static readonly ProviderInfo TimedOnlyProvider = new()
	{
		Id = "tempo",
		Name = "Tempo",
		SupportedModes = WorklogSubmissionMode.Timed,
	};

	public static readonly ProviderInfo BothModesProvider = new()
	{
		Id = "goran",
		Name = "Goran",
		SupportedModes = WorklogSubmissionMode.Timed | WorklogSubmissionMode.Aggregated,
	};

	public Mock<IWorklogSubmissionOrchestrator> Orchestrator { get; } = new();
	public Mock<ISettingsService> Settings { get; } = new();
	public ApplicationSettings SettingsModel { get; private set; } = new();
	public List<WorklogDto> Worklogs { get; } = new();

	public SubmitWorklogViewModelHarness()
	{
		Settings.SetupGet(s => s.Settings).Returns(() => SettingsModel);
		Settings
			.Setup(s => s.UpdateSettingsAsync(It.IsAny<Action<ApplicationSettings>>(), It.IsAny<CancellationToken>()))
			.Returns((Action<ApplicationSettings> change, CancellationToken _) =>
			{
				var updated = SettingsModel.Clone();
				change(updated);
				SettingsModel = updated;
				return Task.FromResult(updated);
			});
		Orchestrator.Setup(o => o.LoadAvailableProviders())
			.Returns([TimedOnlyProvider, BothModesProvider]);
		Orchestrator
			.Setup(o => o.LoadPreviewAsync(It.IsAny<DateTime>(), It.IsAny<bool>(), It.IsAny<WorklogSubmissionMode>(), It.IsAny<CancellationToken>()))
			.ReturnsAsync(() => [new WorklogSubmissionDto { SubmissionDate = LocalNow.Date, Worklogs = Worklogs }]);
	}

	/// <summary>
	/// The English texts of the Windows look unless a test asks for others, so that the tests read
	/// what the dialog shows.
	/// </summary>
	public ILocalizationService Localization { get; init; } = new LocalizationService(CultureInfo.GetCultureInfo("en"), DesignPlatform.Windows);

	public SubmitWorklogViewModel CreateViewModel()
	{
		var timeProvider = new Mock<TimeProvider>();
		timeProvider.Setup(t => t.GetUtcNow()).Returns(new DateTimeOffset(LocalNow, TimeSpan.Zero));
		timeProvider.SetupGet(t => t.LocalTimeZone).Returns(TimeZoneInfo.Utc);

		return new SubmitWorklogViewModel(
			Orchestrator.Object,
			Localization,
			Settings.Object,
			new DateRangeService(),
			timeProvider.Object,
			NullLogger<SubmitWorklogViewModel>.Instance);
	}
}
