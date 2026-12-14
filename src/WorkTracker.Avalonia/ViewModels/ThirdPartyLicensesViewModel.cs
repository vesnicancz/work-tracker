using WorkTracker.Avalonia.Helpers;
using WorkTracker.Avalonia.Services;

namespace WorkTracker.Avalonia.ViewModels;

/// <summary>
/// The list of third-party components and their licenses, opened from the About page.
/// </summary>
public class ThirdPartyLicensesViewModel(ILocalizationService localization) : ViewModelBase
{
	public IReadOnlyList<ThirdPartyLicenseViewModel> Components { get; } =
		ThirdPartyNotices.Components.Select(component => new ThirdPartyLicenseViewModel(component, localization)).ToList();
}

/// <summary>
/// One component: its name, version and license, and when opened its packages and the whole text.
/// </summary>
public class ThirdPartyLicenseViewModel(ThirdPartyComponent component, ILocalizationService localization) : ViewModelBase
{
	private string? _text;

	public string Name => component.Name;

	public string? Version => component.Version;

	public string License => component.License;

	public Uri Url => component.Url;

	/// <summary>
	/// The packages it is made of, null for a component that is no package.
	/// </summary>
	public string? PackagesText => component.Packages.Count == 0
		? null
		: localization.GetFormattedString("LicensePackages", string.Join(", ", component.Packages));

	/// <summary>
	/// Read from the resources the first time it is shown.
	/// </summary>
	public string Text => _text ??= ThirdPartyNotices.FullText(component);
}
