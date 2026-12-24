using WorkTracker.Application.Plugins;
using WorkTracker.Plugin.Abstractions;

namespace WorkTracker.Infrastructure.Plugins;

/// <param name="Failed">The enabled plugins that could not be started.</param>
/// <param name="Incompatible">The plugins that weren't loaded, enabled or not: that isn't known without running them.</param>
public sealed record PluginStartupResult(IReadOnlyList<PluginMetadata> Failed, IReadOnlyList<IncompatiblePlugin> Incompatible);
