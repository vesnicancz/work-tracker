using System.Collections.ObjectModel;
using System.Windows.Input;
using CommunityToolkit.Mvvm.Input;
using WorkTracker.Avalonia.Helpers;
using WorkTracker.Avalonia.Models;

namespace WorkTracker.Avalonia.ViewModels;

/// <summary>
/// The Ticket rules tab of the Settings window: the list and the form editing one of its rules
/// </summary>
public class TicketRulesSettingsViewModel : ViewModelBase
{
	private TicketRule? _selectedItem;
	private TicketRule? _selectedBeforeAdding;
	private TicketRuleMatch _editingMatch;
	private string _editingText = string.Empty;
	private string _editingTicket = string.Empty;
	private bool _isAdding;
	private bool _isReplacing;

	public TicketRulesSettingsViewModel(IEnumerable<TicketRule> rules)
	{
		foreach (var rule in rules)
		{
			Items.Add(rule);
		}

		AddCommand = new RelayCommand(Add);
		SaveCommand = new RelayCommand(Save, CanSave);
		CancelEditCommand = new RelayCommand(CancelEdit);
		RemoveCommand = new RelayCommand(Remove, () => SelectedItem != null);
	}

	public ObservableCollection<TicketRule> Items { get; } = new();

	public TicketRule? SelectedItem
	{
		get => _selectedItem;
		set
		{
			// The list drops its selection when the saved rule takes the place of the selected one, and
			// while Refresh fills it again. The rule is selected right after, and the form must not close
			// and lose the focus meanwhile.
			if (_isReplacing && value == null)
			{
				return;
			}

			if (SetProperty(ref _selectedItem, value))
			{
				RemoveCommand.NotifyCanExecuteChanged();
				SaveCommand.NotifyCanExecuteChanged();
				OnPropertyChanged(nameof(IsEditFormVisible));

				if (value != null)
				{
					IsAdding = false;
					ShowInForm(value);
				}
			}
		}
	}

	public TicketRuleMatch EditingMatch
	{
		get => _editingMatch;
		set => SetProperty(ref _editingMatch, value);
	}

	public string EditingText
	{
		get => _editingText;
		set
		{
			if (SetProperty(ref _editingText, value))
			{
				SaveCommand.NotifyCanExecuteChanged();
			}
		}
	}

	public string EditingTicket
	{
		get => _editingTicket;
		set
		{
			if (SetProperty(ref _editingTicket, value))
			{
				SaveCommand.NotifyCanExecuteChanged();
			}
		}
	}

	public bool IsAdding
	{
		get => _isAdding;
		set
		{
			if (SetProperty(ref _isAdding, value))
			{
				OnPropertyChanged(nameof(IsEditFormVisible));
				SaveCommand.NotifyCanExecuteChanged();
			}
		}
	}

	/// <summary>
	/// A rule of a kind from a later version has no form: saving it here would turn it into another kind.
	/// </summary>
	public bool IsEditFormVisible => IsAdding || SelectedItem is { IsKnownMatch: true };

	/// <summary>
	/// Raised when the list changed: a rule saved or removed. Comes with that one change, to make on
	/// the stored rules as they are by then, which something else may have changed meanwhile.
	/// </summary>
	public event EventHandler<Action<List<TicketRule>>>? Changed;

	public IRelayCommand AddCommand { get; }
	public IRelayCommand SaveCommand { get; }
	public ICommand CancelEditCommand { get; }
	public IRelayCommand RemoveCommand { get; }

	/// <summary>
	/// Shows the rules as they are stored now, after something else changed them. The selection stays
	/// on the rule that matches the same titles, and its form keeps what the user has changed in it and
	/// takes the rest from what is stored, so that saving it doesn't put back what something else has
	/// changed. For a rule that is gone a changed form becomes the form of a new one.
	/// </summary>
	public void Refresh(IReadOnlyList<TicketRule> stored)
	{
		if (Items.SequenceEqual(stored))
		{
			return;
		}

		var selected = SelectedItem;
		var selectedBeforeAdding = _selectedBeforeAdding;
		var isFormChanged = selected is { IsKnownMatch: true } && IsFormChanged(selected);
		var form = (EditingMatch, EditingText, EditingTicket);

		_isReplacing = true;
		try
		{
			Items.Clear();
			foreach (var rule in stored)
			{
				Items.Add(rule);
			}
		}
		finally
		{
			_isReplacing = false;
		}

		_selectedBeforeAdding = selectedBeforeAdding == null ? null : Items.FirstOrDefault(selectedBeforeAdding.MatchesTheSameAs);
		if (selected == null)
		{
			return;
		}

		var current = Items.FirstOrDefault(selected.MatchesTheSameAs);
		if (current != null)
		{
			Reselect(current);
			if (!isFormChanged)
			{
				ShowInForm(current);
			}
			else if (EditingTicket == selected.TicketId)
			{
				// The match and the text are the same in both, or the user has changed them
				EditingTicket = current.TicketId;
			}
		}
		else if (isFormChanged)
		{
			// Adding first, so the form stays open while the selection goes
			IsAdding = true;
			SelectedItem = null;
			(EditingMatch, EditingText, EditingTicket) = form;
		}
		else
		{
			SelectedItem = null;
			ClearEditingFields();
		}
	}

