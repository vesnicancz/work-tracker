using System.ComponentModel;
using FluentAssertions;
using Moq;
using WorkTracker.Avalonia.Models;
using WorkTracker.Avalonia.Services;
using WorkTracker.Avalonia.ViewModels;

namespace WorkTracker.Avalonia.Tests.ViewModels;

public class PomodoroSettingsViewModelTests
{
	private static PomodoroSettingsViewModel Create(PomodoroSettings? settings = null)
	{
		var localization = new Mock<ILocalizationService>();
		localization.Setup(l => l.GetFormattedString("DurationMinutes", It.IsAny<object[]>()))
			.Returns((string _, object[] args) => string.Format("{0} min", args));
		localization.Setup(l => l.GetFormattedString("DurationHoursMinutes", It.IsAny<object[]>()))
			.Returns((string _, object[] args) => string.Format("{0} h {1} min", args));
		localization.Setup(l => l.GetFormattedString("PomodoroCycleLength", It.IsAny<object[]>()))
			.Returns((string _, object[] args) => string.Format("One cycle {0}", args));

		return new PomodoroSettingsViewModel(settings ?? new PomodoroSettings(), localization.Object);
	}

	private static List<string?> RecordChanges(INotifyPropertyChanged source)
	{
		var changed = new List<string?>();
		source.PropertyChanged += (_, e) => changed.Add(e.PropertyName);
		return changed;
	}

	[Fact]
	public void CycleSummary_IsTheLengthOfOneCycle()
	{
		var vm = Create(new PomodoroSettings { WorkMinutes = 25, ShortBreakMinutes = 5, LongBreakMinutes = 15, PomodorosBeforeLongBreak = 4 });

		vm.CycleSummary.Should().Be("One cycle 2 h 10 min");
	}

	[Fact]
	public void ChangingAnInterval_UpdatesTheCycleAtOnce()
	{
		var vm = Create(new PomodoroSettings { WorkMinutes = 25, ShortBreakMinutes = 5, LongBreakMinutes = 15, PomodorosBeforeLongBreak = 4 });
		var changed = RecordChanges(vm);

		vm.PomodorosBeforeLongBreak = 2;

		vm.Cycle.Segments.Should().HaveCount(4);
		vm.Cycle.Total.Should().Be(TimeSpan.FromMinutes(25 + 5 + 25 + 15));
		vm.CycleSummary.Should().Be("One cycle 1 h 10 min");
		changed.Should().Contain([nameof(PomodoroSettingsViewModel.PomodorosBeforeLongBreak), nameof(PomodoroSettingsViewModel.Cycle), nameof(PomodoroSettingsViewModel.CycleSummary)]);
	}

	[Fact]
	public void AnIntervalOutOfRange_IsMovedToTheNearestAllowedValue()
	{
		var vm = Create();

		vm.WorkMinutes = 0;
		vm.ShortBreakMinutes = PomodoroSettings.MaxMinutes + 1;
		vm.LongBreakMinutes = -5;
		vm.PomodorosBeforeLongBreak = PomodoroSettings.MaxPomodoros + 1;

		vm.WorkMinutes.Should().Be(PomodoroSettings.MinMinutes);
		vm.ShortBreakMinutes.Should().Be(PomodoroSettings.MaxMinutes);
		vm.LongBreakMinutes.Should().Be(PomodoroSettings.MinMinutes);
		vm.PomodorosBeforeLongBreak.Should().Be(PomodoroSettings.MaxPomodoros);
	}

	[Fact]
	public void AValueOutOfRange_ThatClampsToTheCurrentOne_StillTellsTheBox()
	{
		var vm = Create(new PomodoroSettings { WorkMinutes = PomodoroSettings.MinMinutes });
		var changed = RecordChanges(vm);

		vm.WorkMinutes = 0;

		vm.WorkMinutes.Should().Be(PomodoroSettings.MinMinutes);
		changed.Should().Equal(nameof(PomodoroSettingsViewModel.WorkMinutes));
	}

	[Fact]
	public void SettingTheSameInterval_RaisesNothing()
	{
		var vm = Create(new PomodoroSettings { WorkMinutes = 25 });
		var changed = RecordChanges(vm);

		vm.WorkMinutes = 25;

		changed.Should().BeEmpty();
	}
}
