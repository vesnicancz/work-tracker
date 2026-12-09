using FluentAssertions;
using Moq;
using WorkTracker.Avalonia.Models;
using WorkTracker.Avalonia.Services;
using WorkTracker.Avalonia.ViewModels;

namespace WorkTracker.Avalonia.Tests.ViewModels;

public class PomodoroViewModelTests
{
	private readonly Mock<IPomodoroService> _pomodoroService = new();
	private readonly Mock<ISettingsService> _settingsService = new();
	private readonly ApplicationSettings _settings = new();
	private static readonly DateTime Now = new(2026, 1, 15, 12, 0, 0);

	private PomodoroViewModel CreateViewModel()
	{
		_settingsService.SetupGet(s => s.Settings).Returns(_settings);

		var localization = new Mock<ILocalizationService>();
		localization.Setup(l => l[It.IsAny<string>()]).Returns((string key) => key);
		localization.Setup(l => l.GetFormattedString(It.IsAny<string>(), It.IsAny<object[]>()))
			.Returns((string key, object[] args) => $"{key} {args[0]}");

		var timeProvider = new Mock<TimeProvider> { CallBase = true };
		timeProvider.Setup(t => t.GetUtcNow()).Returns(new DateTimeOffset(Now, TimeSpan.Zero));
		timeProvider.SetupGet(t => t.LocalTimeZone).Returns(TimeZoneInfo.Utc);

		return new PomodoroViewModel(_pomodoroService.Object, _settingsService.Object, localization.Object, timeProvider.Object);
	}

	private void SetupSnapshot(
		PomodoroPhase phase = PomodoroPhase.Work,
		int completed = 0,
		int beforeLongBreak = 4,
		bool isRunning = false,
		int remainingSeconds = 1500,
		int phaseSeconds = 1500)
	{
		_pomodoroService.Setup(p => p.GetSnapshot()).Returns(new PomodoroSnapshot(
			phase, TimeSpan.FromSeconds(remainingSeconds), TimeSpan.FromSeconds(phaseSeconds), completed, beforeLongBreak, isRunning));
	}

	[Fact]
	public void UpdatePhase_Work_SetsFlagsDisplayAndCount()
	{
		SetupSnapshot(phase: PomodoroPhase.Work, completed: 2, beforeLongBreak: 4, isRunning: true, remainingSeconds: 25 * 60);
		var vm = CreateViewModel();

		vm.UpdatePhase(PomodoroPhase.Work);

		vm.IsWork.Should().BeTrue();
		vm.IsShortBreak.Should().BeFalse();
		vm.IsLongBreak.Should().BeFalse();
		vm.IsRunning.Should().BeTrue();
		vm.PhaseDisplay.Should().Be("PomodoroWork");
		vm.Count.Should().Be("2/4");
		vm.TimeRemaining.Should().Be("25:00");
	}

	[Theory]
	[InlineData(PomodoroPhase.ShortBreak, "PomodoroShortBreak")]
	[InlineData(PomodoroPhase.LongBreak, "PomodoroLongBreak")]
	public void UpdatePhase_Breaks_SetMatchingFlagAndDisplay(PomodoroPhase phase, string expectedDisplay)
	{
		SetupSnapshot(phase: phase);
		var vm = CreateViewModel();

		vm.UpdatePhase(phase);

		vm.PhaseDisplay.Should().Be(expectedDisplay);
		vm.IsShortBreak.Should().Be(phase == PomodoroPhase.ShortBreak);
		vm.IsLongBreak.Should().Be(phase == PomodoroPhase.LongBreak);
		vm.IsWork.Should().BeFalse();
	}

	[Fact]
	public void UpdateTimeDisplay_FormatsMinutesAndSeconds()
	{
		SetupSnapshot(isRunning: true, remainingSeconds: 4 * 60 + 7, phaseSeconds: 25 * 60);
		var vm = CreateViewModel();

		vm.UpdateTimeDisplay();

		vm.TimeRemaining.Should().Be("04:07");
	}

