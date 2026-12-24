using FluentAssertions;
using Moq;
using WorkTracker.Plugin.Abstractions;
using WorkTracker.Tests.Common.Helpers;
using WorkTracker.Avalonia.ViewModels;

namespace WorkTracker.Avalonia.Tests.ViewModels;

public class PluginViewModelTests
{
	// --- Tile and kind ---

	[Fact]
	public void Tile_IsWhatTheMetadataAsksFor()
	{
		var mock = new Mock<IWorklogUploadPlugin>();
		mock.Setup(p => p.Metadata).Returns(new PluginMetadata { Id = "t", Name = "T", Version = new Version(1, 0), Author = "A", IconName = "clock-arrow-up", IconColor = "#0B6BD3" });
		mock.Setup(p => p.GetConfigurationFields()).Returns([]);

		var vm = new PluginViewModel(mock.Object);

		vm.IconName.Should().Be("clock-arrow-up");
		vm.IconColor.Should().Be("#0B6BD3");
		vm.Kind.Should().Be(PluginKind.WorklogUpload);
	}

	[Fact]
	public void Tile_WithoutMetadata_IsLeftToTheFallback()
	{
		var vm = new PluginViewModel(MockPluginFactory.CreatePlugin("p", "P").Object);

		vm.IconName.Should().BeNull();
		vm.IconColor.Should().BeNull();
		vm.Kind.Should().Be(PluginKind.ControlAndIndication);
	}

	[Fact]
	public void ConnectionDetailRows_MaskASecret_ButCopyItsValue()
	{
		var mock = MockPluginFactory.CreatePlugin("p", "P");
		mock.As<IConnectionDetailsProvider>()
			.Setup(p => p.GetConnectionDetails(It.IsAny<IReadOnlyDictionary<string, string>>()))
			.Returns([new PluginConnectionDetail("Address", "http://localhost"), new PluginConnectionDetail("Header", "Bearer x", IsSecret: true)]);

		var vm = new PluginViewModel(mock.Object);

		vm.ConnectionDetailRows.Select(row => row.DisplayValue).Should().Equal("http://localhost", ConfigurationFieldViewModel.SecretMask);
		vm.ConnectionDetailRows[1].Detail.Value.Should().Be("Bearer x");
		vm.HasSecretConnectionDetail.Should().BeTrue();
	}

	// --- Connection details ---

	[Fact]
	public void ConnectionDetails_FollowTheEditedConfiguration()
	{
		var mock = MockPluginFactory.CreatePlugin("p", "P", new PluginConfigurationField { Key = "port", Label = "Port", DefaultValue = "1" });
		mock.As<IConnectionDetailsProvider>()
			.Setup(p => p.GetConnectionDetails(It.IsAny<IReadOnlyDictionary<string, string>>()))
			.Returns((IReadOnlyDictionary<string, string> c) => [new PluginConnectionDetail("Address", c["port"])]);
		var vm = new PluginViewModel(mock.Object);
		vm.ConnectionDetails.Single().Value.Should().Be("1");

		vm.ApplyConfiguration(new Dictionary<string, string> { ["port"] = "2" });
		vm.ConnectionDetails.Single().Value.Should().Be("2");

		vm.ConfigurationFields.Single().Value = "3";
		vm.ConnectionDetails.Single().Value.Should().Be("3");
	}

	[Fact]
	public void ConnectionDetails_PluginWithoutThem_AreEmpty()
	{
		var vm = new PluginViewModel(MockPluginFactory.CreatePlugin().Object);

		vm.HasConnectionDetails.Should().BeFalse();
	}

	// --- Metadata properties ---

	[Fact]
	public void Name_ReturnsPluginName()
	{
		var vm = new PluginViewModel(MockPluginFactory.CreatePlugin(name: "Test Plugin").Object);

		vm.Name.Should().Be("Test Plugin");
	}

	[Fact]
	public void Version_ReturnsPluginVersion()
	{
		var mock = MockPluginFactory.CreatePlugin();
		mock.Setup(p => p.Metadata).Returns(MockPluginFactory.CreateMetadata(version: new Version(2, 1, 0)));
		var vm = new PluginViewModel(mock.Object);

		vm.Version.Should().Be("2.1.0");
	}

