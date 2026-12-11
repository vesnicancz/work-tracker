using CommunityToolkit.Mvvm.ComponentModel;

namespace WorkTracker.Avalonia.ViewModels;

/// <summary>
/// The plugins of one kind under their heading.
/// </summary>
public sealed class PluginGroupViewModel : ObservableObject
{
	private string _title;

	public PluginGroupViewModel(PluginKind kind, string title, IReadOnlyList<PluginViewModel> items)
	{
		Kind = kind;
		_title = title;
		Items = items;
	}

	public PluginKind Kind { get; }

	public string Title
	{
		get => _title;
		set => SetProperty(ref _title, value);
	}

	public IReadOnlyList<PluginViewModel> Items { get; }
}
