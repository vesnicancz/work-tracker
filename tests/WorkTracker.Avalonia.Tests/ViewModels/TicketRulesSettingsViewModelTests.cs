using FluentAssertions;
using WorkTracker.Avalonia.Models;
using WorkTracker.Avalonia.ViewModels;

namespace WorkTracker.Avalonia.Tests.ViewModels;

public class TicketRulesSettingsViewModelTests
{
	private static TicketRule Rule(string text, string ticketId = "ARCH-42") => new() { Text = text, TicketId = ticketId };

	private static (TicketRulesSettingsViewModel Vm, Func<int> Raised) Create(params TicketRule[] rules)
	{
		var vm = new TicketRulesSettingsViewModel(rules);
		var raised = 0;
		vm.Changed += (_, _) => raised++;

		return (vm, () => raised);
	}

	[Fact]
	public void Save_AddsTheNewRuleTrimmedWithTheProjectCodeInUpperCase()
	{
		var (vm, raised) = Create();
		vm.AddCommand.Execute(null);
		vm.EditingMatch = TicketRuleMatch.Exact;
		vm.EditingText = "  Standup KLOW ";
		vm.EditingTicket = " mo-3139 ";

		vm.SaveCommand.Execute(null);

		vm.Items.Should().Equal(new TicketRule { Match = TicketRuleMatch.Exact, Text = "Standup KLOW", TicketId = "MO-3139" });
		vm.SelectedItem.Should().Be(vm.Items[0]);
		vm.IsAdding.Should().BeFalse();
		raised().Should().Be(1);
	}

	[Fact]
	public void Save_ReplacesTheSelectedRuleInItsPlace()
	{
		var (vm, raised) = Create(Rule("First"), Rule("Second"), Rule("Third"));
		vm.SelectedItem = vm.Items[1];
		vm.EditingText = "Changed";

		vm.SaveCommand.Execute(null);

		vm.Items.Select(rule => rule.Text).Should().Equal("First", "Changed", "Third");
		vm.SelectedItem.Should().Be(vm.Items[1]);
		raised().Should().Be(1);
	}

	[Fact]
	public void Save_ANewRuleForTitlesAnotherRuleMatches_TakesItsPlace()
	{
		var (vm, raised) = Create(Rule("First"), Rule("Standup", "ARCH-42"), Rule("Third"));
		vm.AddCommand.Execute(null);
		vm.EditingText = " standup ";
		vm.EditingTicket = "MO-3139";

		vm.SaveCommand.Execute(null);

		vm.Items.Should().Equal(Rule("First"), Rule("standup", "MO-3139"), Rule("Third"));
		vm.SelectedItem.Should().Be(vm.Items[1]);
		raised().Should().Be(1);
	}

	[Fact]
	public void Save_AnEditedRuleForTitlesAnotherRuleMatches_LeavesOnlyTheEditedOne()
	{
		var (vm, _) = Create(Rule("Standup", "ARCH-42"), Rule("Weekly", "ITO-55"), Rule("Third"));
		vm.SelectedItem = vm.Items[1];
		vm.EditingText = "STANDUP";

		vm.SaveCommand.Execute(null);

		vm.Items.Should().Equal(Rule("STANDUP", "ITO-55"), Rule("Third"));
		vm.SelectedItem.Should().Be(vm.Items[0]);
	}

	[Fact]
	public void Save_TheSameTextComparedAnotherWay_IsAnotherRule()
	{
		var (vm, _) = Create(Rule("Standup"));
		vm.AddCommand.Execute(null);
		vm.EditingMatch = TicketRuleMatch.Exact;
		vm.EditingText = "Standup";
		vm.EditingTicket = "MO-3139";

		vm.SaveCommand.Execute(null);

		vm.Items.Should().HaveCount(2);
	}

	[Fact]
	public void Save_KeepsTheFormOpen_WhenTheListDropsItsSelectionOfTheReplacedRule()
	{
		var (vm, _) = Create(Rule("First"), Rule("Second"));
		// As the list box does when the selected item is replaced
		vm.Items.CollectionChanged += (_, e) =>
		{
			if (e.Action == System.Collections.Specialized.NotifyCollectionChangedAction.Replace)
			{
				vm.SelectedItem = null;
			}
		};
		vm.SelectedItem = vm.Items[1];
		vm.EditingTicket = "MO-3139";
		var formClosed = false;
		vm.PropertyChanged += (_, e) => formClosed |= e.PropertyName == nameof(vm.IsEditFormVisible) && !vm.IsEditFormVisible;

		vm.SaveCommand.Execute(null);

		formClosed.Should().BeFalse();
		vm.SelectedItem.Should().Be(Rule("Second", "MO-3139")).And.BeSameAs(vm.Items[1]);
	}

	[Fact]
	public void ARuleOfAKindFromALaterVersion_CanBeRemovedButNotEdited()
	{
		var later = new TicketRule { Match = (TicketRuleMatch)2, Text = "^Standup", TicketId = "ARCH-42" };
		var (vm, _) = Create(later);

		vm.SelectedItem = vm.Items[0];
		vm.EditingText = "Standup";
		vm.EditingTicket = "MO-3139";

		vm.IsEditFormVisible.Should().BeFalse();
		vm.SaveCommand.CanExecute(null).Should().BeFalse();
		vm.SaveCommand.Execute(null);
		vm.Items.Should().Equal(later);
		vm.RemoveCommand.CanExecute(null).Should().BeTrue();
	}

