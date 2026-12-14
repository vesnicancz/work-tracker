using CommunityToolkit.Mvvm.Input;
using WorkTracker.Avalonia.Models;

namespace WorkTracker.Avalonia.ViewModels;

/// <summary>
/// A message over the main window, or in a window of its own when there is none to show it in.
/// </summary>
public partial class AlertViewModel : ViewModelBase
{
	public AlertViewModel(Alert alert)
	{
		Alert = alert;
	}

	public Alert Alert { get; }

	public string Title => Alert.Title;

	public string? Message => Alert.Message;

	public AlertNotice? Notice => Alert.Notice;

	public string? Details => Alert.Details;

	public bool HasDetails => !string.IsNullOrWhiteSpace(Alert.Details);

	public string PrimaryButton => Alert.PrimaryButton;

	public string? CancelButton => Alert.CancelButton;

	public bool HasCancel => Alert.CancelButton != null;

	public bool IsWarning => Alert.Kind == AlertKind.Warning;

	public bool IsError => Alert.Kind == AlertKind.Error;

	public bool IsDestructive => Alert.Kind == AlertKind.Destructive;

	/// <summary>
	/// Whether Enter and the first focus take the main button; before something that can't be undone
	/// they take Cancel.
	/// </summary>
	public bool IsPrimaryDefault => !IsDestructive || !HasCancel;

	public Action? CloseAction { get; set; }

	public bool DialogResult { get; private set; }

	[RelayCommand]
	private void Confirm()
	{
		DialogResult = true;
		CloseAction?.Invoke();
	}

	/// <summary>
	/// Cancel, or the close button and Escape of a message with one button.
	/// </summary>
	[RelayCommand]
	private void Cancel()
	{
		DialogResult = false;
		CloseAction?.Invoke();
	}
}
