using System.Buffers.Binary;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using System.Reflection.PortableExecutable;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using WorkTracker.Application.Plugins;
using WorkTracker.Infrastructure.Plugins;
using WorkTracker.Plugin.Abstractions;

namespace WorkTracker.Infrastructure.Tests.Plugins;

/// <summary>
/// Plugins built for another major version of the plugin contract. They are copies of a real plugin
/// (WorkTracker.Plugin.Luxafor) with only the version in the reference changed, so nothing but the check
/// keeps them from loading.
/// </summary>
public sealed class PluginCompatibilityTests : IAsyncDisposable
{
	private const string PluginFileName = "WorkTracker.Plugin.Luxafor.dll";
	private const string PluginId = "luxafor.status-indicator";

	private static readonly int CurrentMajor = typeof(IPlugin).Assembly.GetName().Version!.Major;

	private readonly string _tempDir = Directory.CreateTempSubdirectory("wt_test_").FullName;
	private readonly PluginManager _pluginManager = new(NullLoggerFactory.Instance, Mock.Of<IHttpClientFactory>());

	public async ValueTask DisposeAsync()
	{
		await _pluginManager.DisposeAsync();

		// The file of a loaded plugin stays locked until its context is garbage collected
		for (var attempt = 0; attempt < 5 && Directory.Exists(_tempDir); attempt++)
		{
			try
			{
				Directory.Delete(_tempDir, recursive: true);
			}
			catch (Exception ex) when (ex is UnauthorizedAccessException or IOException)
			{
				GC.Collect();
				GC.WaitForPendingFinalizers();
			}
		}
	}

	private void CopyPlugin(string directory, int contractMajor)
	{
		var content = File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, PluginFileName));
		using (var assembly = new PEReader(new MemoryStream(content)))
		{
			var metadata = assembly.GetMetadataReader();
			var reference = metadata.AssemblyReferences.Single(handle =>
				metadata.GetString(metadata.GetAssemblyReference(handle).Name) == "WorkTracker.Plugin.Abstractions");

			// A row of the table begins with the major version
			var offset = assembly.PEHeaders.MetadataStartOffset
				+ metadata.GetTableMetadataOffset(TableIndex.AssemblyRef)
				+ (MetadataTokens.GetRowNumber(reference) - 1) * metadata.GetTableRowSize(TableIndex.AssemblyRef);
			BinaryPrimitives.WriteUInt16LittleEndian(content.AsSpan(offset), (ushort)contractMajor);
		}

		var target = Path.Combine(_tempDir, directory);
		Directory.CreateDirectory(target);
		File.WriteAllBytes(Path.Combine(target, PluginFileName), content);
	}

	private async Task<int> DiscoverAsync()
	{
		_pluginManager.AddPluginDirectory(_tempDir);
		return await _pluginManager.DiscoverAndLoadPluginsAsync();
	}

	[Fact]
	public async Task Discover_PluginForAnOlderMajorVersion_IsRefusedAndReported()
	{
		Assert.SkipWhen(CurrentMajor == 0, "A build without git tags has version 0, nothing is older");
		CopyPlugin("old", CurrentMajor - 1);

		Assert.Equal(0, await DiscoverAsync());

		Assert.Empty(_pluginManager.LoadedPlugins);
		Assert.Equal([new IncompatiblePlugin("Luxafor", NeedsNewerApplication: false)], _pluginManager.IncompatiblePlugins);
	}

	[Fact]
	public async Task Discover_PluginForANewerMajorVersion_IsRefusedAndReported()
	{
		CopyPlugin("new", CurrentMajor + 1);

		Assert.Equal(0, await DiscoverAsync());

		Assert.Empty(_pluginManager.LoadedPlugins);
		Assert.Equal([new IncompatiblePlugin("Luxafor", NeedsNewerApplication: true)], _pluginManager.IncompatiblePlugins);
	}

	[Fact]
	public async Task Discover_PluginForTheSameMajorVersion_IsLoaded()
	{
		CopyPlugin("current", CurrentMajor);

		Assert.Equal(1, await DiscoverAsync());

		Assert.Equal(PluginId, Assert.Single(_pluginManager.LoadedPlugins).Key);
		Assert.Empty(_pluginManager.IncompatiblePlugins);
	}

	[Theory]
	[InlineData("a", "b")]
	[InlineData("b", "a")]
	public async Task Discover_OtherVersionLeftBesideTheRightOne_LoadsTheRightOneAndReportsNothing(string wrong, string right)
	{
		CopyPlugin(wrong, CurrentMajor + 1);
		CopyPlugin(right, CurrentMajor);

		Assert.Equal(1, await DiscoverAsync());

		Assert.Single(_pluginManager.LoadedPlugins);
		Assert.Empty(_pluginManager.IncompatiblePlugins);
	}

	[Fact]
	public async Task Startup_EnabledPluginForAnotherMajorVersion_IsReportedOnlyAsIncompatible()
	{
		CopyPlugin("new", CurrentMajor + 1);
		await using var services = new ServiceCollection()
			.AddLogging()
			.AddInfrastructure(new ConfigurationBuilder()
				.AddInMemoryCollection(new Dictionary<string, string?> { ["Plugins:Directories:0"] = _tempDir })
				.Build())
			.BuildServiceProvider();

		var result = await PluginStartup.StartAsync(
			services,
			new Dictionary<string, bool> { [PluginId] = true },
			new Dictionary<string, Dictionary<string, string>>(),
			_ => true,
			TestContext.Current.CancellationToken);

		Assert.Equal("Luxafor", Assert.Single(result.Incompatible).Name);
		Assert.Empty(result.Failed);
	}
}
