using System.Collections.ObjectModel;
using System.Windows.Input;
using CommunityToolkit.Mvvm.Input;
using WorkTracker.Avalonia.Helpers;
using WorkTracker.Avalonia.Models;

namespace WorkTracker.Avalonia.ViewModels;

/// <summary>
/// The Favorites tab of the Settings window: the list and the form editing one of its items
/// </summary>
public class FavoritesSettingsViewModel : ViewModelBase
{
	private FavoriteWorkItem? _selectedItem;
	private FavoriteWorkItem? _selectedBeforeAdding;
	private string _editingName = string.Empty;
	private string _editingTicket = string.Empty;
	private string _editingDescription = string.Empty;
	private bool _editingShowAsTemplate;
	private bool _isAdding;
	private bool _isRefreshing;

	/// <summary>
	/// Copies each favorite instead of binding the live settings objects. Editing a favorite
	/// mutates the item in place, so sharing instances with <see cref="Services.ISettingsService.Settings"/>
	/// would leak unsaved edits into the tray menu and into the next save made from anywhere else -
	/// Cancel could not undo them. The copy keeps <see cref="FavoriteWorkItem.Id"/> so saving
	/// still updates the same favorite rather than replacing it.
	/// </summary>
	public FavoritesSettingsViewModel(IEnumerable<FavoriteWorkItem> favorites)
	{
		foreach (var favorite in favorites)
		{
			Items.Add(FavoriteList.Copy(favorite));
		}

		AddCommand = new RelayCommand(Add);
		SaveCommand = new RelayCommand(Save, () => !string.IsNullOrWhiteSpace(EditingName));
		CancelEditCommand = new RelayCommand(CancelEdit);
		RemoveCommand = new RelayCommand(Remove, () => SelectedItem != null);
		MoveUpCommand = new RelayCommand(MoveUp, CanMoveUp);
		MoveDownCommand = new RelayCommand(MoveDown, CanMoveDown);
		MoveCommand = new RelayCommand<ListMove>(move => Move(move!.From, move.To), CanMove);
	}

	public ObservableCollection<FavoriteWorkItem> Items { get; } = new();

	public FavoriteWorkItem? SelectedItem
	{
		get => _selectedItem;
		set
		{
			// The list drops its selection while Refresh fills it again. Refresh selects the item right
			// after, and the form must not close and lose the focus meanwhile.
			if (_isRefreshing && value == null)
			{
				return;
			}

			if (SetProperty(ref _selectedItem, value))
			{
				NotifySelectionCommands();
				OnPropertyChanged(nameof(IsEditFormVisible));

				if (value != null && IsAdding)
				{
					IsAdding = false;
				}

				if (value != null)
				{
					LoadEditingFields(value);
				}
			}
		}
	}

	public string EditingName
	{
		get => _editingName;
		set
		{
			if (SetProperty(ref _editingName, value))
			{
				SaveCommand.NotifyCanExecuteChanged();
			}
		}
	}

	public string EditingTicket
	{
		get => _editingTicket;
		set => SetProperty(ref _editingTicket, value);
	}

	public string EditingDescription
	{
		get => _editingDescription;
		set => SetProperty(ref _editingDescription, value);
	}

	public bool EditingShowAsTemplate
	{
		get => _editingShowAsTemplate;
		set => SetProperty(ref _editingShowAsTemplate, value);
	}

	public bool IsAdding
	{
		get => _isAdding;
		set
		{
			if (SetProperty(ref _isAdding, value))
			{
				OnPropertyChanged(nameof(IsEditFormVisible));
			}
		}
	}

	public bool IsEditFormVisible => SelectedItem != null || IsAdding;

	/// <summary>
	/// Raised when the list itself changed: an item saved, removed or moved. Comes with that one change,
	/// to make on the stored favorites as they are by then, which something else may have changed meanwhile.
	/// </summary>
	public event EventHandler<Action<List<FavoriteWorkItem>>>? Changed;

	public IRelayCommand AddCommand { get; }
	public IRelayCommand SaveCommand { get; }
	public ICommand CancelEditCommand { get; }
	public IRelayCommand RemoveCommand { get; }
	public IRelayCommand MoveUpCommand { get; }
	public IRelayCommand MoveDownCommand { get; }

	/// <summary>
	/// Moves one item to another place in the list, as dragging it or its keyboard shortcut does.
	/// </summary>
	public IRelayCommand<ListMove> MoveCommand { get; }

	/// <summary>
	/// Shows the favorites as they are stored now, after something else changed them. The selection stays
	/// on the same favorite, and its form keeps what the user has changed in it and takes the rest from
	/// what is stored, so that saving it doesn't put back what something else has changed. For a favorite
	/// that is gone a changed form becomes the form of a new one.
	/// </summary>
	public void Refresh(IReadOnlyList<FavoriteWorkItem> stored)
	{
		if (FavoriteList.AreSame(Items, stored))
		{
			return;
		}

		var selected = SelectedItem;
		var selectedBeforeAdding = _selectedBeforeAdding;
		var isFormChanged = selected != null && IsFormChanged(selected);
		var form = (EditingName, EditingTicket, EditingDescription, EditingShowAsTemplate);

		_isRefreshing = true;
		try
		{
			Items.Clear();
			foreach (var favorite in stored)
			{
				Items.Add(FavoriteList.Copy(favorite));
			}
		}
		finally
		{
			_isRefreshing = false;
		}

		_selectedBeforeAdding = selectedBeforeAdding == null ? null : Items.FirstOrDefault(item => item.Id == selectedBeforeAdding.Id);
		if (selected == null)
		{
			return;
		}

		var current = Items.FirstOrDefault(item => item.Id == selected.Id);
		if (current != null)
		{
			Reselect(current);
			if (EditingName == selected.Name)
			{
				EditingName = current.Name;
			}

			if (EditingTicket == (selected.TicketId ?? string.Empty))
			{
				EditingTicket = current.TicketId ?? string.Empty;
			}

			if (EditingDescription == (selected.Description ?? string.Empty))
			{
				EditingDescription = current.Description ?? string.Empty;
			}

			if (EditingShowAsTemplate == selected.ShowAsTemplate)
			{
				EditingShowAsTemplate = current.ShowAsTemplate;
			}
		}
		else if (isFormChanged)
		{
			// Adding first, so the form stays open while the selection goes
			IsAdding = true;
			SelectedItem = null;
			(EditingName, EditingTicket, EditingDescription, EditingShowAsTemplate) = form;
		}
		else
		{
			SelectedItem = null;
			ClearEditingFields();
		}
	}

