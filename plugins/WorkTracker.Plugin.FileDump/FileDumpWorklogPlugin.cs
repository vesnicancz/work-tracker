using System.Text.Json;
using Microsoft.Extensions.Logging;
using WorkTracker.Plugin.Abstractions;

namespace WorkTracker.Plugin.FileDump;

/// <summary>
/// Appends submitted worklogs to a file, one JSON object per line. It stands in for a real target
/// system when trying out a submission, and is the example of the plugin guide.
/// </summary>
public sealed class FileDumpWorklogPlugin(ILogger<FileDumpWorklogPlugin> logger) : WorklogUploadPluginBase(logger)
{
	private const string OutputPathKey = "OutputPath";

	public override PluginMetadata Metadata => new()
	{
		Id = "filedump.worklog",
		Name = "File Dump",
		Version = new Version(1, 0, 0),
		Author = "WorkTracker Team",
		Description = "Appends worklogs to a file, one JSON object per line. For trying out a submission without a real target system.",
		IconName = "file-json",
		IconColor = "#8E8E93",
		Tags = ["file", "export", "worklog"]
	};

	public override WorklogSubmissionMode SupportedModes =>
		WorklogSubmissionMode.Timed | WorklogSubmissionMode.Aggregated;

	public override IReadOnlyList<PluginConfigurationField> GetConfigurationFields() =>
	[
		new()
		{
			Key = OutputPathKey,
			Label = "Output file",
			Description = "The file the worklogs are appended to. Its directory has to exist.",
			Type = PluginConfigurationFieldType.Text,
			IsRequired = true,
			Placeholder = "worklogs.ndjson"
		}
	];

	public override async Task<PluginResult<bool>> TestConnectionAsync(IProgress<string>? progress, CancellationToken cancellationToken)
	{
		var path = GetRequiredConfigValue(OutputPathKey);
		try
		{
			var directory = Path.GetDirectoryName(Path.GetFullPath(path));
			if (!Directory.Exists(directory))
			{
				return PluginResult<bool>.Failure($"The directory {directory} does not exist.", PluginErrorCategory.Validation);
			}

			// Opening for writing shows whether the file can be written; nothing is added to it
			await using (File.Open(path, FileMode.OpenOrCreate, FileAccess.Write, FileShare.ReadWrite))
			{
			}

			return PluginResult<bool>.Success(true);
		}
		catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
		{
			Logger.LogError(ex, "The output file {Path} cannot be written", path);
			return PluginResult<bool>.Failure(ex.Message, PluginErrorCategory.Internal);
		}
	}

	public override async Task<PluginResult<bool>> UploadWorklogAsync(PluginWorklogEntry worklog, CancellationToken cancellationToken)
	{
		var path = GetRequiredConfigValue(OutputPathKey);
		try
		{
			// One object per line, so appending keeps the file valid
			var line = JsonSerializer.Serialize(worklog) + Environment.NewLine;
			await File.AppendAllTextAsync(path, line, cancellationToken);
			return PluginResult<bool>.Success(true);
		}
		catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
		{
			Logger.LogError(ex, "Writing the worklog for ticket {Ticket} failed", worklog.TicketId);
			return PluginResult<bool>.Failure(ex.Message, PluginErrorCategory.Internal);
		}
	}
}
