using WorkTracker.Avalonia.Models;
using WorkTracker.Avalonia.Services;

namespace WorkTracker.Avalonia.ViewModels;

/// <summary>
/// Appearance mode, accent color and language in the Settings window. All apply as soon as they are
/// picked, and <see cref="RevertPreview"/> puts them back when the dialog is dismissed.
/// </summary>
public class AppearanceSettingsViewModel : ViewModelBase
{
	private readonly ILocalizationService _localization;
	private readonly IAppearanceService _appearanceService;
	private AppearanceOptionViewModel _selectedMode;
	private AppearanceOptionViewModel _selectedAccentColor;
	private LanguageOptionViewModel _selectedLanguage;

	// Snapshot of everything previewed live, taken before the user can touch anything, so every
	// dismissal path can put the application back exactly where it found it.
	private readonly string _initialLanguage;
	private readonly string _initialMode;
	private readonly string _initialAccentColor;

	public AppearanceSettingsViewModel(ApplicationSettings settings, ILocalizationService localization, IAppearanceService appearanceService)
	{
		_localization = localization;
		_appearanceService = appearanceService;

		_initialMode = AppearanceMode.Normalize(settings.Appearance);
		AvailableModes = [.. AppearanceMode.All.Select(mode => new AppearanceOptionViewModel(mode, "AppearanceMode" + mode, localization))];
		_selectedMode = AvailableModes.First(option => option.Value == _initialMode);

		_initialAccentColor = AccentColorCatalog.Normalize(settings.AccentColor);
		AvailableAccentColors = [.. AccentColorCatalog.AllNames.Select(name => new AppearanceOptionViewModel(name, "AccentColor" + name, localization))];
		_selectedAccentColor = AvailableAccentColors.First(option => option.Value == _initialAccentColor);

		_initialLanguage = LanguageCatalog.Normalize(settings.Language);
		AvailableLanguages =
		[
			new LanguageOptionViewModel(LanguageCatalog.SystemLanguage, localization, "LanguageSystem"),
			.. LanguageCatalog.SupportedLanguages.Select(code => new LanguageOptionViewModel(code, localization))
		];
		_selectedLanguage = AvailableLanguages.First(option => option.Code == _initialLanguage);
	}

	public IReadOnlyList<AppearanceOptionViewModel> AvailableModes { get; }

	public AppearanceOptionViewModel SelectedMode
	{
		get => _selectedMode;
		set
		{
			if (value is not null && SetProperty(ref _selectedMode, value))
			{
				ApplyAppearancePreview();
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
				ApplyAppearancePreview();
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
				ApplyLanguagePreview(value.Code);
			}
		}
	}

	/// <summary>
	/// Switches the UI language immediately, mirroring the appearance live preview. Persisted only on
	/// Save; <see cref="RevertPreview"/> undoes it when the dialog is dismissed.
	/// </summary>
	private void ApplyLanguagePreview(string languageCode)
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

	/// <summary>
	/// Undoes every live preview the dialog applied - language and appearance alike - restoring the
	/// state it opened with. Safe to call twice; each revert is a no-op when nothing changed.
	/// </summary>
	public void RevertPreview()
	{
		RevertLanguagePreview();
		RevertAppearancePreview();
	}

	private void RevertLanguagePreview()
	{
		if (SelectedLanguage.Code != _initialLanguage)
		{
			SelectedLanguage = AvailableLanguages.First(option => option.Code == _initialLanguage);
		}
	}

	/// <summary>
	/// Restores both appearance fields at once, then applies them in a single pass - going through
	/// the public setters instead would repaint the app twice on the way back.
	/// </summary>
	private void RevertAppearancePreview()
	{
		if (_selectedMode.Value == _initialMode && _selectedAccentColor.Value == _initialAccentColor)
		{
			return;
		}

		SetProperty(ref _selectedMode, AvailableModes.First(option => option.Value == _initialMode), nameof(SelectedMode));
		SetProperty(ref _selectedAccentColor, AvailableAccentColors.First(option => option.Value == _initialAccentColor), nameof(SelectedAccentColor));

		ApplyAppearancePreview();
	}

	private void ApplyAppearancePreview()
	{
		_appearanceService.Apply(_selectedMode.Value, _selectedAccentColor.Value);
	}
}
