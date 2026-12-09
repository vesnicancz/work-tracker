namespace WorkTracker.Avalonia.Services;

/// <summary>
/// Applies the appearance mode and the accent color. Deliberately mirrors
/// <see cref="ILocalizationService.ApplyLanguage"/>: the Settings dialog previews through it live
/// and reverts through it when dismissed, so the ViewModel never reaches for the UI framework and
/// the revert stays unit-testable.
/// </summary>
public interface IAppearanceService
{
	/// <param name="mode">One of <see cref="Models.AppearanceMode"/>.</param>
	/// <param name="accentColor">A name from <see cref="Models.AccentColorCatalog"/>.</param>
	void Apply(string mode, string accentColor);
}
