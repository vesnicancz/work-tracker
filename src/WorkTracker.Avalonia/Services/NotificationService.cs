using Avalonia;
using Avalonia.Markup.Xaml.MarkupExtensions;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Material.Icons;
using Material.Icons.Avalonia;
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
		ShowNotification(message, MaterialIconKind.CheckCircle, "SuccessText");

	public void ShowInformation(string message) =>
		ShowNotification(message, MaterialIconKind.Information, "InfoText");

	public void ShowWarning(string message) =>
		ShowNotification(message, MaterialIconKind.AlertCircle, "WarningText");

	public void ShowError(string message) =>
		ShowNotification(message, MaterialIconKind.CloseCircle, "DangerText");

	private void ShowNotification(string message, MaterialIconKind icon, string statusBrushKey)
	{
		Dispatcher.UIThread.Post(() =>
		{
			var host = FindNotificationHost();
			if (host == null)
			{
				return;
			}

			var statusIcon = new MaterialIcon
			{
				Kind = icon,
				Width = 20,
				Height = 20,
				VerticalAlignment = VerticalAlignment.Center
			};
			var text = new TextBlock
			{
				Text = message,
				FontSize = 14,
				FontWeight = FontWeight.Medium,
				TextWrapping = TextWrapping.Wrap,
				MaxWidth = 400,
				VerticalAlignment = VerticalAlignment.Center
			};

			var border = new Border
			{
				BorderThickness = new Thickness(1),
				CornerRadius = new CornerRadius(4),
				Padding = new Thickness(16, 12),
				Margin = new Thickness(0, 4),
				HorizontalAlignment = HorizontalAlignment.Center,
				BoxShadow = new BoxShadows(new BoxShadow
				{
					OffsetX = 0,
					OffsetY = 2,
					Blur = 10,
					Color = Color.Parse("#40000000")
				}),
				Child = new StackPanel
				{
					Orientation = global::Avalonia.Layout.Orientation.Horizontal,
					Spacing = 12,
					Children = { statusIcon, text }
				}
			};

			// Resource bindings rather than looked-up brushes, so a toast on screen follows a switch
			// between the light and the dark variant.
			border[!Border.BackgroundProperty] = new DynamicResourceExtension("ToastBackground");
			border[!Border.BorderBrushProperty] = new DynamicResourceExtension("CardBorder");
			statusIcon[!MaterialIcon.ForegroundProperty] = new DynamicResourceExtension(statusBrushKey);
			text[!TextBlock.ForegroundProperty] = new DynamicResourceExtension("TextPrimary");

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
