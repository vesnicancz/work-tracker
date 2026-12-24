using WorkTracker.Avalonia.Models;
using WorkTracker.Avalonia.Services;

namespace WorkTracker.Avalonia.ViewModels;

/// <summary>
/// Appearance mode, accent color and language in the Settings window. All apply as soon as they are
/// picked; <see cref="SettingsViewModel"/> stores them.
/// </summary>
public class AppearanceSettingsViewModel : ViewModelBase
{
	private readonly ILocalizationService _localization;
	private readonly IAppearanceService _appearanceService;
	private AppearanceOptionViewModel _selectedMode;
	private AppearanceOptionViewModel _selectedAccentColor;
	private LanguageOptionViewModel _selectedLanguage;

	public AppearanceSettingsViewModel(ApplicationSettings settings, ILocalizationService localization, IAppearanceService appearanceService)
	{
		_localization = localization;
		_appearanceService = appearanceService;

		var mode = AppearanceMode.Normalize(settings.Appearance);
		AvailableModes = [.. AppearanceMode.All.Select(mode => new AppearanceOptionViewModel(mode, "AppearanceMode" + mode, localization))];
		_selectedMode = AvailableModes.First(option => option.Value == mode);

		var accentColor = AccentColorCatalog.Normalize(settings.AccentColor);
		AvailableAccentColors = [.. AccentColorCatalog.AllNames.Select(name => new AppearanceOptionViewModel(name, "AccentColor" + name, localization))];
		_selectedAccentColor = AvailableAccentColors.First(option => option.Value == accentColor);

		var language = LanguageCatalog.Normalize(settings.Language);
		AvailableLanguages =
		[
			new LanguageOptionViewModel(LanguageCatalog.SystemLanguage, localization, "LanguageSystem"),
			.. LanguageCatalog.SupportedLanguages.Select(code => new LanguageOptionViewModel(code, localization))
		];
		_selectedLanguage = AvailableLanguages.First(option => option.Code == language);
	}

	public IReadOnlyList<AppearanceOptionViewModel> AvailableModes { get; }

	public AppearanceOptionViewModel SelectedMode
	{
		get => _selectedMode;
		set
		{
			if (value is not null && SetProperty(ref _selectedMode, value))
			{
				ApplyAppearance();
			}
		}
	}

	public IReadOnlyList<AppearanceOptionViewModel> AvailableAccentColors { get; }

	public AppearanceOptionViewModel SelectedAccentColor
	{
		get => _selectedAccentColor;
		set
		{
			if (value is not null && SetProperty(ref _selectedAccentColor, value))
			{
				ApplyAppearance();
			}
		}
	}

	public IReadOnlyList<LanguageOptionViewModel> AvailableLanguages { get; }

	public LanguageOptionViewModel SelectedLanguage
	{
		get => _selectedLanguage;
		set
		{
			if (value is not null && SetProperty(ref _selectedLanguage, value))
			{
				ApplyLanguage(value.Code);
			}
		}
	}

	/// <summary>
	/// Switches the UI language immediately, like the appearance.
	/// </summary>
	private void ApplyLanguage(string languageCode)
	{
		_localization.ApplyLanguage(languageCode);

		// The service repaints XAML {markup:Localize} bindings; this refreshes what is computed from
		// resources outside of them. The "everything changed" signal also tells SettingsViewModel.
		foreach (var option in AvailableLanguages)
		{
			option.RefreshDisplayName();
		}

		foreach (var option in AvailableModes.Concat(AvailableAccentColors))
		{
			option.RefreshDisplayName();
		}

		OnPropertyChanged(string.Empty);
	}

	private void ApplyAppearance()
	{
		_appearanceService.Apply(_selectedMode.Value, _selectedAccentColor.Value);
	}
}
