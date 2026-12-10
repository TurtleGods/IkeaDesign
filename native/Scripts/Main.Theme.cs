using Godot;
using System.Collections.Generic;

// Visual language for the editor: palette, fonts, icons and the Godot theme every control inherits.
public partial class Main
{
	private static readonly Color Canvas = new("#eceeea");
	private static readonly Color Surface = new("#ffffff");
	private static readonly Color Sunken = new("#f3f5f2");
	private static readonly Color Line = new("#e0e5df");
	private static readonly Color LineStrong = new("#c6cec6");
	private static readonly Color Ink = new("#1f2925");
	private static readonly Color Ink2 = new("#55625b");
	private static readonly Color Muted = new("#87938b");
	private static readonly Color Accent = new("#2f6b58");
	private static readonly Color AccentHover = new("#285c4b");
	private static readonly Color AccentPressed = new("#214d3f");
	private static readonly Color AccentSoft = new("#e2efe8");
	private static readonly Color Danger = new("#b4483c");
	private static readonly Color DangerSoft = new("#f9ebe8");
	private static readonly Color Warning = new("#c98a1f");
	private static readonly Color Transparent = new(1, 1, 1, 0);

	private Font _fontRegular = null!;
	private Font _fontSemibold = null!;
	private readonly Dictionary<string, Texture2D> _icons = new();

