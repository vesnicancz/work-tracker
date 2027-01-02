using System.Reflection;
using System.Runtime.InteropServices;
using WorkTracker.Avalonia.Services;

namespace WorkTracker.Avalonia.Helpers;

/// <summary>
/// What the About page says about the application and the system it runs on, and the line it copies
/// for a bug report.
/// </summary>
public sealed record AboutInfo(string AppVersion, string Runtime, string OperatingSystem)
{
	public const string ProductName = "WorkTracker";

	private const string RepositoryHost = "github.com/vesnicancz/work-tracker";
	private const string RepositoryUrl = $"https://{RepositoryHost}";

	/// <summary>
	/// The user guide on the default branch, where it describes the released application.
	/// </summary>
	public static Uri UserGuideUri { get; } = new($"{RepositoryUrl}/blob/master/docs/user-guide.md");

	public static Uri RepositoryUri { get; } = new(RepositoryUrl);

	/// <summary>
	/// The author of the build, whom the page names after the copyright as a link to <see cref="AuthorUri"/>.
	/// </summary>
	public static string Author { get; } =
		typeof(AboutInfo).Assembly.GetCustomAttribute<AssemblyCompanyAttribute>()?.Company ?? string.Empty;

	/// <summary>
	/// The profile of the author, the owner of the repository.
	/// </summary>
	public static Uri AuthorUri { get; } = new("https://github.com/vesnicancz");

	/// <summary>
	/// The copyright of the build up to the <see cref="Author"/>, as "© 2026-2027": up to the year it
	/// was built in.
	/// </summary>
	public static string Copyright { get; } = FormatCopyright(
		typeof(AboutInfo).Assembly.GetCustomAttribute<AssemblyCopyrightAttribute>()?.Copyright ?? string.Empty,
		Author);

	/// <summary>
	/// The license of WorkTracker, the <c>LICENSE</c> of the repository.
	/// </summary>
	public static string LicenseText => ThirdPartyNotices.Read("WorkTracker-LICENSE.txt").TrimEnd();

	/// <summary>
	/// The copyright sign in place of the "Copyright (c)" the assembly carries, and without the
	/// author at its end, whom the page writes after it as a link.
	/// </summary>
	public static string FormatCopyright(string copyright, string author)
	{
		var text = copyright.Replace("Copyright (c)", "©", StringComparison.OrdinalIgnoreCase).Trim();
		if (author.Length > 0 && text.EndsWith(author, StringComparison.Ordinal))
		{
			return text[..^author.Length].TrimEnd();
		}

		return text;
	}

	/// <summary>
	/// The repository as the page writes it, without the scheme.
	/// </summary>
	public static string RepositoryName => RepositoryHost;

	/// <summary>
	/// The release of this version. Published builds come from a tag of the version; a build of
	/// the development has none, and the page of the release is not found.
	/// </summary>
	public Uri ReleaseNotesUri => new($"{RepositoryUrl}/releases/tag/v{AppVersion}");

	/// <summary>
	/// A new issue with <see cref="CopyLine"/> under room for the description: the version and the
	/// system only, nothing about the user or their data.
	/// </summary>
	public Uri ReportBugUri => new($"{RepositoryUrl}/issues/new?body={Uri.EscapeDataString($"\n\n---\n{CopyLine}")}");

	/// <summary>
	/// The application as it runs.
	/// </summary>
	public static AboutInfo Current { get; } = Create(
		Application.AppInfo.DisplayVersion,
		Environment.Version,
		PlatformDesign.Current,
		Environment.OSVersion.Version,
		RuntimeInformation.OSDescription,
		RuntimeInformation.OSArchitecture);

	/// <summary>
	/// The runtime and the system, as the page shows them under the version.
	/// </summary>
	public string SystemLine => $"{Runtime} · {OperatingSystem}";

	/// <summary>
	/// Everything on one line, not translated, to paste into a bug report.
	/// </summary>
	public string CopyLine => $"{ProductName} {AppVersion} · {Runtime} · {OperatingSystem}";

	public static AboutInfo Create(
		string appVersion,
		Version runtimeVersion,
		DesignPlatform platform,
		Version osVersion,
		string osDescription,
		Architecture osArchitecture)
	{
		return new AboutInfo(appVersion, $".NET {runtimeVersion}", DescribeOperatingSystem(platform, osVersion, osDescription, osArchitecture));
	}

	/// <summary>
	/// The name a user knows the system by. Windows 11 still reports itself as 10.0, so its build tells
	/// the two apart; macOS is named by its version and its kind of processor; a Linux system by the
	/// distribution, which .NET reads from <c>/etc/os-release</c> (or the kernel without one). On
	/// Windows and Linux the processor is added where it is not the usual x64.
	/// </summary>
	public static string DescribeOperatingSystem(DesignPlatform platform, Version osVersion, string osDescription, Architecture osArchitecture)
	{
		var otherProcessor = osArchitecture == Architecture.X64 ? null : osArchitecture.ToString().ToLowerInvariant();
		switch (platform)
		{
			case DesignPlatform.Windows:
			{
				var release = osVersion.Build >= 22000 ? 11 : 10;
				var build = $"build {osVersion.Build}";
				return $"Windows {release} ({(otherProcessor is null ? build : $"{build}, {otherProcessor}")})";
			}
			case DesignPlatform.MacOS:
			{
				var version = osVersion.Build > 0 ? osVersion.ToString(3) : osVersion.ToString(2);
				var processor = osArchitecture == Architecture.Arm64 ? "Apple silicon" : "Intel";
				return $"macOS {version} ({processor})";
			}
			default:
			{
				var name = string.IsNullOrWhiteSpace(osDescription) ? "Linux" : osDescription.Trim();
				return otherProcessor is null ? name : $"{name} ({otherProcessor})";
			}
		}
	}
}