	/// <summary>
	/// The list lost its selection while it was filled again and this view model kept it. Going through
	/// no selection makes the list take the rule even when it equals the one selected before.
	/// </summary>
	private void Reselect(TicketRule rule)
	{
		_selectedItem = null;
		OnPropertyChanged(nameof(SelectedItem));
		_selectedItem = rule;
		OnPropertyChanged(nameof(SelectedItem));
		RemoveCommand.NotifyCanExecuteChanged();
		SaveCommand.NotifyCanExecuteChanged();
		OnPropertyChanged(nameof(IsEditFormVisible));
	}

	/// <summary>
	/// Opens the form of a new rule with a text and a ticket to start from.
	/// </summary>
	public void StartNew(string text, string ticketId)
	{
		if (!IsAdding)
		{
			Add();
		}

		EditingMatch = TicketRuleMatch.Contains;
		EditingText = text;
		EditingTicket = ticketId;
	}

	private bool IsFormChanged(TicketRule rule) =>
		EditingMatch != rule.Match || EditingText != rule.Text || EditingTicket != rule.TicketId;

	private void Add()
	{
		_selectedBeforeAdding = SelectedItem;
		IsAdding = true;
		SelectedItem = null;
		ClearEditingFields();
	}

	/// <summary>
	/// A rule without a text would match nothing, and one without a ticket would give none.
	/// A saved rule takes the place of one that matches the same titles.
	/// </summary>
	private bool CanSave() => IsEditFormVisible && !string.IsNullOrWhiteSpace(EditingText) && !string.IsNullOrWhiteSpace(EditingTicket);

	private void Save()
	{
		if (!CanSave() || TicketRuleList.Create(EditingMatch, EditingText, EditingTicket) is not { } rule)
		{
			return;
		}

		// The rule being edited; when adding, the one that already matches the same titles is replaced
		var edited = IsAdding ? null : SelectedItem;

		_isReplacing = true;
		try
		{
			TicketRuleList.Set(Items, rule, edited);
		}
		finally
		{
			_isReplacing = false;
		}

		IsAdding = false;
		// Not by the property: a rule saved as it was equals the one selected before, which is no change to tell the list about
		Reselect(rule);
		ShowInForm(rule);
		Changed?.Invoke(this, stored => TicketRuleList.Set(stored, rule, edited));
	}

	private void CancelEdit()
	{
		if (IsAdding)
		{
			// Back to the row that was selected before; Refresh keeps it on the same rule
			SelectedItem = _selectedBeforeAdding;
		}

		IsAdding = false;
		if (SelectedItem != null)
		{
			ShowInForm(SelectedItem);
		}
		else
		{
			ClearEditingFields();
		}
	}

	private void Remove()
	{
		if (SelectedItem == null)
		{
			return;
		}

		var removed = SelectedItem;
		var index = Items.IndexOf(removed);
		Items.RemoveAt(index);
		if (Items.Count > 0)
		{
			SelectedItem = Items[Math.Min(index, Items.Count - 1)];
		}
		else
		{
			SelectedItem = null;
			ClearEditingFields();
		}

		Changed?.Invoke(this, stored => TicketRuleList.Remove(stored, removed));
	}

	private void ShowInForm(TicketRule rule)
	{
		if (!rule.IsKnownMatch)
		{
			ClearEditingFields();
			return;
		}

		EditingMatch = rule.Match;
		EditingText = rule.Text;
		EditingTicket = rule.TicketId;
	}

	private void ClearEditingFields()
	{
		EditingMatch = TicketRuleMatch.Contains;
		EditingText = string.Empty;
		EditingTicket = string.Empty;
	}
}
