using System.Globalization;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Shapes;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using WorkTracker.Application;
using WorkTracker.Avalonia.Controls;
using WorkTracker.Avalonia.Helpers;
using WorkTracker.Avalonia.Models;
using WorkTracker.Avalonia.Orchestrators;
using WorkTracker.Avalonia.Services;
using WorkTracker.Avalonia.ViewModels;
using WorkTracker.Avalonia.Views;
using WorkTracker.Plugin.Abstractions;
using WorkTracker.Tests.Common.Helpers;

namespace WorkTracker.Avalonia.Tests.Smoke;

/// <summary>
/// The Plugins page of the real SettingsWindow over a real view model, in either look: whichever
/// runs, the other one is put on top.
/// </summary>
internal sealed class PluginsPage
{
	public Mock<ISettingsOrchestrator> Orchestrator { get; } = new();

	public Mock<IClipboardService> Clipboard { get; } = new();

	public PluginsPage(params PluginSettingsEntry[] plugins)
	{
		Orchestrator.Setup(o => o.LoadPlugins()).Returns(plugins.ToList());
		Orchestrator
			.Setup(o => o.ApplyPluginAsync(It.IsAny<PluginSettingsEntry>(), It.IsAny<CancellationToken>()))
			.ReturnsAsync([]);
		Clipboard.Setup(c => c.SetTextAsync(It.IsAny<string>())).Returns(Task.CompletedTask);
	}

	public static PluginSettingsEntry Entry(IPlugin plugin, bool isEnabled = false) =>
		new(plugin, isEnabled, new Dictionary<string, string>());

	public static bool RunsTheMacLook => PlatformDesign.Current == DesignPlatform.MacOS;

	public Task Show(bool macLook, Action<SettingsWindow, SettingsViewModel> body) => UiThread.Dispatch(() =>
	{
		var originalInstance = LocalizationService.Instance;
		var localization = new LocalizationService(CultureInfo.CurrentUICulture);
		LocalizationService.SetInstance(localization);
		localization.ApplyLanguage("en");

		var settings = new Mock<ISettingsService>();
		settings.SetupGet(s => s.Settings).Returns(new ApplicationSettings());
		var viewModel = new SettingsViewModel(
			Orchestrator.Object,
			settings.Object,
			NullLogger<SettingsViewModel>.Instance,
			new Mock<IAutostartManager>().Object,
			localization,
			new Mock<IAppearanceService>().Object,
			Clipboard.Object,
			TimeProvider.System,
			Mock.Of<IFileManagerService>(),
			new DatabaseLocation("worktracker.db"),
			Mock.Of<IHotkeyService>(),
			Mock.Of<IUiDispatcher>());
		var window = new SettingsWindow { DataContext = viewModel };
		window.Show();

		try
		{
			if (macLook != RunsTheMacLook)
			{
				// The look of the running platform keeps hiding the parts of the other one, so they are shown again
				var otherLook = macLook ? "MacOS" : "Windows";
				var styles = new Uri($"avares://WorkTracker.Avalonia/Resources/Platforms/{otherLook}/Styles.axaml");
				window.Styles.Add(new StyleInclude(styles) { Source = styles });
				window.Styles.Add(new Style(selector => selector.Is<Control>().Class(macLook ? "macOnly" : "winOnly"))
				{
					Setters = { new Setter(Visual.IsVisibleProperty, true) }
				});
			}

			window.FindControl<ListBoxItem>("NavPlugins")!.IsSelected = true;
			Settle(window);
			body(window, viewModel);
		}
		finally
		{
			window.Close();
			LocalizationService.SetInstance(originalInstance ?? new LocalizationService(CultureInfo.CurrentUICulture));
		}
	});

	public static void Settle(Window window)
	{
		window.UpdateLayout();
		Dispatcher.UIThread.RunJobs();
		window.UpdateLayout();
	}

