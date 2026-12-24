using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using WorkTracker.Avalonia.Models;
using WorkTracker.Avalonia.Services;

namespace WorkTracker.Avalonia.Tests.Services;

/// <summary>
/// The expanded suggestions group lives in the settings file, so the dialog reopens on the same
/// group after a restart rather than only within one session.
/// </summary>
public class SuggestionsViewStateTests
{
	private readonly Mock<ISettingsService> _settingsService = new();
	private readonly ApplicationSettings _settings = new();
	private readonly SuggestionsViewState _sut;

	public SuggestionsViewStateTests()
	{
		_settingsService.Setup(s => s.Settings).Returns(_settings);
		_settingsService
			.Setup(s => s.UpdateSettingsAsync(It.IsAny<Action<ApplicationSettings>>(), It.IsAny<CancellationToken>()))
			.Returns((Action<ApplicationSettings> change, CancellationToken _) =>
			{
				change(_settings);
				return Task.FromResult(_settings);
			});
		_sut = new SuggestionsViewState(_settingsService.Object, NullLogger<SuggestionsViewState>.Instance);
	}

	[Fact]
	public void LastSelectedPluginId_ReadsTheStoredSetting()
	{
		_settings.LastExpandedSuggestionPluginId = "jira-suggestions";

		_sut.LastSelectedPluginId.Should().Be("jira-suggestions");
	}

	[Fact]
	public void LastSelectedPluginId_IsNullWhenNothingWasStored()
	{
		_sut.LastSelectedPluginId.Should().BeNull();
	}

	[Fact]
	public void SettingLastSelectedPluginId_PersistsIt()
	{
		_sut.LastSelectedPluginId = "o365-calendar";

		_settings.LastExpandedSuggestionPluginId.Should().Be("o365-calendar");
		_settingsService.Verify(
			s => s.UpdateSettingsAsync(It.IsAny<Action<ApplicationSettings>>(), It.IsAny<CancellationToken>()),
			Times.Once);
	}

	[Fact]
	public void SettingTheSameValueAgain_DoesNotWriteTheSettingsFile()
	{
		_sut.LastSelectedPluginId = "o365-calendar";
		_sut.LastSelectedPluginId = "o365-calendar";

		_settingsService.Verify(
			s => s.UpdateSettingsAsync(It.IsAny<Action<ApplicationSettings>>(), It.IsAny<CancellationToken>()),
			Times.Once);
	}

	[Fact]
	public void AFailedSave_DoesNotEscapeToTheCaller()
	{
		_settingsService
			.Setup(s => s.UpdateSettingsAsync(It.IsAny<Action<ApplicationSettings>>(), It.IsAny<CancellationToken>()))
			.ThrowsAsync(new IOException("settings file is locked"));

		var selecting = () => _sut.LastSelectedPluginId = "o365-calendar";

		selecting.Should().NotThrow();
		_sut.LastSelectedPluginId.Should().BeNull("a save that failed leaves the stored value as it was");
	}
}
