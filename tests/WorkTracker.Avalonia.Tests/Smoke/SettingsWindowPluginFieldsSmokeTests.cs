using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.VisualTree;
using FluentAssertions;
using Moq;
using WorkTracker.Avalonia.Orchestrators;
using WorkTracker.Avalonia.ViewModels;
using WorkTracker.Avalonia.Views;
using WorkTracker.Plugin.Abstractions;
using WorkTracker.Tests.Common.Helpers;

namespace WorkTracker.Avalonia.Tests.Smoke;

/// <summary>
/// The plugin configuration form is one DataTemplate per look for every field type, styled by
/// classes the field type switches on. Only the real SettingsWindow XAML shows whether those classes
/// take effect, so this renders it with one field of each kind that looks different.
/// </summary>
[Collection("LocalizationTests")]
public class SettingsWindowPluginFieldsSmokeTests
{
	private static PluginsPage CreatePage()
	{
		var plugin = MockPluginFactory.CreatePlugin("test.plugin", "Test Plugin",
			new PluginConfigurationField { Key = "Token", Label = "Token", Type = PluginConfigurationFieldType.Password, Description = "Your API token" },
			new PluginConfigurationField { Key = "Query", Label = "Query", Type = PluginConfigurationFieldType.MultilineText },
			new PluginConfigurationField { Key = "Url", Label = "Url", Type = PluginConfigurationFieldType.Url },
			new PluginConfigurationField { Key = "Port", Label = "Port", Type = PluginConfigurationFieldType.Number },
			new PluginConfigurationField { Key = "Mail", Label = "Mail", Type = PluginConfigurationFieldType.Email },
			new PluginConfigurationField { Key = "Name", Label = "Name", Type = PluginConfigurationFieldType.Text },
			new PluginConfigurationField { Key = "Flag", Label = "Flag", Type = PluginConfigurationFieldType.Checkbox });

		plugin.As<IConnectionDetailsProvider>()
			.Setup(p => p.GetConnectionDetails(It.IsAny<IReadOnlyDictionary<string, string>>()))
			.Returns([new PluginConnectionDetail("Address", "http://localhost"), new PluginConnectionDetail("Header", "Bearer x", IsSecret: true)]);

		return new PluginsPage(new PluginSettingsEntry(plugin.Object, false, new Dictionary<string, string> { ["Token"] = "stored-secret", ["Flag"] = "true" }));
	}

	private static UserControl Detail(SettingsWindow window, SettingsViewModel viewModel, bool macLook)
	{
		if (!macLook)
		{
			viewModel.Plugins.OpenDetailCommand.Execute(viewModel.Plugins.Items[0]);
			PluginsPage.Settle(window);
		}

		return PluginsPage.Page(window, macLook);
	}

	private static Dictionary<string, TextBox> Boxes(Control page) =>
		page.GetVisualDescendants().OfType<TextBox>()
			.Where(t => t.DataContext is ConfigurationFieldViewModel && t.Classes.Contains("pluginInput"))
			.ToDictionary(t => ((ConfigurationFieldViewModel)t.DataContext!).Key);

	/// <summary>
	/// On macOS the fields and their notes reach the right edge of the detail, where the switch of the
	/// header ends, so that a long value (a tenant GUID) stays whole.
	/// </summary>
	[Fact]
	public Task MacFields_ReachTheRightEdgeOfTheDetail() => CreatePage().Show(macLook: true, (window, viewModel) =>
	{
		var page = Detail(window, viewModel, macLook: true);
		var boxes = Boxes(page);
		var pluginSwitch = page.GetVisualDescendants().OfType<ToggleSwitch>().Single(s => s.Classes.Contains("pluginSwitch"));
		var note = page.GetVisualDescendants().OfType<TextBlock>().First(t => t.Classes.Contains("pluginFieldNote") && t.IsEffectivelyVisible);
		double Right(Control control) => control.TranslatePoint(new Point(control.Bounds.Width, 0), page)!.Value.X;

		Right(boxes["Url"]).Should().BeApproximately(Right(pluginSwitch), 0.5);
		Right(note).Should().BeApproximately(Right(pluginSwitch), 0.5);
		boxes["Port"].Bounds.Width.Should().BeLessThan(boxes["Url"].Bounds.Width, "a number stays short");
	});