	[Theory]
	[InlineData("", "ARCH-42")]
	[InlineData("   ", "ARCH-42")]
	[InlineData("Standup", "")]
	[InlineData("Standup", "  ")]
	public void Save_NeedsATextAndATicket(string text, string ticket)
	{
		var (vm, raised) = Create();
		vm.AddCommand.Execute(null);
		vm.EditingText = text;
		vm.EditingTicket = ticket;

		vm.SaveCommand.CanExecute(null).Should().BeFalse();
		vm.SaveCommand.Execute(null);

		vm.Items.Should().BeEmpty();
		raised().Should().Be(0);
	}

	[Fact]
	public void SelectingARule_FillsTheForm()
	{
		var (vm, _) = Create(new TicketRule { Match = TicketRuleMatch.Exact, Text = "New Core status", TicketId = "ARCH-42" });

		vm.SelectedItem = vm.Items[0];

		vm.EditingMatch.Should().Be(TicketRuleMatch.Exact);
		vm.EditingText.Should().Be("New Core status");
		vm.EditingTicket.Should().Be("ARCH-42");
		vm.IsEditFormVisible.Should().BeTrue();
	}

	[Fact]
	public void Add_OpensAnEmptyForm_AndCancelGoesBackToTheSelectedRule()
	{
		var (vm, raised) = Create(Rule("First"));
		vm.SelectedItem = vm.Items[0];

		vm.AddCommand.Execute(null);

		vm.IsAdding.Should().BeTrue();
		vm.SelectedItem.Should().BeNull();
		vm.EditingText.Should().BeEmpty();
		vm.EditingTicket.Should().BeEmpty();

		vm.CancelEditCommand.Execute(null);

		vm.IsAdding.Should().BeFalse();
		vm.SelectedItem.Should().Be(vm.Items[0]);
		vm.EditingText.Should().Be("First");
		raised().Should().Be(0);
	}

	[Fact]
	public void Remove_SelectsTheRuleThatTakesItsPlace()
	{
		var (vm, raised) = Create(Rule("First"), Rule("Second"));
		vm.SelectedItem = vm.Items[1];

		vm.RemoveCommand.Execute(null);

		vm.Items.Select(rule => rule.Text).Should().Equal("First");
		vm.SelectedItem.Should().Be(vm.Items[0]);
		raised().Should().Be(1);
	}

	[Fact]
	public void Remove_TheLastRule_ClosesTheForm()
	{
		var (vm, _) = Create(Rule("Only"));
		vm.SelectedItem = vm.Items[0];

		vm.RemoveCommand.Execute(null);

		vm.Items.Should().BeEmpty();
		vm.IsEditFormVisible.Should().BeFalse();
		vm.RemoveCommand.CanExecute(null).Should().BeFalse();
	}

	/// <summary>
	/// The stored rules take each change the view model raises, as the settings do.
	/// </summary>
	private static (TicketRulesSettingsViewModel Vm, List<TicketRule> Stored) CreateStored(params TicketRule[] rules)
	{
		var stored = rules.ToList();
		var vm = new TicketRulesSettingsViewModel(stored);
		vm.Changed += (_, change) => change(stored);

		return (vm, stored);
	}

	[Fact]
	public void Changes_AreMadeOnTheStoredRulesOneAtATime_AndKeepWhatWasAddedElsewhere()
	{
		var (vm, stored) = CreateStored(Rule("First"), Rule("Second"));
		stored.Add(Rule("Added elsewhere"));

		vm.AddCommand.Execute(null);
		vm.EditingText = "Third";
		vm.EditingTicket = "mo-3";
		vm.SaveCommand.Execute(null);
		stored.Should().Equal(Rule("First"), Rule("Second"), Rule("Added elsewhere"), Rule("Third", "MO-3"));

		vm.SelectedItem = vm.Items[0];
		vm.EditingText = "First renamed";
		vm.SaveCommand.Execute(null);
		stored.Should().Equal(Rule("First renamed"), Rule("Second"), Rule("Added elsewhere"), Rule("Third", "MO-3"));

		vm.RemoveCommand.Execute(null);
		stored.Should().Equal(Rule("Second"), Rule("Added elsewhere"), Rule("Third", "MO-3"));
	}

	[Fact]
	public void Save_OfARuleWhoseTicketChangedElsewhere_ReplacesThatRule()
	{
		var (vm, stored) = CreateStored(Rule("First"), Rule("Second"));
		vm.SelectedItem = vm.Items[0];
		stored[0] = Rule("First", "MO-1");

		vm.EditingText = "First renamed";
		vm.SaveCommand.Execute(null);

		stored.Should().Equal(Rule("First renamed"), Rule("Second"));
	}