	// 24 x 24 outline icons, drawn in white so buttons can tint them with their text color.
	private static readonly Dictionary<string, string> IconPaths = new()
	{
		["logo"] = "<rect x='3' y='3' width='18' height='18' rx='3.5'/><path d='M3 10.5h7.5M14.5 10.5H21M10.5 10.5v3.5M10.5 18v3'/>",
		["plan"] = "<rect x='3.5' y='3.5' width='17' height='17' rx='1.5'/><path d='M3.5 11h7M14 11h6.5M10.5 11v3.5M10.5 18v2.5'/>",
		["cube"] = "<path d='M12 3l8 4.5v9L12 21l-8-4.5v-9L12 3z'/><path d='M4 7.5l8 4.5 8-4.5M12 12v9'/>",
		["room"] = "<path d='M3.5 8L12 3.5 20.5 8v8L12 20.5 3.5 16V8z'/><path d='M3.5 16L12 11.5l8.5 4.5M12 3.5v8'/>",
		["person"] = "<circle cx='12' cy='6' r='2.75'/><path d='M6.5 21v-6a5.5 5.5 0 0 1 11 0v6'/>",
		["eye"] = "<path d='M2.5 12s3.5-6.5 9.5-6.5 9.5 6.5 9.5 6.5-3.5 6.5-9.5 6.5S2.5 12 2.5 12z'/><circle cx='12' cy='12' r='2.75'/>",
		["undo"] = "<path d='M8 5L3.5 9.5 8 14'/><path d='M3.5 9.5h11a5 5 0 0 1 0 10H11'/>",
		["folder"] = "<path d='M3 7.5a2 2 0 0 1 2-2h4l2 2.5h8a2 2 0 0 1 2 2v7.5a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2v-10z'/>",
		["save"] = "<path d='M5 3.5h11l4.5 4.5V19a1.5 1.5 0 0 1-1.5 1.5H5A1.5 1.5 0 0 1 3.5 19V5A1.5 1.5 0 0 1 5 3.5z'/><path d='M7.5 3.5v5h8v-5M7.5 20.5v-7h9v7'/>",
		["plus"] = "<path d='M12 5v14M5 12h14'/>",
		["file"] = "<path d='M6 3.5h8l4.5 4.5v11A1.5 1.5 0 0 1 17 20.5H6A1.5 1.5 0 0 1 4.5 19V5A1.5 1.5 0 0 1 6 3.5z'/><path d='M13.5 3.5v5h5'/>",
		["chevron"] = "<path d='M6 9l6 6 6-6'/>",
		["trash"] = "<path d='M4 6.5h16M9.5 6.5V4h5v2.5M6.5 6.5l1 13.5h9l1-13.5M10 10.5v6M14 10.5v6'/>",
		["search"] = "<circle cx='11' cy='11' r='6.5'/><path d='M16 16l4.5 4.5'/>",
		["import"] = "<path d='M12 3.5v11M7.5 10.5L12 15l4.5-4.5M4 17v2.5h16V17'/>",
		["export"] = "<path d='M12 15V4M7.5 8.5L12 4l4.5 4.5M4 17v2.5h16V17'/>",
		["bookmark"] = "<path d='M6.5 3.5h11v17L12 16.5l-5.5 4v-17z'/>",
		["photo"] = "<rect x='3.5' y='4.5' width='17' height='15' rx='2'/><circle cx='8.5' cy='9.5' r='1.5'/><path d='M4 17l5-4.5 3.5 3 3-2.5 5 4'/>",
		["link"] = "<path d='M10 14a4 4 0 0 0 5.7 0l3-3a4 4 0 0 0-5.7-5.7l-1 1'/><path d='M14 10a4 4 0 0 0-5.7 0l-3 3a4 4 0 0 0 5.7 5.7l1-1'/>",
		["sparkle"] = "<path d='M11 3.5l1.9 5.1 5.1 1.9-5.1 1.9L11 17.5l-1.9-5.1L4 10.5l5.1-1.9L11 3.5z'/><path d='M18.5 15.5l.8 2.2 2.2.8-2.2.8-.8 2.2-.8-2.2-2.2-.8 2.2-.8.8-2.2z'/>",
		["pointer"] = "<path d='M5.5 3.5l13 7.5-5.5 1.5 3.5 6-2.5 1.5-3.5-6-4 4-1-14.5z'/>",
		["light"] = "<path d='M12 3.5a6 6 0 0 0-3.5 10.9c.6.5 1 1.2 1 2v1.1h5v-1.1c0-.8.4-1.5 1-2A6 6 0 0 0 12 3.5z'/><path d='M10 20.5h4'/>",
		["floor"] = "<path d='M12 6l9 5.5-9 5.5-9-5.5L12 6z'/><path d='M7.5 8.75l9 5.5M16.5 8.75l-9 5.5'/>",
		["ceiling"] = "<path d='M12 3.5l9 4.5-9 4.5-9-4.5 9-4.5z'/><path d='M5 13v6M19 13v6M12 16v5'/>",
		["wall"] = "<rect x='3.5' y='5' width='17' height='14' rx='1'/><path d='M3.5 9.7h17M3.5 14.3h17M9 5v4.7M15 9.7v4.6M9 14.3V19'/>",
		["column"] = "<path d='M6.5 3.5h11M6.5 20.5h11M8 6.5h8M8 17.5h8M9.5 6.5v11M14.5 6.5v11'/>",
		["door"] = "<path d='M6 20.5v-16a1 1 0 0 1 1-1h10a1 1 0 0 1 1 1v16M3.5 20.5h17M14.5 11.5v1.5'/>",
		["sliding"] = "<rect x='3.5' y='4' width='17' height='16' rx='1'/><path d='M12 4v16M6 12h3.5M8 10.5L9.5 12 8 13.5'/>",
		["window"] = "<rect x='4' y='4' width='16' height='16' rx='1.5'/><path d='M12 4v16M4 12h16'/>",
		["sofa"] = "<path d='M5.5 11V8a2 2 0 0 1 2-2h9a2 2 0 0 1 2 2v3'/><path d='M3.5 12.5a1.75 1.75 0 0 1 3.5 0V15h10v-2.5a1.75 1.75 0 0 1 3.5 0V18h-17v-5.5zM5.5 18v2M18.5 18v2'/>",
		["table"] = "<path d='M3.5 7.5h17V10h-17zM5.5 10v9.5M18.5 10v9.5'/>",
		["chair"] = "<path d='M7 3.5v17M7 13h10v7.5M7 8h4'/>",
		["bed"] = "<path d='M3.5 19.5v-13M3.5 15h17v4.5M20.5 15v-2.5a2 2 0 0 0-2-2H10V15'/><circle cx='6.75' cy='12' r='1.5'/>",
		["cabinet"] = "<rect x='4' y='4' width='16' height='16' rx='1.5'/><path d='M12 4v16M9.5 11v2M14.5 11v2'/>",
		["sink"] = "<path d='M3.5 12h17v2a5 5 0 0 1-5 5h-7a5 5 0 0 1-5-5v-2zM12 12V6.5a2 2 0 0 1 2-2h1.5'/>",
		["cooktop"] = "<rect x='3.5' y='3.5' width='17' height='17' rx='2'/><circle cx='8.5' cy='8.5' r='2'/><circle cx='15.5' cy='8.5' r='2'/><circle cx='8.5' cy='15.5' r='2'/><circle cx='15.5' cy='15.5' r='2'/>",
		["fridge"] = "<rect x='6' y='3' width='12' height='18' rx='1.5'/><path d='M6 10h12M9 6v1.5M9 13v2.5'/>",
		["shelf"] = "<path d='M5 3.5v17M19 3.5v17M5 8h14M5 13h14M5 18h14'/>"
	};

