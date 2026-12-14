namespace WorkTracker.Avalonia.Services;

/// <summary>
/// The file manager of the system: Explorer, Finder, or what the Linux desktop opens folders with.
/// </summary>
public interface IFileManagerService
{
	/// <summary>
	/// Opens a folder, or the folder of a file with the file selected where the file manager can
	/// do that (Explorer and Finder; on Linux only the folder opens). For a path that does not
	/// exist, its nearest existing folder opens.
	/// </summary>
	void Reveal(string path);
}
