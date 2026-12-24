using WorkTracker.Plugin.Abstractions;

namespace WorkTracker.Avalonia.ViewModels;

/// <summary>
/// A row of a plugin's connection details: what it is, the value as shown, and how its copy went.
/// </summary>
public sealed class ConnectionDetailViewModel
{
	public ConnectionDetailViewModel(PluginConnectionDetail detail)
	{
		Detail = detail;
	}

	public PluginConnectionDetail Detail { get; }

	public string Label => Detail.Label;

	/// <summary>
	/// A secret is only copied, never shown.
	/// </summary>
	public string DisplayValue => Detail.IsSecret ? ConfigurationFieldViewModel.SecretMask : Detail.Value;

	public bool IsSecret => Detail.IsSecret;

	public CopyFeedback Copy { get; } = new();
}