	[Fact]
	public void Author_ReturnsPluginAuthor()
	{
		var mock = MockPluginFactory.CreatePlugin();
		mock.Setup(p => p.Metadata).Returns(MockPluginFactory.CreateMetadata(author: "Test Author"));
		var vm = new PluginViewModel(mock.Object);

		vm.Author.Should().Be("Test Author");
	}

	[Fact]
	public void Description_ReturnsPluginDescription()
	{
		var mock = MockPluginFactory.CreatePlugin();
		mock.Setup(p => p.Metadata).Returns(MockPluginFactory.CreateMetadata(description: "A test plugin"));
		var vm = new PluginViewModel(mock.Object);

		vm.Description.Should().Be("A test plugin");
	}

	[Fact]
	public void Description_WhenNull_ReturnsEmpty()
	{
		var mock = MockPluginFactory.CreatePlugin();
		mock.Setup(p => p.Metadata).Returns(MockPluginFactory.CreateMetadata(description: null));
		var vm = new PluginViewModel(mock.Object);

		vm.Description.Should().BeEmpty();
	}

	// --- Configuration fields ---

	[Fact]
	public void Constructor_CreatesFieldViewModels()
	{
		var fields = new[]
		{
			new PluginConfigurationField { Key = "url", Label = "URL" },
			new PluginConfigurationField { Key = "token", Label = "Token" }
		};
		var vm = new PluginViewModel(MockPluginFactory.CreatePlugin(fields: fields).Object);

		vm.ConfigurationFields.Should().HaveCount(2);
		vm.ConfigurationFields[0].Key.Should().Be("url");
		vm.ConfigurationFields[1].Key.Should().Be("token");
	}

	[Fact]
	public void Constructor_AppliesDefaultValues()
	{
		var fields = new[]
		{
			new PluginConfigurationField { Key = "baseUrl", Label = "Base URL", DefaultValue = "https://api.example.com" },
			new PluginConfigurationField { Key = "token", Label = "Token" }
		};
		var vm = new PluginViewModel(MockPluginFactory.CreatePlugin(fields: fields).Object);

		vm.Configuration["baseUrl"].Should().Be("https://api.example.com");
		vm.Configuration.Should().NotContainKey("token");
	}

	[Fact]
	public void Constructor_NoFields_CreatesEmptyCollections()
	{
		var vm = new PluginViewModel(MockPluginFactory.CreatePlugin().Object);

		vm.ConfigurationFields.Should().BeEmpty();
		vm.Configuration.Should().BeEmpty();
	}

	// --- SupportsTestConnection ---

	[Fact]
	public void SupportsTestConnection_NonTestablePlugin_ReturnsFalse()
	{
		var vm = new PluginViewModel(MockPluginFactory.CreatePlugin().Object);

		vm.SupportsTestConnection.Should().BeFalse();
	}

	[Fact]
	public void SupportsTestConnection_TestablePlugin_ReturnsTrue()
	{
		var vm = new PluginViewModel(MockPluginFactory.CreateTestablePlugin().Object);

		vm.SupportsTestConnection.Should().BeTrue();
	}

	// --- IsEnabled ---

	[Fact]
	public void IsEnabled_DefaultsFalse()
	{
		var vm = new PluginViewModel(MockPluginFactory.CreatePlugin().Object);

		vm.IsEnabled.Should().BeFalse();
	}

	[Fact]
	public void IsEnabled_Set_RaisesPropertyChanged()
	{
		var vm = new PluginViewModel(MockPluginFactory.CreatePlugin().Object);
		var raised = false;
		vm.PropertyChanged += (_, e) =>
		{
			if (e.PropertyName == nameof(PluginViewModel.IsEnabled))
			{
				raised = true;
			}
		};

		vm.IsEnabled = true;

		raised.Should().BeTrue();
		vm.IsEnabled.Should().BeTrue();
	}

	// --- Plugin reference ---

	[Fact]
	public void Plugin_ReturnsOriginalPlugin()
	{
		var plugin = MockPluginFactory.CreatePlugin().Object;
		var vm = new PluginViewModel(plugin);

		vm.Plugin.Should().BeSameAs(plugin);
	}

	// --- Pending changes ---

	private static PluginViewModel CardOf(params PluginConfigurationField[] fields)
	{
		var vm = new PluginViewModel(MockPluginFactory.CreatePlugin("p", "P", fields).Object);
		vm.MarkApplied(vm.ToEntry());
		return vm;
	}

