using WorkTracker.Avalonia.Models;
using WorkTracker.Domain.Entities;

namespace WorkTracker.Avalonia.Helpers;

/// <summary>
/// The changes to the favorites in the settings, one item at a time, for everything that makes them: the
/// Settings window and the remote controllers. None of them holds the whole list, so none can
/// overwrite what another one changed meanwhile.
/// </summary>
public static class FavoriteList
{
	/// <summary>
	/// A favorite with its texts as the settings keep them: no ticket or description rather than a blank one.
	/// The description keeps its spaces, a template's one can end with a space to type after.
	/// </summary>
	public static FavoriteWorkItem Create(Guid id, string name, string? ticketId, string? description, bool showAsTemplate) => new()
	{
		Id = id,
		Name = name,
		TicketId = string.IsNullOrWhiteSpace(ticketId) ? null : WorkEntry.NormalizeTicketId(ticketId),
		Description = string.IsNullOrWhiteSpace(description) ? null : description,
		ShowAsTemplate = showAsTemplate
	};

	public static FavoriteWorkItem Copy(FavoriteWorkItem source) => new()
	{
		Id = source.Id,
		Name = source.Name,
		TicketId = source.TicketId,
		Description = source.Description,
		ShowAsTemplate = source.ShowAsTemplate
	};

	/// <summary>
	/// Whether both lists hold the same favorites in the same order.
	/// </summary>
	public static bool AreSame(IEnumerable<FavoriteWorkItem> favorites, IEnumerable<FavoriteWorkItem> others) =>
		favorites.Select(ValuesOf).SequenceEqual(others.Select(ValuesOf));

	private static (Guid Id, string Name, string? TicketId, string? Description, bool ShowAsTemplate) ValuesOf(FavoriteWorkItem favorite) =>
		(favorite.Id, favorite.Name, favorite.TicketId, favorite.Description, favorite.ShowAsTemplate);

	/// <summary>
	/// Puts <paramref name="favorite"/> in the place of the one with its id, or at the end when there is none.
	/// </summary>
	public static void Put(List<FavoriteWorkItem> favorites, FavoriteWorkItem favorite)
	{
		var index = favorites.FindIndex(item => item.Id == favorite.Id);
		if (index >= 0)
		{
			favorites[index] = favorite;
		}
		else
		{
			favorites.Add(favorite);
		}
	}

	/// <summary>
	/// Moves the favorite to <paramref name="index"/>, or to the nearest end when the list is shorter by now.
	/// </summary>
	public static void Move(List<FavoriteWorkItem> favorites, Guid id, int index)
	{
		var from = favorites.FindIndex(item => item.Id == id);
		if (from < 0)
		{
			return;
		}

		var favorite = favorites[from];
		favorites.RemoveAt(from);
		favorites.Insert(Math.Clamp(index, 0, favorites.Count), favorite);
	}

	public static void Remove(List<FavoriteWorkItem> favorites, Guid id)
	{
		favorites.RemoveAll(item => item.Id == id);
	}
}
