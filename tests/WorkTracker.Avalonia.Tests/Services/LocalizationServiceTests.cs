using System.Globalization;
using FluentAssertions;
using WorkTracker.Avalonia.Models;
using WorkTracker.Avalonia.Services;

namespace WorkTracker.Avalonia.Tests.Services;

[Collection("LocalizationTests")]
public class LocalizationServiceTests : IDisposable
{
	private readonly LocalizationService _sut = new(CultureInfo.CurrentUICulture);
	private readonly CultureInfo _originalCulture = CultureInfo.CurrentCulture;
	private readonly CultureInfo _originalUICulture = CultureInfo.CurrentUICulture;
	private readonly LocalizationService? _originalInstance = LocalizationService.Instance;

	public void Dispose()
	{
		CultureInfo.CurrentCulture = _originalCulture;
		CultureInfo.CurrentUICulture = _originalUICulture;
		LocalizationService.SetInstance(_originalInstance ?? new LocalizationService(CultureInfo.CurrentUICulture));
	}

	#region GetString

	[Fact]
	public void GetString_ExistingKey_ReturnsLocalizedValue()
	{
		var result = _sut.GetString("AppTitle");

		result.Should().NotStartWith("[");
		result.Should().NotBeNullOrEmpty();
	}

	[Fact]
	public void GetString_NonExistentKey_ReturnsBracketedKey()
	{
		var result = _sut.GetString("NonExistentKey_12345");

		result.Should().Be("[NonExistentKey_12345]");
	}

	[Fact]
	public void Indexer_ReturnsGetString()
	{
		var viaGetString = _sut.GetString("AppTitle");
		var viaIndexer = _sut["AppTitle"];

		viaIndexer.Should().Be(viaGetString);
	}

	[Fact]
	public void Indexer_NonExistentKey_ReturnsBracketedKey()
	{
		var result = _sut["DoesNotExist_XYZ"];

		result.Should().Be("[DoesNotExist_XYZ]");
	}

	#endregion

	#region GetFormattedString

	[Fact]
	public void GetFormattedString_NonExistentKey_ReturnsBracketedKey()
	{
		var result = _sut.GetFormattedString("NonExistentKey_FMT", "arg1");

		result.Should().Be("[NonExistentKey_FMT]");
	}

	#endregion

	#region Culture switching

	[Fact]
	public void CurrentCulture_Default_MatchesSystemCulture()
	{
		_sut.CurrentCulture.Should().Be(CultureInfo.CurrentUICulture);
	}

	[Fact]
	public void CurrentCulture_Changed_RaisesPropertyChanged()
	{
		var propertyNames = new List<string>();
		_sut.PropertyChanged += (_, e) => propertyNames.Add(e.PropertyName!);

		_sut.CurrentCulture = new CultureInfo("cs");

		propertyNames.Should().Contain(nameof(LocalizationService.CurrentCulture));
	}

	[Fact]
	public void CurrentCulture_ChangedToSameValue_DoesNotRaiseEvent()
	{
		var current = _sut.CurrentCulture;
		var raised = false;
		_sut.PropertyChanged += (_, _) => raised = true;

		_sut.CurrentCulture = current;

		raised.Should().BeFalse();
	}

	[Fact]
	public void CurrentCulture_Changed_RaisesEmptyPropertyChangedForLanguageRefresh()
	{
		var propertyNames = new List<string?>();
		_sut.PropertyChanged += (_, e) => propertyNames.Add(e.PropertyName);

		_sut.CurrentCulture = new CultureInfo("cs");

		// Empty PropertyName signals all bindings to refresh
		propertyNames.Should().Contain(string.Empty);
	}

	[Fact]
	public void CurrentCulture_ChangeToCzech_AffectsTranslations()
	{
		_sut.CurrentCulture = new CultureInfo("cs");
		var czech = _sut.GetString("AppTitle");

		_sut.CurrentCulture = new CultureInfo("en");
		var english = _sut.GetString("AppTitle");

		czech.Should().NotStartWith("[");
		english.Should().NotStartWith("[");
	}

