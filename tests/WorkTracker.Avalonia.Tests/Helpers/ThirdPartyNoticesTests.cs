using System.Text.Json;
using FluentAssertions;
using WorkTracker.Avalonia.Helpers;

namespace WorkTracker.Avalonia.Tests.Helpers;

/// <summary>
/// The list of third-party components is kept by hand. These tests compare it with the packages
/// the application and the released plugins restore, so a new or updated package is not missed.
/// </summary>
public class ThirdPartyNoticesTests
{
	/// <summary>
	/// What a release ships: the application and every plugin but FileDump, which is for development.
	/// </summary>
	private static readonly string[] ShippedProjects =
	[
		"src/WorkTracker.Avalonia",
		"plugins/WorkTracker.Plugin.Atlassian",
		"plugins/WorkTracker.Plugin.GoranG3",
		"plugins/WorkTracker.Plugin.Luxafor",
		"plugins/WorkTracker.Plugin.Mcp",
		"plugins/WorkTracker.Plugin.Office365Calendar",
		"plugins/WorkTracker.Plugin.StreamDeck",
	];

	private static readonly Lazy<IReadOnlyDictionary<string, IReadOnlyList<Version>>> Shipped = new(ShippedPackages);

	[Fact]
	public void EveryShippedPackage_IsListed()
	{
		var listed = ThirdPartyNotices.Components.SelectMany(component => component.Packages);

		Shipped.Value.Keys.Should().BeSubsetOf(listed, "a package the application or a plugin ships needs its license in Resources/Licenses/third-party.json");
	}

	[Fact]
	public void EveryListedPackage_IsShipped()
	{
		var listed = ThirdPartyNotices.Components.SelectMany(component => component.Packages).ToList();

		listed.Should().OnlyHaveUniqueItems();
		listed.Should().BeSubsetOf(Shipped.Value.Keys, "a package nothing ships any more is taken off the list");
	}

	[Fact]
	public void TheVersionOfAComponent_IsTheNewestOfItsFirstPackage()
	{
		foreach (var component in ThirdPartyNotices.Components.Where(component => component.Packages.Count > 0))
		{
			var newest = Shipped.Value[component.Packages[0]].Max();

			component.Version.Should().Be(newest!.ToString(), $"{component.Name} ships {component.Packages[0]} {newest}");
		}
	}

	[Fact]
	public void EveryComponent_HasItsLicenseText()
	{
		ThirdPartyNotices.Components.Should().NotBeEmpty();
		foreach (var component in ThirdPartyNotices.Components)
		{
			ThirdPartyNotices.FullText(component).Should().NotBeNullOrWhiteSpace(component.Name);
		}
	}

	[Fact]
	public void FullText_PutsTheCopyrightAboveTheLicense()
	{
		var component = new ThirdPartyComponent("Example", "1.0.0", "MIT", new Uri("https://example.com"),
			"Copyright (c) Example", "MIT.txt", null, []);

		var text = ThirdPartyNotices.FullText(component);

		text.Should().StartWith("Copyright (c) Example\n\nPermission is hereby granted");
	}

	[Fact]
	public void TheComponents_AreInTheOrderOfTheirNames()
	{
		ThirdPartyNotices.Components.Select(component => component.Name)
			.Should().BeInAscendingOrder(StringComparer.OrdinalIgnoreCase);
	}

	/// <summary>
	/// The packages that put an assembly, a native library or resources in the published output, by
	/// name, with every version some project restores. Packages that only compile, as analyzers, ship
	/// nothing, and neither does a private reference (<c>PrivateAssets="all"</c>, as EF Core Design for
	/// the migration tools) with what only it depends on: publishing leaves them out.
	/// </summary>
	private static IReadOnlyDictionary<string, IReadOnlyList<Version>> ShippedPackages()
	{
		var root = FindRepositoryRoot();
		var packages = new Dictionary<string, List<Version>>(StringComparer.OrdinalIgnoreCase);
		foreach (var project in ShippedProjects)
		{
			var assets = Path.Combine(root, project, "obj", "project.assets.json");
			File.Exists(assets).Should().BeTrue($"{project} is restored by a build of the solution");

			using var document = JsonDocument.Parse(File.ReadAllText(assets));
			var frameworks = document.RootElement.GetProperty("project").GetProperty("frameworks");
			foreach (var target in document.RootElement.GetProperty("targets").EnumerateObject().Where(target => !target.Name.Contains('/')))
			{
				var entries = target.Value.EnumerateObject().ToDictionary(
					entry => entry.Name.Split('/')[0], entry => (Key: entry.Name, entry.Value), StringComparer.OrdinalIgnoreCase);
				foreach (var name in Published(entries, PublishedReferences(frameworks, target.Name, entries)))
				{
					var (key, package) = entries[name];
					if (package.GetProperty("type").GetString() != "package" || !Ships(package))
					{
						continue;
					}

					var versions = packages.TryGetValue(name, out var list) ? list : packages[name] = [];
					versions.Add(Version.Parse(key.Split('/')[1]));
				}
			}
		}

		return packages.ToDictionary(pair => pair.Key, pair => (IReadOnlyList<Version>)pair.Value, StringComparer.OrdinalIgnoreCase);
	}

	/// <summary>
	/// What the project publishes directly: its package references but the private ones, and the
	/// projects it references.
	/// </summary>
	private static IEnumerable<string> PublishedReferences(
		JsonElement frameworks, string target, IReadOnlyDictionary<string, (string Key, JsonElement Value)> entries)
	{
		var references = frameworks.GetProperty(target).TryGetProperty("dependencies", out var dependencies)
			? dependencies.EnumerateObject()
				.Where(dependency => !(dependency.Value.TryGetProperty("suppressParent", out var suppress)
					&& suppress.GetString()!.Equals("All", StringComparison.OrdinalIgnoreCase)))
				.Select(dependency => dependency.Name)
			: [];

		return references.Concat(entries.Where(entry => entry.Value.Value.GetProperty("type").GetString() == "project").Select(entry => entry.Key));
	}

	/// <summary>
	/// The references and everything they depend on.
	/// </summary>
	private static HashSet<string> Published(IReadOnlyDictionary<string, (string Key, JsonElement Value)> entries, IEnumerable<string> references)
	{
		var published = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		var pending = new Stack<string>(references);
		while (pending.TryPop(out var name))
		{
			if (!entries.TryGetValue(name, out var entry) || !published.Add(name))
			{
				continue;
			}

			if (entry.Value.TryGetProperty("dependencies", out var dependencies))
			{
				foreach (var dependency in dependencies.EnumerateObject())
				{
					pending.Push(dependency.Name);
				}
			}
		}

		return published;
	}

	private static bool Ships(JsonElement package) =>
		new[] { "runtime", "native", "runtimeTargets", "resource" }.Any(kind =>
			package.TryGetProperty(kind, out var assets)
			&& assets.EnumerateObject().Any(asset => !asset.Name.EndsWith("_._", StringComparison.Ordinal)));

	private static string FindRepositoryRoot()
	{
		var directory = new DirectoryInfo(AppContext.BaseDirectory);
		while (directory != null && !File.Exists(Path.Combine(directory.FullName, "WorkTracker.slnx")))
		{
			directory = directory.Parent;
		}

		return directory?.FullName ?? throw new InvalidOperationException("WorkTracker.slnx not found above the test output");
	}
}
