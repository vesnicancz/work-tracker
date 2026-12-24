using Avalonia.Data;
using Avalonia.Data.Converters;
using Avalonia.Markup.Xaml;
using WorkTracker.Avalonia.Services;

namespace WorkTracker.Avalonia.Markup;

/// <summary>
/// Markup extension for localized strings in AXAML.
/// Usage: Text="{markup:Localize AppTitle}"
/// Binds to LocalizationService indexer so the UI updates when language changes.
/// With <see cref="Shortcut"/> the text ends with the keys of the command, as a tooltip has them:
/// ToolTip.Tip="{markup:Localize NewEntry, Shortcut=NewEntry}" gives "New entry (Ctrl+N)".
/// </summary>
public class LocalizeExtension : MarkupExtension
{
	public LocalizeExtension()
	{
	}

	public LocalizeExtension(string key)
	{
		Key = key;
	}

	public string? Key { get; set; }

	public AppShortcut? Shortcut { get; set; }

	public override object ProvideValue(IServiceProvider serviceProvider)
	{
		if (string.IsNullOrEmpty(Key))
		{
			return "[No Key]";
		}

		// Create a binding to the LocalizationService indexer
		var binding = new Binding($"[{Key}]")
		{
			Source = LocalizationService.Instance,
			Mode = BindingMode.OneWay
		};

		if (Shortcut is { } shortcut)
		{
			var keys = AppShortcuts.Format(shortcut, PlatformDesign.Current);
			binding.Converter = new FuncValueConverter<string?, string>(text => $"{text} ({keys})");
		}

		return binding;
	}
}