	[Theory]
	[InlineData(false)]
	[InlineData(true)]
	public Task PluginFields_RenderAccordingToTheirType(bool macLook) => CreatePage().Show(macLook, (window, viewModel) =>
	{
		var page = Detail(window, viewModel, macLook);
		var boxes = Boxes(page);

		boxes.Keys.Should().BeEquivalentTo(["Token", "Query", "Url", "Port", "Mail", "Name", "Flag"]);
		boxes["Flag"].IsEffectivelyVisible.Should().BeFalse("a checkbox field is a switch, not a text box");
		boxes.Where(b => b.Key != "Flag").Should().OnlyContain(b => b.Value.IsEffectivelyVisible);

		boxes["Token"].PasswordChar.Should().NotBe('\0', "a password field must be masked");
		boxes["Query"].AcceptsReturn.Should().BeTrue("a multi-line field must take Enter as a new line");
		boxes["Query"].Bounds.Height.Should().BeGreaterThan(boxes["Url"].Bounds.Height);
		boxes["Port"].Bounds.Width.Should().BeLessThan(boxes["Url"].Bounds.Width, "a number is short");
		foreach (var key in new[] { "Url", "Mail", "Name", "Port" })
		{
			boxes[key].PasswordChar.Should().Be('\0', key);
			boxes[key].AcceptsReturn.Should().BeFalse(key);
			boxes[key].Bounds.Height.Should().Be(boxes["Url"].Bounds.Height, key);
		}

		var flag = page.GetVisualDescendants().OfType<ToggleSwitch>().Single(t => t.DataContext is ConfigurationFieldViewModel { Key: "Flag" });
		flag.IsEffectivelyVisible.Should().BeTrue();
		flag.IsChecked.Should().BeTrue();
		flag.IsChecked = false;
		viewModel.Plugins.Items[0].Configuration["Flag"].Should().Be("false");

		var texts = PluginsPage.VisibleTexts(page);
		texts.Should().Contain("Your API token", "the field description is the user's only hint for what goes in");
		texts.Should().Contain("Flag", "a switch has its label beside or before it");
	});

	/// <summary>
	/// A focused field looks the same everywhere on a platform: on Windows its bottom edge turns into
	/// the accent line, on macOS the ring lies around it, and neither the field nor the form cuts the
	/// ring off.
	/// </summary>
	[Theory]
	[InlineData(false)]
	[InlineData(true)]
	public Task FocusedField_TakesTheFocusLookOfThePlatform(bool macLook) => CreatePage().Show(macLook, (window, viewModel) =>
	{
		var page = Detail(window, viewModel, macLook);
		var url = Boxes(page)["Url"];
		Border Frame() => url.GetVisualDescendants().OfType<Border>().Single(b => b.Name == "PART_BorderElement");
		object? Resource(string key) => window.TryFindResource(key, window.ActualThemeVariant, out var value) ? value : null;

		Frame().BorderBrush.Should().BeSameAs(Resource("InputBorderRest"));

		url.Focus();
		PluginsPage.Settle(window);

		if (macLook)
		{
			Frame().BorderBrush.Should().BeSameAs(Resource("InputBorderRest"));
			Frame().BoxShadow.Should().Be(Resource("InputFocusRing"));
			url.GetVisualAncestors().OfType<Visual>().TakeWhile(v => v != page)
				.Prepend(url)
				.Where(v => v is not ScrollViewer and not ScrollContentPresenter)
				.Should().OnlyContain(v => !v.ClipToBounds, "the ring lies outside the field");
		}
		else
		{
			Frame().BorderBrush.Should().BeSameAs(Resource("InputFocusBorder"));
			Frame().BorderThickness.Should().Be(new Thickness(1, 1, 1, 2));
		}
	});

	[Theory]
	[InlineData(false)]
	[InlineData(true)]
	public Task StoredSecret_IsNotInTheBox_AndTheEyeRevealsOnlyWhatIsTyped(bool macLook) => CreatePage().Show(macLook, (window, viewModel) =>
	{
		var page = Detail(window, viewModel, macLook);
		var token = Boxes(page)["Token"];
		var eye = token.GetVisualDescendants().OfType<Button>().Single(b => b.Classes.Contains("reveal"));

		token.Text.Should().BeEmpty("the stored secret is never in the box");
		token.PlaceholderText.Should().Be(ConfigurationFieldViewModel.SecretMask, "the dots say a secret is stored");
		token.Classes.Should().Contain("storedSecret");
		eye.IsEffectivelyVisible.Should().BeTrue();
		eye.IsEffectivelyEnabled.Should().BeFalse("a stored secret cannot be shown");

		Type(window, token, "typed");
		eye.IsEffectivelyEnabled.Should().BeTrue();

		PluginsPage.Click(window, eye);

		token.RevealPassword.Should().BeTrue();
		token.Text.Should().Be("typed");
		Boxes(page)["Url"].GetVisualDescendants().OfType<Button>().Where(b => b.Classes.Contains("reveal"))
			.Should().OnlyContain(b => !b.IsEffectivelyVisible, "only a secret has the eye");
	});

