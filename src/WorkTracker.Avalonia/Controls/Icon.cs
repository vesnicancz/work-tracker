using System;
using System.Collections.Generic;
using Avalonia;
using Avalonia.Controls;
using Material.Icons;
using Material.Icons.Avalonia;

namespace WorkTracker.Avalonia.Controls;

/// <summary>
/// An icon by logical name. Renders the Material Symbols Outlined glyph, or the filled Material
/// Design icon when <see cref="Filled"/> is set.
/// </summary>
/// <remarks>
/// Usage:  <c>&lt;wt:Icon Symbol="play" Size="18" Foreground="..." /&gt;</c>
/// </remarks>
public class Icon : ContentControl
{
	public static readonly StyledProperty<string> SymbolProperty =
		AvaloniaProperty.Register<Icon, string>(nameof(Symbol), string.Empty);

	public static readonly StyledProperty<double> SizeProperty =
		AvaloniaProperty.Register<Icon, double>(nameof(Size), 16.0);

	public static readonly StyledProperty<bool> FilledProperty =
		AvaloniaProperty.Register<Icon, bool>(nameof(Filled), false);

	public string Symbol
	{
		get => GetValue(SymbolProperty);
		set => SetValue(SymbolProperty, value);
	}

	public double Size
	{
		get => GetValue(SizeProperty);
		set => SetValue(SizeProperty, value);
	}

	/// <summary>
	/// When true, the icon is rendered from the Material Design Icons pack. Use for action glyphs
	/// (play, stop, dots) where Material Symbols Outlined renders an outline and the design calls
	/// for a filled shape. Avalonia cannot set the Material Symbols variable font's <c>FILL</c>
	/// axis, so MDI is the fallback for filled.
	/// </summary>
	public bool Filled
	{
		get => GetValue(FilledProperty);
		set => SetValue(FilledProperty, value);
	}

	static Icon()
	{
		SymbolProperty.Changed.AddClassHandler<Icon>((sender, _) => sender.UpdateContent());
		SizeProperty.Changed.AddClassHandler<Icon>((sender, _) => sender.UpdateContent());
		FilledProperty.Changed.AddClassHandler<Icon>((sender, _) => sender.UpdateContent());
	}

	private void UpdateContent()
	{
		if (string.IsNullOrEmpty(Symbol) || !Registry.TryGetValue(Symbol, out var entry))
		{
			Content = null;
			return;
		}

		Width = Size;
		Height = Size;

		if (Filled)
		{
			// MDI: Width/Height map 1:1 to glyph pixels.
			Content = new MaterialIcon
			{
				Kind = entry.Mdi,
				Width = Size,
				Height = Size
			};
		}
		else
		{
			// Material Symbols are rendered via TextBlock (ligature glyph). Font metrics
			// (ascent/descent) don't sit symmetrically around the em-square center, so
			// hand-tuning FontSize + LineHeight to land the glyph at the geometric centre
			// of a Size×Size box never lands reliably across glyphs.
			//
			// Viewbox sidesteps it: measures TextBlock's natural bounds and uniform-
			// stretches them into Size×Size, centred. Glyph ends up at geometric centre
			// regardless of font metrics. Internal FontSize is arbitrary (Viewbox scales
			// it); 100 gives sub-pixel precision after the scale-down.
			// Em-square Grid (100×100) keeps Viewbox scaling 1:1 with Size so the visible
			// glyph stays at ~80% of Size (matching MDI). TextBlock inside uses negative
			// top margin to shift the glyph upward — Material Symbols Outlined's font
			// line metric leaves more leading above the visible glyph than below, so
			// without compensation the glyph drifts below the geometric centre.
			Content = new global::Avalonia.Controls.Viewbox
			{
				Stretch = global::Avalonia.Media.Stretch.Uniform,
				Child = new Grid
				{
					Width = 100,
					Height = 100,
					Children =
					{
						new TextBlock
						{
							Classes = { "symbol" },
							Text = entry.Symbol,
							FontSize = 100,
							Margin = new Thickness(0, -10, 0, 0)
						}
					}
				}
			};
		}
	}

	// Logical icon name → (MDI MaterialIconKind, Material Symbols Outlined ligature)
	private static readonly Dictionary<string, (MaterialIconKind Mdi, string Symbol)> Registry = new(StringComparer.OrdinalIgnoreCase)
	{
		["app"]              = (MaterialIconKind.ClockTimeFourOutline, "schedule"),
		["play"]             = (MaterialIconKind.Play, "play_arrow"),
		["stop"]             = (MaterialIconKind.Stop, "stop"),
		["skip-next"]        = (MaterialIconKind.SkipNext, "skip_next"),
		["cloud-upload"]     = (MaterialIconKind.CloudUploadOutline, "cloud_upload"),
		["settings"]         = (MaterialIconKind.CogOutline, "settings"),
		["refresh"]          = (MaterialIconKind.Refresh, "refresh"),
		["lightbulb"]        = (MaterialIconKind.LightbulbOutline, "lightbulb"),
		["plus"]             = (MaterialIconKind.Plus, "add"),
		["chevron-left"]     = (MaterialIconKind.ChevronLeft, "chevron_left"),
		["chevron-right"]    = (MaterialIconKind.ChevronRight, "chevron_right"),
		["calendar"]         = (MaterialIconKind.CalendarBlankOutline, "calendar_today"),
		["star"]             = (MaterialIconKind.Star, "star"),
		["return"]           = (MaterialIconKind.KeyboardReturn, "keyboard_return"),
		["edit"]             = (MaterialIconKind.Pencil, "edit"),
		["delete"]           = (MaterialIconKind.Delete, "delete"),
		["chevron-down"]     = (MaterialIconKind.ChevronDown, "expand_more"),
		["arrow-up"]         = (MaterialIconKind.ArrowUp, "arrow_upward"),
		["arrow-down"]       = (MaterialIconKind.ArrowDown, "arrow_downward"),
		["timer"]            = (MaterialIconKind.TimerOutline, "timer"),
		["extension"]        = (MaterialIconKind.PuzzleOutline, "extension"),
		["info"]             = (MaterialIconKind.InformationOutline, "info"),
		["window"]           = (MaterialIconKind.ApplicationOutline, "web_asset"),
		["power"]            = (MaterialIconKind.Power, "power_settings_new"),
		["tray"]             = (MaterialIconKind.DockBottom, "dock_to_bottom"),
		["notifications"]    = (MaterialIconKind.BellOutline, "notifications"),
		["contrast"]         = (MaterialIconKind.ThemeLightDark, "contrast"),
		["palette"]          = (MaterialIconKind.PaletteOutline, "palette"),
		["translate"]        = (MaterialIconKind.Translate, "translate"),
		["work"]             = (MaterialIconKind.BriefcaseOutline, "work"),
		["coffee"]           = (MaterialIconKind.CoffeeOutline, "coffee"),
		["weekend"]          = (MaterialIconKind.SofaOutline, "weekend"),
		["repeat"]           = (MaterialIconKind.Repeat, "repeat"),
		["play-circle"]      = (MaterialIconKind.PlayCircleOutline, "play_circle"),
		["stop-circle"]      = (MaterialIconKind.StopCircleOutline, "stop_circle"),
		["label"]            = (MaterialIconKind.LabelOutline, "label"),
		["tag"]              = (MaterialIconKind.Pound, "tag"),
		["notes"]            = (MaterialIconKind.TextBoxOutline, "notes")
	};
}
