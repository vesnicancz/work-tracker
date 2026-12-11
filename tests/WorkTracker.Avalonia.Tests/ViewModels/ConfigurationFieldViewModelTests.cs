using FluentAssertions;
using WorkTracker.Plugin.Abstractions;
using WorkTracker.Tests.Common.Helpers;
using WorkTracker.Avalonia.ViewModels;

namespace WorkTracker.Avalonia.Tests.ViewModels;

public class ConfigurationFieldViewModelTests
{
	private static PluginConfigurationField CreateField(
		string key = "TestKey",
		string label = "Test Label",
		string? defaultValue = null,
		PluginConfigurationFieldType type = PluginConfigurationFieldType.Text,
		bool isRequired = false) => new()
	{
		Key = key,
		Label = label,
		DefaultValue = defaultValue,
		Type = type,
		IsRequired = isRequired
	};

	private static (ConfigurationFieldViewModel Vm, PluginViewModel Plugin) CreateVm(
		PluginConfigurationField? field = null)
	{
		var pluginVm = new PluginViewModel(MockPluginFactory.CreatePlugin(id: "test-plugin").Object);
		var f = field ?? CreateField();
		var vm = new ConfigurationFieldViewModel(f, pluginVm);
		return (vm, pluginVm);
	}

	[Fact]
	public void Key_ReturnsFieldKey()
	{
		var (vm, _) = CreateVm(CreateField(key: "ApiToken"));

		vm.Key.Should().Be("ApiToken");
	}

	[Fact]
	public void Label_ReturnsFieldLabel()
	{
		var (vm, _) = CreateVm(CreateField(label: "API Token"));

		vm.Label.Should().Be("API Token");
	}

	[Fact]
	public void Type_ReturnsFieldType()
	{
		var (vm, _) = CreateVm(CreateField(type: PluginConfigurationFieldType.Password));

		vm.Type.Should().Be(PluginConfigurationFieldType.Password);
	}

	[Fact]
	public void IsRequired_ReturnsFieldIsRequired()
	{
		var (vm, _) = CreateVm(CreateField(isRequired: true));

		vm.IsRequired.Should().BeTrue();
	}

	[Fact]
	public void Value_WhenKeyNotInDictionary_ReturnsEmpty()
	{
		var (vm, _) = CreateVm();

		vm.Value.Should().BeEmpty();
	}

	[Fact]
	public void Value_WhenKeyInDictionary_ReturnsValue()
	{
		var (vm, plugin) = CreateVm();
		plugin.Configuration["TestKey"] = "my-value";

		vm.Value.Should().Be("my-value");
	}

	[Fact]
	public void Value_Set_UpdatesDictionary()
	{
		var (vm, plugin) = CreateVm();

		vm.Value = "new-value";

		plugin.Configuration["TestKey"].Should().Be("new-value");
	}

	[Fact]
	public void Value_Set_RaisesPropertyChanged()
	{
		var (vm, _) = CreateVm();
		var raised = false;
		vm.PropertyChanged += (_, e) =>
		{
			if (e.PropertyName == nameof(ConfigurationFieldViewModel.Value))
			{
				raised = true;
			}
		};

		vm.Value = "changed";

		raised.Should().BeTrue();
	}

	[Fact]
	public void Value_SetSameValue_DoesNotRaisePropertyChanged()
	{
		var (vm, plugin) = CreateVm();
		plugin.Configuration["TestKey"] = "existing";
		var raised = false;
		vm.PropertyChanged += (_, e) =>
		{
			if (e.PropertyName == nameof(ConfigurationFieldViewModel.Value))
			{
				raised = true;
			}
		};

		vm.Value = "existing";

		raised.Should().BeFalse();
	}

	[Fact]
	public void RefreshValue_RaisesPropertyChanged()
	{
		var (vm, _) = CreateVm();
		var raised = false;
		vm.PropertyChanged += (_, e) =>
		{
			if (e.PropertyName == nameof(ConfigurationFieldViewModel.Value))
			{
				raised = true;
			}
		};

		vm.RefreshValue();

		raised.Should().BeTrue();
	}

	[Fact]
	public void IsCheckbox_WhenTypeCheckbox_ReturnsTrue()
	{
		var (vm, _) = CreateVm(CreateField(type: PluginConfigurationFieldType.Checkbox));

		vm.IsCheckbox.Should().BeTrue();
		vm.IsTextInput.Should().BeFalse();
	}

	[Theory]
	[InlineData(PluginConfigurationFieldType.Password, true, false)]
	[InlineData(PluginConfigurationFieldType.MultilineText, false, true)]
	[InlineData(PluginConfigurationFieldType.Text, false, false)]
	[InlineData(PluginConfigurationFieldType.Url, false, false)]
	public void IsPasswordAndIsMultiline_FollowFieldType(PluginConfigurationFieldType type, bool isPassword, bool isMultiline)
	{
		var (vm, _) = CreateVm(CreateField(type: type));

		vm.IsPassword.Should().Be(isPassword);
		vm.IsMultiline.Should().Be(isMultiline);
	}

