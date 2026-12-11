using WorkTracker.Plugin.Abstractions;

namespace WorkTracker.Avalonia.ViewModels;

/// <summary>
/// The group a plugin is listed under in Settings, in the order of the groups.
/// </summary>
public enum PluginKind
{
	WorklogUpload,
	WorkSuggestion,
	ControlAndIndication
}

public static class PluginKinds
{
	/// <summary>
	/// The kind follows from the interface the plugin implements. A plugin that implements more
	/// than one is listed once, under the first of them in the order of the groups.
	/// </summary>
	public static PluginKind Of(IPluginDescriptor plugin) => plugin switch
	{
		IWorklogUploadPlugin => PluginKind.WorklogUpload,
		IWorkSuggestionPlugin => PluginKind.WorkSuggestion,
		_ => PluginKind.ControlAndIndication
	};
}