	private static void Type(SettingsWindow window, TextBox box, string text)
	{
		box.Focus();
		box.CaretIndex = box.Text?.Length ?? 0;
		window.KeyTextInput(text);
		PluginsPage.Settle(window);
	}

	private static void Press(SettingsWindow window, Key key, RawInputModifiers modifiers, PhysicalKey physicalKey, string? symbol)
	{
		window.KeyPress(key, modifiers, physicalKey, symbol);
		window.KeyRelease(key, modifiers, physicalKey, symbol);
		PluginsPage.Settle(window);
	}

	private static ConfigurationFieldViewModel Token(SettingsViewModel viewModel) =>
		viewModel.Plugins.Items[0].ConfigurationFields.Single(f => f.Key == "Token");

	/// <summary>
	/// The modifier of the editing shortcuts as the running platform has it: the headless one keeps
	/// Control on macOS too. Both enums give the modifiers the same values.
	/// </summary>
	private static RawInputModifiers Command =>
		(RawInputModifiers)(int)global::Avalonia.Application.Current!.PlatformSettings!.HotkeyConfiguration.CommandModifiers;

	[Theory]
	[InlineData(false)]
	[InlineData(true)]
	public Task TypingAtAStoredSecret_StoresExactlyWhatWasTyped(bool macLook) => CreatePage().Show(macLook, (window, viewModel) =>
	{
		var token = Boxes(Detail(window, viewModel, macLook))["Token"];

		Type(window, token, "x");

		token.Text.Should().Be("x");
		Token(viewModel).Value.Should().Be("x");
		viewModel.Plugins.Items[0].HasPendingChanges.Should().BeTrue();
	});

	[Theory]
	[InlineData(false)]
	[InlineData(true)]
	public Task TypingThenDeleting_ClearsTheSecret(bool macLook) => CreatePage().Show(macLook, (window, viewModel) =>
	{
		var token = Boxes(Detail(window, viewModel, macLook))["Token"];

		Type(window, token, "x");
		Press(window, Key.Back, RawInputModifiers.None, PhysicalKey.Backspace, null);

		token.Text.Should().BeEmpty();
		Token(viewModel).Value.Should().BeEmpty("the user deleted what replaced the secret");
		viewModel.Plugins.Items[0].HasPendingChanges.Should().BeTrue();
		token.PlaceholderText.Should().NotBe(ConfigurationFieldViewModel.SecretMask);
	});

	[Theory]
	[InlineData(false)]
	[InlineData(true)]
	public Task Undo_BringsBackNeitherDotsNorTheStoredSecret(bool macLook) => CreatePage().Show(macLook, (window, viewModel) =>
	{
		var token = Boxes(Detail(window, viewModel, macLook))["Token"];
		var shown = new List<string?>();
		token.PropertyChanged += (_, e) =>
		{
			if (e.Property == TextBox.TextProperty)
			{
				shown.Add(token.Text);
			}
		};

		Type(window, token, "ab");
		Press(window, Key.Back, RawInputModifiers.None, PhysicalKey.Backspace, null);
		Press(window, Key.Z, Command, PhysicalKey.Z, "z");
		Press(window, Key.Z, Command, PhysicalKey.Z, "z");
		Press(window, Key.Z, Command, PhysicalKey.Z, "z");

		shown.Should().NotBeEmpty();
		shown.Should().NotContain(text => text != null && (text.Contains('●') || text.Contains("stored-secret")),
			"the box never holds what the user did not type, so undo cannot bring it back");
		(token.Text ?? string.Empty).Should().NotContain("stored-secret");
		Token(viewModel).Value.Should().Be(token.Text ?? string.Empty, "the box and the value agree");
	});

	[Theory]
	[InlineData(false)]
	[InlineData(true)]
	public Task UndoAfterOneTypedCharacter_DoesNotShowTheStoredSecret(bool macLook) => CreatePage().Show(macLook, (window, viewModel) =>
	{
		var token = Boxes(Detail(window, viewModel, macLook))["Token"];

		Type(window, token, "x");
		Press(window, Key.Z, Command, PhysicalKey.Z, "z");

		(token.Text ?? string.Empty).Should().NotContain("stored-secret");
		Token(viewModel).Value.Should().NotBe("stored-secret", "undo of the typing is not a way back to the stored value");
	});

