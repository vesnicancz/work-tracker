using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Media;

namespace WorkTracker.Avalonia.Controls;

/// <summary>
/// An icon by logical name, drawn as a Lucide icon: round-capped strokes in <see cref="Foreground"/>,
/// scaled from the icons' 24×24 grid into <see cref="Size"/>, so the stroke scales with the icon.
/// </summary>
/// <remarks>
/// Usage:  <c>&lt;wt:Icon Symbol="play" Size="18" Foreground="..." /&gt;</c>
/// </remarks>
public class Icon : Control
{
	/// <summary>
	/// The side of the grid the Lucide path data is drawn in.
	/// </summary>
	public const double GridSize = 24;

	/// <summary>
	/// The stroke width in units of the grid, the same on every platform. Lucide's own 2 runs
	/// the details of a 16 px icon together.
	/// </summary>
	public const double StrokeThickness = 1.75;

	public static readonly StyledProperty<string> SymbolProperty =
		AvaloniaProperty.Register<Icon, string>(nameof(Symbol), string.Empty);

	public static readonly StyledProperty<string?> FallbackSymbolProperty =
		AvaloniaProperty.Register<Icon, string?>(nameof(FallbackSymbol));

	public static readonly StyledProperty<double> SizeProperty =
		AvaloniaProperty.Register<Icon, double>(nameof(Size), 16.0);

	public static readonly StyledProperty<bool> FilledProperty =
		AvaloniaProperty.Register<Icon, bool>(nameof(Filled), false);

	public static readonly StyledProperty<IBrush?> ForegroundProperty =
		TextElement.ForegroundProperty.AddOwner<Icon>();

	public string Symbol
	{
		get => GetValue(SymbolProperty);
		set => SetValue(SymbolProperty, value);
	}

	/// <summary>
	/// Drawn when <see cref="Symbol"/> is not a known name, for names that come from outside
	/// (a plugin's metadata).
	/// </summary>
	public string? FallbackSymbol
	{
		get => GetValue(FallbackSymbolProperty);
		set => SetValue(FallbackSymbolProperty, value);
	}

	public double Size
	{
		get => GetValue(SizeProperty);
		set => SetValue(SizeProperty, value);
	}

	/// <summary>
	/// When true, the shape is also filled with <see cref="Foreground"/>, for the solid action glyphs
	/// (play, stop) and the favourite star.
	/// </summary>
	public bool Filled
	{
		get => GetValue(FilledProperty);
		set => SetValue(FilledProperty, value);
	}

	public IBrush? Foreground
	{
		get => GetValue(ForegroundProperty);
		set => SetValue(ForegroundProperty, value);
	}

	static Icon()
	{
		AffectsMeasure<Icon>(SizeProperty);
		AffectsRender<Icon>(SymbolProperty, FallbackSymbolProperty, SizeProperty, FilledProperty, ForegroundProperty);
	}

	/// <summary>
	/// The logical names the views use.
	/// </summary>
	public static IEnumerable<string> Symbols => Registry.Keys;

	/// <summary>
	/// The geometry of a logical icon in the 24×24 grid, or false for an unknown name.
	/// </summary>
	public static bool TryGetGeometry(string? symbol, out Geometry geometry)
	{
		if (string.IsNullOrEmpty(symbol) || !Registry.TryGetValue(symbol, out var lucideName))
		{
			geometry = null!;
			return false;
		}

		geometry = Geometries.GetOrAdd(lucideName, name => Geometry.Parse(LucideIcons.PathData[name]));
		return true;
	}

	/// <summary>
	/// Draws an icon's geometry in the 24×24 grid; the caller scales the context to the icon's size.
	/// </summary>
	public static void Draw(DrawingContext context, Geometry geometry, IBrush brush, bool filled)
	{
		Draw(context, geometry, brush, filled, StrokeThickness);
	}

	/// <summary>
	/// Draws an icon's geometry in the 24×24 grid with its own stroke width, for a place that follows
	/// the look of the system rather than the application's.
	/// </summary>
	public static void Draw(DrawingContext context, Geometry geometry, IBrush brush, bool filled, double strokeThickness)
	{
		var pen = new Pen(brush, strokeThickness, lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round);
		context.DrawGeometry(filled ? brush : null, pen, geometry);
	}

