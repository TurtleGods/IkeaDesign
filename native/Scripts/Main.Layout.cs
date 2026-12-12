using Godot;
using Homeform;
using System;
using System.Linq;

// Window frame: top bar, side panels, viewport and status bar, plus the small widgets the panels are built from.
public partial class Main
{
	private const int PanelWidth = 312;
	private Button _planTab = null!;
	private Button _perspectiveTab = null!;
	private readonly Button[] _leftTabs = new Button[4];
	private Panel _statusDot = null!;
	private string _statusShown = "";

	private void BuildUi()
	{
		_fontRegular = MakeFont(400);
		_fontSemibold = MakeFont(600);
		Theme = BuildTheme();

		var backdrop = new ColorRect { Color = Canvas, MouseFilter = MouseFilterEnum.Ignore };
		backdrop.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
		AddChild(backdrop);
		var root = new VBoxContainer();
		root.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
		root.AddThemeConstantOverride("separation", 0);
		AddChild(root);
		root.AddChild(BuildTopBar());

		var body = new HBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
		body.AddThemeConstantOverride("separation", 0);
		root.AddChild(body);
		_left = SidePanel(body, Side.Right, BuildLeftTabs());
		_viewportHost = new SubViewportContainer { Stretch = true, FocusMode = FocusModeEnum.All, SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ExpandFill };
		_viewportHost.FocusExited += () => { _movementKeys.Clear(); _walkPath.Clear(); };
		body.AddChild(_viewportHost);
		_viewport = new SubViewport { Size = new Vector2I(800, 600),PositionalShadowAtlasSize=4096 };
		_viewportHost.AddChild(_viewport);
		var inputSurface = new SceneInputSurface { CanPlacePerson = CanPlacePersonAt, PlacePerson = point => PlacePersonAt(point, false) };
		_sceneInput=inputSurface;
		inputSurface.ClipContents=true;
		inputSurface.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
		inputSurface.GuiInput += OnViewportInput;
		_viewportHost.AddChild(inputSurface);
		var clearances=new WallClearanceOverlay { Guides=ClearanceGuides,LabelFont=_fontRegular,MouseFilter=MouseFilterEnum.Ignore };
		clearances.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
		inputSurface.AddChild(clearances);
		var lightSource=new LightSourceOverlay { Source=SelectedLightSource,LabelFont=_fontRegular,MouseFilter=MouseFilterEnum.Ignore };
		lightSource.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
		inputSurface.AddChild(lightSource);
		var resizeOverlay=new ResizeHandleOverlay { Handles=ResizeHandles,MouseFilter=MouseFilterEnum.Ignore };
		resizeOverlay.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
		inputSurface.AddChild(resizeOverlay);
		var resetView = Action("回到房間", ResetRoomView, "Button", "room");
		resetView.TooltipText = "將整個房間置中並恢復縮放與角度（點選場景後按 Home）";
		resetView.SetAnchorsPreset(LayoutPreset.TopRight);
		resetView.OffsetLeft = -136; resetView.OffsetRight = -12;
		resetView.OffsetTop = 12; resetView.OffsetBottom = 46;
		inputSurface.AddChild(resetView);
		_structureLockButton = Action("鎖定結構", () => { }, "Button");
		_structureLockButton.ToggleMode = true;
		_structureLockButton.TooltipText = "全域鎖定地板、天花板、牆、柱、門窗；避免選取、移動、縮放與刪除。";
		_structureLockButton.Position = new Vector2(12, 12);
		_structureLockButton.CustomMinimumSize = new Vector2(120, 34);
		_structureLockButton.Toggled += SetStructuresLocked;
		inputSurface.AddChild(_structureLockButton);
		RefreshStructureLock();
		_right = SidePanel(body, Side.Left, null);
		root.AddChild(BuildStatusBar());
		UpdateNavigationHint();

		_fileDialog = new FileDialog { Access = FileDialog.AccessEnum.Filesystem, UseNativeDialog = true };
		_fileDialog.FileSelected += OnFileSelected;
		AddChild(_fileDialog);

	}

