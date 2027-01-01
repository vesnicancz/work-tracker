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

	/// <summary>
	/// The stored favorites take each change the view model raises, as the settings do.
	/// </summary>
	private static (FavoritesSettingsViewModel Vm, List<FavoriteWorkItem> Stored) CreateStored(params string[] names)
	{
		var stored = names.Select(Favorite).ToList();
		var vm = new FavoritesSettingsViewModel(stored);
		vm.Changed += (_, change) => change(stored);

		return (vm, stored);
	}

	[Fact]
	public void Changes_AreMadeOnTheStoredFavoritesOneAtATime_AndKeepWhatWasAddedElsewhere()
	{
		var (vm, stored) = CreateStored("First", "Second");
		stored.Add(Favorite("Added elsewhere"));

		vm.AddCommand.Execute(null);
		vm.EditingName = "Third";
		vm.EditingTicket = "proj-3";
		vm.SaveCommand.Execute(null);
		stored.Select(f => f.Name).Should().Equal("First", "Second", "Added elsewhere", "Third");
		stored[3].TicketId.Should().Be("PROJ-3");
		stored[3].Id.Should().Be(vm.Items[2].Id);
		stored[3].Should().NotBeSameAs(vm.Items[2]);

		vm.SelectedItem = vm.Items[0];
		vm.EditingName = "First renamed";
		vm.SaveCommand.Execute(null);
		stored.Select(f => f.Name).Should().Equal("First renamed", "Second", "Added elsewhere", "Third");

		vm.MoveDownCommand.Execute(null);
		stored.Select(f => f.Name).Should().Equal("Second", "First renamed", "Added elsewhere", "Third");

		vm.RemoveCommand.Execute(null);
		stored.Select(f => f.Name).Should().Equal("Second", "Added elsewhere", "Third");
	}

	[Fact]
	public void Save_OfAFavoriteRemovedElsewhere_PutsItBack()
	{
		var (vm, stored) = CreateStored("First", "Second");
		vm.SelectedItem = vm.Items[0];
		stored.RemoveAt(0);

		vm.EditingName = "First renamed";
		vm.SaveCommand.Execute(null);

		stored.Select(f => f.Name).Should().Equal("Second", "First renamed");
	}

	[Fact]
	public void Refresh_ShowsWhatChangedElsewhereAndKeepsTheSelection()
	{
		var (vm, stored) = CreateStored("First", "Second");
		vm.SelectedItem = vm.Items[1];
		stored.Insert(0, Favorite("Added elsewhere"));
		stored[2].TicketId = "PROJ-2";

		vm.Refresh(stored);

		vm.Items.Select(f => f.Name).Should().Equal("Added elsewhere", "First", "Second");
		vm.Items[0].Should().NotBeSameAs(stored[0]);
		vm.SelectedItem.Should().BeSameAs(vm.Items[2]);
		vm.EditingTicket.Should().Be("PROJ-2", "the form was not changed, so it shows the favorite as it is now");
		vm.MoveDownCommand.CanExecute(null).Should().BeFalse();
	}

	[Fact]
	public void Refresh_KeepsTheFormOpenWithWhatTheUserTyped()
	{
		var (vm, stored) = CreateStored("First", "Second");
		vm.SelectedItem = vm.Items[0];
		vm.EditingName = "Being renamed";
		// As the list box does when its items go
		vm.Items.CollectionChanged += (_, e) =>
		{
			if (e.Action == System.Collections.Specialized.NotifyCollectionChangedAction.Reset)
			{
				vm.SelectedItem = null;
			}
		};
		var formClosed = false;
		vm.PropertyChanged += (_, e) => formClosed |= e.PropertyName == nameof(vm.IsEditFormVisible) && !vm.IsEditFormVisible;
		stored.Add(Favorite("Added elsewhere"));
		stored[0].TicketId = "PROJ-1";

		vm.Refresh(stored);

		formClosed.Should().BeFalse();
		vm.SelectedItem.Should().BeSameAs(vm.Items[0]);
		vm.EditingName.Should().Be("Being renamed");
		vm.EditingTicket.Should().Be("PROJ-1", "the user has not touched the ticket");

		vm.SaveCommand.Execute(null);
		stored.Select(f => f.Name).Should().Equal("Being renamed", "Second", "Added elsewhere");
		stored[0].TicketId.Should().Be("PROJ-1", "saving the new name doesn't put the old ticket back");
	}

	[Fact]
	public void Refresh_WhileAdding_KeepsTheNewFavoriteInTheForm()
	{
		var (vm, stored) = CreateStored("First");
		vm.SelectedItem = vm.Items[0];
		vm.AddCommand.Execute(null);
		vm.EditingName = "Being added";
		stored.Add(Favorite("Added elsewhere"));

		vm.Refresh(stored);

		vm.IsAdding.Should().BeTrue();
		vm.EditingName.Should().Be("Being added");
		vm.Items.Should().HaveCount(2);

		vm.CancelEditCommand.Execute(null);
		vm.SelectedItem.Should().BeSameAs(vm.Items[0], "the row selected before adding is selected again");
	}

	[Fact]
	public void Refresh_SelectedFavoriteRemovedElsewhere_ClosesAnUnchangedFormAndTurnsAChangedOneIntoANewFavorite()
	{
		var (unchanged, stored) = CreateStored("First", "Second");
		unchanged.SelectedItem = unchanged.Items[0];
		var changed = new FavoritesSettingsViewModel(stored);
		changed.SelectedItem = changed.Items[0];
		changed.EditingName = "Being renamed";
		stored.RemoveAt(0);

		unchanged.Refresh(stored);
		changed.Refresh(stored);

		unchanged.SelectedItem.Should().BeNull();
		unchanged.IsEditFormVisible.Should().BeFalse();
		unchanged.EditingName.Should().BeEmpty();
		changed.SelectedItem.Should().BeNull();
		changed.IsAdding.Should().BeTrue();
		changed.EditingName.Should().Be("Being renamed");
	}

	[Fact]
	public void Refresh_WithTheSameFavorites_TouchesNothing()
	{
		var (vm, stored) = CreateStored("First", "Second");
		var first = vm.Items[0];
		vm.SelectedItem = first;
		vm.EditingName = "Being renamed";

		vm.Refresh(stored);

		vm.Items[0].Should().BeSameAs(first);
		vm.SelectedItem.Should().BeSameAs(first);
		vm.EditingName.Should().Be("Being renamed");
	}
}