	private static PluginConfigurationField Field(string key, string? defaultValue = null) =>
		new() { Key = key, Label = key, DefaultValue = defaultValue };

	[Fact]
	public void HasPendingChanges_BeforeAnythingIsKnownToBeApplied_IsTrue()
	{
		var vm = new PluginViewModel(MockPluginFactory.CreatePlugin().Object);

		vm.HasPendingChanges.Should().BeTrue();
	}

	[Fact]
	public void HasPendingChanges_AfterMarkApplied_IsFalse()
	{
		var vm = CardOf(Field("Url", "https://default"));

		vm.HasPendingChanges.Should().BeFalse();
	}

	[Fact]
	public void HasPendingChanges_AfterEditingAField_IsTrueAndRaised()
	{
		var vm = CardOf(Field("Url", "https://default"));
		using var monitor = vm.Monitor();

		vm.ConfigurationFields.Single().Value = "https://edited";

		vm.HasPendingChanges.Should().BeTrue();
		monitor.Should().RaisePropertyChangeFor(x => x.HasPendingChanges);
	}

	[Fact]
	public void HasPendingChanges_FieldEditedBackToTheAppliedValue_IsFalse()
	{
		var vm = CardOf(Field("Url", "https://default"));

		vm.ConfigurationFields.Single().Value = "https://edited";
		vm.ConfigurationFields.Single().Value = "https://default";

		vm.HasPendingChanges.Should().BeFalse();
	}

	[Fact]
	public void HasPendingChanges_FieldFilledThatWasEmpty_IsTrue()
	{
		var vm = CardOf(Field("Token"));

		vm.ConfigurationFields.Single().Value = "secret";

		vm.HasPendingChanges.Should().BeTrue();
	}

	[Fact]
	public void HasPendingChanges_AfterTogglingIsEnabled_IsTrueAndRaised()
	{
		var vm = CardOf();
		using var monitor = vm.Monitor();

		vm.IsEnabled = true;

		vm.HasPendingChanges.Should().BeTrue();
		monitor.Should().RaisePropertyChangeFor(x => x.HasPendingChanges);

		vm.IsEnabled = false;

		vm.HasPendingChanges.Should().BeFalse();
	}

	[Fact]
	public void MarkApplied_RecordsTheEntryAsTheStoredState()
	{
		var vm = CardOf(Field("Url"));
		vm.IsEnabled = true;
		vm.ConfigurationFields.Single().Value = "https://edited";

		vm.MarkApplied(vm.ToEntry());

		vm.HasPendingChanges.Should().BeFalse();
	}

	[Fact]
	public void MarkApplied_WithAnOlderEntry_KeepsWhatWasEditedSinceAsPending()
	{
		var vm = CardOf(Field("Url", "https://one"));
		var sent = vm.ToEntry();

		vm.ConfigurationFields.Single().Value = "https://two";
		vm.MarkApplied(sent);

		vm.HasPendingChanges.Should().BeTrue();
	}

	[Fact]
	public void MarkApplied_ClearsTheApplyError()
	{
		var vm = CardOf();
		vm.ApplyError = "Bad colour";

		vm.MarkApplied(vm.ToEntry());

		vm.ApplyError.Should().BeNull();
		vm.HasApplyError.Should().BeFalse();
	}

	[Fact]
	public void ApplyError_Set_RaisesHasApplyError()
	{
		var vm = CardOf();
		using var monitor = vm.Monitor();

		vm.ApplyError = "Bad colour";

		vm.HasApplyError.Should().BeTrue();
		monitor.Should().RaisePropertyChangeFor(x => x.HasApplyError);
	}

	[Fact]
	public void ApplyConfiguration_KeepsAKeyWithoutAFieldInTheEntry()
	{
		var vm = new PluginViewModel(MockPluginFactory.CreatePlugin("p", "P", Field("Url")).Object);

		vm.ApplyConfiguration(new Dictionary<string, string> { ["Url"] = "https://stored", ["Hidden"] = "kept" });
		vm.MarkApplied(vm.ToEntry());

		vm.HasPendingChanges.Should().BeFalse();
		vm.ToEntry().Configuration.Should().Contain("Hidden", "kept");
	}
}