	private Control BuildTopBar()
	{
		var bar = new PanelContainer { CustomMinimumSize = new Vector2(0, 52) };
		bar.AddThemeStyleboxOverride("panel", Edge(Surface, Line, Side.Bottom));
		var margin = new MarginContainer(); Pad(margin, 16, 0, 12, 1); bar.AddChild(margin);
		var row = new HBoxContainer(); row.AddThemeConstantOverride("separation", 8); margin.AddChild(row);

		var brand = new HBoxContainer { SizeFlagsVertical = SizeFlags.ShrinkCenter };
		brand.AddThemeConstantOverride("separation", 8);
		brand.AddChild(Glyph("logo", 22, Accent));
		var wordmark = Text("homeform", 16, true, Ink); wordmark.AutowrapMode = TextServer.AutowrapMode.Off;
		brand.AddChild(wordmark);
		row.AddChild(brand);
		row.AddChild(Divider());
		_projectName = new LineEdit { Text = _project.Name, CustomMinimumSize = new Vector2(210, 0), ThemeTypeVariation = "TitleEdit", TooltipText = "專案名稱", SelectAllOnFocus = true, SizeFlagsVertical = SizeFlags.ShrinkCenter };
		TrackHistoryControl(_projectName);
		_projectName.TextChanged += value => RunHistoryEdit("project-name", () => { _project.Name = value; MarkDirty(); });
		row.AddChild(_projectName);

		row.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill });
		var views = Segmented();
		_planTab = Action("平面圖", () => SetView(true), "TabButton", "plan");
		_perspectiveTab = Action("3D 視圖", () => SetView(false), "TabButton", "cube");
		foreach (var tab in new[] { _planTab, _perspectiveTab }) { tab.ToggleMode = true; views.GetChild(0).AddChild(tab); }
		row.AddChild(views);
		row.AddChild(Divider());
		var person = Action("放置人物", () => BeginPlacePerson(), "Button", "person", draggablePerson: true);
		row.AddChild(person);
		_walkButton = Action("漫遊", ToggleWalk, "Button", "eye");
		_walkButton.ToggleMode = true;
		_walkButton.TooltipText = "以視線高度在平面圖中走動";
		row.AddChild(_walkButton);
		var lighting = new CheckBox
		{
			Text = "室內燈光",
			ButtonPressed = _roomLightsEnabled,
			SizeFlagsVertical = SizeFlags.ShrinkCenter,
			TooltipText = "開關室內燈具。關閉時仍有柔和的編輯光源，讓家具細節保持清楚。"
		};
		lighting.Toggled += SetRoomLightsEnabled;
		_roomLightsToggle=lighting;
		row.AddChild(lighting);
		row.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill });

		_undoButton = Action("復原", Undo, "GhostButton", "undo");
		row.AddChild(_undoButton);
		row.AddChild(Divider());
		var create = new MenuButton { Text = "新增", Flat = false, ThemeTypeVariation = "GhostButton", Icon = Icon("file"), SizeFlagsVertical = SizeFlags.ShrinkCenter, CustomMinimumSize = new Vector2(0, 34), TooltipText = "建立新專案" };
		var menu = create.GetPopup();
		menu.AddItem("空白房間", 0);
		menu.AddItem("B9 範例平面圖", 1);
		menu.AddItem("B03F07 平面圖", 2);
		menu.IdPressed += id => { BreakUndoMerge(); if (id == 0) NewBlankProject(); else if (id == 2) StartProject(B03F07FloorPlan.Create()); else NewProject(); };
		row.AddChild(create);
		var open = Action("開啟", () => OpenDialog("project-open"), "GhostButton", "folder");
		open.TooltipText = "開啟 .homeform.json 專案";
		row.AddChild(open);
		var save = Action("儲存", () => SaveProjectWithDialog(), "PrimaryButton", "save");
		save.TooltipText = "儲存專案（Ctrl+S）";
		row.AddChild(save);
		return bar;
	}

	private Control BuildLeftTabs()
	{
		var margin = new MarginContainer(); Pad(margin, 12, 10, 12, 10);
		var tabs = Segmented();
		tabs.SizeFlagsHorizontal = SizeFlags.ExpandFill;
		margin.AddChild(tabs);
		var entries = new (string Label, string? Icon, Action Show)[] { ("房間", "room", ShowRoomControls), ("物件", "sofa", ShowObjects), ("匯入", "import", ShowImport), ("燈源開關", null, ShowLightSwitches) };
		for (int index = 0; index < entries.Length; index++)
		{
			var tab = Action(entries[index].Label, entries[index].Show, "TabButton", entries[index].Icon);
			tab.ToggleMode = true;
			tab.SizeFlagsHorizontal = SizeFlags.ExpandFill;
			tabs.GetChild(0).AddChild(tab);
			_leftTabs[index] = tab;
		}
		return margin;
	}

	private void SetLeftSection(string section)
	{
		if (_leftSection != section) _left.GetParent().GetParent<ScrollContainer>().ScrollVertical = 0;
		_leftSection = section;
		var names = new[] { "room", "objects", "import", "lights" };
		for (int index = 0; index < names.Length; index++) _leftTabs[index].SetPressedNoSignal(names[index] == section);
		Clear(_left);
		_masterLightSwitch=null; _lightsOnlySwitch=null; _fixtureSwitchButtons.Clear();
		_objectRows = null;
		_objectRowButtons.Clear();
	}

	private Control BuildStatusBar()
	{
		var bar = new PanelContainer { CustomMinimumSize = new Vector2(0, 30) };
		bar.AddThemeStyleboxOverride("panel", Edge(Surface, Line, Side.Top));
		var margin = new MarginContainer(); Pad(margin, 16, 1, 16, 0); bar.AddChild(margin);
		var row = new HBoxContainer(); row.AddThemeConstantOverride("separation", 8); margin.AddChild(row);
		_statusDot = new Panel { CustomMinimumSize = new Vector2(8, 8), SizeFlagsVertical = SizeFlags.ShrinkCenter, MouseFilter = MouseFilterEnum.Ignore };
		row.AddChild(_statusDot);
		_status = Text("本機草稿", 12, false, Ink2);
		_status.AutowrapMode = TextServer.AutowrapMode.Off;
		_status.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
		_status.SizeFlagsHorizontal = SizeFlags.ExpandFill;
		_status.VerticalAlignment = VerticalAlignment.Center;
		row.AddChild(_status);
		_navigationHint = Text("", 12, false, Muted);
		_navigationHint.AutowrapMode = TextServer.AutowrapMode.Off;
		_navigationHint.VerticalAlignment = VerticalAlignment.Center;
		row.AddChild(_navigationHint);
		row.AddChild(Action("畫質", ShowGraphicsSettings, "GhostButton"));
		row.AddChild(Action("檢查更新", () => { if (_stagedUpdate != null) ShowUpdateRestart(); else _ = CheckForUpdates(true); }, "GhostButton"));
		RefreshStatusTone();
		return bar;
	}

	public override void _Process(double delta) { RefreshStatusTone(); RefreshWallClearances(); RefreshLightSwitches(); }

	// The status label is written from many places; its dot color follows whatever message is showing.
	private void RefreshStatusTone()
	{
		if (_status.Text == _statusShown && _statusDot.HasThemeStyleboxOverride("panel")) return;
		_statusShown = _status.Text;
		var text = _statusShown;
		bool problem = new[] { "失敗", "錯誤", "無法", "找不到", "沒有", "不存在", "無效", "請", "已有" }.Any(text.Contains);
		var tone = problem ? Danger : text == "尚未儲存" ? Warning : text is "本機草稿" or "已開啟" ? Muted : Accent;
		_statusDot.AddThemeStyleboxOverride("panel", Flat(tone, 4));
		_status.AddThemeColorOverride("font_color", problem ? Danger : Ink2);
		_status.TooltipText = _statusShown;
	}

	private void UpdateViewButtons()
	{
		_planTab.SetPressedNoSignal(_topView && !_walkMode);
		_perspectiveTab.SetPressedNoSignal(!_topView && !_walkMode);
		_walkButton.SetPressedNoSignal(_walkMode);
	}

	private VBoxContainer SidePanel(HBoxContainer parent, Side border, Control? header)
	{
		var panel = new PanelContainer { CustomMinimumSize = new Vector2(PanelWidth, 0), SizeFlagsVertical = SizeFlags.ExpandFill, ClipContents = true };
		panel.AddThemeStyleboxOverride("panel", Edge(Surface, Line, border));
		parent.AddChild(panel);
		var column = new VBoxContainer();
		column.AddThemeConstantOverride("separation", 0);
		panel.AddChild(column);
		if (header != null) { column.AddChild(header); column.AddChild(new HSeparator()); }
		var scroll = new ScrollContainer { SizeFlagsVertical = SizeFlags.ExpandFill, HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
		column.AddChild(scroll);
		var margin = new MarginContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
		Pad(margin, 16, 16, 16, 20);
		scroll.AddChild(margin);
		var stack = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
		stack.AddThemeConstantOverride("separation", 8);
		margin.AddChild(stack);
		return stack;
	}

	private static void Pad(Control control, int left = 18, int top = 14, int right = 18, int bottom = 14)
	{
		control.AddThemeConstantOverride("margin_left", left);
		control.AddThemeConstantOverride("margin_top", top);
		control.AddThemeConstantOverride("margin_right", right);
		control.AddThemeConstantOverride("margin_bottom", bottom);
	}

	private Label Text(string content, int size = 13, bool bold = false, Color? color = null)
	{
		var label = new Label { Text = content, AutowrapMode = TextServer.AutowrapMode.WordSmart };
		label.AddThemeColorOverride("font_color", color ?? Ink);
		label.AddThemeFontSizeOverride("font_size", size);
		if (bold) label.AddThemeFontOverride("font", _fontSemibold);
		return label;
	}

	private Label Note(string content) => Text(content, 12, false, Muted);

	private Button Action(string text, Action callback, string variation = "Button", string? icon = null, bool draggablePerson = false)
	{
		Button button = draggablePerson ? new PersonPlacementButton() : new Button();
		button.Text = text;
		button.ThemeTypeVariation = variation;
		button.CustomMinimumSize = new Vector2(0, variation == "TabButton" ? 30 : 34);
		button.SizeFlagsVertical = SizeFlags.ShrinkCenter;
		if (icon != null) button.Icon = Icon(icon, variation == "TabButton" ? 16 : 18);
		if (variation == "PrimaryButton") button.AddThemeFontOverride("font", _fontSemibold);
		button.Pressed += () => { BreakUndoMerge(); callback(); };
		return button;
	}

	private TextureRect Glyph(string icon, int size, Color color) => new()
	{
		Texture = Icon(icon, size),
		Modulate = color,
		StretchMode = TextureRect.StretchModeEnum.KeepCentered,
		CustomMinimumSize = new Vector2(size, size),
		SizeFlagsVertical = SizeFlags.ShrinkCenter,
		MouseFilter = MouseFilterEnum.Ignore
	};

	private static Control Divider()
	{
		var holder = new CenterContainer { CustomMinimumSize = new Vector2(9, 0), MouseFilter = MouseFilterEnum.Ignore };
		holder.AddChild(new ColorRect { Color = Line, CustomMinimumSize = new Vector2(1, 22), MouseFilter = MouseFilterEnum.Ignore });
		return holder;
	}

	private static Control Gap(int height) => new() { CustomMinimumSize = new Vector2(0, height), MouseFilter = MouseFilterEnum.Ignore };

	// A pill-shaped holder; its single HBox child takes the toggle buttons.
	private static PanelContainer Segmented()
	{
		var holder = new PanelContainer { SizeFlagsVertical = SizeFlags.ShrinkCenter };
		var box = Flat(Canvas, 8, null, 3, 3);
		holder.AddThemeStyleboxOverride("panel", box);
		var row = new HBoxContainer();
		row.AddThemeConstantOverride("separation", 2);
		holder.AddChild(row);
		return holder;
	}

	private VBoxContainer Card(Container parent, bool outlined = false)
	{
		var panel = new PanelContainer();
		panel.AddThemeStyleboxOverride("panel", outlined ? Flat(Surface, 8, Line, 12, 12) : Flat(Sunken, 8, null, 12, 10));
		parent.AddChild(panel);
		var stack = new VBoxContainer();
		stack.AddThemeConstantOverride("separation", 8);
		panel.AddChild(stack);
		return stack;
	}

	private void Section(Container parent, string title, string? description = null)
	{
		if (parent.GetChildCount() > 0)
		{
			parent.AddChild(Gap(4));
			parent.AddChild(new HSeparator());
			parent.AddChild(Gap(2));
		}
		parent.AddChild(Text(title, 13, true));
		if (description != null) parent.AddChild(Note(description));
	}

	private static HBoxContainer Row(Container parent, int separation = 8)
	{
		var row = new HBoxContainer();
		row.AddThemeConstantOverride("separation", separation);
		parent.AddChild(row);
		return row;
	}

	private void Field(Container parent, string title, Control input)
	{
		var field = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
		field.AddThemeConstantOverride("separation", 3);
		var label = Text(title, 12, false, Ink2);
		label.AutowrapMode = TextServer.AutowrapMode.Off;
		label.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
		label.TooltipText = title;
		label.MouseFilter = MouseFilterEnum.Pass;
		field.AddChild(label);
		field.AddChild(input);
		parent.AddChild(field);
	}

	private SpinBox Number(Container parent, string title, double value, double min, double max, double step, Action<double> changed, string suffix = "m")
	{
		var input = new SpinBox { MinValue = min, MaxValue = max, Step = Math.Min(step, .01), CustomArrowStep = step, Value = value, Suffix = suffix, SelectAllOnFocus = true, CustomMinimumSize = new Vector2(0, 32), SizeFlagsHorizontal = SizeFlags.ExpandFill };
		TrackHistoryControl(input);
		TrackHistoryControl(input.GetLineEdit());
		input.ValueChanged += v => RunHistoryEdit("number:" + input.GetInstanceId(), () => changed(v));
		Field(parent, title, input);
		return input;
	}

	private void LightTemperatureField(Container parent,ItemData item)
	{
		var input=new OptionButton { CustomMinimumSize=new Vector2(0,32),SizeFlagsHorizontal=SizeFlags.ExpandFill };
		int selected=LightTemperature.Resolve(item);
		foreach(int kelvin in LightTemperature.Presets)
		{
			string label=kelvin switch { 2700=>"暖黃光",3000=>"暖白光",4000=>"自然光",5000=>"白光",_=>"冷白光" };
			input.AddItem($"{kelvin} K · {label}",kelvin);
			if(kelvin==selected) input.Select(input.ItemCount-1);
		}
		input.ItemSelected+=index=>
		{
			BreakUndoMerge();
			UpdateItem(item,i=>i.ColorTemperatureKelvin=input.GetItemId((int)index));
		};
		Field(parent,"色溫",input);
	}

	private void ColorField(Container parent, string title, string value, Action<string> changed)
	{
		var row = Row(parent);
		var label = Text(title, 13); label.SizeFlagsHorizontal = SizeFlags.ExpandFill; label.AutowrapMode = TextServer.AutowrapMode.Off;
		row.AddChild(label);
		var picker = new ColorPickerButton { Color = new Color(value), CustomMinimumSize = new Vector2(46, 28), EditAlpha = false, TooltipText = "變更" + title + "顏色" };
		TrackHistoryControl(picker);
		picker.PopupClosed += BreakUndoMerge;
		picker.ColorChanged += c => RunHistoryEdit("color:" + picker.GetInstanceId(), () => changed("#" + c.ToHtml(false)));
		row.AddChild(picker);
	}
}
