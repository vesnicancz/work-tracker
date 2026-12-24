using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace WorkTracker.Avalonia.Helpers;

/// <summary>
/// A component of another author that the application or one of its plugins ships: a library made
/// of one or more NuGet packages, a font or the icons.
/// </summary>
/// <param name="Version">Null for a component without a version of its own, as a font inside a package.</param>
/// <param name="Text">The file of the license text; an MIT text has the <paramref name="Copyright"/> put above it.</param>
/// <param name="Notices">A file of further notices the component ships with, as those of the libraries it is built from.</param>
/// <param name="Packages">The NuGet packages the component is made of, none for a font or the icons.</param>
public sealed record ThirdPartyComponent(
	string Name,
	string? Version,
	string License,
	Uri Url,
	string? Copyright,
	string Text,
	string? Notices,
	IReadOnlyList<string> Packages);

/// <summary>
/// The licenses of the third-party components, from <c>Resources/Licenses/third-party.json</c> and
/// the texts beside it. The list is kept by hand; a test compares it with the packages the
/// application and the plugins restore.
/// </summary>
public static class ThirdPartyNotices
{
	private const string Folder = "Licenses/";

	private static readonly JsonSerializerOptions Options = new()
	{
		PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
		DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
	};

	/// <summary>
	/// The components by name, as the file lists them.
	/// </summary>
	public static IReadOnlyList<ThirdPartyComponent> Components { get; } = Load();

	/// <summary>
	/// The whole text to show for a component: its copyright, its license and its further notices.
	/// </summary>
	public static string FullText(ThirdPartyComponent component)
	{
		var text = new StringBuilder();
		if (component.Copyright is { } copyright)
		{
			text.Append(copyright).Append("\n\n");
		}

		text.Append(Read(component.Text).TrimEnd());
		if (component.Notices is { } notices)
		{
			text.Append("\n\n").Append(Read(notices).TrimEnd());
		}

		return text.ToString();
	}

	private static IReadOnlyList<ThirdPartyComponent> Load()
	{
		using var stream = Open("third-party.json");
		return JsonSerializer.Deserialize<List<ThirdPartyComponent>>(stream, Options)
			?? throw new InvalidOperationException("The list of third-party components is empty.");
	}

	internal static string Read(string file)
	{
		using var reader = new StreamReader(Open(file));
		return reader.ReadToEnd().ReplaceLineEndings("\n");
	}

	private static Stream Open(string file) =>
		typeof(ThirdPartyNotices).Assembly.GetManifestResourceStream(Folder + file)
			?? throw new InvalidOperationException($"The license file {file} is not embedded.");
}
