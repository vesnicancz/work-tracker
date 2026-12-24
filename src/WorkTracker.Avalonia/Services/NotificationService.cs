using Avalonia;
using Avalonia.Markup.Xaml.MarkupExtensions;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using WorkTracker.Avalonia.Controls;
using WorkTracker.Avalonia.Services;

namespace WorkTracker.Avalonia.Services;

/// <summary>
/// Implementation of INotificationService using a custom overlay panel.
/// The overlay must be a Panel named "NotificationHost" in MainWindow.
/// Notifications auto-dismiss after 3 seconds.
/// Uses theme-aware brushes from the current resource dictionary.
/// </summary>
public sealed class NotificationService : INotificationService
{
	private readonly IMainWindowAccessor _mainWindowAccessor;

	public NotificationService(IMainWindowAccessor mainWindowAccessor)
	{
		_mainWindowAccessor = mainWindowAccessor;
	}

	public bool IsVisibleToUser =>
		_mainWindowAccessor.MainWindow is { IsVisible: true, IsActive: true, WindowState: not WindowState.Minimized };

	public void ShowSuccess(string message) =>
		ShowNotification(message, "success", "SuccessText");

	public void ShowInformation(string message) =>
		ShowNotification(message, "info", "InfoText");

	public void ShowWarning(string message) =>
		ShowNotification(message, "alert", "WarningText");

	public void ShowError(string message) =>
		ShowNotification(message, "error", "DangerText");

	private void ShowNotification(string message, string symbol, string statusBrushKey)
	{
		Dispatcher.UIThread.Post(() =>
		{
			var host = FindNotificationHost();
			if (host == null)
			{
				return;
			}

			var statusIcon = new Icon
			{
				Symbol = symbol,
				Size = 20,
				VerticalAlignment = VerticalAlignment.Center
			};
			var text = new TextBlock
			{
				Text = message,
				TextWrapping = TextWrapping.Wrap,
				MaxWidth = 400,
				Margin = new Thickness(10, 0, 0, 0),
				VerticalAlignment = VerticalAlignment.Center
			};

			// A strip in the status color along the edge, where the platform's style shows one
			var stripe = new Border { Classes = { "toastStripe" } };

			// The look is the "toast" style's; only the status color is chosen here. Resource bindings
			// rather than looked-up brushes, so a toast on screen follows a switch of the variant.
			var border = new Border
			{
				Classes = { "toast" },
				Margin = new Thickness(0, 4),
				HorizontalAlignment = HorizontalAlignment.Center,
				Child = new StackPanel
				{
					Orientation = global::Avalonia.Layout.Orientation.Horizontal,
					Children = { stripe, statusIcon, text }
				}
			};
			statusIcon[!Icon.ForegroundProperty] = new DynamicResourceExtension(statusBrushKey);
			stripe[!Border.BackgroundProperty] = new DynamicResourceExtension(statusBrushKey);

			host.Children.Add(border);

			// Auto-dismiss after 3 seconds
			var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
			timer.Tick += (_, _) =>
			{
				timer.Stop();
				host.Children.Remove(border);
			};
			timer.Start();
		});
	}

	private Panel? FindNotificationHost()
	{
		return _mainWindowAccessor.MainWindow?.FindControl<Panel>("NotificationHost");
	}
}
