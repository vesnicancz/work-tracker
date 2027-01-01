using System.Collections.ObjectModel;
using System.Windows.Input;
using CommunityToolkit.Mvvm.Input;
using WorkTracker.Avalonia.Models;
using WorkTracker.Domain.Entities;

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
			// The list drops its selection when the saved rule takes the place of the selected one. The
			// new one is selected right after, and the form must not close and lose the focus meanwhile.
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
	/// Raised when the list changed: a rule saved or removed.
	/// </summary>
	public event EventHandler? Changed;

	public IRelayCommand AddCommand { get; }
	public IRelayCommand SaveCommand { get; }
	public ICommand CancelEditCommand { get; }
	public IRelayCommand RemoveCommand { get; }

	/// <summary>
	/// A list of its own, so that a change made here later does not reach into what was stored.
	/// </summary>
	public List<TicketRule> ToSettings() => Items.ToList();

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
		if (!CanSave())
		{
			return;
		}

		var rule = new TicketRule
		{
			Match = EditingMatch,
			Text = EditingText.Trim(),
			TicketId = WorkEntry.NormalizeTexts(EditingTicket, null).TicketId ?? string.Empty
		};

		// The rule being edited, or when adding, the one that already matches the same titles
		var replaced = IsAdding ? Items.FirstOrDefault(rule.MatchesTheSameAs) : SelectedItem;
		foreach (var duplicate in Items.Where(item => item != replaced && item.MatchesTheSameAs(rule)).ToList())
		{
			Items.Remove(duplicate);
		}

		if (replaced != null)
		{
			_isReplacing = true;
			try
			{
				Items[Items.IndexOf(replaced)] = rule;
			}
			finally
			{
				_isReplacing = false;
			}
		}
		else
		{
			Items.Add(rule);
		}

		IsAdding = false;
		SelectedItem = rule;
		Changed?.Invoke(this, EventArgs.Empty);
	}

	private void CancelEdit()
	{
		if (IsAdding)
		{
			// Back to the row that was selected before; nothing else can change the list while adding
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

		var index = Items.IndexOf(SelectedItem);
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

		Changed?.Invoke(this, EventArgs.Empty);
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
