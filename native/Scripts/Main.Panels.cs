using Godot;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Homeform;

// Contents of the left panel tabs (Room, Objects, Import) and the right-hand inspector.
public partial class Main
{
	private string _objectFilter = "";
	private VBoxContainer? _objectRows;
	private readonly Dictionary<string, Button> _objectRowButtons = new();
	private Label? _inspectorTitle;
	private readonly HashSet<string> _expandedFurnitureCategories = new() { "椅子" };
	private static string FurnitureCategory(string type) => type switch
	{
		"chair" => "椅子", "sofa" => "沙發", "bed" => "床", "table" => "桌子",
		"shelf" => "架子", "storage" or "tvstand" => "收納櫃", "rug" => "地毯", _ => "其他配件"
	};

	private static (string Label, string Icon) KindInfo(string kind) => kind switch
	{
		"floorzone" => ("地板區域", "floor"),
		"lamp" => ("燈具", "light"),
		"rug" => ("地毯", "floor"),
		"tvstand" => ("電視櫃", "cabinet"),
		"storage" => ("收納櫃", "cabinet"),
		"ceilingpanel" => ("天花板", "ceiling"),
		"wall" => ("牆段", "wall"),
		"column" => ("柱子", "column"),
		"doorway" => ("門洞", "door"),
		"slidingdoor" => ("拉門", "sliding"),
		"windowwall" => ("窗牆", "window"),
		"sofa" => ("沙發", "sofa"),
		"table" => ("桌子", "table"),
		"chair" => ("椅子", "chair"),
		"bed" => ("床", "bed"),
		"cabinet" => ("廚櫃", "cabinet"),
		"sink" => ("水槽", "sink"),
		"cooktop" => ("爐台", "cooktop"),
		"fridge" => ("冰箱", "fridge"),
		"shelf" => ("層架", "shelf"),
		"light" => ("吸頂燈", "light"),
		"lightstrip" => ("燈條", "light"),
		"person" => ("人物", "person"),
		"model" => ("3D 模型", "cube"),
		_ => ("物件", "cube")
	};

	private static Button Wide(Button button)
	{
		button.SizeFlagsHorizontal = SizeFlags.ExpandFill;
		button.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
		return button;
	}

	private Label Caption(string content)
	{
		var label = Text(content, 12, true, Muted);
		label.AutowrapMode = TextServer.AutowrapMode.Off;
		return label;
	}

	private HBoxContainer Heading(Container parent, string icon, string title)
	{
		var row = Row(parent);
		row.AddChild(Glyph(icon, 18, Accent));
		var label = Text(title, 13, true);
		label.AutowrapMode = TextServer.AutowrapMode.Off;
		label.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
		label.SizeFlagsHorizontal = SizeFlags.ExpandFill;
		row.AddChild(label);
		return row;
	}

