using System.Text.RegularExpressions;
using FluentAssertions;
using WorkTracker.Avalonia.Controls;

namespace WorkTracker.Avalonia.Tests.Smoke;

public partial class IconSmokeTests
{
	// A name written in place, in a view or in code: set on an icon, or handed to the methods
	// that take one. Bindings are left out.
	[GeneratedRegex(@"(?:\bSymbol\s*=\s*|\bRenderMenuIcon\(|\bShowNotification\(message,\s*|\bIconName\s*\?\?\s*)""([^""{]+)""")]
	private static partial Regex SymbolUse();

	[Fact]
	public Task EverySymbol_HasAGeometryInsideTheGrid() => UiThread.Dispatch(() =>
	{
		Icon.Symbols.Should().NotBeEmpty();
		foreach (var symbol in Icon.Symbols)
		{
			Icon.TryGetGeometry(symbol, out var geometry).Should().BeTrue(symbol);
			var bounds = geometry.Bounds;
			(bounds.Width + bounds.Height).Should().BeGreaterThan(0, symbol);
			bounds.Left.Should().BeGreaterThanOrEqualTo(0, symbol);
			bounds.Top.Should().BeGreaterThanOrEqualTo(0, symbol);
			bounds.Right.Should().BeLessThanOrEqualTo(Icon.GridSize, symbol);
			bounds.Bottom.Should().BeLessThanOrEqualTo(Icon.GridSize, symbol);
		}
	});

	[Fact]
	public void EverySymbolUsedInTheViewsAndTheCode_IsInTheRegistry()
	{
		var used = new[] { "*.axaml", "*.cs" }
			.SelectMany(pattern => Directory.EnumerateFiles(DesignTokensSmokeTests.AvaloniaProjectDirectory(), pattern, SearchOption.AllDirectories))
			.Where(path => !path.Split(Path.DirectorySeparatorChar).Any(part => part is "obj" or "bin"))
			.SelectMany(path => SymbolUse().Matches(File.ReadAllText(path)).Select(m => (File: Path.GetFileName(path), Symbol: m.Groups[1].Value)))
			.ToList();
		used.Select(use => use.File).Should().Contain(["MainWindow.axaml", "SettingsWindow.axaml.cs", "TrayIconService.cs", "NotificationService.cs", "WorkSuggestionOrchestrator.cs"]);

		used.Where(use => !Icon.Symbols.Contains(use.Symbol, StringComparer.OrdinalIgnoreCase))
			.Select(use => $"{use.Symbol} ({use.File})")
			.Should().BeEmpty();
	}
}