	private Texture2D Icon(string name, int size = 18, string color = "fff")
	{
		var key = name + ":" + size + ":" + color;
		if (_icons.TryGetValue(key, out var cached)) return cached;
		var body = IconPaths.TryGetValue(name, out var paths) ? paths : IconPaths["cube"];
		var stroke = size <= 16 ? "2" : "1.75";
		return _icons[key] = Svg($"<svg xmlns='http://www.w3.org/2000/svg' width='{size}' height='{size}' viewBox='0 0 24 24' fill='none' stroke='#{color}' stroke-width='{stroke}' stroke-linecap='round' stroke-linejoin='round'>{body}</svg>");
	}

	// DPITexture rasterizes again whenever the window scale changes, so icons stay sharp at any size.
	private static Texture2D Svg(string source) => DpiTexture.CreateFromString(source);

	private static Font MakeFont(int weight) => new SystemFont
	{
		FontNames = new[] { "Segoe UI", "SF Pro Text", "Helvetica Neue", "Noto Sans", "Arial" },
		FontWeight = weight,
		// Latin text keeps the platform UI face; Chinese falls back to the matching system face and weight.
		Fallbacks = new Godot.Collections.Array<Font>
		{
			new SystemFont { FontNames = new[] { "Microsoft JhengHei UI", "PingFang TC", "Noto Sans CJK TC", "Noto Sans TC" }, FontWeight = weight }
		},
		Hinting = TextServer.Hinting.Light,
		SubpixelPositioning = TextServer.SubpixelPositioning.Auto
	};

	private static StyleBoxFlat Flat(Color background, int radius = 6, Color? border = null, int horizontal = 0, int vertical = 0)
	{
		var box = new StyleBoxFlat { BgColor = background, AntiAliasing = true };
		box.SetCornerRadiusAll(radius);
		if (border.HasValue) { box.BorderColor = border.Value; box.SetBorderWidthAll(1); }
		box.ContentMarginLeft = box.ContentMarginRight = horizontal;
		box.ContentMarginTop = box.ContentMarginBottom = vertical;
		return box;
	}

	private static StyleBoxFlat Edge(Color background, Color line, Side side)
	{
		var box = new StyleBoxFlat { BgColor = background, BorderColor = line };
		box.SetBorderWidth(side, 1);
		return box;
	}

