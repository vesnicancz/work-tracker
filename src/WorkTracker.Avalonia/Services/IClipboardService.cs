namespace WorkTracker.Avalonia.Services;

/// <summary>
/// The system clipboard, for view models that copy text. To be called on the UI thread.
/// </summary>
public interface IClipboardService
{
	/// <summary>
	/// Throws when the clipboard cannot be written, for example while another program holds it.
	/// </summary>
	Task SetTextAsync(string text);
}
