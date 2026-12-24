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
	public void Save_WritesTheProjectCodeOfTheTicketInUpperCase()
	{
		var (vm, _) = Create();
		vm.AddCommand.Execute(null);
		vm.EditingName = "Standup";
		vm.EditingTicket = "ito-55";

		vm.SaveCommand.Execute(null);

		vm.Items.Single().TicketId.Should().Be("ITO-55");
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
	public void CancellingAnAddition_ReturnsToTheRowSelectedBefore()
	{
		var (vm, _) = Create("First", "Second");
		vm.SelectedItem = vm.Items[1];

		vm.AddCommand.Execute(null);
		vm.EditingName = "Unfinished";
		vm.CancelEditCommand.Execute(null);

		vm.SelectedItem.Should().BeSameAs(vm.Items[1]);
		vm.IsAdding.Should().BeFalse();
		vm.IsEditFormVisible.Should().BeTrue();
		vm.EditingName.Should().Be("Second");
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

	[Theory]
	[InlineData(0, 2, new[] { "Second", "Third", "First" })]
	[InlineData(2, 0, new[] { "Third", "First", "Second" })]
	[InlineData(1, 2, new[] { "First", "Third", "Second" })]
	public void Move_PutsTheItemAtTheIndex_AndKeepsItSelected(int from, int to, string[] expected)
	{
		var (vm, raised) = Create("First", "Second", "Third");
		var moved = vm.Items[from];

		vm.MoveCommand.Execute(new ListMove(from, to));

		vm.Items.Select(f => f.Name).Should().Equal(expected);
		vm.SelectedItem.Should().BeSameAs(moved);
		raised().Should().Be(1);
	}

	[Theory]
	[InlineData(0, 0)]
	[InlineData(-1, 0)]
	[InlineData(0, 3)]
	[InlineData(3, 1)]
	public void Move_ToTheSamePlaceOrOutOfTheList_CannotRun(int from, int to)
	{
		var (vm, _) = Create("First", "Second", "Third");

		vm.MoveCommand.CanExecute(new ListMove(from, to)).Should().BeFalse();
		vm.MoveCommand.CanExecute(null).Should().BeFalse();
	}

	[Fact]
	public void MoveUpAndDown_CannotRunPastTheEnds()
	{
		var (vm, _) = Create("First", "Second");

		vm.SelectedItem = vm.Items[0];
		vm.MoveUpCommand.CanExecute(null).Should().BeFalse();
		vm.MoveDownCommand.CanExecute(null).Should().BeTrue();

		vm.SelectedItem = vm.Items[1];
		vm.MoveUpCommand.CanExecute(null).Should().BeTrue();
		vm.MoveDownCommand.CanExecute(null).Should().BeFalse();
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