	protected override Size MeasureOverride(Size availableSize) => new(Size, Size);

	public override void Render(DrawingContext context)
	{
		if (Foreground is not { } brush
			|| (!TryGetGeometry(Symbol, out var geometry) && !TryGetGeometry(FallbackSymbol, out geometry)))
		{
			return;
		}

		var scale = Size / GridSize;
		var origin = new Vector((Bounds.Width - Size) / 2, (Bounds.Height - Size) / 2);
		using (context.PushTransform(Matrix.CreateScale(scale, scale) * Matrix.CreateTranslation(origin)))
		{
			Draw(context, geometry, brush, Filled);
		}
	}

	private static readonly ConcurrentDictionary<string, Geometry> Geometries = new(StringComparer.Ordinal);

	// Logical icon name → Lucide icon
	private static readonly Dictionary<string, string> Registry = new(StringComparer.OrdinalIgnoreCase)
	{
		["app"]           = "clock",
		["play"]          = "play",
		["stop"]          = "square",
		["skip-next"]     = "skip-forward",
		["cloud-upload"]  = "cloud-upload",
		["settings"]      = "settings",
		["refresh"]       = "rotate-cw",
		["lightbulb"]     = "lightbulb",
		["plus"]          = "plus",
		["minus"]         = "minus",
		["chevron-left"]  = "chevron-left",
		["chevron-right"] = "chevron-right",
		["chevron-down"]  = "chevron-down",
		["chevron-up"]    = "chevron-up",
		["calendar"]      = "calendar",
		["calendar-clock"] = "calendar-clock",
		["schedule"]      = "clock",
		["star"]          = "star",
		["return"]        = "corner-down-left",
		["edit"]          = "pencil-line",
		["template"]      = "file-pen",
		["delete"]        = "trash",
		["arrow-up"]      = "arrow-up",
		["arrow-down"]    = "arrow-down",
		["timer"]         = "timer",
		["target"]        = "target",
		["extension"]     = "puzzle",
		["info"]          = "info",
		["window"]        = "app-window",
		["power"]         = "power",
		["tray"]          = "panel-bottom",
		["keyboard"]      = "keyboard",
		["panel-left"]    = "panel-left",
		["notifications"] = "bell",
		["contrast"]      = "sun-moon",
		["palette"]       = "palette",
		["translate"]     = "languages",
		["work"]          = "briefcase",
		["coffee"]        = "coffee",
		["weekend"]       = "sofa",
		["repeat"]        = "repeat",
		["label"]         = "tag",
		["tag"]           = "hash",
		["notes"]         = "text-align-start",
		["ticket"]        = "ticket",
		["copy"]          = "copy",
		["check"]         = "check",
		["book-open"]     = "book-open",
		["send"]          = "send",
		["select-all"]    = "list-checks",
		["restore"]       = "rotate-ccw",
		["warning"]       = "triangle-alert",
		["success"]       = "circle-check",
		["alert"]         = "circle-exclamation-point",
		["error"]         = "circle-x",
		["search"]        = "search",
		["close"]         = "x",
		["clear"]         = "circle-x",
		["reveal"]        = "eye",
		["conceal"]       = "eye-off",
		["folder"]        = "folder",
		["folder-open"]   = "folder-open",
		["database"]      = "database",
		["logs"]          = "scroll-text",
		["whats-new"]     = "sparkles",
		["bug"]           = "bug",
		["code"]          = "code",
		["external-link"] = "arrow-up-right",
		["license"]       = "scale",
		["trim"]          = "scissors",
		["shift"]         = "move-horizontal",
		["split"]         = "split",
		// The tiles of the bundled plugins, by the names their metadata gives
		["clock-arrow-up"] = "clock-arrow-up",
		["building-2"]    = "building-2",
		["file-json"]     = "file-json",
		["bot"]           = "bot",
		["layout-grid"]   = "layout-grid",
		["circle-dot"]    = "circle-dot"
	};
}