	[Theory]
	[InlineData("Your Jira API token", true)]
	[InlineData("", false)]
	[InlineData(null, false)]
	public void HasDescription_ReflectsFieldDescription(string? description, bool expected)
	{
		var field = new PluginConfigurationField { Key = "Token", Label = "Token", Description = description };
		var (vm, _) = CreateVm(field);

		vm.HasDescription.Should().Be(expected);
	}

	[Theory]
	[InlineData(PluginConfigurationFieldType.Text)]
	[InlineData(PluginConfigurationFieldType.Password)]
	[InlineData(PluginConfigurationFieldType.Url)]
	[InlineData(PluginConfigurationFieldType.Number)]
	[InlineData(PluginConfigurationFieldType.Email)]
	[InlineData(PluginConfigurationFieldType.MultilineText)]
	public void IsTextInput_WhenTypeNotCheckbox_ReturnsTrue(PluginConfigurationFieldType type)
	{
		var (vm, _) = CreateVm(CreateField(type: type));

		vm.IsTextInput.Should().BeTrue();
		vm.IsCheckbox.Should().BeFalse();
	}

	[Theory]
	[InlineData("true", true)]
	[InlineData("True", true)]
	[InlineData("TRUE", true)]
	[InlineData("false", false)]
	[InlineData("False", false)]
	[InlineData("", false)]
	[InlineData("not-a-bool", false)]
	public void BoolValue_ParsesStoredValue(string stored, bool expected)
	{
		var (vm, plugin) = CreateVm(CreateField(type: PluginConfigurationFieldType.Checkbox));
		plugin.Configuration["TestKey"] = stored;

		vm.BoolValue.Should().Be(expected);
	}

	[Fact]
	public void BoolValue_WhenKeyMissing_ReturnsFalse()
	{
		var (vm, _) = CreateVm(CreateField(type: PluginConfigurationFieldType.Checkbox));

		vm.BoolValue.Should().BeFalse();
	}

	[Fact]
	public void BoolValue_SetTrue_WritesTrueString()
	{
		var (vm, plugin) = CreateVm(CreateField(type: PluginConfigurationFieldType.Checkbox));

		vm.BoolValue = true;

		plugin.Configuration["TestKey"].Should().Be("true");
	}

	[Fact]
	public void BoolValue_SetFalse_WritesFalseString()
	{
		var (vm, plugin) = CreateVm(CreateField(type: PluginConfigurationFieldType.Checkbox));
		plugin.Configuration["TestKey"] = "true";

		vm.BoolValue = false;

		plugin.Configuration["TestKey"].Should().Be("false");
	}

	[Fact]
	public void BoolValue_Set_RaisesBoolValueAndValuePropertyChanged()
	{
		var (vm, _) = CreateVm(CreateField(type: PluginConfigurationFieldType.Checkbox));
		var raised = new List<string?>();
		vm.PropertyChanged += (_, e) => raised.Add(e.PropertyName);

		vm.BoolValue = true;

		raised.Should().Contain(nameof(ConfigurationFieldViewModel.Value));
		raised.Should().Contain(nameof(ConfigurationFieldViewModel.BoolValue));
	}

	[Fact]
	public void BoolValue_SetSameValue_DoesNotRaisePropertyChanged()
	{
		var (vm, plugin) = CreateVm(CreateField(type: PluginConfigurationFieldType.Checkbox));
		plugin.Configuration["TestKey"] = "true";
		var raised = false;
		vm.PropertyChanged += (_, _) => raised = true;

		vm.BoolValue = true;

		raised.Should().BeFalse();
	}

	[Fact]
	public void Value_Set_RaisesBoolValuePropertyChanged()
	{
		var (vm, _) = CreateVm(CreateField(type: PluginConfigurationFieldType.Checkbox));
		var raised = false;
		vm.PropertyChanged += (_, e) =>
		{
			if (e.PropertyName == nameof(ConfigurationFieldViewModel.BoolValue))
			{
				raised = true;
			}
		};

		vm.Value = "true";

		raised.Should().BeTrue();
	}

	[Fact]
	public void RefreshValue_RaisesBoolValuePropertyChanged()
	{
		var (vm, _) = CreateVm(CreateField(type: PluginConfigurationFieldType.Checkbox));
		var raised = false;
		vm.PropertyChanged += (_, e) =>
		{
			if (e.PropertyName == nameof(ConfigurationFieldViewModel.BoolValue))
			{
				raised = true;
			}
		};

		vm.RefreshValue();

		raised.Should().BeTrue();
	}

	#region Secrets

	private static (ConfigurationFieldViewModel Field, PluginViewModel Plugin) StoredSecret(string stored)
	{
		var plugin = new PluginViewModel(MockPluginFactory.CreatePlugin("test-plugin", "Test",
			CreateField("Token", type: PluginConfigurationFieldType.Password)).Object);
		plugin.ApplyConfiguration(new Dictionary<string, string> { ["Token"] = stored });
		plugin.MarkApplied(plugin.ToEntry());
		return (plugin.ConfigurationFields.Single(), plugin);
	}

