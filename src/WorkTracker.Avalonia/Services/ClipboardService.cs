using Avalonia.Input.Platform;

namespace WorkTracker.Avalonia.Services;

/// <summary>
/// Avalonia reaches the system clipboard through a window; the main one serves, hidden or not.
/// </summary>
public sealed class ClipboardService : IClipboardService
{
	private readonly IMainWindowAccessor _mainWindowAccessor;

	public ClipboardService(IMainWindowAccessor mainWindowAccessor)
	{
		_mainWindowAccessor = mainWindowAccessor;
	}

	public async Task SetTextAsync(string text)
	{
		if (_mainWindowAccessor.MainWindow?.Clipboard is not { } clipboard)
		{
			throw new InvalidOperationException("No window to reach the clipboard through");
		}

		await clipboard.SetTextAsync(text);
	}
}