	private Theme BuildTheme()
	{
		var theme = new Theme { DefaultFont = _fontRegular, DefaultFontSize = 13 };
		var focus = new StyleBoxFlat { DrawCenter = false, BorderColor = new Color(Accent, .55f), AntiAliasing = true };
		focus.SetBorderWidthAll(2); focus.SetCornerRadiusAll(7); focus.SetExpandMarginAll(1);
		var none = new StyleBoxEmpty();

		theme.SetColor("font_color", "Label", Ink);
		theme.SetConstant("line_spacing", "Label", 2);

		void ButtonKind(string type, StyleBox normal, StyleBox hover, StyleBox pressed, StyleBox disabled, Color text, Color textHover, Color textPressed, Color textDisabled)
		{
			if (type != "Button") theme.SetTypeVariation(type, "Button");
			theme.SetStylebox("normal", type, normal);
			theme.SetStylebox("hover", type, hover);
			theme.SetStylebox("pressed", type, pressed);
			theme.SetStylebox("hover_pressed", type, pressed);
			theme.SetStylebox("disabled", type, disabled);
			theme.SetStylebox("focus", type, focus);
			foreach (var part in new[] { "font", "icon" })
			{
				theme.SetColor(part == "font" ? "font_color" : "icon_normal_color", type, text);
				theme.SetColor(part + "_focus_color", type, text);
				theme.SetColor(part + "_hover_color", type, textHover);
				theme.SetColor(part + "_pressed_color", type, textPressed);
				theme.SetColor(part + "_hover_pressed_color", type, textPressed);
				theme.SetColor(part + "_disabled_color", type, textDisabled);
			}
			theme.SetConstant("h_separation", type, 6);
		}

		ButtonKind("Button", Flat(Surface, 6, LineStrong, 12, 6), Flat(Sunken, 6, Muted, 12, 6), Flat(AccentSoft, 6, Accent, 12, 6), Flat(Sunken, 6, Line, 12, 6), Ink, Ink, AccentPressed, LineStrong);
		ButtonKind("PrimaryButton", Flat(Accent, 6, null, 14, 6), Flat(AccentHover, 6, null, 14, 6), Flat(AccentPressed, 6, null, 14, 6), Flat(LineStrong, 6, null, 14, 6), Colors.White, Colors.White, Colors.White, Sunken);
		ButtonKind("GhostButton", Flat(Transparent, 6, null, 10, 6), Flat(Sunken, 6, null, 10, 6), Flat(AccentSoft, 6, null, 10, 6), Flat(Transparent, 6, null, 10, 6), Ink2, Ink, AccentPressed, LineStrong);
		ButtonKind("DangerButton", Flat(Surface, 6, LineStrong, 12, 6), Flat(DangerSoft, 6, Danger, 12, 6), Flat(DangerSoft, 6, Danger, 12, 6), Flat(Sunken, 6, Line, 12, 6), Danger, Danger, Danger, LineStrong);
		var activeTab = Flat(Surface, 6, Line, 12, 5);
		activeTab.ShadowColor = new Color(0, 0, 0, .07f); activeTab.ShadowSize = 2; activeTab.ShadowOffset = new Vector2(0, 1);
		ButtonKind("TabButton", Flat(Transparent, 6, null, 12, 5), Flat(new Color(1, 1, 1, .55f), 6, null, 12, 5), activeTab, Flat(Transparent, 6, null, 12, 5), Ink2, Ink, Ink, LineStrong);
		ButtonKind("TileButton", Flat(Surface, 8, Line, 4, 8), Flat(AccentSoft, 8, Accent, 4, 8), Flat(AccentSoft, 8, AccentPressed, 4, 8), Flat(Sunken, 8, Line, 4, 8), Ink2, AccentPressed, AccentPressed, LineStrong);
		theme.SetFontSize("font_size", "TileButton", 12);
		theme.SetConstant("h_separation", "TileButton", 5);
		ButtonKind("RowButton", Flat(Transparent, 6, null, 8, 5), Flat(Sunken, 6, null, 8, 5), Flat(AccentSoft, 6, null, 8, 5), Flat(Transparent, 6, null, 8, 5), Ink, Ink, AccentPressed, LineStrong);
		theme.SetConstant("h_separation", "RowButton", 8);

		theme.SetStylebox("normal", "LineEdit", Flat(Sunken, 6, Line, 9, 5));
		theme.SetStylebox("focus", "LineEdit", Flat(Surface, 6, Accent, 9, 5));
		theme.SetStylebox("read_only", "LineEdit", Flat(Canvas, 6, Line, 9, 5));
		theme.SetColor("font_color", "LineEdit", Ink);
		theme.SetColor("font_selected_color", "LineEdit", Ink);
		theme.SetColor("font_uneditable_color", "LineEdit", Muted);
		theme.SetColor("font_placeholder_color", "LineEdit", Muted);
		theme.SetColor("caret_color", "LineEdit", Accent);
		theme.SetColor("selection_color", "LineEdit", new Color(Accent, .22f));
		theme.SetColor("clear_button_color", "LineEdit", Muted);
		theme.SetColor("clear_button_color_pressed", "LineEdit", Ink);
		theme.SetConstant("minimum_character_width", "LineEdit", 3);
		theme.SetTypeVariation("TitleEdit", "LineEdit");
		theme.SetStylebox("normal", "TitleEdit", Flat(Transparent, 6, Transparent, 9, 5));
		theme.SetStylebox("focus", "TitleEdit", Flat(Surface, 6, Accent, 9, 5));
		theme.SetFontSize("font_size", "TitleEdit", 14);
		theme.SetFont("font", "TitleEdit", _fontSemibold);

		foreach (var direction in new[] { "up", "down" })
		{
			foreach (var state in new[] { "", "_hovered", "_pressed", "_disabled" })
				theme.SetStylebox(direction + "_background" + state, "SpinBox", none);
			theme.SetColor(direction + "_icon_modulate", "SpinBox", Muted);
			theme.SetColor(direction + "_hover_icon_modulate", "SpinBox", Ink);
			theme.SetColor(direction + "_pressed_icon_modulate", "SpinBox", Accent);
			theme.SetColor(direction + "_disabled_icon_modulate", "SpinBox", LineStrong);
		}
		theme.SetStylebox("field_and_buttons_separator", "SpinBox", none);
		theme.SetStylebox("up_down_buttons_separator", "SpinBox", none);
		theme.SetConstant("field_and_buttons_separation", "SpinBox", 1);

		var boxOff = Svg($"<svg xmlns='http://www.w3.org/2000/svg' width='16' height='16' viewBox='0 0 16 16'><rect x='1' y='1' width='14' height='14' rx='4' fill='#ffffff' stroke='#{LineStrong.ToHtml(false)}' stroke-width='1.25'/></svg>");
		var checkedIcon = Svg($"<svg xmlns='http://www.w3.org/2000/svg' width='16' height='16' viewBox='0 0 16 16'><rect x='.5' y='.5' width='15' height='15' rx='4.5' fill='#{Accent.ToHtml(false)}'/><path d='M4.3 8.3l2.5 2.5 4.9-5.3' fill='none' stroke='#ffffff' stroke-width='1.8' stroke-linecap='round' stroke-linejoin='round'/></svg>");
		foreach (var type in new[] { "CheckBox", "PopupMenu" })
		{
			theme.SetIcon("checked", type, checkedIcon);
			theme.SetIcon("unchecked", type, boxOff);
			theme.SetIcon("checked_disabled", type, checkedIcon);
			theme.SetIcon("unchecked_disabled", type, boxOff);
		}
		var checkPadding = new StyleBoxEmpty { ContentMarginLeft = 2, ContentMarginRight = 4, ContentMarginTop = 4, ContentMarginBottom = 4 };
		foreach (var state in new[] { "normal", "pressed", "disabled", "hover", "hover_pressed" })
			theme.SetStylebox(state, "CheckBox", checkPadding);
		theme.SetStylebox("focus", "CheckBox", focus);
		foreach (var state in new[] { "font_color", "font_pressed_color", "font_hover_color", "font_hover_pressed_color", "font_focus_color" })
			theme.SetColor(state, "CheckBox", Ink);
		theme.SetColor("font_disabled_color", "CheckBox", Muted);
		theme.SetColor("checkbox_checked_color", "CheckBox", Colors.White);
		theme.SetColor("checkbox_unchecked_color", "CheckBox", Colors.White);
		theme.SetConstant("h_separation", "CheckBox", 8);

		var track = Flat(Line, 2); track.ContentMarginTop = track.ContentMarginBottom = 2;
		var filled = Flat(Accent, 2); filled.ContentMarginTop = filled.ContentMarginBottom = 2;
		theme.SetStylebox("slider", "HSlider", track);
		theme.SetStylebox("grabber_area", "HSlider", filled);
		theme.SetStylebox("grabber_area_highlight", "HSlider", filled);
		var grabber = Svg($"<svg xmlns='http://www.w3.org/2000/svg' width='16' height='16' viewBox='0 0 16 16'><circle cx='8' cy='8' r='6' fill='#ffffff' stroke='#{Accent.ToHtml(false)}' stroke-width='2'/></svg>");
		foreach (var state in new[] { "grabber", "grabber_highlight", "grabber_disabled" }) theme.SetIcon(state, "HSlider", grabber);

		foreach (var bar in new[] { "VScrollBar", "HScrollBar" })
		{
			var gutter = new StyleBoxEmpty();
			if (bar == "VScrollBar") gutter.ContentMarginLeft = gutter.ContentMarginRight = 3;
			else gutter.ContentMarginTop = gutter.ContentMarginBottom = 3;
			theme.SetStylebox("scroll", bar, gutter);
			theme.SetStylebox("scroll_focus", bar, gutter);
			theme.SetStylebox("grabber", bar, Flat(LineStrong, 3));
			theme.SetStylebox("grabber_highlight", bar, Flat(Muted, 3));
			theme.SetStylebox("grabber_pressed", bar, Flat(Ink2, 3));
		}
		theme.SetStylebox("panel", "ScrollContainer", none);

		theme.SetStylebox("separator", "HSeparator", new StyleBoxLine { Color = Line, Thickness = 1 });
		theme.SetConstant("separation", "HSeparator", 1);
		theme.SetStylebox("separator", "VSeparator", new StyleBoxLine { Color = Line, Thickness = 1, Vertical = true });
		theme.SetConstant("separation", "VSeparator", 1);

		StyleBoxFlat Floating(int padding)
		{
			var box = Flat(Surface, 8, Line, padding, padding);
			box.ShadowColor = new Color(0, 0, 0, .14f); box.ShadowSize = 10; box.ShadowOffset = new Vector2(0, 3);
			return box;
		}
		theme.SetStylebox("panel", "PopupMenu", Floating(5));
		theme.SetStylebox("hover", "PopupMenu", Flat(AccentSoft, 5));
		theme.SetStylebox("separator", "PopupMenu", new StyleBoxLine { Color = Line, Thickness = 1 });
		theme.SetColor("font_color", "PopupMenu", Ink);
		theme.SetColor("font_hover_color", "PopupMenu", AccentPressed);
		theme.SetColor("font_disabled_color", "PopupMenu", Muted);
		theme.SetColor("font_separator_color", "PopupMenu", Muted);
		theme.SetColor("font_accelerator_color", "PopupMenu", Muted);
		theme.SetConstant("v_separation", "PopupMenu", 9);
		theme.SetConstant("h_separation", "PopupMenu", 8);
		theme.SetConstant("item_start_padding", "PopupMenu", 10);
		theme.SetConstant("item_end_padding", "PopupMenu", 14);
		theme.SetStylebox("panel", "PopupPanel", Floating(10));
		theme.SetStylebox("panel", "TooltipPanel", Flat(Ink, 5, null, 8, 5));
		theme.SetColor("font_color", "TooltipLabel", Colors.White);
		theme.SetFontSize("font_size", "TooltipLabel", 12);

		theme.SetStylebox("panel", "AcceptDialog", Flat(Surface, 0, null, 18, 14));
		foreach (var state in new[] { "embedded_border", "embedded_unfocused_border" })
		{
			var frame = Flat(Surface, 10, Line);
			frame.ExpandMarginLeft = frame.ExpandMarginRight = frame.ExpandMarginBottom = 8; frame.ExpandMarginTop = 38;
			frame.ShadowColor = new Color(0, 0, 0, .2f); frame.ShadowSize = 18; frame.ShadowOffset = new Vector2(0, 6);
			theme.SetStylebox(state, "Window", frame);
		}
		theme.SetColor("title_color", "Window", Ink);
		theme.SetFont("title_font", "Window", _fontSemibold);
		theme.SetFontSize("title_font_size", "Window", 14);
		theme.SetConstant("title_height", "Window", 38);
		var close = Svg($"<svg xmlns='http://www.w3.org/2000/svg' width='16' height='16' viewBox='0 0 16 16'><path d='M4 4l8 8M12 4l-8 8' fill='none' stroke='#{Ink2.ToHtml(false)}' stroke-width='1.6' stroke-linecap='round'/></svg>");
		theme.SetIcon("close", "Window", close);
		theme.SetIcon("close_pressed", "Window", close);

		foreach (var state in new[] { "normal", "hover", "pressed", "disabled" })
			theme.SetStylebox(state, "ColorPickerButton", Flat(Surface, 6, state == "hover" ? Muted : LineStrong, 4, 4));
		theme.SetStylebox("focus", "ColorPickerButton", focus);
		return theme;
	}
}
