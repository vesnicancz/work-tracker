using Moq;
using WorkTracker.Application.Plugins;
using WorkTracker.Avalonia.Services;

namespace WorkTracker.Avalonia.Tests.Services;

public class PluginFailureNotificationsTests
{
	private readonly Mock<IActionFeedbackService> _feedback = new();
	private readonly Mock<ILocalizationService> _localization = new();

	private static CancellationToken TestToken => TestContext.Current.CancellationToken;

	public PluginFailureNotificationsTests()
	{
		_localization
			.Setup(l => l.GetFormattedString(It.IsAny<string>(), It.IsAny<object[]>()))
			.Returns((string key, object[] args) => $"{key}: {string.Join(", ", args)}");
	}

	[Fact]
	public async Task ReportIncompatiblePlugins_SeveralOutdated_AreInOneNotification()
	{
		await _feedback.Object.ReportIncompatiblePluginsAsync(
			_localization.Object,
			[new IncompatiblePlugin("GoranG3", false), new IncompatiblePlugin("Mcp", false)],
			TestToken);

		_feedback.Verify(f => f.ReportFailureAsync("PluginsOutdated: GoranG3, Mcp", TestToken), Times.Once);
		_feedback.VerifyNoOtherCalls();
	}

	[Fact]
	public async Task ReportIncompatiblePlugins_PluginNewerThanTheApplication_AsksForTheApplication()
	{
		await _feedback.Object.ReportIncompatiblePluginsAsync(
			_localization.Object,
			[new IncompatiblePlugin("GoranG3", false), new IncompatiblePlugin("Mcp", true)],
			TestToken);

		_feedback.Verify(f => f.ReportFailureAsync("PluginsOutdated: GoranG3", TestToken), Times.Once);
		_feedback.Verify(f => f.ReportFailureAsync("PluginsNeedNewerApplication: Mcp", TestToken), Times.Once);
	}

	[Fact]
	public async Task ReportIncompatiblePlugins_None_ReportsNothing()
	{
		await _feedback.Object.ReportIncompatiblePluginsAsync(_localization.Object, [], TestToken);

		_feedback.VerifyNoOtherCalls();
	}
}