	[Fact]
	public void UpdatePhase_Running_SetsProgressAndEndTime()
	{
		SetupSnapshot(isRunning: true, remainingSeconds: 15 * 60, phaseSeconds: 25 * 60);
		var vm = CreateViewModel();

		vm.UpdatePhase(PomodoroPhase.Work);

		vm.Progress.Should().BeApproximately(0.4, 1e-9);
		vm.EndsAtDisplay.Should().Be("PomodoroUntil 12:15");
	}

	[Fact]
	public void UpdatePhase_NotRunning_ResetsProgressAndEndTime()
	{
		SetupSnapshot(isRunning: true, remainingSeconds: 15 * 60, phaseSeconds: 25 * 60);
		var vm = CreateViewModel();
		vm.UpdatePhase(PomodoroPhase.Work);

		SetupSnapshot(phase: PomodoroPhase.Idle, isRunning: false, remainingSeconds: 0, phaseSeconds: 0);
		vm.UpdatePhase(PomodoroPhase.Idle);

		vm.Progress.Should().Be(0);
		vm.EndsAtDisplay.Should().BeNull();
	}

	[Fact]
	public void UpdateTimeDisplay_Running_AdvancesProgress()
	{
		SetupSnapshot(isRunning: true, remainingSeconds: 25 * 60, phaseSeconds: 25 * 60);
		var vm = CreateViewModel();
		vm.UpdatePhase(PomodoroPhase.Work);
		vm.Progress.Should().Be(0);

		SetupSnapshot(isRunning: true, remainingSeconds: 5 * 60, phaseSeconds: 25 * 60);
		vm.UpdateTimeDisplay();

		vm.Progress.Should().BeApproximately(0.8, 1e-9);
		vm.EndsAtDisplay.Should().Be("PomodoroUntil 12:05");
	}

	[Fact]
	public void Commands_DelegateToService()
	{
		var vm = CreateViewModel();

		vm.StartCommand.Execute(null);
		vm.StopCommand.Execute(null);
		vm.SkipPhaseCommand.Execute(null);

		_pomodoroService.Verify(p => p.Start(), Times.Once);
		_pomodoroService.Verify(p => p.Stop(), Times.Once);
		_pomodoroService.Verify(p => p.Skip(), Times.Once);
	}

	[Fact]
	public void ServiceEvents_AreReRaisedForPlatformMarshalling()
	{
		var vm = CreateViewModel();
		PomodoroPhase? phaseRaised = null;
		var tickRaised = false;
		vm.PhaseChangedOnService += (_, phase) => phaseRaised = phase;
		vm.TickOnService += (_, _) => tickRaised = true;

		_pomodoroService.Raise(p => p.PhaseChanged += null, _pomodoroService.Object, PomodoroPhase.ShortBreak);
		_pomodoroService.Raise(p => p.Tick += null, _pomodoroService.Object, EventArgs.Empty);

		phaseRaised.Should().Be(PomodoroPhase.ShortBreak);
		tickRaised.Should().BeTrue();
	}

	[Fact]
	public void IsEnabled_ReflectsSettings()
	{
		_settings.Pomodoro.Enabled = true;
		var vm = CreateViewModel();

		vm.IsEnabled.Should().BeTrue();

		_settings.Pomodoro.Enabled = false;
		var raised = new List<string?>();
		vm.PropertyChanged += (_, e) => raised.Add(e.PropertyName);

		vm.RefreshEnabled();

		vm.IsEnabled.Should().BeFalse();
		raised.Should().Contain(nameof(PomodoroViewModel.IsEnabled));
	}

	[Fact]
	public void Dispose_UnsubscribesFromServiceEvents()
	{
		var vm = CreateViewModel();
		var phaseRaised = false;
		vm.PhaseChangedOnService += (_, _) => phaseRaised = true;

		vm.Dispose();
		_pomodoroService.Raise(p => p.PhaseChanged += null, _pomodoroService.Object, PomodoroPhase.Work);

		phaseRaised.Should().BeFalse();
	}
}
