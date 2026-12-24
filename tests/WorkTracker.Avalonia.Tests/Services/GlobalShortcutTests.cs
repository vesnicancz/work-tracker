using Avalonia.Input;
using FluentAssertions;
using WorkTracker.Avalonia.Models;
using WorkTracker.Avalonia.Services;

namespace WorkTracker.Avalonia.Tests.Services;

public class GlobalShortcutTests
{
	[Theory]
	[InlineData("Ctrl+Shift+W", true)]
	[InlineData("Ctrl+Alt+K", true)]
	[InlineData("Meta+Shift+D5", true)]
	[InlineData("Ctrl+Shift+F12", true)]
	[InlineData("Ctrl+K", false)]
	[InlineData("Shift+F5", false)]
	[InlineData("Ctrl+Shift+Space", false)]
	[InlineData("Ctrl+Shift+OemComma", false)]
	public void IsAllowed_TakesTwoModifiersAndALetterDigitOrFunctionKey(string text, bool allowed)
	{
		GlobalShortcut.IsAllowed(KeyGesture.Parse(text)).Should().Be(allowed);
	}

	[Theory]
	[InlineData(Key.W, KeyModifiers.Control | KeyModifiers.Shift)]
	[InlineData(Key.K, KeyModifiers.Control | KeyModifiers.Alt)]
	[InlineData(Key.D5, KeyModifiers.Meta | KeyModifiers.Shift)]
	[InlineData(Key.F12, KeyModifiers.Control | KeyModifiers.Alt | KeyModifiers.Shift)]
	public void ToText_IsReadBackAsTheSameKeys(Key key, KeyModifiers modifiers)
	{
		var gesture = new KeyGesture(key, modifiers);

		GlobalShortcut.TryParse(GlobalShortcut.ToText(gesture)).Should().Be(gesture);
	}

	[Theory]
	[InlineData(null)]
	[InlineData("")]
	[InlineData("Ctrl+Nonsense+")]
	public void TryParse_TextThatIsNoKeys_GivesNull(string? text)
	{
		GlobalShortcut.TryParse(text).Should().BeNull();
	}

	[Fact]
	public void Default_IsAllowed()
	{
		GlobalShortcut.IsAllowed(KeyGesture.Parse(ApplicationSettings.DefaultNewWorkEntryShortcut)).Should().BeTrue();
	}

	[Fact]
	public void TheKeysWindowsRegisters_HaveACodeOnMacOSToo()
	{
		var keys = Enum.GetValues<Key>().Where(key => GlobalShortcut.WindowsVirtualKey(key) != null).Distinct().ToList();

		keys.Should().HaveCount(26 + 10 + 12);
		keys.Select(GlobalShortcut.MacKeyCode).Should().NotContainNulls().And.OnlyHaveUniqueItems();
	}

	[Fact]
	public void NativeKeys_OfW_AreTheOnesEachSystemNames()
	{
		GlobalShortcut.WindowsVirtualKey(Key.W).Should().Be(0x57u);
		GlobalShortcut.MacKeyCode(Key.W).Should().Be(0x0Du);
		GlobalShortcut.WindowsModifiers(KeyModifiers.Control | KeyModifiers.Shift).Should().Be(0x0006u);
		GlobalShortcut.MacModifiers(KeyModifiers.Control | KeyModifiers.Shift).Should().Be(0x1200u);
	}
}