	[Fact]
	public void StoredSecret_LeavesTheBoxEmpty_WithTheDotsAsPlaceholder_AndCannotBeRevealed()
	{
		var (field, _) = StoredSecret("s3cret");

		field.Text.Should().BeEmpty("the stored secret never reaches the box");
		field.ShowsStoredSecret.Should().BeTrue();
		field.Placeholder.Should().Be(ConfigurationFieldViewModel.SecretMask);
		field.Value.Should().Be("s3cret", "the plugin is applied and tested with the stored value");
		field.CanReveal.Should().BeFalse();
		field.ToggleRevealCommand.CanExecute(null).Should().BeFalse();
	}

	[Fact]
	public void DefaultSecret_IsHiddenLikeAStoredOne()
	{
		var plugin = new PluginViewModel(MockPluginFactory.CreatePlugin("test-plugin", "Test",
			CreateField("Token", defaultValue: "generated", type: PluginConfigurationFieldType.Password)).Object);

		var field = plugin.ConfigurationFields.Single();

		field.Text.Should().BeEmpty();
		field.Placeholder.Should().Be(ConfigurationFieldViewModel.SecretMask);
		field.CanReveal.Should().BeFalse();
	}

	[Fact]
	public void EmptyTextFromTheView_WhileNothingWasTyped_ChangesNothing()
	{
		var (field, plugin) = StoredSecret("s3cret");

		field.Text = string.Empty;

		field.Value.Should().Be("s3cret");
		plugin.HasPendingChanges.Should().BeFalse();
		field.CanReveal.Should().BeFalse();
	}

	[Fact]
	public void Typing_ReplacesTheSecretWithExactlyWhatWasTyped_AndCanBeRevealed()
	{
		var (field, plugin) = StoredSecret("s3cret");

		field.Text = "x";

		field.Value.Should().Be("x");
		field.Text.Should().Be("x");
		field.ShowsStoredSecret.Should().BeFalse();
		plugin.HasPendingChanges.Should().BeTrue();
		field.CanReveal.Should().BeTrue();

		field.ToggleRevealCommand.Execute(null);
		field.IsRevealed.Should().BeTrue();
		field.ToggleRevealCommand.Execute(null);
		field.IsRevealed.Should().BeFalse();
	}

	[Fact]
	public void TypingThenDeletingEverything_ClearsTheSecret_AndShowsTheFieldsOwnPlaceholder()
	{
		var plugin = new PluginViewModel(MockPluginFactory.CreatePlugin("test-plugin", "Test",
			new PluginConfigurationField { Key = "Token", Label = "Token", Type = PluginConfigurationFieldType.Password, Placeholder = "Paste a token" }).Object);
		plugin.ApplyConfiguration(new Dictionary<string, string> { ["Token"] = "s3cret" });
		plugin.MarkApplied(plugin.ToEntry());
		var field = plugin.ConfigurationFields.Single();

		field.Text = "x";
		field.Text = string.Empty;

		field.Value.Should().BeEmpty();
		plugin.HasPendingChanges.Should().BeTrue();
		field.Placeholder.Should().Be("Paste a token");
	}

	[Fact]
	public void ASecretWithTheDotCharacter_IsKeptAsTyped()
	{
		var (field, _) = StoredSecret("s3cret");

		field.Text = "a●b" + ConfigurationFieldViewModel.SecretMask;

		field.Value.Should().Be("a●b" + ConfigurationFieldViewModel.SecretMask);
	}

	[Fact]
	public void TypedSecret_OnceApplied_IsHiddenAgain()
	{
		var (field, plugin) = StoredSecret("s3cret");
		field.Text = "new";
		field.ToggleRevealCommand.Execute(null);

		plugin.MarkApplied(plugin.ToEntry());

		field.Text.Should().BeEmpty();
		field.Placeholder.Should().Be(ConfigurationFieldViewModel.SecretMask);
		field.Value.Should().Be("new");
		field.IsRevealed.Should().BeFalse();
		field.CanReveal.Should().BeFalse();
	}

	[Fact]
	public void TypedSecret_ChangedWhileApplying_StaysTheUsers()
	{
		var (field, plugin) = StoredSecret("s3cret");
		field.Text = "new";
		var sent = plugin.ToEntry();
		field.Text = "newer";

		plugin.MarkApplied(sent);

		field.Text.Should().Be("newer");
		field.CanReveal.Should().BeTrue();
	}

	[Fact]
	public void EmptySecret_TypedFromScratch_CanBeRevealed()
	{
		var (field, _) = StoredSecret(string.Empty);

		field.Text.Should().BeEmpty();
		field.ShowsStoredSecret.Should().BeFalse();
		field.Text = "typed";

		field.CanReveal.Should().BeTrue();
	}

	[Fact]
	public void TextField_IsNeverMasked()
	{
		var (vm, plugin) = CreateVm(CreateField("Url"));
		plugin.Configuration["Url"] = "https://x";
		vm.RefreshValue();

		vm.Text.Should().Be("https://x");
		vm.ShowsStoredSecret.Should().BeFalse();
		vm.CanReveal.Should().BeFalse();
	}

	#endregion
}
