using System.Text.RegularExpressions;
using System.Xml.Linq;
using Avalonia.Styling;
using FluentAssertions;

namespace WorkTracker.Avalonia.Tests.Smoke;

public partial class DesignTokensSmokeTests
{
	private static readonly XNamespace Xaml = "http://schemas.microsoft.com/winfx/2006/xaml";

	[GeneratedRegex(@"\{DynamicResource\s+(\w+)\s*\}")]
	private static partial Regex DynamicResourceUse();

	// Code that binds a resource by a key written in place
	[GeneratedRegex(@"DynamicResourceExtension\(""(\w+)""\)")]
	private static partial Regex DynamicResourceUseInCode();

	// Goes by the source folder, because compiled XAML doesn't show up among the assets at runtime.
	internal static string AvaloniaProjectDirectory()
	{
		var root = new DirectoryInfo(AppContext.BaseDirectory);
		while (!File.Exists(Path.Combine(root.FullName, "WorkTracker.slnx")))
		{
			root = root.Parent!;
		}

		return Path.Combine(root.FullName, "src", "WorkTracker.Avalonia");
	}

	private static string TokensFile(string platform) =>
		Path.Combine(AvaloniaProjectDirectory(), "Resources", "Platforms", platform, "Tokens.axaml");

	private static IEnumerable<string> KeysIn(IEnumerable<XElement> elements) =>
		elements.Select(e => (string?)e.Attribute(Xaml + "Key")).OfType<string>();

	private static bool IsVariantDictionary(XElement element) =>
		element.Name.LocalName == "ResourceDictionary" && (string?)element.Attribute(Xaml + "Key") is "Light" or "Dark";

	private static IEnumerable<XElement> VariantDictionaries(XDocument tokens) =>
		tokens.Root!.Descendants().Where(IsVariantDictionary);

	private static IEnumerable<string> SharedKeys(XDocument tokens) =>
		KeysIn(tokens.Root!.Elements().Where(e => e.Name.LocalName != "ResourceDictionary.ThemeDictionaries"));

	private static IEnumerable<string> AllKeys(XDocument tokens) =>
		SharedKeys(tokens).Concat(VariantDictionaries(tokens).SelectMany(d => KeysIn(d.Elements()))).Distinct();

	[Fact]
	public void Tokens_WindowsAndMacOS_DefineTheSameKeys()
	{
		var windows = AllKeys(XDocument.Load(TokensFile("Windows")));
		var macOS = AllKeys(XDocument.Load(TokensFile("MacOS")));

		windows.Should().NotBeEmpty();
		macOS.Should().BeEquivalentTo(windows, "a view that works on one platform look has to work on the other");
	}

	[Theory]
	[InlineData("Windows")]
	[InlineData("MacOS")]
	public void Tokens_LightAndDark_DefineTheSameKeys(string platform)
	{
		var tokens = XDocument.Load(TokensFile(platform));
		var variants = VariantDictionaries(tokens).ToDictionary(d => (string)d.Attribute(Xaml + "Key")!, d => KeysIn(d.Elements()).ToList());

		variants.Keys.Should().BeEquivalentTo(["Light", "Dark"]);
		variants["Dark"].Should().BeEquivalentTo(variants["Light"]);
		variants["Light"].Should().OnlyHaveUniqueItems();
	}

	[Theory]
	[InlineData("Windows")]
	[InlineData("MacOS")]
	public void Tokens_ColorsAreOnlyDefinedPerVariant(string platform)
	{
		var tokens = XDocument.Load(TokensFile(platform));

		SharedKeys(tokens).Intersect(VariantDictionaries(tokens).SelectMany(d => KeysIn(d.Elements())))
			.Should().BeEmpty("a key defined both per variant and for both would make the variant one unreachable");
	}

	/// <summary>
	/// Under a dialog inside the window WinUI lays its smoke, black at 30 % in both variants; a
	/// macOS sheet does not dim the window at all, its layer only takes the input.
	/// </summary>
	[Theory]
	[InlineData("Windows", "#4D000000")]
	[InlineData("MacOS", "Transparent")]
	public void Tokens_DialogSmoke_IsThePlatformsOwn(string platform, string expected)
	{
		var tokens = XDocument.Load(TokensFile(platform));

		var smokes = VariantDictionaries(tokens)
			.SelectMany(d => d.Elements())
			.Where(e => (string?)e.Attribute(Xaml + "Key") is "DialogSmoke" or "WideDialogSmoke")
			.Select(e => (string?)e.Attribute("Color"))
			.ToList();

		smokes.Should().HaveCount(4).And.AllBe(expected);
	}

	/// <summary>
	/// A key a view uses but nothing defines resolves to nothing at runtime, silently: the property
	/// just keeps its default. This finds those at build-test time, in both variants.
	/// </summary>
	[Fact]
	public Task EveryDynamicResourceKeyInTheViewsAndTheCode_ResolvesInBothVariants() => UiThread.Dispatch(() =>
	{
		var sourceFiles = new[] { "*.axaml", "*.cs" }
			.SelectMany(pattern => Directory.EnumerateFiles(AvaloniaProjectDirectory(), pattern, SearchOption.AllDirectories))
			.Where(path => !path.Split(Path.DirectorySeparatorChar).Any(part => part is "obj" or "bin"))
			.ToList();
		sourceFiles.Should().Contain(path => path.EndsWith(".axaml")).And.Contain(path => path.EndsWith(".cs"));

		var used = sourceFiles
			.SelectMany(path =>
			{
				var uses = path.EndsWith(".cs") ? DynamicResourceUseInCode() : DynamicResourceUse();
				return uses.Matches(File.ReadAllText(path)).Select(m => (File: Path.GetFileName(path), Key: m.Groups[1].Value));
			})
			.Distinct()
			.ToList();
		used.Should().Contain(use => use.File.EndsWith(".axaml"));

		var app = global::Avalonia.Application.Current!;
		var unresolved = new List<string>();
		foreach (var variant in new[] { ThemeVariant.Light, ThemeVariant.Dark })
		{
			foreach (var (file, key) in used)
			{
				if (!app.TryGetResource(key, variant, out _))
				{
					unresolved.Add($"{key} ({file}, {variant})");
				}
			}
		}

		unresolved.Should().BeEmpty("every DynamicResource key must come from the tokens, from the accent or from Fluent");
	});
}