	private void ShowRoomControls()
	{
		SetLeftSection("room");
		if (_project.StructuresLocked)
		{
			Section(_left, "結構已鎖定", "配置家具時，結構不會被選取、移動、調整尺寸或刪除。要編輯結構，請取消場景左上角的「鎖定結構」。");
			ShowInspector(); return;
		}
		var r = _project.Room;
		if (!r.UseDefaultShell)
		{
			Section(_left, "平面圖", "這個專案由個別的牆、窗、柱與地板組成，在畫面中選取任一個即可編輯。");
			var height = Row(_left);
			Number(height, "天花板高度", r.Height, 1.8, 8, .01, v =>
			{
				foreach (var item in _project.Items.Where(i => i.Kind is "wall" or "windowwall" or "doorway" or "slidingdoor" or "column"))
					if (Mathf.IsEqualApprox(item.Height, r.Height)) item.Height = (float)v;
				r.Height = (float)v;
				RebuildRoom(); RebuildItems(); ShowInspector(); UpdateCamera(); MarkDirty();
			});
			height.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill });
			_left.AddChild(Note("全高的牆會跟著這個數值調整。"));
			var notes = _project.Notes ?? new List<string>();
			if (notes.Count > 0)
			{
				Section(_left, "平面圖備註");
				foreach (var note in notes) Card(_left).AddChild(Text(note, 12, false, Ink2));
			}
			ShowInspector();
			return;
		}
		Section(_left, "房間尺寸");
		var size = Row(_left);
		Number(size, "寬", r.Width, 1, 30, .1, v => { r.Width = (float)v; RebuildRoom(); UpdateCamera(); MarkDirty(); });
		Number(size, "深", r.Depth, 1, 30, .1, v => { r.Depth = (float)v; RebuildRoom(); UpdateCamera(); MarkDirty(); });
		Number(size, "天花板高", r.Height, 1.8, 8, .1, v => { r.Height = (float)v; RebuildRoom(); UpdateCamera(); MarkDirty(); });
		Section(_left, "表面顏色");
		ColorField(_left, "地板", r.FloorColor, c => { r.FloorColor = c; RebuildRoom(); MarkDirty(); });
		ColorField(_left, "牆面", r.WallColor, c => { r.WallColor = c; RebuildRoom(); MarkDirty(); });
		ColorField(_left, "天花板", r.CeilingColor, c => { r.CeilingColor = c; RebuildRoom(); MarkDirty(); });
		ShowSurfaceControls(_left,r.FloorSurface ??= new(),()=> { RebuildRoom(); MarkDirty(); },"地板材質");
		ShowSurfaceControls(_left,r.WallSurface ??= new(),()=> { RebuildRoom(); MarkDirty(); },"牆面材質");
		var ceiling = new CheckBox { Text = "顯示天花板", ButtonPressed = r.ShowCeiling, TooltipText = "預設隱藏天花板，方便看到房間內部。" };
		ceiling.Toggled += value => { r.ShowCeiling = value; RebuildRoom(); MarkDirty(); };
		_left.AddChild(ceiling);
		Section(_left, "牆面開口", "後牆與左牆上的門窗，這兩面牆在 3D 視圖中會保持顯示。");
		var add = new GridContainer { Columns = 2 };
		add.AddThemeConstantOverride("h_separation", 6); add.AddThemeConstantOverride("v_separation", 6);
		_left.AddChild(add);
		foreach (var (wall, isWindow) in new[] { ("Back", false), ("Back", true), ("Left", false), ("Left", true) })
			add.AddChild(Wide(Action($"{(wall == "Back" ? "後牆" : "左牆")}{(isWindow ? "窗" : "門")}", () => AddRoomOpening(wall, isWindow), "Button", "plus")));
		foreach (var opening in r.Openings ?? new List<RoomOpeningData>())
		{
			var current = opening;
			var card = Card(_left);
			var heading = Heading(card, current.IsWindow ? "window" : "door", $"{(current.Wall == "Back" ? "後牆" : "左牆")}{(current.IsWindow ? "窗" : "門")}");
			var remove = Action("", () => { r.Openings?.Remove(current); RebuildRoom(); ShowRoomControls(); MarkDirty(); }, "GhostButton", "trash");
			remove.TooltipText = "移除開口";
			remove.CustomMinimumSize = new Vector2(30, 28);
			heading.AddChild(remove);
			var first = Row(card);
			Number(first, "距牆中心", current.Center, -15, 15, .05, v => { current.Center = (float)v; RebuildRoom(); MarkDirty(); });
			Number(first, "寬", current.Width, .3, 15, .05, v => { current.Width = (float)v; RebuildRoom(); MarkDirty(); });
			var second = Row(card);
			Number(second, "高", current.Height, .3, 8, .05, v => { current.Height = (float)v; RebuildRoom(); MarkDirty(); });
			if (current.IsWindow) Number(second, "窗台高", current.SillHeight, .1, 7, .05, v => { current.SillHeight = (float)v; RebuildRoom(); MarkDirty(); });
			else second.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill });
		}
		ShowInspector();
	}

	private void ShowObjects()
	{
		SetLeftSection("objects");
		Section(_left, "加入房間", "點一下即可放置，之後再設定精確尺寸。");
		var installedModels = ModelPackStore.Catalog(_modelPackRoot);
		var groups = new (string Title, (string Kind, string Tile, string Name)[] Pieces)[]
		{
			("結構", new[] { ("floorzone", "地板區域", "地板區域"), ("ceilingpanel", "天花板", "天花板"), ("wall", "牆", "牆段"), ("doorway", "門", "門洞"), ("windowwall", "窗", "窗牆") }),
			("家具", new[] { ("sofa", "沙發", "沙發"), ("table", "桌子", "桌子"), ("chair", "椅子", "椅子"), ("bed", "床", "床"), ("shelf", "層架", "層架") }),
			("廚房", new[] { ("cabinet", "廚櫃", "廚櫃"), ("sink", "水槽", "水槽"), ("cooktop", "爐台", "爐台"), ("fridge", "冰箱", "冰箱") }),
			("燈光", new[] { ("light", "吸頂燈", "吸頂燈"), ("lightstrip", "燈條", "天花板燈條") }),
			("人物", new[] { ("person", "人物", "人物 170 cm") })
		};
		foreach (var group in groups)
		{
			_left.AddChild(Caption(group.Title));
			if (group.Title == "家具")
			{
				foreach (string category in new[] { "椅子", "沙發", "床", "桌子", "架子", "收納櫃", "地毯", "其他配件" })
				{
					var pieces = group.Pieces.Where(p => FurnitureCategory(p.Kind) == category).ToArray();
					var models = installedModels.Where(e => CatalogCategory(e.Model) == "家具"
						&& FurnitureCategory(e.Model.Properties?.Type ?? "object") == category).ToArray();
					if (pieces.Length + models.Length == 0) continue;
					var body = new GridContainer { Columns = 3, Visible = _expandedFurnitureCategories.Contains(category) };
					body.SetMeta("catalog_category", "家具"); body.SetMeta("catalog_subcategory", category);
					body.AddThemeConstantOverride("h_separation", 6); body.AddThemeConstantOverride("v_separation", 6);
					var heading = Wide(Action("", () => { }, "RowButton"));
					heading.Alignment = HorizontalAlignment.Left;
					void UpdateHeading() => heading.Text = $"{(body.Visible ? "▾" : "▸")}  {category} · {pieces.Length + models.Length}";
					heading.Pressed += () =>
					{
						body.Visible = !body.Visible;
						if (body.Visible) _expandedFurnitureCategories.Add(category); else _expandedFurnitureCategories.Remove(category);
						UpdateHeading();
					};
					UpdateHeading(); _left.AddChild(heading); _left.AddChild(body);
					foreach (var piece in pieces)
					{
						var current = piece;
						var tile = Wide(Action(current.Tile, () => BeginItemPlacement(CreateBuiltinItem(current.Kind, current.Name)), "TileButton"));
						tile.Icon = Icon(KindInfo(current.Kind).Icon, 22); tile.IconAlignment = HorizontalAlignment.Center;
						tile.VerticalIconAlignment = VerticalAlignment.Top; tile.CustomMinimumSize = new Vector2(0, 62);
						tile.TooltipText = "加入" + current.Name; body.AddChild(tile);
					}
					foreach (var model in models) AddCatalogModelTile(body, model);
					for (int filler = body.GetChildCount(); filler < body.Columns; filler++)
						body.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill });
				}
				continue;
			}
			var grid = new GridContainer { Columns = 3 };
			grid.SetMeta("catalog_category", group.Title);
			grid.AddThemeConstantOverride("h_separation", 6); grid.AddThemeConstantOverride("v_separation", 6);
			_left.AddChild(grid);
			foreach (var piece in group.Pieces)
			{
				var current = piece;
				bool person = current.Kind == "person";
				var tile = Action(current.Tile, person ? () => BeginPlacePerson() : () => BeginItemPlacement(CreateBuiltinItem(current.Kind, current.Name)), "TileButton", null, person);
				tile.Icon = Icon(KindInfo(current.Kind).Icon, 22);
				tile.IconAlignment = HorizontalAlignment.Center;
				tile.VerticalIconAlignment = VerticalAlignment.Top;
				tile.CustomMinimumSize = new Vector2(0, 62);
				tile.SizeFlagsVertical = SizeFlags.Fill;
				tile.TooltipText = "加入" + current.Name;
				grid.AddChild(Wide(tile));
			}
			foreach (var model in installedModels.Where(entry => CatalogCategory(entry.Model) == group.Title))
				AddCatalogModelTile(grid, model);
			for (int filler = grid.GetChildCount(); filler < grid.Columns; filler++)
				grid.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill });
		}

		Section(_left, "我的模型庫", "選取物件後按「存入模型庫」，就能在其他專案重複使用。");
		var savedModels = Directory.Exists(ModelLibraryDirectory)
			? Directory.EnumerateFiles(ModelLibraryDirectory, "*.glb").OrderBy(Path.GetFileName).ToArray()
			: Array.Empty<string>();
		if (savedModels.Length == 0) Card(_left).AddChild(Note("還沒有儲存的模型。"));
		foreach (var path in savedModels)
		{
			var modelPath = path;
			var saved = Wide(Action(LibraryDisplayName(path), () => BeginLibraryPlacement(modelPath), "RowButton", "bookmark"));
			saved.Alignment = HorizontalAlignment.Left;
			saved.TooltipText = "把 " + LibraryDisplayName(path) + " 加入這個專案";
			_left.AddChild(saved);
		}

		Section(_left, $"專案中的物件  ·  {_project.Items.Count}");
		var filter = new LineEdit { Text = _objectFilter, PlaceholderText = "依名稱或類型篩選", ClearButtonEnabled = true, RightIcon = Icon("search", 16, Muted.ToHtml(false)), CustomMinimumSize = new Vector2(0, 32) };
		filter.TextChanged += value => { _objectFilter = value; FillObjectRows(); };
		_left.AddChild(filter);
		_objectRows = new VBoxContainer();
		_objectRows.AddThemeConstantOverride("separation", 1);
		_left.AddChild(_objectRows);
		FillObjectRows();
		ShowInspector();
		RevealSelectedRow();
	}

	private void FillObjectRows()
	{
		if (_objectRows == null) return;
		Clear(_objectRows);
		_objectRowButtons.Clear();
		_objectRoomBodies.Clear(); _objectRoomHeaders.Clear(); _objectRowRooms.Clear();
		_objectRowsFingerprint = ObjectRowsFingerprint();
		var filter = _objectFilter.Trim();
		bool any = false;
		foreach (var group in ObjectRooms.Groups(_project))
		{
			var matches = group.Items.Where(i => filter.Length == 0
				|| group.Room.Name.Contains(filter, StringComparison.OrdinalIgnoreCase)
				|| i.Name.Contains(filter, StringComparison.OrdinalIgnoreCase)
				|| KindInfo(i.Properties?.Type ?? i.Kind).Label.Contains(filter, StringComparison.OrdinalIgnoreCase)).ToArray();
			if (matches.Length == 0) continue;
			any = true;
			string id = group.Room.Id, caption = $"{group.Room.Name}  ·  {matches.Length}";
			var body = new VBoxContainer(); body.AddThemeConstantOverride("separation", 1);
			var header = Wide(Action("", () => SetObjectRoomExpanded(id, !body.Visible), "RowButton"));
			header.Alignment = HorizontalAlignment.Left;
			header.SetMeta("room_caption", caption); header.SetMeta("room_id", id);
			_objectRoomHeaders[id] = header; _objectRoomBodies[id] = body;
			_objectRows.AddChild(header); _objectRows.AddChild(body);
			bool expanded = _expandedObjectRooms.Contains(id) || filter.Length > 0;
			body.Visible = expanded; header.Text = (expanded ? "▾  " : "▸  ") + caption;
			foreach (var item in matches)
			{
				var current = item;
				var row = Wide(Action((IsItemLocked(current) ? "[鎖定] " : "") + current.Name, () => SelectItem(current.Id), "RowButton"));
				row.Icon = Icon(KindInfo(current.Kind).Icon, 16);
				row.ToggleMode = true; row.Alignment = HorizontalAlignment.Left;
				row.CustomMinimumSize = new Vector2(0, 30); row.TooltipText = current.Name;
				row.SetPressedNoSignal(current.Id == _selectedId);
				body.AddChild(row); _objectRowButtons[current.Id] = row; _objectRowRooms[current.Id] = id;
			}
		}
		if (!any) _objectRows.AddChild(Note(_project.Items.Count == 0 ? "還沒有放置任何物件，從上方挑一個加入。" : "沒有符合篩選條件的物件。"));
	}

	// Expand the selected room without moving the catalog's scroll position.
	private void RevealSelectedRow()
	{
		if (_selectedId == null || !_objectRowButtons.ContainsKey(_selectedId)) return;
		if (_objectRowRooms.TryGetValue(_selectedId, out var room)) SetObjectRoomExpanded(room, true);
	}

	private void ShowImport()
	{
		SetLeftSection("import");
		Section(_left, "匯入自己的物件", "匯入 GLB 模型，或安裝整包家具模型。");
		var pack = Card(_left, true);
		Heading(pack,"folder","物件套件");
		pack.AddChild(Note("安裝 Homeform 模型包 ZIP，一次加入整包家具與正確尺寸，之後可在「物件」分頁選用。"));
		pack.AddChild(Wide(Action("安裝物件套件 ZIP…",() => OpenDialog("model-pack"),"PrimaryButton")));
		ShowInstalledModelPacks(pack);
		var surfaces=Card(_left,true);
		Heading(surfaces,"floor","材質套件");
		surfaces.AddChild(Note("已內建白色牆面與無縫瓷面。選取牆或地板，在右側調整材質、紋理方向與尺寸。"));
		surfaces.AddChild(Wide(Action("安裝材質套件 ZIP…",()=>OpenDialog("material-pack"))));

		var model = Card(_left, true);
		Heading(model, "cube", "3D 模型");
		model.AddChild(Note("載入 GLB 檔案中真實的幾何與貼圖。"));
		model.AddChild(Wide(Action("選擇 GLB 檔案…", () => OpenDialog("model"))));
	}

	private void ShowInspector()
	{
		_clearanceFields.Clear(); _clearancePositionX=null; _clearancePositionZ=null;
		_inspectorLightSwitch=null; _stripSummary=null;
		Clear(_right);
		_inspectorTitle = null;
		foreach (var (id, row) in _objectRowButtons) row.SetPressedNoSignal(id == _selectedId);
		var item = _project.Items.FirstOrDefault(x => x.Id == _selectedId);
		if (item == null)
		{
			if(_selectedRoomSurface!=null && _project.Room.UseDefaultShell)
			{
				if (_project.StructuresLocked) { _right.AddChild(Note("結構已鎖定，請先取消場景左上角的「鎖定結構」。")); return; }
				ShowRoomSurfaceInspector(_selectedRoomSurface);
				return;
			}
			_right.AddChild(Gap(28));
			var mark = Glyph("pointer", 30, LineStrong);
			mark.SizeFlagsHorizontal = SizeFlags.ShrinkCenter;
			_right.AddChild(mark);
			var title = Text("尚未選取物件", 15, true);
			title.HorizontalAlignment = HorizontalAlignment.Center;
			_right.AddChild(title);
			var hint = Note("在畫面或「物件」清單中選取物件，即可調整尺寸、位置與顏色。");
			hint.HorizontalAlignment = HorizontalAlignment.Center;
			_right.AddChild(hint);
			_right.AddChild(Gap(14));
			var keys = Card(_right);
			keys.AddChild(Caption("滑鼠與鍵盤"));
			foreach (var (action, gesture) in new[] { ("選取與移動", "左鍵拖曳"), ("平移畫面", "中鍵拖曳"), ("3D 環繞", "右鍵拖曳"), ("縮放", "滾輪"), ("復原", "Ctrl+Z"), ("刪除物件", "Delete"), ("儲存", "Ctrl+S") })
			{
				var line = Row(keys);
				var what = Text(action, 12, false, Ink2); what.SizeFlagsHorizontal = SizeFlags.ExpandFill; what.AutowrapMode = TextServer.AutowrapMode.Off;
				line.AddChild(what);
				var key = Text(gesture, 12, true, Ink); key.AutowrapMode = TextServer.AutowrapMode.Off;
				line.AddChild(key);
			}
			return;
		}

		var info = KindInfo(item.Kind);
		var header = Row(_right, 10);
		var badge = new PanelContainer { CustomMinimumSize = new Vector2(38, 38), SizeFlagsVertical = SizeFlags.ShrinkCenter };
		badge.AddThemeStyleboxOverride("panel", Flat(AccentSoft, 9));
		var glyph = Glyph(info.Icon, 20, Accent); glyph.SizeFlagsHorizontal = SizeFlags.ShrinkCenter;
		badge.AddChild(glyph);
		header.AddChild(badge);
		var titles = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ShrinkCenter };
		titles.AddThemeConstantOverride("separation", 0);
		header.AddChild(titles);
		_inspectorTitle = Text(item.Name, 15, true);
		_inspectorTitle.AutowrapMode = TextServer.AutowrapMode.Off;
		_inspectorTitle.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
		_inspectorTitle.TooltipText = item.Name;
		_inspectorTitle.MouseFilter = MouseFilterEnum.Pass;
		titles.AddChild(_inspectorTitle);
		titles.AddChild(Text(info.Label, 12, false, Muted));
		if (IsStructure(item))
		{
			var locked = new CheckBox { Text = "鎖定此結構", ButtonPressed = item.Locked, Disabled = _project.StructuresLocked };
			locked.Toggled += value => { BreakUndoMerge(); _dragging = false; _resizeDrag = null; item.Locked = value; RebuildItems(); ShowInspector(); MarkDirty(); };
			_right.AddChild(locked);
		}
		if (IsItemLocked(item))
		{
			_right.AddChild(Note(_project.StructuresLocked && IsStructure(item) ? "全域結構鎖定中。請先取消場景左上角的「鎖定結構」。" : "此物件已鎖定。解除鎖定後即可編輯。"));
			_right.AddChild(Note($"尺寸：{item.Width:0.###} × {item.Depth:0.###} × {item.Height:0.###} m"));
			return;
		}
		if(item.Kind is "floorzone" or "wall" or "windowwall" or "doorway" or "slidingdoor")
			_right.AddChild(Note("拖曳畫面中的箭頭可拉長或縮短，拖曳物件本體可移動位置。"));

		if (item.Kind == "person")
		{
			_right.AddChild(Wide(Action("進入視線高度視角", () => EnterWalk(item), "PrimaryButton", "eye")));
			_right.AddChild(Note("預設身高 1.70 m，視線高度為身高的 93%。進入前請先放在空的地板上。"));
			if (string.IsNullOrEmpty(item.SeatId))
				_right.AddChild(Wide(Action("坐到最近的座位", () => SitOnNearestSeat(item))));
			else
				_right.AddChild(Wide(Action("站起來", () => StandUp(item))));
			_right.AddChild(Note("人物會坐在最近的椅子、沙發或床上，並依座面高度調整位置。"));
		}
		var name = new LineEdit { Text = item.Name, CustomMinimumSize = new Vector2(0, 32) };
		TrackHistoryControl(name);
		name.TextChanged += value => RunHistoryEdit("name:" + item.Id, () =>
		{
			item.Name = value;
			if (_inspectorTitle != null) { _inspectorTitle.Text = value; _inspectorTitle.TooltipText = value; }
			if (_objectRowButtons.TryGetValue(item.Id, out var row)) { row.Text = value; row.TooltipText = value; }
			MarkDirty();
		});
		Field(_right, "名稱", name);
		ShowRoomAssignment(item);

		Section(_right, "尺寸");
		var size = Row(_right);
		if (IsHanging(item)) ShowHangingSize(size, item);
		else
		{
		Number(size, item.Kind=="lightstrip" ? "長度" : "寬", item.Width, .1, 20, .05, v => UpdateItem(item, i => i.Width = (float)v));
		Number(size, "深", item.Depth, .04, 20, .05, v => UpdateItem(item, i => i.Depth = (float)v));
		Number(size, item.Kind is "floorzone" or "ceilingpanel" || item.Properties?.Type == "rug" ? "厚度" : "高", item.Height,
			item.Kind == "model" ? .001 : .02, 8, item.Properties?.Type == "rug" ? .001 : .05, v => UpdateItem(item, i => i.Height = (float)v));
		}

		Section(_right, "位置");
		var position = Row(_right);
		_clearancePositionX=Number(position, "X", item.X, -30, 30, .05, v => UpdateItem(item, i => i.X = (float)v));
		_clearancePositionZ=Number(position, "Z", item.Z, -30, 30, .05, v => UpdateItem(item, i => i.Z = (float)v));
		Number(position, "離地高度", item.Y, -2, 8, .05, v => UpdateItem(item, i => i.Y = (float)v));
		var rotation = Row(_right);
		Number(rotation, "旋轉", item.Rotation * 180 / Mathf.Pi, -360, 360, 5, v => UpdateItem(item, i => i.Rotation = (float)v * Mathf.Pi / 180), "°");
		rotation.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsStretchRatio = 2 });
		ShowWallClearanceControls(item);
		if(HasSurface(item)) ShowSurfaceControls(_right,item.Surface ??= new(),()=>UpdateItem(item,_=>{}));

		if (item.Kind is "doorway" or "windowwall" or "slidingdoor")
		{
			Section(_right, "開口");
			var opening = Row(_right);
			Number(opening, "開口寬", item.OpeningWidth, .3, 10, .05, v => UpdateItem(item, i => i.OpeningWidth = (float)v));
			Number(opening, "開口高", item.OpeningHeight, .3, 8, .05, v => UpdateItem(item, i => i.OpeningHeight = (float)v));
			if (item.Kind == "slidingdoor")
			{
				var slide = new HSlider { MinValue = -100, MaxValue = 100, Step = 5, Value = item.SlideAmount * 100, CustomMinimumSize = new Vector2(0, 24) };
				TrackHistoryControl(slide);
				slide.DragStarted += BreakUndoMerge;
				slide.DragEnded += _ => BreakUndoMerge();
				slide.ValueChanged += v => RunHistoryEdit("slide:" + item.Id, () => UpdateItem(item, i => i.SlideAmount = (float)v / 100));
				Field(_right, "左右滑動 · 置中為關閉", slide);
			}
			if (item.Kind == "windowwall")
			{
				var glass = Row(_right);
				Number(glass, "窗台高", item.SillHeight, .15, 4, .05, v => UpdateItem(item, i => i.SillHeight = (float)v));
				Number(glass, "下方固定玻璃", item.FixedGlassHeight, 0, 4, .01, v => UpdateItem(item, i => i.FixedGlassHeight = (float)v));
			}
		}
		if (item.Kind is "light" or "lightstrip")
		{
			Section(_right, "燈光");
			var lighting = Row(_right);
			if(item.Kind=="lightstrip") StripLightingControls(item);
			else Number(lighting, "亮度", Math.Round(item.Brightness * LumensPerEnergy), 0, 8000, 50, v => UpdateItem(item, i => i.Brightness = (float)v / LumensPerEnergy), "lm");
			Number(lighting, "照射範圍", item.LightRange, .5, 20, .25, v => UpdateItem(item, i => i.LightRange = (float)v));
			LightTemperatureField(_right,item);
			FixtureShadowControl(item);
		}
		else if (item.Kind == "model")
		{
			ShowFurnitureProperties(item);
			Section(_right, "燈光");
			var emits = new CheckBox { Text = "作為燈具發光", ButtonPressed = item.EmitsLight, TooltipText = "讓這個匯入的模型像燈具一樣照亮房間。需開啟上方的「室內燈光」才看得到。" };
			emits.Toggled += value => UpdateItem(item, i => i.EmitsLight = value);
			_right.AddChild(emits);
			var lighting = Row(_right);
			Number(lighting, "亮度", Math.Round(item.Brightness * LumensPerEnergy), 0, 8000, 50, v => UpdateItem(item, i => i.Brightness = (float)v / LumensPerEnergy), "lm");
			Number(lighting, "照射範圍", item.LightRange, .5, 20, .25, v => UpdateItem(item, i => i.LightRange = (float)v));
			LightTemperatureField(_right,item);
			FixtureShadowControl(item);
		}
		else
		{
			Section(_right, "外觀");
			ColorField(_right, "表面顏色", item.Color, c => UpdateItem(item, i => i.Color = c));
		}

		Section(_right, "動作");
		if(IsLightFixture(item))
		{
			var enabled=new CheckButton { Text="這盞燈開啟",ButtonPressed=item.LightEnabled };
			_inspectorLightSwitch=enabled;
			enabled.Toggled+=value=>SetLightEnabled(item,value);
			_right.AddChild(enabled);
			_right.AddChild(Wide(Action("管理燈源開關",ShowLightSwitches,"Button","light")));
		}
		var reuse = Row(_right, 6);
		var library = Wide(Action("存入模型庫", () => SaveSelectedToLibrary(item.Id), "Button", "bookmark"));
		library.TooltipText = "把這個物件存到我的模型庫，供其他專案使用";
		reuse.AddChild(library);
		var export = Wide(Action("匯出 GLB", () => { _pendingExportId = item.Id; OpenDialog("model-export"); }, "Button", "export"));
		export.TooltipText = "把這個物件存成獨立的 .glb 模型";
		reuse.AddChild(export);
		_right.AddChild(Wide(Action("移除物件", () => RemoveItem(item), "DangerButton", "trash")));
	}

	private void ShowRoomSurfaceInspector(string surface)
	{
		var room=_project.Room;
		bool floor=surface=="Floor";
		var title=floor ? "地板" : surface=="Back" ? "後牆" : "左牆";
		Section(_right,title,floor ? "拖曳四邊箭頭調整地板範圍，另一側保持固定。" : "拖曳箭頭調整尺寸；3D 視角可向上調整牆高，牆底以地面為基準。");
		Section(_right,"尺寸");
		var dimensions=Row(_right);
		Number(dimensions,"房間寬",room.Width,1,30,.1,v => { room.Width=(float)v;RebuildRoom();UpdateCamera();MarkDirty(); });
		Number(dimensions,"房間深",room.Depth,1,30,.1,v => { room.Depth=(float)v;RebuildRoom();UpdateCamera();MarkDirty(); });
		if(!floor)
		{
			var height=Row(_right);
			Number(height,"牆高",room.Height,1.8,8,.1,v => { room.Height=(float)v;RebuildRoom();UpdateCamera();MarkDirty(); });
			height.AddChild(new Control { SizeFlagsHorizontal=SizeFlags.ExpandFill });
		}
		Section(_right,"表面");
		ShowSurfaceControls(_right,floor ? room.FloorSurface ??= new() : room.WallSurface ??= new(),()=> { RebuildRoom(); MarkDirty(); });
		ColorField(_right,"顏色",floor ? room.FloorColor : room.WallColor,c =>
		{
			if(floor) room.FloorColor=c; else room.WallColor=c;
			RebuildRoom();MarkDirty();
		});
		if(!floor)
		{
			Section(_right,"牆面開口");
			_right.AddChild(Wide(Action("加入門洞",() => AddRoomOpening(surface,false),"Button","plus")));
			_right.AddChild(Wide(Action("加入窗戶",() => AddRoomOpening(surface,true),"Button","plus")));
		}
	}
}
