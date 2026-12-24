namespace WorkTracker.Application.Plugins;

/// <summary>
/// A plugin that wasn't loaded, because it was built for another major version of the plugin contract.
/// </summary>
/// <param name="Name">The name its package is downloaded under. The plugin's own name isn't known without running it.</param>
/// <param name="NeedsNewerApplication">True when the application is the older of the two, false when the plugin is.</param>
public sealed record IncompatiblePlugin(string Name, bool NeedsNewerApplication);
