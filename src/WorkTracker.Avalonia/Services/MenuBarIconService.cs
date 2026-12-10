using System.Runtime.Versioning;
using Avalonia.Threading;
using Microsoft.Extensions.Logging;
using WorkTracker.Avalonia.Services.MacOS;
using WorkTracker.Avalonia.ViewModels;

namespace WorkTracker.Avalonia.Services;

/// <summary>
/// The item in the macOS menu bar. A click opens the panel right below it; the panel carries every
/// action, so there is no menu.
/// </summary>
[SupportedOSPlatform("macos")]
public sealed class MenuBarIconService : TrayIconServiceBase
{
	private StatusItem? _statusItem;

	public MenuBarIconService(
		IDialogService dialogService,
		IWorklogStateService worklogStateService,
		ILocalizationService localizationService,
		IActionFeedbackService actionFeedback,
		IMainWindowAccessor mainWindowAccessor,
		MainViewModel viewModel,
		ILogger<MenuBarIconService> logger)
		: base(dialogService, worklogStateService, localizationService, actionFeedback, mainWindowAccessor, viewModel, logger)
	{
	}

	public override void Show()
	{
		_statusItem?.SetVisible(true);
	}

	public override void Hide()
	{
		_statusItem?.SetVisible(false);
	}

	/// <summary>
	/// The panel lists the favorites from the main view model, which keeps them up to date itself.
	/// </summary>
	public override void RefreshFavoritesMenu()
	{
	}

	protected override void CreateIcon()
	{
		try
		{
			_statusItem = new StatusItem(Logger);
			_statusItem.Clicked += OnClicked;
		}
		catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException or InvalidOperationException)
		{
			// The app works without the item; the window, the Dock and the global shortcut still reach it.
			Logger.LogWarning(ex, "Could not add the item to the menu bar");
		}
	}

	protected override void UpdateWorkState()
	{
		if (_statusItem == null)
		{
			return;
		}

		if (AppIconProvider.GetTrayTemplatePng(WorklogStateService.IsWorking) is { } image)
		{
			_statusItem.SetImage(image);
		}

		_statusItem.SetToolTip(ToolTipText);
	}

	protected override void DisposeIcon()
	{
		if (_statusItem != null)
		{
			_statusItem.Clicked -= OnClicked;
			_statusItem.Dispose();
			_statusItem = null;
		}
	}

	/// <summary>
	/// The click comes from inside AppKit's handling of the mouse; the panel opens once that is done.
	/// </summary>
	private void OnClicked()
	{
		Dispatcher.UIThread.Post(() =>
		{
			if (!IsDisposed && _statusItem != null)
			{
				Flyout.ToggleBelow(_statusItem.Frame);
			}
		});
	}
}
