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

	private static (string Label, string Icon) KindInfo(string kind) => kind switch
	{
		"floorzone" => ("Floor area", "floor"),
		"ceilingpanel" => ("Ceiling panel", "ceiling"),
		"wall" => ("Wall segment", "wall"),
		"column" => ("Column", "column"),
		"doorway" => ("Door opening", "door"),
		"slidingdoor" => ("Sliding door", "sliding"),
		"windowwall" => ("Window wall", "window"),
		"catalogsofa" => ("Catalog sofa", "sofa"),
		"sofa" => ("Sofa", "sofa"),
		"table" => ("Table", "table"),
		"chair" => ("Chair", "chair"),
		"bed" => ("Bed", "bed"),
		"cabinet" => ("Kitchen cabinet", "cabinet"),
		"sink" => ("Kitchen sink", "sink"),
		"cooktop" => ("Cooktop", "cooktop"),
		"fridge" => ("Refrigerator", "fridge"),
		"shelf" => ("Shelf", "shelf"),
		"light" => ("Ceiling light", "light"),
		"person" => ("Person", "person"),
		"photo" => ("Photo object", "photo"),
		"model" => ("3D model", "cube"),
		_ => ("Object", "cube")
	};

	private static Button Wide(Button button)
	{
		button.SizeFlagsHorizontal = SizeFlags.ExpandFill;
		button.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
		return button;
	}

	private Label Caption(string content)
	{
		var label = Text(content, 11, true, Muted);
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
		var r = _project.Room;
		if (!r.UseDefaultShell)
		{
			Section(_left, "Floor plan", "This project is built from individual walls, windows, columns and floors. Select any of them in the view to edit it.");
			var height = Row(_left);
			Number(height, "Ceiling height", r.Height, 1.8, 8, .01, v =>
			{
				foreach (var item in _project.Items.Where(i => i.Kind is "wall" or "windowwall" or "doorway" or "slidingdoor" or "column"))
					if (Mathf.IsEqualApprox(item.Height, r.Height)) item.Height = (float)v;
				r.Height = (float)v;
				RebuildRoom(); RebuildItems(); ShowInspector(); UpdateCamera(); MarkDirty();
			});
			height.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill });
			_left.AddChild(Note("Full-height walls follow this value."));
			var notes = _project.Notes ?? new List<string>();
			if (notes.Count > 0)
			{
				Section(_left, "Plan notes");
				foreach (var note in notes) Card(_left).AddChild(Text(note, 12, false, Ink2));
			}
			ShowInspector();
			return;
		}
		Section(_left, "Room size");
		var size = Row(_left);
		Number(size, "Width", r.Width, 1, 30, .1, v => { r.Width = (float)v; RebuildRoom(); UpdateCamera(); MarkDirty(); });
		Number(size, "Depth", r.Depth, 1, 30, .1, v => { r.Depth = (float)v; RebuildRoom(); UpdateCamera(); MarkDirty(); });
		Number(size, "Ceiling", r.Height, 1.8, 8, .1, v => { r.Height = (float)v; RebuildRoom(); UpdateCamera(); MarkDirty(); });
		Section(_left, "Finishes");
		ColorField(_left, "Floor", r.FloorColor, c => { r.FloorColor = c; RebuildRoom(); MarkDirty(); });
		ColorField(_left, "Walls", r.WallColor, c => { r.WallColor = c; RebuildRoom(); MarkDirty(); });
		ColorField(_left, "Ceiling", r.CeilingColor, c => { r.CeilingColor = c; RebuildRoom(); MarkDirty(); });
		var ceiling = new CheckBox { Text = "Show ceiling", ButtonPressed = r.ShowCeiling, TooltipText = "Ceiling is hidden by default to keep the room visible." };
		ceiling.Toggled += value => { r.ShowCeiling = value; RebuildRoom(); MarkDirty(); };
		_left.AddChild(ceiling);
		Section(_left, "Wall openings", "Doors and windows on the back and left walls, which stay visible in the 3D view.");
		var add = new GridContainer { Columns = 2 };
		add.AddThemeConstantOverride("h_separation", 6); add.AddThemeConstantOverride("v_separation", 6);
		_left.AddChild(add);
		foreach (var (wall, isWindow) in new[] { ("Back", false), ("Back", true), ("Left", false), ("Left", true) })
			add.AddChild(Wide(Action($"{wall} {(isWindow ? "window" : "door")}", () => AddRoomOpening(wall, isWindow), "Button", "plus")));
		foreach (var opening in r.Openings ?? new List<RoomOpeningData>())
		{
			var current = opening;
			var card = Card(_left);
			var heading = Heading(card, current.IsWindow ? "window" : "door", $"{current.Wall} wall {(current.IsWindow ? "window" : "door")}");
			var remove = Action("", () => { r.Openings?.Remove(current); RebuildRoom(); ShowRoomControls(); MarkDirty(); }, "GhostButton", "trash");
			remove.TooltipText = "Remove opening";
			remove.CustomMinimumSize = new Vector2(30, 28);
			heading.AddChild(remove);
			var first = Row(card);
			Number(first, "Offset from center", current.Center, -15, 15, .05, v => { current.Center = (float)v; RebuildRoom(); MarkDirty(); });
			Number(first, "Width", current.Width, .3, 15, .05, v => { current.Width = (float)v; RebuildRoom(); MarkDirty(); });
			var second = Row(card);
			Number(second, "Height", current.Height, .3, 8, .05, v => { current.Height = (float)v; RebuildRoom(); MarkDirty(); });
			if (current.IsWindow) Number(second, "Sill height", current.SillHeight, .1, 7, .05, v => { current.SillHeight = (float)v; RebuildRoom(); MarkDirty(); });
			else second.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill });
		}
		ShowInspector();
	}

	private void ShowObjects()
	{
		SetLeftSection("objects");
		Section(_left, "Add to room", "Click a piece to place it, then set its exact size.");
		var groups = new (string Title, (string Kind, string Tile, string Name)[] Pieces)[]
		{
			("Structure", new[] { ("floorzone", "Floor area", "Floor area"), ("ceilingpanel", "Ceiling panel", "Ceiling panel"), ("wall", "Wall", "Wall segment"), ("doorway", "Door", "Door opening"), ("windowwall", "Window", "Window wall") }),
			("Furniture", new[] { ("catalogsofa", "Sofa 204 cm", "Catalog sofa 204 cm"), ("sofa", "Sofa", "Sofa"), ("table", "Table", "Table"), ("chair", "Chair", "Chair"), ("bed", "Bed", "Bed"), ("shelf", "Shelf", "Shelf") }),
			("Kitchen", new[] { ("cabinet", "Cabinet", "Kitchen cabinet"), ("sink", "Sink", "Kitchen sink"), ("cooktop", "Cooktop", "Cooktop"), ("fridge", "Fridge", "Refrigerator") }),
			("Lighting and people", new[] { ("light", "Ceiling light", "Ceiling light"), ("person", "Person", "Person 170 cm") })
		};
		foreach (var group in groups)
		{
			_left.AddChild(Caption(group.Title));
			var grid = new GridContainer { Columns = 3 };
			grid.AddThemeConstantOverride("h_separation", 6); grid.AddThemeConstantOverride("v_separation", 6);
			_left.AddChild(grid);
			foreach (var piece in group.Pieces)
			{
				var current = piece;
				bool person = current.Kind == "person";
				var tile = Action(current.Tile, person ? () => BeginPlacePerson() : () => AddItem(current.Kind, current.Name), "TileButton", null, person);
				tile.Icon = Icon(KindInfo(current.Kind).Icon, 22);
				tile.IconAlignment = HorizontalAlignment.Center;
				tile.VerticalIconAlignment = VerticalAlignment.Top;
				tile.CustomMinimumSize = new Vector2(0, 62);
				tile.SizeFlagsVertical = SizeFlags.Fill;
				tile.TooltipText = "Add " + current.Name;
				grid.AddChild(Wide(tile));
			}
			for (int filler = group.Pieces.Length; filler < grid.Columns; filler++)
				grid.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill });
		}

		Section(_left, "My model library", "Select an object and choose Save to library to reuse it in other projects.");
		var savedModels = Directory.Exists(ModelLibraryDirectory)
			? Directory.EnumerateFiles(ModelLibraryDirectory, "*.glb").OrderBy(Path.GetFileName).ToArray()
			: Array.Empty<string>();
		if (savedModels.Length == 0) Card(_left).AddChild(Note("No saved models yet."));
		foreach (var path in savedModels)
		{
			var modelPath = path;
			var saved = Wide(Action(LibraryDisplayName(path), () => ImportLibraryModel(modelPath), "RowButton", "bookmark"));
			saved.Alignment = HorizontalAlignment.Left;
			saved.TooltipText = "Add " + LibraryDisplayName(path) + " to this project";
			_left.AddChild(saved);
		}

		Section(_left, $"In this project  ·  {_project.Items.Count}");
		var filter = new LineEdit { Text = _objectFilter, PlaceholderText = "Filter by name or type", ClearButtonEnabled = true, RightIcon = Icon("search", 16, Muted.ToHtml(false)), CustomMinimumSize = new Vector2(0, 32) };
		filter.TextChanged += value => { _objectFilter = value; FillObjectRows(); };
		_left.AddChild(filter);
		_objectRows = new VBoxContainer();
		_objectRows.AddThemeConstantOverride("separation", 1);
		_left.AddChild(_objectRows);
		FillObjectRows();
		ShowInspector();
	}

	private void FillObjectRows()
	{
		if (_objectRows == null) return;
		Clear(_objectRows);
		_objectRowButtons.Clear();
		var filter = _objectFilter.Trim();
		var matches = _project.Items.Where(i => filter.Length == 0
			|| i.Name.Contains(filter, StringComparison.OrdinalIgnoreCase)
			|| KindInfo(i.Kind).Label.Contains(filter, StringComparison.OrdinalIgnoreCase)).ToArray();
		if (matches.Length == 0)
		{
			_objectRows.AddChild(Note(_project.Items.Count == 0 ? "Nothing placed yet. Pick a piece above to add it." : "No objects match this filter."));
			return;
		}
		foreach (var item in matches)
		{
			var current = item;
			var row = Wide(Action(current.Name, () => SelectItem(current.Id), "RowButton"));
			row.Icon = Icon(KindInfo(current.Kind).Icon, 16);
			row.ToggleMode = true;
			row.Alignment = HorizontalAlignment.Left;
			row.CustomMinimumSize = new Vector2(0, 30);
			row.TooltipText = current.Name;
			row.SetPressedNoSignal(current.Id == _selectedId);
			_objectRows.AddChild(row);
			_objectRowButtons[current.Id] = row;
		}
	}

	// Scrolls the object list to the selection, for picks made in the 3D view.
	private void RevealSelectedRow()
	{
		if (_selectedId == null || !_objectRowButtons.TryGetValue(_selectedId, out var row)) return;
		Callable.From(() =>
		{
			if (IsInstanceValid(row) && row.IsInsideTree()) _left.GetParent().GetParent<ScrollContainer>().EnsureControlVisible(row);
		}).CallDeferred();
	}

	private void ShowImport()
	{
		SetLeftSection("import");
		Section(_left, "Bring your own", "Turn product photos, web pages and 3D files into objects you can place.");

		var photo = Card(_left, true);
		Heading(photo, "photo", "Product photo");
		photo.AddChild(Note("A clear or transparent background becomes an extruded silhouette; other photos become a textured size proxy."));
		photo.AddChild(Wide(Action("Choose photo…", () => OpenDialog("photo"), "PrimaryButton")));

		var web = Card(_left, true);
		Heading(web, "link", "Product page or image URL");
		_imageUrlInput = new LineEdit { PlaceholderText = "https://…/product", ClearButtonEnabled = true, CustomMinimumSize = new Vector2(0, 32) };
		_imageUrlInput.TextSubmitted += _ => { BreakUndoMerge(); ImportImageUrl(); };
		web.AddChild(_imageUrlInput);
		web.AddChild(Wide(Action("Import from URL", ImportImageUrl)));
		web.AddChild(Note("Paste a product page or a direct PNG, JPEG or WebP address. Listed measurements set the starting size."));

		var model = Card(_left, true);
		Heading(model, "cube", "3D model");
		model.AddChild(Note("Loads the real geometry and textures from a GLB file."));
		model.AddChild(Wide(Action("Choose GLB file…", () => OpenDialog("model"))));

		var ai = Card(_left, true);
		Heading(ai, "sparkle", "Local AI 3D reconstruction");
		var generator = Card(ai);
		var state = Text(_aiCliPath == null ? "No generator selected" : Path.GetFileName(_aiCliPath), 12, true, _aiCliPath == null ? Ink2 : Accent);
		state.AutowrapMode = TextServer.AutowrapMode.Off;
		state.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
		state.TooltipText = _aiCliPath ?? "";
		state.MouseFilter = MouseFilterEnum.Pass;
		generator.AddChild(state);
		ai.AddChild(Note("Import a photo, select it, then generate a full GLB model from its details. Windows uses DirectML on a suitable GPU; Mac uses the CPU."));
		var buttons = Row(ai, 6);
		buttons.AddChild(Wide(Action("Choose CLI…", () => OpenDialog("ai-cli"))));
		var get = Wide(Action("Get Modelado", () => OS.ShellOpen("https://github.com/alegauss/modelado"), "GhostButton"));
		get.TooltipText = "Open the Modelado CLI project page";
		buttons.AddChild(get);

		_left.AddChild(Note("A single photo cannot reveal hidden surfaces or exact measurements. Check the result before using it for precise work."));
	}

	private void ShowInspector()
	{
		Clear(_right);
		_inspectorTitle = null;
		foreach (var (id, row) in _objectRowButtons) row.SetPressedNoSignal(id == _selectedId);
		var item = _project.Items.FirstOrDefault(x => x.Id == _selectedId);
		if (item == null)
		{
			_right.AddChild(Gap(28));
			var mark = Glyph("pointer", 30, LineStrong);
			mark.SizeFlagsHorizontal = SizeFlags.ShrinkCenter;
			_right.AddChild(mark);
			var title = Text("Nothing selected", 15, true);
			title.HorizontalAlignment = HorizontalAlignment.Center;
			_right.AddChild(title);
			var hint = Note("Select an object in the view or in the Objects list to adjust its size, position and finish.");
			hint.HorizontalAlignment = HorizontalAlignment.Center;
			_right.AddChild(hint);
			_right.AddChild(Gap(14));
			var keys = Card(_right);
			keys.AddChild(Caption("Mouse and keyboard"));
			foreach (var (action, gesture) in new[] { ("Select and move", "Left drag"), ("Pan the view", "Middle drag"), ("Orbit in 3D", "Right drag"), ("Zoom", "Scroll"), ("Undo", "Ctrl+Z"), ("Save", "Ctrl+S") })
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

		if (item.Kind == "person")
		{
			_right.AddChild(Wide(Action("Enter eye-level view", () => EnterWalk(item), "PrimaryButton", "eye")));
			_right.AddChild(Note("Default height 1.70 m. Eye level is 93% of body height. Place on clear floor before entering."));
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
		Field(_right, "Name", name);

		Section(_right, "Size");
		var size = Row(_right);
		Number(size, "Width", item.Width, .1, 20, .05, v => UpdateItem(item, i => i.Width = (float)v));
		Number(size, "Depth", item.Depth, .04, 20, .05, v => UpdateItem(item, i => i.Depth = (float)v));
		Number(size, item.Kind is "floorzone" or "ceilingpanel" ? "Thickness" : "Height", item.Height, .02, 8, .05, v => UpdateItem(item, i => i.Height = (float)v));

		Section(_right, "Position");
		var position = Row(_right);
		Number(position, "X", item.X, -30, 30, .05, v => UpdateItem(item, i => i.X = (float)v));
		Number(position, "Z", item.Z, -30, 30, .05, v => UpdateItem(item, i => i.Z = (float)v));
		Number(position, "Elevation", item.Y, -2, 8, .05, v => UpdateItem(item, i => i.Y = (float)v));
		var rotation = Row(_right);
		Number(rotation, "Rotation", item.Rotation * 180 / Mathf.Pi, -360, 360, 5, v => UpdateItem(item, i => i.Rotation = (float)v * Mathf.Pi / 180), "°");
		rotation.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsStretchRatio = 2 });

		if (item.Kind is "doorway" or "windowwall" or "slidingdoor")
		{
			Section(_right, "Opening");
			var opening = Row(_right);
			Number(opening, "Opening width", item.OpeningWidth, .3, 10, .05, v => UpdateItem(item, i => i.OpeningWidth = (float)v));
			Number(opening, "Opening height", item.OpeningHeight, .3, 8, .05, v => UpdateItem(item, i => i.OpeningHeight = (float)v));
			if (item.Kind == "slidingdoor")
			{
				var slide = new HSlider { MinValue = -100, MaxValue = 100, Step = 5, Value = item.SlideAmount * 100, CustomMinimumSize = new Vector2(0, 24) };
				TrackHistoryControl(slide);
				slide.DragStarted += BreakUndoMerge;
				slide.DragEnded += _ => BreakUndoMerge();
				slide.ValueChanged += v => RunHistoryEdit("slide:" + item.Id, () => UpdateItem(item, i => i.SlideAmount = (float)v / 100));
				Field(_right, "Slide left / right · centered is closed", slide);
			}
			if (item.Kind == "windowwall")
			{
				var glass = Row(_right);
				Number(glass, "Sill height", item.SillHeight, .15, 4, .05, v => UpdateItem(item, i => i.SillHeight = (float)v));
				Number(glass, "Fixed lower glass", item.FixedGlassHeight, 0, 4, .01, v => UpdateItem(item, i => i.FixedGlassHeight = (float)v));
			}
		}
		if (item.Kind == "light")
		{
			Section(_right, "Lighting");
			var lighting = Row(_right);
			Number(lighting, "Brightness", item.Brightness, 0, 10, .1, v => UpdateItem(item, i => i.Brightness = (float)v), "");
			Number(lighting, "Range", item.LightRange, .5, 20, .25, v => UpdateItem(item, i => i.LightRange = (float)v));
			ColorField(_right, "Light color", item.Color, c => UpdateItem(item, i => i.Color = c));
			var shadows = new CheckBox { Text = "Cast shadows", ButtonPressed = item.CastShadows, TooltipText = "Shadows use more GPU time; leave off for faster editing." };
			shadows.Toggled += value => UpdateItem(item, i => i.CastShadows = value);
			_right.AddChild(shadows);
		}
		else if (item.Kind != "photo" && item.Kind != "model")
		{
			Section(_right, "Appearance");
			ColorField(_right, "Finish", item.Color, c => UpdateItem(item, i => i.Color = c));
		}

		Section(_right, "Actions");
		if (item.Kind == "photo")
		{
			var generate = Wide(Action("Generate full 3D with local AI", () => ConfirmAiGeneration(item.Id), "Button", "sparkle"));
			generate.TooltipText = "Requires the optional Modelado CLI. The generated GLB keeps this object's dimensions and position.";
			_right.AddChild(generate);
		}
		var reuse = Row(_right, 6);
		var library = Wide(Action("Save to library", () => SaveSelectedToLibrary(item.Id), "Button", "bookmark"));
		library.TooltipText = "Keep this object in My model library for other projects";
		reuse.AddChild(library);
		var export = Wide(Action("Export GLB", () => { _pendingExportId = item.Id; OpenDialog("model-export"); }, "Button", "export"));
		export.TooltipText = "Save this object as a standalone .glb model";
		reuse.AddChild(export);
		_right.AddChild(Wide(Action("Remove object", () => { _project.Items.Remove(item); _selectedId = null; RebuildItems(); ShowObjects(); MarkDirty(); }, "DangerButton", "trash")));
	}
}