	/// <summary>
	/// The page of the look that shows; the other one is in the window too, hidden.
	/// </summary>
	public static UserControl Page(SettingsWindow window, bool macLook)
	{
		UserControl page = macLook
			? window.GetVisualDescendants().OfType<PluginSettingsPageMacOS>().Single()
			: window.GetVisualDescendants().OfType<PluginSettingsPageWindows>().Single();
		page.IsEffectivelyVisible.Should().BeTrue();
		return page;
	}

	public static void Click(Window window, Control control)
	{
		control.BringIntoView();
		Settle(window);
		var center = control.TranslatePoint(new Point(control.Bounds.Width / 2, control.Bounds.Height / 2), window)!.Value;
		window.MouseDown(center, MouseButton.Left);
		window.MouseUp(center, MouseButton.Left);
		Settle(window);
	}

	public static List<string?> VisibleTexts(Visual root) =>
		root.GetVisualDescendants().OfType<TextBlock>()
			.Where(text => text.IsEffectivelyVisible)
			.Select(text => text.Text)
			.ToList();

	public static string Text(string key) => LocalizationService.Instance[key];
}

[Collection("LocalizationTests")]
public class SettingsWindowPluginsSmokeTests
{
	private static PluginsPage TwoPlugins() => new(
		PluginsPage.Entry(MockPluginFactory.CreatePlugin("first", "First").Object),
		PluginsPage.Entry(MockPluginFactory.CreateWorklogPlugin("second", "Second").Object));

	#region Windows: cards and a page per plugin

	private static List<Button> Cards(SettingsWindow window) =>
		PluginsPage.Page(window, macLook: false).GetVisualDescendants().OfType<Button>()
			.Where(button => button.Classes.Contains("pluginCard") && button.IsEffectivelyVisible)
			.ToList();

	private static StackPanel Breadcrumb(SettingsWindow window) =>
		window.GetVisualDescendants().OfType<StackPanel>().Single(panel => panel.Classes.Contains("breadcrumb"));

	private static TextBlock PageTitle(SettingsWindow window) =>
		window.GetVisualDescendants().OfType<TextBlock>().Single(text => text.Classes.Contains("pageTitle"));

	private static ScrollViewer DetailPage(SettingsWindow window) =>
		PluginsPage.Page(window, macLook: false).FindControl<ScrollViewer>("DetailPage")!;

	private static void OpenSecond(SettingsWindow window, SettingsViewModel viewModel)
	{
		PluginsPage.Click(window, Cards(window).Single(card => card.DataContext == viewModel.Plugins.Items[1]));
		viewModel.Plugins.IsDetailOpen.Should().BeTrue();
	}

	[Fact]
	public Task WindowsLook_ListsACardPerPlugin_UnderTheHeadingOfItsKind() => TwoPlugins().Show(macLook: false, (window, viewModel) =>
	{
		var page = PluginsPage.Page(window, macLook: false);

		page.GetVisualDescendants().OfType<TextBlock>()
			.Where(text => text.Classes.Contains("sectionLabel") && text.IsEffectivelyVisible)
			.Select(text => text.Text)
			.Should().Equal(PluginsPage.Text("PluginKindWorklogUpload"), PluginsPage.Text("PluginKindControlAndIndication"));
		Cards(window).Select(card => card.DataContext).Should().Equal(viewModel.Plugins.Items[1], viewModel.Plugins.Items[0]);
		Cards(window).Should().OnlyContain(card => AutomationProperties.GetName(card) == ((PluginViewModel)card.DataContext!).Name);
		PageTitle(window).IsEffectivelyVisible.Should().BeTrue();
		Breadcrumb(window).IsEffectivelyVisible.Should().BeFalse();
	});

	[Fact]
	public Task WindowsLook_ClickingACard_OpensItsPage_WithTheWayBackInTheTitle() => TwoPlugins().Show(macLook: false, (window, viewModel) =>
	{
		OpenSecond(window, viewModel);

		viewModel.Plugins.SelectedItem.Should().BeSameAs(viewModel.Plugins.Items[1]);
		DetailPage(window).IsEffectivelyVisible.Should().BeTrue();
		Cards(window).Should().BeEmpty("the list gives way to the page");
		PageTitle(window).IsEffectivelyVisible.Should().BeFalse();
		PluginsPage.VisibleTexts(Breadcrumb(window)).Should().Equal(PluginsPage.Text("Plugins"), "Second");
		window.FocusManager!.GetFocusedElement().Should().BeOfType<ToggleSwitch>()
			.Which.Name.Should().Be("DetailSwitch", "the page starts at the plugin's switch");
	});

