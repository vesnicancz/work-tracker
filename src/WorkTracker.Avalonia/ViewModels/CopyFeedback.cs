using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.Extensions.Logging;
using WorkTracker.Avalonia.Services;

namespace WorkTracker.Avalonia.ViewModels;

public enum CopyState
{
	None,
	Copied,
	Failed
}

/// <summary>
/// What a copy button says after it was used: that it copied, or that it could not, for
/// <see cref="ClipboardCopy.FeedbackDuration"/>. One per button.
/// </summary>
public sealed class CopyFeedback : ObservableObject
{
	private CopyState _state;
	private CancellationTokenSource? _shown;

	public CopyState State
	{
		get => _state;
		private set
		{
			if (SetProperty(ref _state, value))
			{
				OnPropertyChanged(nameof(IsIdle));
				OnPropertyChanged(nameof(IsCopied));
				OnPropertyChanged(nameof(IsFailed));
			}
		}
	}

	public bool IsIdle => _state == CopyState.None;

	public bool IsCopied => _state == CopyState.Copied;

	public bool IsFailed => _state == CopyState.Failed;

	/// <summary>
	/// Shows <paramref name="state"/> until the time is up or the next copy shows its own.
	/// </summary>
	internal async Task ShowAsync(CopyState state, TimeProvider timeProvider)
	{
		_shown?.Cancel();
		var shown = new CancellationTokenSource();
		_shown = shown;
		State = state;

		try
		{
			await Task.Delay(ClipboardCopy.FeedbackDuration, timeProvider, shown.Token);
			State = CopyState.None;
		}
		catch (OperationCanceledException)
		{
			// A later copy shows its own state
		}
		finally
		{
			if (_shown == shown)
			{
				_shown = null;
			}

			shown.Dispose();
		}
	}
}

/// <summary>
/// Copies a text and lets the button that asked say how it went.
/// </summary>
public sealed class ClipboardCopy
{
	/// <summary>
	/// How long a copy button says that it copied, or that it could not.
	/// </summary>
	public static readonly TimeSpan FeedbackDuration = TimeSpan.FromSeconds(2);

	private readonly IClipboardService _clipboard;
	private readonly TimeProvider _timeProvider;
	private readonly ILogger _logger;

	public ClipboardCopy(IClipboardService clipboard, TimeProvider timeProvider, ILogger logger)
	{
		_clipboard = clipboard;
		_timeProvider = timeProvider;
		_logger = logger;
	}

	public async Task CopyAsync(string text, CopyFeedback feedback)
	{
		CopyState state;
		try
		{
			await _clipboard.SetTextAsync(text);
			state = CopyState.Copied;
		}
		catch (Exception ex)
		{
			// Another program can hold the clipboard
			_logger.LogWarning(ex, "Failed to copy to the clipboard");
			state = CopyState.Failed;
		}

		await feedback.ShowAsync(state, _timeProvider);
	}
}
