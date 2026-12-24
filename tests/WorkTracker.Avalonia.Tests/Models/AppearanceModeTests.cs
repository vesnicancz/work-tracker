using System.Text.Json;
using FluentAssertions;
using WorkTracker.Avalonia.Models;

namespace WorkTracker.Avalonia.Tests.Models;

public class AppearanceModeTests
{
	private static string Read(string json)
	{
		using var doc = JsonDocument.Parse(json);
		return AppearanceMode.Read(doc.RootElement);
	}

	[Theory]
	[InlineData("System", "System")]
	[InlineData("Light", "Light")]
	[InlineData("Dark", "Dark")]
	[InlineData("Sepia", "System")]
	[InlineData("dark", "System")]
	[InlineData("", "System")]
	[InlineData(null, "System")]
	public void Normalize_KeepsKnownModes_AndTreatsEverythingElseAsSystem(string? mode, string expected)
	{
		AppearanceMode.Normalize(mode).Should().Be(expected);
	}

	[Fact]
	public void Read_NewKeyWins_OverTheLegacyOnes()
	{
		Read("""{"Appearance":"Light","Theme":"Abyss","FollowSystemTheme":true}""").Should().Be(AppearanceMode.Light);
	}

	[Fact]
	public void Read_NonStringAppearance_IsSystem_AndIgnoresTheLegacyKeys()
	{
		Read("""{"Appearance":5,"Theme":"Abyss"}""").Should().Be(AppearanceMode.System);
	}

	[Fact]
	public void Read_UnknownAppearance_IsSystem()
	{
		Read("""{"Appearance":"Sepia"}""").Should().Be(AppearanceMode.System);
	}

	[Fact]
	public void Read_FollowSystemTheme_IsSystem_WhateverTheThemeWas()
	{
		Read("""{"Theme":"Abyss","FollowSystemTheme":true,"LightTheme":"Coral","DarkTheme":"Eclipse"}""").Should().Be(AppearanceMode.System);
	}

	[Theory]
	[InlineData("Cobalt")]
	[InlineData("Coral")]
	[InlineData("Light")]
	[InlineData("Modern Blue")]
	[InlineData("Sandstone")]
	public void Read_LegacyLightTheme_IsLight(string theme)
	{
		Read($$"""{"Theme":"{{theme}}","FollowSystemTheme":false}""").Should().Be(AppearanceMode.Light);
	}

	[Theory]
	[InlineData("Dark")]
	[InlineData("Abyss")]
	[InlineData("Synthwave")]
	public void Read_LegacyDarkTheme_IsDark(string theme)
	{
		Read($$"""{"Theme":"{{theme}}"}""").Should().Be(AppearanceMode.Dark);
	}

	[Fact]
	public void Read_UnknownLegacyTheme_IsDark()
	{
		Read("""{"Theme":"Removed long ago"}""").Should().Be(AppearanceMode.Dark);
	}

	[Fact]
	public void Read_EmptyObject_IsSystem()
	{
		Read("{}").Should().Be(AppearanceMode.System);
	}
}