	[Fact]
	public void Remove_OfARuleOfAKindFromALaterVersion_RemovesItFromTheStoredRules()
	{
		var later = new TicketRule { Match = (TicketRuleMatch)2, Text = "Standup", TicketId = "ARCH-42" };
		var (vm, stored) = CreateStored(Rule("Standup"), later);
		vm.SelectedItem = vm.Items[1];

		vm.RemoveCommand.Execute(null);

		stored.Should().Equal(Rule("Standup"));
	}

	[Fact]
	public void Refresh_ShowsWhatChangedElsewhereAndKeepsTheSelection()
	{
		var (vm, stored) = CreateStored(Rule("First"), Rule("Second"));
		vm.SelectedItem = vm.Items[1];
		var notified = new List<string?>();
		vm.PropertyChanged += (_, e) => notified.Add(e.PropertyName);
		stored.Insert(0, Rule("Added elsewhere"));

		vm.Refresh(stored);

		vm.Items.Should().Equal(Rule("Added elsewhere"), Rule("First"), Rule("Second"));
		vm.SelectedItem.Should().BeSameAs(vm.Items[2]);
		notified.Should().Contain(nameof(vm.SelectedItem), "the list lost its selection and has to take it again");
	}

	[Fact]
	public void Refresh_OfTheSelectedRule_ShowsItsNewTicketInAnUnchangedForm()
	{
		var (vm, stored) = CreateStored(Rule("First"));
		vm.SelectedItem = vm.Items[0];
		stored[0] = Rule("First", "MO-1");

		vm.Refresh(stored);

		vm.SelectedItem.Should().Be(Rule("First", "MO-1"));
		vm.EditingTicket.Should().Be("MO-1");
	}

	[Fact]
	public void Refresh_KeepsTheFormOpenWithWhatTheUserTyped()
	{
		var (vm, stored) = CreateStored(Rule("First"), Rule("Second"));
		vm.SelectedItem = vm.Items[0];
		vm.EditingTicket = "MO-9";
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
		stored.Add(Rule("Added elsewhere"));

		vm.Refresh(stored);

		formClosed.Should().BeFalse();
		vm.SelectedItem.Should().BeSameAs(vm.Items[0]);
		vm.EditingTicket.Should().Be("MO-9");
	}

	[Fact]
	public void Refresh_OfTheSelectedRule_ShowsItsNewTicketNextToATextTheUserIsChanging()
	{
		var (vm, stored) = CreateStored(Rule("Standup"));
		vm.SelectedItem = vm.Items[0];
		vm.EditingText = "Daily standup";
		stored[0] = Rule("Standup", "MO-9");

		vm.Refresh(stored);

		vm.EditingText.Should().Be("Daily standup");
		vm.EditingTicket.Should().Be("MO-9", "the user has not touched the ticket");

		vm.SaveCommand.Execute(null);
		stored.Should().Equal(Rule("Daily standup", "MO-9"));
	}

	[Fact]
	public void StartNew_OpensTheFormOfANewRuleWithWhatItIsGiven_AndCancelGoesBackToTheSelectedRule()
	{
		var (vm, stored) = CreateStored(Rule("First"));
		vm.SelectedItem = vm.Items[0];

		vm.StartNew("Standup", "MO-9");

		vm.IsAdding.Should().BeTrue();
		(vm.EditingMatch, vm.EditingText, vm.EditingTicket).Should().Be((TicketRuleMatch.Contains, "Standup", "MO-9"));
		stored.Should().Equal(Rule("First"));

		vm.CancelEditCommand.Execute(null);
		vm.SelectedItem.Should().BeSameAs(vm.Items[0]);

		vm.StartNew("Standup", "MO-9");
		vm.SaveCommand.Execute(null);
		stored.Should().Equal(Rule("First"), Rule("Standup", "MO-9"));
	}

	[Fact]
	public void Refresh_WhileAdding_KeepsTheNewRuleInTheForm()
	{
		var (vm, stored) = CreateStored(Rule("First"));
		vm.AddCommand.Execute(null);
		vm.EditingText = "Being added";
		stored.Add(Rule("Added elsewhere"));

		vm.Refresh(stored);

		vm.IsAdding.Should().BeTrue();
		vm.EditingText.Should().Be("Being added");
		vm.Items.Should().HaveCount(2);
	}

	[Fact]
	public void Refresh_SelectedRuleRemovedElsewhere_ClosesAnUnchangedFormAndTurnsAChangedOneIntoANewRule()
	{
		var (unchanged, stored) = CreateStored(Rule("First"), Rule("Second"));
		unchanged.SelectedItem = unchanged.Items[0];
		var changed = new TicketRulesSettingsViewModel(stored);
		changed.SelectedItem = changed.Items[0];
		changed.EditingTicket = "MO-9";
		stored.RemoveAt(0);

		unchanged.Refresh(stored);
		changed.Refresh(stored);

		unchanged.SelectedItem.Should().BeNull();
		unchanged.IsEditFormVisible.Should().BeFalse();
		unchanged.EditingText.Should().BeEmpty();
		changed.SelectedItem.Should().BeNull();
		changed.IsAdding.Should().BeTrue();
		changed.EditingText.Should().Be("First");
		changed.EditingTicket.Should().Be("MO-9");
	}
}
