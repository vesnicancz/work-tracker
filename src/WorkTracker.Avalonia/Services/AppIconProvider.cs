using Avalonia.Controls;
using Avalonia.Media.Imaging;

namespace WorkTracker.Avalonia.Services;

public static class AppIconProvider
{
	private const string AppIconResource = "app-ico.ico";
	private const string AppImageResource = "app-ico.png";
	private const string MacOSAppImageResource = "app-ico-macos.png";
	private const string TrayInactiveIconResource = "app-ico-inactive.ico";
	private const string TrayActiveIconResource = "app-ico-active.ico";
	private const string TrayInactiveTemplateResource = "tray-inactive-template.png";
	private const string TrayActiveTemplateResource = "tray-active-template.png";
	private const string TrayActiveDotResource = "tray-active-dot.png";

	private static WindowIcon? _appIcon;
	private static Bitmap? _appImage;
	private static WindowIcon? _trayInactiveIcon;
	private static WindowIcon? _trayActiveIcon;

	public static WindowIcon? GetIcon()
	{
		return _appIcon ??= LoadIcon(AppIconResource);
	}

	/// <summary>
	/// The application icon as a picture, for a page that shows it larger than a window icon. Decoded
	/// at a size that stays sharp on a high-density display. On macOS it is the icon of the Dock, on
	/// its plate.
	/// </summary>
	public static Bitmap? AppImage =>
		_appImage ??= LoadBitmap(OperatingSystem.IsMacOS() ? MacOSAppImageResource : AppImageResource, 256);

	/// <summary>
	/// The icon in the notification area on Windows and Linux.
	/// </summary>
	public static WindowIcon? GetTrayIcon(bool isActive)
	{
		if (isActive)
		{
			return _trayActiveIcon ??= LoadIcon(TrayActiveIconResource);
		}

		return _trayInactiveIcon ??= LoadIcon(TrayInactiveIconResource);
	}

	/// <summary>
	/// The PNG of the item in the macOS menu bar. It is a template image: only its shape counts, the
	/// system tints it to match the menu bar.
	/// </summary>
	public static byte[]? GetTrayTemplatePng(bool isActive)
	{
		return ReadResource(isActive ? TrayActiveTemplateResource : TrayInactiveTemplateResource)?.ToArray();
	}

	/// <summary>
	/// The PNG of the dot that marks running work in the macOS menu bar, as large as the template
	/// image and with the dot where the template has it. Unlike the template it keeps its color.
	/// </summary>
	public static byte[]? GetTrayDotPng()
	{
		return ReadResource(TrayActiveDotResource)?.ToArray();
	}

	private static WindowIcon? LoadIcon(string resourceName)
	{
		try
		{
			var memoryStream = ReadResource(resourceName);
			return memoryStream == null ? null : new WindowIcon(memoryStream);
		}
		catch
		{
			return null;
		}
	}

	private static Bitmap? LoadBitmap(string resourceName, int width)
	{
		try
		{
			using var memoryStream = ReadResource(resourceName);
			return memoryStream == null ? null : Bitmap.DecodeToWidth(memoryStream, width, BitmapInterpolationMode.HighQuality);
		}
		catch
		{
			return null;
		}
	}

	/// <summary>
	/// Copied to a MemoryStream so the manifest resource stream can be disposed.
	/// </summary>
	private static MemoryStream? ReadResource(string resourceName)
	{
		using var resourceStream = typeof(AppIconProvider).Assembly.GetManifestResourceStream(resourceName);
		if (resourceStream == null)
		{
			return null;
		}

		var memoryStream = new MemoryStream();
		resourceStream.CopyTo(memoryStream);
		memoryStream.Position = 0;
		return memoryStream;
	}
}