	/// <summary>
	/// The list lost its selection while it was filled again and this view model kept it. Going through
	/// no selection makes the list take the new item whatever it remembers of the old one.
	/// </summary>
	private void Reselect(FavoriteWorkItem item)
	{
		_selectedItem = null;
		OnPropertyChanged(nameof(SelectedItem));
		_selectedItem = item;
		OnPropertyChanged(nameof(SelectedItem));
		NotifySelectionCommands();
	}

	private void NotifySelectionCommands()
	{
		RemoveCommand.NotifyCanExecuteChanged();
		MoveUpCommand.NotifyCanExecuteChanged();
		MoveDownCommand.NotifyCanExecuteChanged();
		MoveCommand.NotifyCanExecuteChanged();
	}

	private bool IsFormChanged(FavoriteWorkItem item) =>
		EditingName != item.Name
		|| EditingTicket != (item.TicketId ?? string.Empty)
		|| EditingDescription != (item.Description ?? string.Empty)
		|| EditingShowAsTemplate != item.ShowAsTemplate;

	private void Add()
	{
		_selectedBeforeAdding = SelectedItem;
		IsAdding = true;
		SelectedItem = null;
		ClearEditingFields();
	}

	private void Save()
	{
		if (string.IsNullOrWhiteSpace(EditingName))
		{
			return;
		}

		var isNew = SelectedItem == null || IsAdding;
		var saved = FavoriteList.Create(isNew ? Guid.NewGuid() : SelectedItem!.Id, EditingName, EditingTicket, EditingDescription, EditingShowAsTemplate);

		if (isNew)
		{
			// A copy, as with the other items: the saved one goes to the settings
			var newFavorite = FavoriteList.Copy(saved);
			Items.Add(newFavorite);
			SelectedItem = newFavorite;
		}
		else
		{
			SelectedItem!.Name = saved.Name;
			SelectedItem.TicketId = saved.TicketId;
			SelectedItem.Description = saved.Description;
			SelectedItem.ShowAsTemplate = saved.ShowAsTemplate;
		}

		IsAdding = false;

		// A favorite that something else removed meanwhile comes back: the user has just saved it
		Changed?.Invoke(this, stored => FavoriteList.Put(stored, saved));
	}

	private void CancelEdit()
	{
		if (IsAdding)
		{
			// Back to the row that was selected before; Refresh keeps it on the same favorite
			SelectedItem = _selectedBeforeAdding;
		}

		IsAdding = false;
		if (SelectedItem != null)
		{
			LoadEditingFields(SelectedItem);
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

		var id = SelectedItem.Id;
		var index = Items.IndexOf(SelectedItem);
		Items.Remove(SelectedItem);
		if (Items.Count > 0)
		{
			SelectedItem = Items[Math.Min(index, Items.Count - 1)];
		}
		else
		{
			SelectedItem = null;
			ClearEditingFields();
		}

		Changed?.Invoke(this, stored => FavoriteList.Remove(stored, id));
	}

	private void LoadEditingFields(FavoriteWorkItem item)
	{
		EditingName = item.Name;
		EditingTicket = item.TicketId ?? string.Empty;
		EditingDescription = item.Description ?? string.Empty;
		EditingShowAsTemplate = item.ShowAsTemplate;
	}

	private void ClearEditingFields()
	{
		EditingName = string.Empty;
		EditingTicket = string.Empty;
		EditingDescription = string.Empty;
		EditingShowAsTemplate = false;
	}

	private bool CanMoveUp() => SelectedItem != null && Items.IndexOf(SelectedItem) > 0;

	private void MoveUp()
	{
		if (SelectedItem != null)
		{
			var index = Items.IndexOf(SelectedItem);
			Move(index, index - 1);
		}
	}

	private bool CanMoveDown() => SelectedItem != null && Items.IndexOf(SelectedItem) < Items.Count - 1;

	private void MoveDown()
	{
		if (SelectedItem != null)
		{
			var index = Items.IndexOf(SelectedItem);
			Move(index, index + 1);
		}
	}

	private bool CanMove(ListMove? move) =>
		move != null && move.From != move.To && IsIndex(move.From) && IsIndex(move.To);

	private bool IsIndex(int index) => index >= 0 && index < Items.Count;

	/// <summary>
	/// The moved item becomes the selected one, so what the form shows follows the item that moved.
	/// </summary>
	private void Move(int from, int to)
	{
		if (from == to || !IsIndex(from) || !IsIndex(to))
		{
			return;
		}

		var item = Items[from];
		Items.Move(from, to);
		SelectedItem = item;
		MoveUpCommand.NotifyCanExecuteChanged();
		MoveDownCommand.NotifyCanExecuteChanged();
		Changed?.Invoke(this, stored => FavoriteList.Move(stored, item.Id, to));
	}
}
