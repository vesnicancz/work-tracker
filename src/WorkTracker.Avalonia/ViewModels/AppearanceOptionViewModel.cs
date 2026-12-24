using CommunityToolkit.Mvvm.ComponentModel;
using WorkTracker.Avalonia.Services;

namespace WorkTracker.Avalonia.ViewModels;

/// <summary>
/// One entry in the appearance mode or accent color dropdown: the value that gets persisted, plus
/// its translated label.
/// </summary>
public sealed class AppearanceOptionViewModel : ObservableObject
{
	private readonly ILocalizationService _localization;
	private readonly string _resourceKey;

	public AppearanceOptionViewModel(string value, string resourceKey, ILocalizationService localization)
	{
		Value = value;
		_resourceKey = resourceKey;
		_localization = localization;
	}

	/// <summary>Value persisted in settings.json.</summary>
	public string Value { get; }

	// Computed on every get rather than captured, so it follows a live language switch.
	public string DisplayName => _localization[_resourceKey];

	/// <summary>Called after a language switch so the label repaints.</summary>
	public void RefreshDisplayName() => OnPropertyChanged(nameof(DisplayName));
}
