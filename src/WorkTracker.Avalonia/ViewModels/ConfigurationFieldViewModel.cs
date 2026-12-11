using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using WorkTracker.Plugin.Abstractions;

namespace WorkTracker.Avalonia.ViewModels;

/// <summary>
/// ViewModel for a configuration field
/// </summary>
/// <remarks>
/// A secret (a <see cref="PluginConfigurationFieldType.Password"/> field) that the user did not type
/// in this window, because it was stored or is a generated default, never reaches the view: the box
/// is empty and <see cref="SecretMask"/> is its placeholder, so neither revealing, selecting, copying
/// nor undoing in the box can read it out. The first text typed is the new value; the box never holds
/// anything the user did not type.
/// </remarks>
public class ConfigurationFieldViewModel : ObservableObject
{
	/// <summary>
	/// The placeholder of a secret field holding a value the user did not type, and what a secret
	/// connection detail shows. It is drawn like a typed password, so the box reads as filled.
	/// </summary>
	public static readonly string SecretMask = new('●', 12);

	private readonly PluginConfigurationField _field;
	private readonly PluginViewModel _pluginViewModel;
	private bool _isSecretTyped;
	private bool _isRevealed;

	public ConfigurationFieldViewModel(PluginConfigurationField field, PluginViewModel pluginViewModel)
	{
		_field = field;
		_pluginViewModel = pluginViewModel;

		ToggleRevealCommand = new RelayCommand(() => IsRevealed = !IsRevealed, () => CanReveal);
	}

	public string Key => _field.Key;
	public string Label => _field.Label;
	public string? Description => _field.Description;
	/// <summary>
	/// The field's own placeholder, or <see cref="SecretMask"/> for a secret the user did not type.
	/// </summary>
	public string? Placeholder => ShowsStoredSecret ? SecretMask : _field.Placeholder;
	public PluginConfigurationFieldType Type => _field.Type;
	public bool IsRequired => _field.IsRequired;

	public bool HasDescription => !string.IsNullOrWhiteSpace(Description);

	public bool IsCheckbox => Type == PluginConfigurationFieldType.Checkbox;
	public bool IsTextInput => !IsCheckbox;
	public bool IsPassword => Type == PluginConfigurationFieldType.Password;
	public bool IsMultiline => Type == PluginConfigurationFieldType.MultilineText;
	public bool IsNumber => Type == PluginConfigurationFieldType.Number;

	/// <summary>
	/// The value in the plugin's configuration: what is applied and tested. Not for the view.
	/// </summary>
	public string Value
	{
		get => _pluginViewModel.Configuration.TryGetValue(Key, out var value) ? value : string.Empty;
		set
		{
			if (_pluginViewModel.Configuration.TryGetValue(Key, out var current) && current == value)
			{
				return;
			}

			_pluginViewModel.Configuration[Key] = value;
			OnPropertyChanged();
			OnPropertyChanged(nameof(Text));
			OnPropertyChanged(nameof(BoolValue));
			NotifyStoredSecret();
			_pluginViewModel.OnConfigurationEdited();
		}
	}

	/// <summary>
	/// What the field's text box holds: the value, or nothing for a secret the user did not type.
	/// </summary>
	public string Text
	{
		get => ShowsStoredSecret ? string.Empty : Value;
		set
		{
			// The box of a secret not typed is empty; it saying so again is no edit
			if (ShowsStoredSecret && string.IsNullOrEmpty(value))
			{
				return;
			}

			// The value goes in before anything is told about the typing: a notification in between
			// would hand the stored secret to the box as if it were the typed text
			var startsTyping = IsPassword && !_isSecretTyped;
			_isSecretTyped |= startsTyping;
			Value = value ?? string.Empty;
			if (startsTyping)
			{
				NotifySecretTyped();
			}
		}
	}

	/// <summary>
	/// The secret in the configuration is the user's own typing, not a stored or generated one.
	/// </summary>
	public bool IsSecretTyped
	{
		get => _isSecretTyped;
		private set
		{
			if (_isSecretTyped != value)
			{
				_isSecretTyped = value;
				NotifySecretTyped();
			}
		}
	}

	/// <summary>
	/// A secret is there that the user did not type: the box is empty and its placeholder shows the dots.
	/// </summary>
	public bool ShowsStoredSecret => IsPassword && !_isSecretTyped && Value.Length > 0;

	private void NotifySecretTyped()
	{
		OnPropertyChanged(nameof(IsSecretTyped));
		OnPropertyChanged(nameof(CanReveal));
		ToggleRevealCommand.NotifyCanExecuteChanged();
		NotifyStoredSecret();
	}

	private void NotifyStoredSecret()
	{
		OnPropertyChanged(nameof(ShowsStoredSecret));
		OnPropertyChanged(nameof(Placeholder));
		OnPropertyChanged(nameof(Text));
	}

	/// <summary>
	/// Only a value typed in this window can be shown; a stored secret cannot.
	/// </summary>
	public bool CanReveal => IsPassword && _isSecretTyped;

	/// <summary>
	/// The typed secret is shown in plain text.
	/// </summary>
	public bool IsRevealed
	{
		get => _isRevealed;
		private set => SetProperty(ref _isRevealed, value);
	}

	public IRelayCommand ToggleRevealCommand { get; }

	public bool BoolValue
	{
		get => bool.TryParse(Value, out var parsed) && parsed;
		set
		{
			var serialized = value ? "true" : "false";
			if (Value == serialized)
			{
				return;
			}

			Value = serialized;
		}
	}

	/// <summary>
	/// The value was loaded: it is a stored one, so a secret is masked.
	/// </summary>
	public void RefreshValue()
	{
		Conceal();
		OnPropertyChanged(nameof(Value));
		OnPropertyChanged(nameof(Text));
		OnPropertyChanged(nameof(BoolValue));
	}

	/// <summary>
	/// <paramref name="applied"/> was stored. A secret the user has not changed since is a stored one
	/// now and is masked; one typed on meanwhile stays the user's.
	/// </summary>
	public void MarkApplied(IReadOnlyDictionary<string, string> applied)
	{
		if (IsPassword && applied.TryGetValue(Key, out var stored) && stored == Value)
		{
			Conceal();
			OnPropertyChanged(nameof(Text));
		}
	}

	private void Conceal()
	{
		IsRevealed = false;
		IsSecretTyped = false;
	}
}
