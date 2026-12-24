using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Runtime.Loader;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using WorkTracker.Plugin.Abstractions;

namespace WorkTracker.Infrastructure.Plugins;

internal sealed class PluginLoader(IServiceProvider pluginServiceProvider, ILogger<PluginLoader> logger)
{
	public const string AssemblyPrefix = "WorkTracker.Plugin.";

	/// <summary>
	/// The plugin contract the application runs on. Every plugin gets this one, whatever it was built against.
	/// </summary>
	public static AssemblyName Contract { get; } = typeof(IPlugin).Assembly.GetName();

	/// <summary>
	/// Reads which version of the plugin contract an assembly was built against, or null when it doesn't
	/// refer to it. Only the metadata is read: nothing gets loaded, so no code of the plugin can run.
	/// </summary>
	public static Version? ReadContractVersion(string assemblyPath)
	{
		using var assembly = new PEReader(File.OpenRead(assemblyPath));
		var metadata = assembly.GetMetadataReader();

		foreach (var handle in metadata.AssemblyReferences)
		{
			var reference = metadata.GetAssemblyReference(handle);
			if (metadata.StringComparer.Equals(reference.Name, Contract.Name!))
			{
				return reference.Version;
			}
		}

		return null;
	}

	public IReadOnlyList<(IPlugin Plugin, AssemblyLoadContext Context)> LoadFromFile(string assemblyPath)
	{
		var results = new List<(IPlugin Plugin, AssemblyLoadContext Context)>();

		var context = new PluginLoadContext(assemblyPath);
		var assembly = context.LoadFromAssemblyName(
			new AssemblyName(Path.GetFileNameWithoutExtension(assemblyPath))
		);

		var pluginTypes = assembly.GetTypes()
			.Where(t => typeof(IPlugin).IsAssignableFrom(t) && !t.IsInterface && !t.IsAbstract)
			.ToList();

		if (pluginTypes.Count == 0)
		{
			logger.LogWarning("No plugin types found in {Assembly}", assemblyPath);
			context.Unload();
			return results;
		}

		foreach (var pluginType in pluginTypes)
		{
			try
			{
				var plugin = ActivatorUtilities.CreateInstance(pluginServiceProvider, pluginType) as IPlugin;
				if (plugin == null)
				{
					logger.LogWarning("Failed to create instance of {Type}", pluginType.FullName);
					continue;
				}

				results.Add((plugin, context));
			}
			catch (Exception ex)
			{
				logger.LogError(ex, "Failed to instantiate plugin type {Type}", pluginType.FullName);
			}
		}

		if (results.Count == 0)
		{
			context.Unload();
		}

		return results;
	}

	public T LoadEmbedded<T>() where T : class, IPlugin
	{
		return ActivatorUtilities.CreateInstance<T>(pluginServiceProvider);
	}

	public IPlugin CreateInstance(Type pluginType)
	{
		return (IPlugin)ActivatorUtilities.CreateInstance(pluginServiceProvider, pluginType);
	}

	public IReadOnlyList<string> DiscoverPluginFiles(IEnumerable<string> directories)
	{
		var results = new List<string>();

		foreach (var directory in directories)
		{
			var pluginFiles = Directory.GetFiles(directory, AssemblyPrefix + "*.dll", SearchOption.AllDirectories)
				.Where(f => !Path.GetFileName(f).Equals("WorkTracker.Plugin.Abstractions.dll", StringComparison.OrdinalIgnoreCase));
			results.AddRange(pluginFiles);
		}

		return results;
	}
}
