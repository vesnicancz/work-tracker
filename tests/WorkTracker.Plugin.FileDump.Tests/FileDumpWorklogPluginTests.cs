using System.Text.Json;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using WorkTracker.Plugin.Abstractions;

namespace WorkTracker.Plugin.FileDump.Tests;

public sealed class FileDumpWorklogPluginTests : IDisposable
{
	private readonly string _directory = Directory.CreateTempSubdirectory("filedump-tests").FullName;

	public void Dispose() => Directory.Delete(_directory, recursive: true);

	private async Task<FileDumpWorklogPlugin> StartAsync(string outputPath)
	{
		var plugin = new FileDumpWorklogPlugin(NullLogger<FileDumpWorklogPlugin>.Instance);
		var initialized = await plugin.InitializeAsync(
			new Dictionary<string, string> { ["OutputPath"] = outputPath }, TestContext.Current.CancellationToken);
		initialized.Should().BeTrue();
		return plugin;
	}

	private static PluginWorklogEntry Worklog(string? ticket, int minutes) => new()
	{
		TicketId = ticket,
		Description = "Work",
		StartTime = new DateTime(2025, 1, 15, 9, 0, 0),
		EndTime = new DateTime(2025, 1, 15, 9, 0, 0).AddMinutes(minutes),
		DurationMinutes = minutes
	};

	[Fact]
	public void Descriptor_TakesBothModesAndRequiresNoField()
	{
		var plugin = new FileDumpWorklogPlugin(NullLogger<FileDumpWorklogPlugin>.Instance);

		plugin.SupportedModes.Should().Be(WorklogSubmissionMode.Timed | WorklogSubmissionMode.Aggregated);
		plugin.RequiredFields.Should().Be(WorklogFields.None);
	}

	[Fact]
	public async Task UploadWorklogsAsync_AppendsOneJsonObjectPerWorklog()
	{
		var path = Path.Combine(_directory, "worklogs.ndjson");
		await using var plugin = await StartAsync(path);
		await plugin.UploadWorklogAsync(Worklog("PROJ-1", 30), TestContext.Current.CancellationToken);

		var result = await plugin.UploadWorklogsAsync(
			[Worklog("PROJ-2", 45), Worklog(null, 15)], WorklogSubmissionMode.Aggregated, TestContext.Current.CancellationToken);

		result.IsSuccess.Should().BeTrue();
		result.Value!.SuccessfulEntries.Should().Be(2);
		var written = (await File.ReadAllLinesAsync(path, TestContext.Current.CancellationToken))
			.Select(line => JsonSerializer.Deserialize<PluginWorklogEntry>(line)!)
			.ToList();
		written.Select(w => (w.TicketId, w.DurationMinutes)).Should().Equal(("PROJ-1", 30), ("PROJ-2", 45), (null, 15));
	}

	[Fact]
	public async Task UploadWorklogsAsync_FileThatCannotBeWritten_FailsEachWorklog()
	{
		// A directory in the place of the file
		await using var plugin = await StartAsync(_directory);

		var result = await plugin.UploadWorklogsAsync(
			[Worklog("PROJ-1", 30)], WorklogSubmissionMode.Timed, TestContext.Current.CancellationToken);

		result.IsSuccess.Should().BeTrue();
		result.Value!.FailedEntries.Should().Be(1);
		result.Value.Errors.Should().ContainSingle().Which.WorklogIndex.Should().Be(0);
	}

	[Fact]
	public async Task TestConnectionAsync_WritableFile_SucceedsWithoutWritingAnything()
	{
		var path = Path.Combine(_directory, "worklogs.ndjson");
		await using var plugin = await StartAsync(path);

		var result = await plugin.TestConnectionAsync(null, TestContext.Current.CancellationToken);

		result.IsSuccess.Should().BeTrue();
		(await File.ReadAllTextAsync(path, TestContext.Current.CancellationToken)).Should().BeEmpty();
	}

	[Fact]
	public async Task TestConnectionAsync_MissingDirectory_Fails()
	{
		await using var plugin = await StartAsync(Path.Combine(_directory, "missing", "worklogs.ndjson"));

		var result = await plugin.TestConnectionAsync(null, TestContext.Current.CancellationToken);

		result.IsSuccess.Should().BeFalse();
		result.ErrorCategory.Should().Be(PluginErrorCategory.Validation);
	}
}
