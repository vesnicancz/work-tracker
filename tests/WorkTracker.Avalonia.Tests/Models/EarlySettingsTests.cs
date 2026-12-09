using FluentAssertions;
using WorkTracker.Avalonia.Models;

namespace WorkTracker.Avalonia.Tests.Models;

public sealed class EarlySettingsTests : IDisposable
{
	private readonly string _path = Path.Combine(Path.GetTempPath(), $"early-settings-{Guid.NewGuid():N}.json");

	public void Dispose()
	{
		File.Delete(_path);
	}

	private EarlySettings ReadFrom(string json)
	{
		File.WriteAllText(_path, json);
		return EarlySettings.Read(_path);
	}

	[Fact]
	public void MissingFile_GivesDefaults()
	{
		var settings = EarlySettings.Read(_path);

		settings.Appearance.Should().Be(AppearanceMode.System);
		settings.AccentColor.Should().Be(AccentColorCatalog.System);
		settings.StartMinimized.Should().BeFalse();
		settings.Language.Should().Be(LanguageCatalog.SystemLanguage);
	}

	[Fact]
	public void BrokenFile_GivesDefaults()
	{
		ReadFrom("{ not json").Appearance.Should().Be(AppearanceMode.System);
	}

	[Fact]
	public void ReadsWhatIsThere()
	{
		var settings = ReadFrom("""{"Appearance":"Dark","AccentColor":"Purple","StartMinimized":true,"Language":"cs"}""");

		settings.Should().Be(new EarlySettings(AppearanceMode.Dark, "Purple", true, "cs"));
	}

	[Fact]
	public void UnknownAccentColor_FallsBackToSystem()
	{
		ReadFrom("""{"AccentColor":"Chartreuse"}""").AccentColor.Should().Be(AccentColorCatalog.System);
	}

	[Fact]
	public void OldFileWithATheme_ReadsItsBrightness()
	{
		ReadFrom("""{"Theme":"Abyss","StartMinimized":true}""").Appearance.Should().Be(AppearanceMode.Dark);
		ReadFrom("""{"Theme":"Sandstone"}""").Appearance.Should().Be(AppearanceMode.Light);
	}

	[Fact]
	public void LanguageOfTheWrongType_KeepsTheAppearance()
	{
		var settings = ReadFrom("""{"Appearance":"Dark","Language":5}""");

		settings.Appearance.Should().Be(AppearanceMode.Dark);
		settings.Language.Should().Be(LanguageCatalog.SystemLanguage);
	}
}