	/// <summary>
	/// Avalonia's ReflectionIndexerNode - the node behind every {markup:Localize} binding - looks the
	/// changed property up with GetDeclaredProperty and ignores the empty "everything changed" name.
	/// If this regresses, live language switching silently stops repainting the UI.
	/// </summary>
	[Fact]
	public void CurrentCulture_Changed_RaisesPropertyChangedForIndexer()
	{
		var propertyNames = new List<string?>();
		_sut.PropertyChanged += (_, e) => propertyNames.Add(e.PropertyName);

		_sut.CurrentCulture = new CultureInfo("cs");

		propertyNames.Should().Contain("Item");
		typeof(LocalizationService).GetProperty("Item").Should()
			.NotBeNull("the raised name must be the CLR indexer name Avalonia looks up");
	}

	#endregion

	#region ApplyLanguage

	[Fact]
	public void ApplyLanguage_SupportedCode_SwitchesCultureAndLanguage()
	{
		_sut.ApplyLanguage("cs");

		_sut.CurrentLanguage.Should().Be("cs");
		_sut.CurrentCulture.TwoLetterISOLanguageName.Should().Be("cs");
	}

	[Theory]
	[InlineData(null)]
	[InlineData("")]
	[InlineData("zz")]
	public void ApplyLanguage_UnknownCode_FallsBackToSystem(string? code)
	{
		_sut.ApplyLanguage(code);

		_sut.CurrentLanguage.Should().Be(LanguageCatalog.SystemLanguage);
		_sut.CurrentCulture.Should().Be(_sut.SystemCulture);
	}

	/// <summary>
	/// Switching away and back must land on the culture the OS had at startup. This fails if the
	/// service ever re-reads CultureInfo.CurrentUICulture lazily, because its own setter overwrites it.
	/// </summary>
	[Fact]
	public void ApplyLanguage_BackToSystem_RestoresOriginalSystemCulture()
	{
		var systemCulture = _sut.SystemCulture;

		_sut.ApplyLanguage("cs");
		_sut.ApplyLanguage(LanguageCatalog.SystemLanguage);

		_sut.CurrentCulture.Should().Be(systemCulture);
	}

	[Fact]
	public void ApplyLanguage_SameLanguageTwice_RaisesEventsOnlyOnce()
	{
		_sut.ApplyLanguage("cs");
		var raised = 0;
		_sut.PropertyChanged += (_, _) => raised++;

		_sut.ApplyLanguage("cs");

		raised.Should().Be(0);
	}

	#endregion

	#region AvailableCultures

	[Fact]
	public void AvailableCultures_ContainsEnglishAndCzech()
	{
		var cultures = _sut.AvailableCultures.ToList();

		cultures.Should().HaveCount(2);
		cultures.Should().Contain(c => c.TwoLetterISOLanguageName == "en");
		cultures.Should().Contain(c => c.TwoLetterISOLanguageName == "cs");
	}

	#endregion

	#region SetInstance

	[Fact]
	public void SetInstance_SetsStaticInstance()
	{
		var instance = new LocalizationService(CultureInfo.CurrentUICulture);
		LocalizationService.SetInstance(instance);

		LocalizationService.Instance.Should().BeSameAs(instance);
	}

	#endregion

	#region Platform wording

	[Theory]
	[InlineData(DesignPlatform.Windows, "Použít nastavení systému")]
	[InlineData(DesignPlatform.Linux, "Použít nastavení systému")]
	[InlineData(DesignPlatform.MacOS, "Automaticky")]
	public void GetString_TextWithMacOSWording_TakesItOnlyOnMacOS(DesignPlatform platform, string expected)
	{
		var sut = new LocalizationService(new CultureInfo("cs"), platform);

		sut.GetString("AppearanceModeSystem").Should().Be(expected);
	}

	[Fact]
	public void GetString_TextWithoutMacOSWording_IsTheSameOnMacOS()
	{
		var sut = new LocalizationService(new CultureInfo("cs"), DesignPlatform.MacOS);

		sut.GetString("AppearanceModeLight").Should().Be("Světlý");
	}

	#endregion
}