	[Fact]
	public Task WindowsLook_TheSwitchOnACard_AppliesWithoutOpeningIt() => TwoPlugins().Show(macLook: false, (window, viewModel) =>
	{
		var card = Cards(window)[0];
		var toggle = card.GetVisualParent()!.GetVisualDescendants().OfType<ToggleSwitch>().Single();

		PluginsPage.Click(window, toggle);

		viewModel.Plugins.Items[1].IsEnabled.Should().BeTrue();
		viewModel.Plugins.IsDetailOpen.Should().BeFalse();
	});

	[Fact]
	public Task WindowsLook_Escape_GoesBack_AndOnlyThenClosesTheWindow() => TwoPlugins().Show(macLook: false, (window, viewModel) =>
	{
		var closed = false;
		window.Closed += (_, _) => closed = true;
		OpenSecond(window, viewModel);

		window.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
		PluginsPage.Settle(window);

		closed.Should().BeFalse();
		viewModel.Plugins.IsDetailOpen.Should().BeFalse();
		var card = Cards(window).Single(c => c.DataContext == viewModel.Plugins.Items[1]);
		card.IsFocused.Should().BeTrue("the focus goes back to the card that was opened");

		window.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);

		closed.Should().Be(SettingsWindow.EscapeClosesWindow(PlatformDesign.Current));
	});

	[Fact]
	public Task WindowsLook_AltLeft_GoesBack() => TwoPlugins().Show(macLook: false, (window, viewModel) =>
	{
		OpenSecond(window, viewModel);

		window.KeyPress(Key.Left, RawInputModifiers.Alt, PhysicalKey.ArrowLeft, null);
		PluginsPage.Settle(window);

		viewModel.Plugins.IsDetailOpen.Should().BeFalse();
		Cards(window).Should().HaveCount(2);
	});

	[Fact]
	public Task WindowsLook_ThePluginsInTheTitle_GoBack() => TwoPlugins().Show(macLook: false, (window, viewModel) =>
	{
		OpenSecond(window, viewModel);

		PluginsPage.Click(window, Breadcrumb(window).GetVisualDescendants().OfType<Button>().Single());

		viewModel.Plugins.IsDetailOpen.Should().BeFalse();
		PageTitle(window).IsEffectivelyVisible.Should().BeTrue();
	});

	[Fact]
	public Task WindowsLook_AnotherTab_ClosesThePage() => TwoPlugins().Show(macLook: false, (window, viewModel) =>
	{
		OpenSecond(window, viewModel);

		window.FindControl<ListBoxItem>("NavGeneral")!.IsSelected = true;
		PluginsPage.Settle(window);

		viewModel.Plugins.IsDetailOpen.Should().BeFalse();
		Breadcrumb(window).IsEffectivelyVisible.Should().BeFalse();

		window.FindControl<ListBoxItem>("NavPlugins")!.IsSelected = true;
		PluginsPage.Settle(window);
		Cards(window).Should().HaveCount(2, "coming back shows the list");
	});

	[Fact]
	public Task WindowsLook_RefusedSwitch_ShowsWhyOnTheCard() => TwoPlugins().Show(macLook: false, (window, viewModel) =>
	{
		var card = Cards(window).Single(c => c.DataContext == viewModel.Plugins.Items[0]).GetVisualParent()!;
		viewModel.Plugins.Items[0].ApplyError = "Url is required";
		window.UpdateLayout();

		PluginsPage.VisibleTexts(card).Should().Contain("Url is required");
	});

	#endregion

	#region macOS: the list beside the selected plugin

	private static ListBox PluginList(SettingsWindow window) =>
		PluginsPage.Page(window, macLook: true).FindControl<ListBox>("PluginList")!;

	[Fact]
	public Task MacLook_ListsTheHeadingsAndThePlugins_AndSelectsTheFirst() => TwoPlugins().Show(macLook: true, (window, viewModel) =>
	{
		var list = PluginList(window);
		var containers = viewModel.Plugins.Rows.Select(row => list.ContainerFromItem(row)!).ToList();

		containers.Select(c => c.IsEnabled).Should().Equal(false, true, false, true);
		containers.Select(c => c.Focusable).Should().Equal(false, true, false, true);
		PluginsPage.VisibleTexts(containers[0]).Should().Equal(PluginsPage.Text("PluginKindWorklogUpload"));
		list.SelectedItem.Should().BeSameAs(viewModel.Plugins.Items[1]);
		PluginsPage.VisibleTexts(PluginsPage.Page(window, macLook: true).FindControl<ScrollViewer>("DetailPage")!).Should().Contain("Second");
	});

	[Fact]
	public Task MacLook_ClickingARow_SelectsIt_AndAHeadingCannotBe() => TwoPlugins().Show(macLook: true, (window, viewModel) =>
	{
		var list = PluginList(window);

		PluginsPage.Click(window, list.ContainerFromItem(viewModel.Plugins.Items[0])!);

		viewModel.Plugins.SelectedItem.Should().BeSameAs(viewModel.Plugins.Items[0]);
		PluginsPage.VisibleTexts(PluginsPage.Page(window, macLook: true).FindControl<ScrollViewer>("DetailPage")!).Should().Contain("First");

		PluginsPage.Click(window, list.ContainerFromItem(viewModel.Plugins.Groups[0])!);

		viewModel.Plugins.SelectedItem.Should().BeSameAs(viewModel.Plugins.Items[0]);
	});

	[Fact]
	public Task MacLook_TheSelectedRow_TakesTheAccent_WithItsTextAndDotInTheAccentForeground() => TwoPlugins().Show(macLook: true, (window, viewModel) =>
	{
		var list = PluginList(window);
		Ellipse Dot(PluginViewModel plugin) => list.ContainerFromItem(plugin)!.GetVisualDescendants().OfType<Ellipse>().Single(e => e.Classes.Contains("enabledDot"));
		var (first, second) = (viewModel.Plugins.Items[0], viewModel.Plugins.Items[1]);
		first.IsEnabled = true;
		second.IsEnabled = true;
		window.UpdateLayout();

		object? Resource(string key) => window.TryFindResource(key, window.ActualThemeVariant, out var value) ? value : null;

		Dot(first).Fill.Should().BeSameAs(Resource("SuccessFill"));
		Dot(second).Fill.Should().BeSameAs(Resource("AccentForeground"), "the selected row has the accent fill");

		TextBlock Name(PluginViewModel plugin) => list.ContainerFromItem(plugin)!.GetVisualDescendants().OfType<TextBlock>().Single(t => t.Classes.Contains("pluginRowName"));
		var selectedRow = (ListBoxItem)list.ContainerFromItem(second)!;
		selectedRow.IsSelected.Should().BeTrue();
		selectedRow.Background.Should().BeSameAs(Resource("Accent"));
		Name(second).Foreground.Should().BeSameAs(Resource("AccentForeground"));
		Name(first).Foreground.Should().NotBeSameAs(Resource("AccentForeground"));
		// The Fluent fills of a selected or hovered item must not cover the row
		selectedRow.GetVisualDescendants().OfType<ContentPresenter>().Single(p => p.Name == "Presenter").Background.Should().BeNull();

		ToolTip.GetTip(Name(first)).Should().Be(first.Name, "a long name is cut short");
	});

	[Fact]
	public Task MacLook_ARow_ShowsADotWhenEnabled_AndAWarningWhenTheApplyFailed() => TwoPlugins().Show(macLook: true, (window, viewModel) =>
	{
		var list = PluginList(window);
		Ellipse Dot(PluginViewModel plugin) => list.ContainerFromItem(plugin)!.GetVisualDescendants().OfType<Ellipse>().Single(e => e.Classes.Contains("enabledDot"));
		Panel Warning(PluginViewModel plugin) => list.ContainerFromItem(plugin)!.GetVisualDescendants().OfType<Panel>().Single(p => p.Classes.Contains("warningMark"));
		var first = viewModel.Plugins.Items[0];

		Dot(first).IsEffectivelyVisible.Should().BeFalse();
		Warning(first).IsEffectivelyVisible.Should().BeFalse();

		first.IsEnabled = true;
		window.UpdateLayout();
		Dot(first).IsEffectivelyVisible.Should().BeTrue();

		first.ApplyError = "Device not found";
		window.UpdateLayout();
		Warning(first).IsEffectivelyVisible.Should().BeTrue();
		ToolTip.GetTip(Warning(first)).Should().Be("Device not found");
	});

	[Fact]
	public Task MacLook_ThePageKeepsItsHeight_WhicheverPluginIsSelected() => TwoPlugins().Show(macLook: true, (window, viewModel) =>
	{
		var page = PluginsPage.Page(window, macLook: true);
		var height = page.Bounds.Height;

		viewModel.Plugins.SelectedItem = viewModel.Plugins.Items[0];
		window.UpdateLayout();

		page.Bounds.Height.Should().Be(height).And.BeGreaterThan(0);
	});

	#endregion

	#region Both looks

	[Theory]
	[InlineData(false)]
	[InlineData(true)]
	public Task WithoutPlugins_SaysSo(bool macLook) => new PluginsPage().Show(macLook, (window, _) =>
	{
		var note = window.GetVisualDescendants().OfType<TextBlock>().Single(text => text.Classes.Contains("pluginsEmpty"));

		note.IsEffectivelyVisible.Should().BeTrue();
		note.Text.Should().Be(PluginsPage.Text("NoPluginsAvailable"));
		window.GetVisualDescendants().OfType<PluginSettingsPageWindows>().Single().IsEffectivelyVisible.Should().BeFalse();
		window.GetVisualDescendants().OfType<PluginSettingsPageMacOS>().Single().IsEffectivelyVisible.Should().BeFalse();
	});

	private static PluginsPage WithAField() => new(PluginsPage.Entry(MockPluginFactory.CreatePlugin("tempo", "Tempo",
		new PluginConfigurationField { Key = "Url", Label = "Url", Type = PluginConfigurationFieldType.Url }).Object));

	private static UserControl DetailOf(SettingsWindow window, SettingsViewModel viewModel, bool macLook)
	{
		if (!macLook)
		{
			viewModel.Plugins.OpenDetailCommand.Execute(viewModel.Plugins.Items[0]);
			PluginsPage.Settle(window);
		}

		return PluginsPage.Page(window, macLook);
	}

	[Theory]
	[InlineData(false)]
	[InlineData(true)]
	public Task UnappliedChanges_AreSaid_AndEnableApply(bool macLook) => WithAField().Show(macLook, (window, viewModel) =>
	{
		var page = DetailOf(window, viewModel, macLook);
		var apply = page.GetVisualDescendants().OfType<Button>().Single(button => Equals(button.Content, PluginsPage.Text("Apply")));

		PluginsPage.VisibleTexts(page).Should().NotContain(PluginsPage.Text("UnappliedChanges"));
		apply.IsEffectivelyEnabled.Should().BeFalse();

		viewModel.Plugins.Items[0].ConfigurationFields.Single().Value = "https://edited";
		window.UpdateLayout();

		PluginsPage.VisibleTexts(page).Should().Contain(PluginsPage.Text("UnappliedChanges"));
		apply.IsEffectivelyEnabled.Should().BeTrue();
	});

	[Theory]
	[InlineData(false)]
	[InlineData(true)]
	public Task UnappliedChanges_MarkThePluginInTheList_UntilApplied(bool macLook) => WithAField().Show(macLook, (window, viewModel) =>
	{
		var plugin = viewModel.Plugins.Items[0];
		var dot = PluginsPage.Page(window, macLook).GetVisualDescendants().OfType<Ellipse>()
			.Single(ellipse => ellipse.Classes.Contains("pendingDot"));

		dot.IsEffectivelyVisible.Should().BeFalse();

		plugin.ConfigurationFields.Single().Value = "https://edited";
		PluginsPage.Settle(window);

		dot.IsEffectivelyVisible.Should().BeTrue();
		dot.Bounds.Width.Should().BeGreaterThan(0);

		plugin.MarkApplied(plugin.ToEntry());
		PluginsPage.Settle(window);

		dot.IsEffectivelyVisible.Should().BeFalse();
	});

	[Theory]
	[InlineData(false)]
	[InlineData(true)]
	public Task ApplyRefused_ShowsWhyOnThePage(bool macLook) => WithAField().Show(macLook, (window, viewModel) =>
	{
		var page = DetailOf(window, viewModel, macLook);

		viewModel.Plugins.Items[0].ApplyError = "Field 'Url' is required";
		window.UpdateLayout();

		PluginsPage.VisibleTexts(page).Should().Contain("Field 'Url' is required");
	});

	[Theory]
	[InlineData(false)]
	[InlineData(true)]
	public Task TestConnection_ShowsWhatItDoes_ThenHowItWent(bool macLook)
	{
		var page = new PluginsPage(PluginsPage.Entry(MockPluginFactory.CreateTestablePlugin("lux", "Luxafor").Object));
		var result = new TaskCompletionSource<ConnectionTestResult>();
		IProgress<string>? progress = null;
		page.Orchestrator
			.Setup(o => o.TestConnectionAsync(It.IsAny<PluginSettingsEntry>(), It.IsAny<IProgress<string>?>(), It.IsAny<CancellationToken>()))
			.Callback((PluginSettingsEntry _, IProgress<string>? reporter, CancellationToken _) => progress = reporter)
			.Returns(() => result.Task);

		return page.Show(macLook, (window, viewModel) =>
		{
			var detail = DetailOf(window, viewModel, macLook);
			Control State(string state) => detail.GetVisualDescendants().OfType<Control>()
				.Single(c => c.Classes.Contains("testResult") && c.Classes.Contains(state));
			var test = detail.GetVisualDescendants().OfType<Button>().Single(button => Equals(button.Content, PluginsPage.Text("TestConnection")));
			test.IsEffectivelyVisible.Should().BeTrue();

			PluginsPage.Click(window, test);
			progress!.Report("Looking for a Luxafor device…");
			PluginsPage.Settle(window);

			State("testing").IsEffectivelyVisible.Should().BeTrue();
			State("testing").GetVisualDescendants().OfType<SelectableTextBlock>().Single().Text.Should().Be("Looking for a Luxafor device…");
			test.IsEffectivelyEnabled.Should().BeFalse();

			result.SetResult(ConnectionTestResult.Failure("No device"));
			PluginsPage.Settle(window);

			State("testing").IsEffectivelyVisible.Should().BeFalse();
			State("failed").IsEffectivelyVisible.Should().BeTrue();
			PluginsPage.VisibleTexts(State("failed")).Should().Equal(PluginsPage.Text("ConnectionTestFailed"), "No device");

			result = new TaskCompletionSource<ConnectionTestResult>();
			result.SetResult(ConnectionTestResult.Success);
			PluginsPage.Click(window, test);

			State("failed").IsEffectivelyVisible.Should().BeFalse();
			State("succeeded").IsEffectivelyVisible.Should().BeTrue();
			PluginsPage.VisibleTexts(State("succeeded")).Should().Equal(PluginsPage.Text("ConnectionTestSucceeded"));
		});
	}

	[Theory]
	[InlineData(false)]
	[InlineData(true)]
	public Task TestConnection_IsNotOfferedForAPluginThatCannotTest(bool macLook) => WithAField().Show(macLook, (window, viewModel) =>
	{
		var page = DetailOf(window, viewModel, macLook);

		page.GetVisualDescendants().OfType<Button>()
			.Where(button => Equals(button.Content, PluginsPage.Text("TestConnection")))
			.Should().OnlyContain(button => !button.IsEffectivelyVisible);
	});

	#endregion
}