	[Theory]
	[InlineData(false)]
	[InlineData(true)]
	public Task Paste_AtAStoredSecret_StoresWhatWasPasted(bool macLook) => CreatePage().Show(macLook, (window, viewModel) =>
	{
		var token = Boxes(Detail(window, viewModel, macLook))["Token"];
		var clipboard = TopLevel.GetTopLevel(window)!.Clipboard!;
		clipboard.SetTextAsync("pasted-token").GetAwaiter().GetResult();
		token.Focus();

		Press(window, Key.V, Command, PhysicalKey.V, "v");

		Token(viewModel).Value.Should().Be("pasted-token");
	});

	[Theory]
	[InlineData(false)]
	[InlineData(true)]
	public Task UntouchedSecret_IsWhatApplyAndTestSend(bool macLook)
	{
		var setup = CreatePage();
		var sent = new List<PluginSettingsEntry>();
		setup.Orchestrator
			.Setup(o => o.ApplyPluginAsync(It.IsAny<PluginSettingsEntry>(), It.IsAny<CancellationToken>()))
			.Callback((PluginSettingsEntry entry, CancellationToken _) => sent.Add(entry))
			.ReturnsAsync([]);
		setup.Orchestrator
			.Setup(o => o.TestConnectionAsync(It.IsAny<PluginSettingsEntry>(), It.IsAny<IProgress<string>?>(), It.IsAny<CancellationToken>()))
			.Callback((PluginSettingsEntry entry, IProgress<string>? _, CancellationToken _) => sent.Add(entry))
			.ReturnsAsync(ConnectionTestResult.Success);
		return setup.Show(macLook, (window, viewModel) =>
		{
			var token = Boxes(Detail(window, viewModel, macLook))["Token"];
			token.Focus();
			PluginsPage.Settle(window);

			viewModel.Plugins.TestConnectionCommand.Execute(null);
			viewModel.Plugins.Items[0].IsEnabled = true;
			PluginsPage.Settle(window);

			sent.Should().HaveCount(2).And.OnlyContain(entry => entry.Configuration["Token"] == "stored-secret");
		});
	}

	private static Button CopyButton(Control page, string label) =>
		page.GetVisualDescendants().OfType<Button>()
			.Single(b => b.Classes.Contains("copyDetail") && b.DataContext is ConnectionDetailViewModel row && row.Label == label);

	[Theory]
	[InlineData(false)]
	[InlineData(true)]
	public Task ConnectionDetails_ShowTheValues_ButNotTheSecret(bool macLook) => CreatePage().Show(macLook, (window, viewModel) =>
	{
		var page = Detail(window, viewModel, macLook);

		var details = page.GetVisualDescendants().OfType<TextBlock>()
			.Where(t => t.DataContext is ConnectionDetailViewModel && t.IsEffectivelyVisible)
			.Select(t => t.Text)
			.ToList();

		details.Should().Contain(["Address", "http://localhost", "Header", ConfigurationFieldViewModel.SecretMask]);
		details.Should().NotContain("Bearer x", "a secret must not be shown");
		PluginsPage.VisibleTexts(page).Should().Contain(PluginsPage.Text("ConnectionSecretHint"));
	});

	[Theory]
	[InlineData(false)]
	[InlineData(true)]
	public Task CopyingAConnectionDetail_CopiesIt_AndSaysSo(bool macLook)
	{
		var setup = CreatePage();
		return setup.Show(macLook, (window, viewModel) =>
		{
			var page = Detail(window, viewModel, macLook);

			PluginsPage.Click(window, CopyButton(page, "Header"));

			setup.Clipboard.Verify(c => c.SetTextAsync("Bearer x"), Times.Once);
			PluginsPage.VisibleTexts(page).Should().ContainSingle(text => text == PluginsPage.Text("Copied"), "only the row copied says so");
			PluginsPage.VisibleTexts(page).Should().NotContain(PluginsPage.Text("CopyFailed"));
			CopyButton(page, "Header").Classes.Should().Contain("copied");
		});
	}

	[Theory]
	[InlineData(false)]
	[InlineData(true)]
	public Task CopyingAConnectionDetail_WhenTheClipboardFails_SaysSo(bool macLook)
	{
		var setup = CreatePage();
		setup.Clipboard.Setup(c => c.SetTextAsync(It.IsAny<string>())).ThrowsAsync(new InvalidOperationException("busy"));
		return setup.Show(macLook, (window, viewModel) =>
		{
			var page = Detail(window, viewModel, macLook);

			PluginsPage.Click(window, CopyButton(page, "Address"));

			PluginsPage.VisibleTexts(page).Should().Contain(PluginsPage.Text("CopyFailed"));
			PluginsPage.VisibleTexts(page).Should().NotContain(PluginsPage.Text("Copied"));
			CopyButton(page, "Address").Classes.Should().Contain("failed");
		});
	}
}
