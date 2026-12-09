using FluentAssertions;
using WorkTracker.Avalonia.Models;
using WorkTracker.Avalonia.ViewModels;

namespace WorkTracker.Avalonia.Tests.ViewModels;

public class FavoritesSettingsViewModelTests
{
	private static FavoriteWorkItem Favorite(string name) => new() { Name = name };

	private static (FavoritesSettingsViewModel Vm, Func<int> Raised) Create(params string[] names)
	{
		var vm = new FavoritesSettingsViewModel(names.Select(Favorite));
		var raised = 0;
		vm.Changed += (_, _) => raised++;

		return (vm, () => raised);
	}

	[Fact]
	public void Changed_RaisedWhenANewItemIsSaved()
	{
		var (vm, raised) = Create();
		vm.AddCommand.Execute(null);
		vm.EditingName = "Standup";

		vm.SaveCommand.Execute(null);

		raised().Should().Be(1);
	}

	[Fact]
	public void Changed_RaisedWhenAnExistingItemIsSaved()
	{
		var (vm, raised) = Create("Old");
		vm.SelectedItem = vm.Items[0];
		vm.EditingName = "New";

		vm.SaveCommand.Execute(null);

		raised().Should().Be(1);
	}

	[Fact]
	public void Changed_NotRaisedWhenSavingWithoutAName()
	{
		var (vm, raised) = Create();
		vm.AddCommand.Execute(null);

		vm.SaveCommand.Execute(null);

		raised().Should().Be(0);
	}

	[Fact]
	public void Changed_RaisedWhenAnItemIsRemoved()
	{
		var (vm, raised) = Create("First", "Second");
		vm.SelectedItem = vm.Items[0];

		vm.RemoveCommand.Execute(null);

		raised().Should().Be(1);
	}

	[Fact]
	public void Changed_RaisedWhenAnItemIsMoved()
	{
		var (vm, raised) = Create("First", "Second", "Third");
		vm.SelectedItem = vm.Items[1];

		vm.MoveUpCommand.Execute(null);
		vm.MoveDownCommand.Execute(null);

		raised().Should().Be(2);
	}

	[Fact]
	public void Changed_NotRaisedWhenNothingCanMove()
	{
		var (vm, raised) = Create("First", "Second");
		vm.SelectedItem = vm.Items[0];

		vm.MoveUpCommand.Execute(null);

		raised().Should().Be(0);
	}

	[Fact]
	public void Changed_NotRaisedByCancellingTheEditOrStartingToAdd()
	{
		var (vm, raised) = Create("First");
		vm.SelectedItem = vm.Items[0];
		vm.EditingName = "Edited but not saved";

		vm.CancelEditCommand.Execute(null);
		vm.AddCommand.Execute(null);
		vm.CancelEditCommand.Execute(null);

		raised().Should().Be(0);
		vm.Items[0].Name.Should().Be("First");
	}

	[Fact]
	public void ToSettings_ReturnsCopiesInTheListOrder()
	{
		var (vm, _) = Create("First", "Second");
		vm.SelectedItem = vm.Items[0];
		vm.MoveDownCommand.Execute(null);

		var copies = vm.ToSettings();

		copies.Select(f => f.Name).Should().Equal("Second", "First");
		copies.Select(f => f.Id).Should().Equal(vm.Items.Select(f => f.Id));
		copies[0].Should().NotBeSameAs(vm.Items[0]);

		copies[0].Name = "Changed afterwards";
		vm.Items[0].Name.Should().Be("Second");
	}
}
