using System.Diagnostics;
using Microsoft.Extensions.Logging;

namespace WorkTracker.Avalonia.Services;

/// <summary>
/// Starts the file manager of the system and leaves it running on its own.
/// </summary>
public sealed class FileManagerService(ILogger<FileManagerService> logger) : IFileManagerService
{
	public void Reveal(string path)
	{
		try
		{
			using var process = Process.Start(StartInfo(path));
		}
		catch (Exception ex)
		{
			logger.LogWarning(ex, "Could not show {Path} in the file manager", path);
		}
	}

	private static ProcessStartInfo StartInfo(string path)
	{
		var isFile = File.Exists(path);
		var folder = isFile ? Path.GetDirectoryName(path)! : NearestFolder(path);

		if (OperatingSystem.IsWindows())
		{
			// Explorer parses its own command line: the switch and the quoted path make one argument
			return new ProcessStartInfo("explorer.exe", isFile ? $"/select,\"{path}\"" : $"\"{folder}\"");
		}

		if (OperatingSystem.IsMacOS())
		{
			return isFile ? StartInfo("open", "-R", path) : StartInfo("open", folder);
		}

		return StartInfo("xdg-open", folder);
	}

	private static ProcessStartInfo StartInfo(string fileName, params string[] arguments)
	{
		var startInfo = new ProcessStartInfo(fileName) { UseShellExecute = false };
		foreach (var argument in arguments)
		{
			startInfo.ArgumentList.Add(argument);
		}

		return startInfo;
	}

	private static string NearestFolder(string path)
	{
		var folder = Path.GetFullPath(path);
		while (!Directory.Exists(folder) && Path.GetDirectoryName(folder) is { } parent)
		{
			folder = parent;
		}

		return folder;
	}
}
