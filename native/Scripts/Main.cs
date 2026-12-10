using Godot;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Homeform;

public partial class Main : Control
{
	private HomeProject _project = B9FloorPlan.Create();
	private string? _projectPath;
	private string? _selectedId;
	private string _pendingImport = "";
	private readonly Dictionary<string, Node3D> _itemNodes = new();
	private readonly Color _ink = new("#26312d");
	private readonly Color _muted = new("#84938a");
	private readonly Color _green = new("#386d5d");
	private readonly Color _paper = new("#ffffff");
	private readonly Color _line = new("#e1e7e0");
	private VBoxContainer _left = null!;
	private VBoxContainer _right = null!;
	private Label _status = null!;
	private LineEdit _projectName = null!;
	private SubViewportContainer _viewportHost = null!;
	private SubViewport _viewport = null!;
	private Node3D _roomRoot = null!;
	private Node3D _itemRoot = null!;
	private Camera3D _camera = null!;
	private FileDialog _fileDialog = null!;
	private string? _pendingExportId;
	private HttpRequest _imageRequest = null!;
	private LineEdit? _imageUrlInput;
	private Uri? _pendingImageUrl;
	private bool _downloadingProductImage;
	private ProductDimensions? _pendingProductDimensions;
	private bool _topView = true;
	private bool _roomLightsEnabled;
	private bool _dragging;
	private bool _orbiting;
	private Vector2 _lastMouse;
	private Vector3 _dragOffset;
	private float _yaw = .7f;
	private float _pitch = .58f;
	private float _distance = 10.5f;

	public override void _Ready()
	{
		LoadAiCliPath();
		BuildUi();
		BuildWorld();
		RebuildRoom();
		RebuildItems();
		ShowRoomControls();
		if (!_project.Room.UseDefaultShell) _distance=Math.Max(_project.Room.Width,_project.Room.Depth)*1.9f;
		UpdateCamera();
		ResetHistory();
		SetProcess(true);
		GD.Print($"Homeform ready: {_project.Room.Width} x {_project.Room.Depth} m, {_project.Items.Count} objects");
	}

	private static StyleBoxFlat Style(Color background, int radius = 0, Color? border = null)
	{
		var box = new StyleBoxFlat { BgColor = background };
		box.SetCornerRadiusAll(radius);
		if (border.HasValue) { box.BorderColor = border.Value; box.SetBorderWidthAll(1); }
		return box;
	}

	private Label Text(string content, int size = 13, bool bold = false, Color? color = null)
	{
		var label = new Label { Text = content, AutowrapMode = TextServer.AutowrapMode.WordSmart };
		label.AddThemeColorOverride("font_color", color ?? _ink);
		label.AddThemeFontSizeOverride("font_size", size);
		if (bold) label.AddThemeColorOverride("font_shadow_color", new Color(0,0,0,0));
		return label;
	}

	private Button Action(string text, Action callback, bool primary = false, bool draggablePerson = false)
	{
		Button button = draggablePerson ? new PersonPlacementButton() : new Button();
		button.Text=text;
		button.CustomMinimumSize=new Vector2(0,37);
		button.AddThemeStyleboxOverride("normal", Style(primary ? _green : _paper, 7, primary ? null : _line));
		button.AddThemeStyleboxOverride("hover", Style(primary ? new Color("#2f5e50") : new Color("#f1f6f1"), 7, primary ? null : new Color("#b5d1bc")));
		button.AddThemeStyleboxOverride("pressed", Style(new Color("#dceadf"), 7));
		button.AddThemeColorOverride("font_color", primary ? Colors.White : _ink);
		button.AddThemeColorOverride("font_hover_color", primary ? Colors.White : _green);
		button.Pressed += () => { BreakUndoMerge(); callback(); };
		return button;
	}

	private static void Pad(Control control, int left = 18, int top = 14, int right = 18, int bottom = 14)
	{
		control.AddThemeConstantOverride("margin_left", left);
		control.AddThemeConstantOverride("margin_top", top);
		control.AddThemeConstantOverride("margin_right", right);
		control.AddThemeConstantOverride("margin_bottom", bottom);
	}

	private void BuildUi()
	{
		var root = new VBoxContainer();
		root.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
		root.AddThemeConstantOverride("separation", 0);
		AddChild(root);

		var header = new PanelContainer { CustomMinimumSize = new Vector2(0, 67) };
		header.AddThemeStyleboxOverride("panel", Style(_paper));
		root.AddChild(header);
		var headerMargin = new MarginContainer(); Pad(headerMargin, 22, 12, 22, 12); header.AddChild(headerMargin);
		var headerRow = new HBoxContainer(); headerRow.AddThemeConstantOverride("separation", 10); headerMargin.AddChild(headerRow);
		var brand = Text("▥  homeform", 21, true, _green); brand.CustomMinimumSize = new Vector2(205, 0); brand.AutowrapMode = TextServer.AutowrapMode.Off; headerRow.AddChild(brand);
		_projectName = new LineEdit { Text = _project.Name, CustomMinimumSize = new Vector2(180, 0) };
		TrackHistoryControl(_projectName);
		_projectName.TextChanged += value => RunHistoryEdit("project-name",()=>{_project.Name=value;MarkDirty();}); headerRow.AddChild(_projectName);
		_status = Text("Local draft", 11, false, _muted); _status.AutowrapMode = TextServer.AutowrapMode.Off; _status.CustomMinimumSize = new Vector2(92, 0); headerRow.AddChild(_status);
		var spacer = new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill }; headerRow.AddChild(spacer);
		headerRow.AddChild(Action("New blank", NewBlankProject));
		headerRow.AddChild(Action("B9 example", NewProject));
		headerRow.AddChild(Action("Open", () => OpenDialog("project-open")));
		_undoButton=Action("Undo",Undo);
		headerRow.AddChild(_undoButton);
		headerRow.AddChild(Action("Save project", () => SaveProjectWithDialog(), true));

		var body = new HBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
		body.AddThemeConstantOverride("separation", 0); root.AddChild(body);
		_left = Sidebar(body, 294);
		var center = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ExpandFill };
		center.AddThemeConstantOverride("separation", 0); body.AddChild(center);
		var tools = new PanelContainer { CustomMinimumSize = new Vector2(0, 55) };
		tools.AddThemeStyleboxOverride("panel", Style(new Color("#edf0ec"))); center.AddChild(tools);
		var toolsMargin = new MarginContainer(); Pad(toolsMargin, 16, 8, 16, 8); tools.AddChild(toolsMargin);
		var toolsStack = new VBoxContainer(); toolsMargin.AddChild(toolsStack);
		var toolsRow = new HBoxContainer(); toolsRow.AddThemeConstantOverride("separation", 8); toolsStack.AddChild(toolsRow);
		toolsRow.AddChild(Action("3D view", () => SetView(false)));
		toolsRow.AddChild(Action("Floor plan", () => SetView(true)));
		toolsRow.AddChild(Action("Place person", () => BeginPlacePerson(),draggablePerson:true));
		_walkButton=Action("Walk",ToggleWalk);
		toolsRow.AddChild(_walkButton);
		var lighting = new CheckBox
		{
			Text = "Room lights",
			ButtonPressed = false,
			TooltipText = "Toggle room fixtures. Soft editor lighting keeps furniture details visible when fixtures are off."
		};
		lighting.AddThemeColorOverride("font_color", _ink);
		lighting.Toggled += enabled =>
		{
			_roomLightsEnabled = enabled;
			RebuildItems();
		};
		toolsRow.AddChild(lighting);
		_navigationHint=Text("",11,false,_muted);
		toolsStack.AddChild(_navigationHint);
		UpdateNavigationHint();
		_viewportHost = new SubViewportContainer { Stretch = true, FocusMode = FocusModeEnum.All, SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ExpandFill };
		_viewportHost.FocusExited += () => { _movementKeys.Clear(); _walkPath.Clear(); };
		center.AddChild(_viewportHost);
		_viewport = new SubViewport { Size = new Vector2I(800, 600) };
		_viewportHost.AddChild(_viewport);
		var inputSurface=new SceneInputSurface { CanPlacePerson=CanPlacePersonAt,PlacePerson=point=>PlacePersonAt(point,false) };
		inputSurface.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
		inputSurface.GuiInput += OnViewportInput;
		_viewportHost.AddChild(inputSurface);
		_right = Sidebar(body, 276);

		_fileDialog = new FileDialog { Access = FileDialog.AccessEnum.Filesystem, UseNativeDialog = true };
		_fileDialog.FileSelected += OnFileSelected;
		AddChild(_fileDialog);
		_aiConfirmation = new ConfirmationDialog
		{
			Title = "Generate a local AI 3D model",
			DialogText = "Modelado may download about 1.9 GB of model files on first use. Generation runs on this computer. Continue?"
		};
		_aiConfirmation.Confirmed += StartAiGeneration;
		AddChild(_aiConfirmation);
		_imageRequest = new HttpRequest { BodySizeLimit = 20 * 1024 * 1024, MaxRedirects = 5 };
		_imageRequest.RequestCompleted += OnImageDownload;
		AddChild(_imageRequest);
	}

	private VBoxContainer Sidebar(HBoxContainer parent, int width)
	{
		var panel = new PanelContainer { CustomMinimumSize = new Vector2(width, 0), SizeFlagsVertical = SizeFlags.ExpandFill };
		panel.AddThemeStyleboxOverride("panel", Style(_paper, 0, _line)); parent.AddChild(panel);
		var margin = new MarginContainer(); Pad(margin, 20, 26, 20, 18); panel.AddChild(margin);
		var scroll = new ScrollContainer { SizeFlagsVertical = SizeFlags.ExpandFill, HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
		margin.AddChild(scroll);
		var stack = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
		stack.AddThemeConstantOverride("separation", 9); scroll.AddChild(stack);
		return stack;
	}

	private void BuildWorld()
	{
		var world = new Node3D(); _viewport.AddChild(world);
		_roomRoot = new Node3D(); world.AddChild(_roomRoot);
		_itemRoot = new Node3D(); world.AddChild(_itemRoot);
		_camera = new Camera3D { Current = true, Fov = 42, Near = .05f, Far = 100 };
		world.AddChild(_camera);
		var environment = new WorldEnvironment();
		environment.Environment = new Godot.Environment { BackgroundMode = Godot.Environment.BGMode.Color, BackgroundColor = new Color("#e9ece9"), AmbientLightSource = Godot.Environment.AmbientSource.Color, AmbientLightColor = Colors.White, AmbientLightEnergy = .4f };
		world.AddChild(environment);
		var sun = new DirectionalLight3D { RotationDegrees = new Vector3(-55, -30, 0), LightEnergy = .65f, ShadowEnabled = false };
		world.AddChild(sun);
	}

	private StandardMaterial3D MakeMaterial(string color, bool transparent = false)
	{
		var mat = new StandardMaterial3D { AlbedoColor = new Color(color), Roughness = .84f };
		if (transparent) mat.Transparency = BaseMaterial3D.TransparencyEnum.Alpha;
		return mat;
	}

	private MeshInstance3D Box(Node3D parent, Vector3 size, Vector3 position, string color)
	{
		var mesh = new MeshInstance3D { Mesh = new BoxMesh { Size = size }, Position = position, MaterialOverride = MakeMaterial(color) };
		parent.AddChild(mesh); return mesh;
	}

	private static void Clear(Node node)
	{
		foreach (Node child in node.GetChildren()) { node.RemoveChild(child); child.QueueFree(); }
	}

	private void RebuildRoom()
	{
		InvalidateWalkNavigation();
		Clear(_roomRoot);
		var r = _project.Room;
		if (!r.UseDefaultShell)
		{
			if(_walkMode)
			foreach(var floor in _project.Items.Where(i=>i.Kind=="floorzone" && !i.IsOutdoor))
			{
				var ceiling=Box(_roomRoot,new Vector3(floor.Width,.06f,floor.Depth),new Vector3(floor.X,r.Height,floor.Z),r.CeilingColor);
				ceiling.Rotation=new Vector3(0,floor.Rotation,0);
			}
			return;
		}
		Box(_roomRoot, new Vector3(r.Width, .08f, r.Depth), new Vector3(0, -.04f, 0), r.FloorColor);
		BuildRoomWall(r, "Back");
		BuildRoomWall(r, "Left");
		if (r.ShowCeiling || _walkMode)
		{
			var ceiling = Box(_roomRoot, new Vector3(r.Width, .06f, r.Depth), new Vector3(0, r.Height, 0), r.CeilingColor);
			var material = (StandardMaterial3D)ceiling.MaterialOverride;
			material.CullMode = BaseMaterial3D.CullModeEnum.Front;
		}
		for (float x = -r.Width/2; x <= r.Width/2 + .01f; x += .5f)
			Box(_roomRoot, new Vector3(.006f, .002f, r.Depth), new Vector3(x, .005f, 0), "#b5b3aa");
		for (float z = -r.Depth/2; z <= r.Depth/2 + .01f; z += .5f)
			Box(_roomRoot, new Vector3(r.Width, .002f, .006f), new Vector3(0, .005f, z), "#b5b3aa");
	}

	private void BuildRoomWall(RoomData room, string wall)
	{
		float length = wall == "Back" ? room.Width : room.Depth;
		float height = room.Height;
		var openings = (room.Openings ?? new List<RoomOpeningData>())
			.Where(x => x.Wall == wall).Select(x =>
			{
				float width = Mathf.Clamp(x.Width, .3f, length);
				float center = Mathf.Clamp(x.Center, -length / 2 + width / 2, length / 2 - width / 2);
				float bottom = x.IsWindow ? Mathf.Clamp(x.SillHeight, .1f, height - .4f) : 0;
				float top = Mathf.Min(height, bottom + Mathf.Clamp(x.Height, .3f, height - bottom));
				return (Data: x, Left: center - width / 2, Right: center + width / 2, Bottom: bottom, Top: top);
			}).ToArray();
		var horizontal = new List<float> { -length / 2, length / 2 };
		var vertical = new List<float> { 0, height };
		foreach (var opening in openings)
		{
			horizontal.Add(opening.Left); horizontal.Add(opening.Right);
			vertical.Add(opening.Bottom); vertical.Add(opening.Top);
		}
		horizontal = horizontal.Distinct().OrderBy(x => x).ToList();
		vertical = vertical.Distinct().OrderBy(x => x).ToList();
		for (int x = 0; x < horizontal.Count - 1; x++)
		for (int y = 0; y < vertical.Count - 1; y++)
		{
			float start = horizontal[x], end = horizontal[x + 1];
			float bottom = vertical[y], top = vertical[y + 1];
			if (end - start < .001f || top - bottom < .001f) continue;
			float midX = (start + end) / 2, midY = (bottom + top) / 2;
			if (openings.Any(o => midX > o.Left && midX < o.Right && midY > o.Bottom && midY < o.Top)) continue;
			RoomWallBox(room, wall, end - start, top - bottom, midX, midY, .08f, room.WallColor);
		}
		foreach (var opening in openings.Where(x => x.Data.IsWindow))
		{
			var glass = RoomWallBox(room, wall, opening.Right - opening.Left, opening.Top - opening.Bottom,
				(opening.Left + opening.Right) / 2, (opening.Bottom + opening.Top) / 2, .018f, "#a9c6ce");
			var material = (StandardMaterial3D)glass.MaterialOverride;
			material.AlbedoColor = new Color(.55f, .76f, .83f, .35f);
			material.Transparency = BaseMaterial3D.TransparencyEnum.Alpha;
		}
	}

	private MeshInstance3D RoomWallBox(RoomData room, string wall, float length, float height, float along, float elevation, float thickness, string color)
		=> wall == "Back"
			? Box(_roomRoot, new Vector3(length, height, thickness), new Vector3(along, elevation, -room.Depth / 2), color)
			: Box(_roomRoot, new Vector3(thickness, height, length), new Vector3(-room.Width / 2, elevation, along), color);

	private void RebuildItems()
	{
		InvalidateWalkNavigation();
		Clear(_itemRoot); _itemNodes.Clear();
		foreach (var item in _project.Items) CreateItem(item);
		if(_walkMode)
		{
			if(ActivePerson==null)
			{
				_walkMode=false;
				_walkPath.Clear();
				_movementKeys.Clear();
				RebuildRoom();
				UpdateNavigationHint();
			}
			UpdateCamera();
		}
	}

	private void CreateItem(ItemData item)
	{
		var root = new Node3D { Name = item.Id, Position = new Vector3(item.X, item.Y, item.Z), Rotation = new Vector3(0, item.Rotation, 0) };
		_itemRoot.AddChild(root); _itemNodes[item.Id] = root;
		var w = item.Width; var d = item.Depth; var h = item.Height;
		switch (item.Kind)
		{
			case "person": root.AddChild(PersonModel.Create(item)); break;
			case "catalogsofa":
				var catalogSofa = CatalogSofa.Create(item.Color);
				catalogSofa.Scale = new Vector3(w/2.04f,h/.78f,d/.89f);
				root.AddChild(catalogSofa);
				break;
			case "floorzone":
				Box(root, new Vector3(w,h,d), new Vector3(0,-h/2+.015f,0), item.Color);
				if (_topView && !string.IsNullOrWhiteSpace(item.PlanLabel))
				{
					root.AddChild(new Label3D { Text=item.PlanLabel, FontSize=48, PixelSize=.0035f, Modulate=new Color("#333b35"), OutlineSize=0, Position=new Vector3(0,.08f,0), RotationDegrees=new Vector3(-90,0,0) });
				}
				break;
			case "ceilingpanel":
				Box(root, new Vector3(w,h,d), Vector3.Zero, item.Color);
				break;
			case "sofa":
				Box(root, new Vector3(w*.94f, h*.22f, d*.92f), new Vector3(0, h*.26f, 0), "#59625b");
				foreach (float x in new[] { -w*.4f, w*.4f })
					foreach (float z in new[] { -d*.36f, d*.36f })
						Box(root, new Vector3(w*.035f,h*.15f,d*.065f), new Vector3(x,h*.075f,z), "#5d5047");
				int seats = Math.Clamp((int)Math.Round(w/.7f), 1, 4);
				float seatWidth = w*.82f/seats;
				for (int seat = 0; seat < seats; seat++)
				{
					float x = -w*.41f + seatWidth*(seat+.5f);
					Box(root, new Vector3(seatWidth*.97f,h*.22f,d*.73f), new Vector3(x,h*.48f,d*.07f), item.Color);
					var back = Box(root, new Vector3(seatWidth*.97f,h*.49f,d*.17f), new Vector3(x,h*.74f,-d*.36f), item.Color);
					back.RotationDegrees = new Vector3(-8,0,0);
				}
				foreach (float x in new[] { -w*.455f, w*.455f })
					Box(root, new Vector3(w*.09f,h*.48f,d*.94f), new Vector3(x,h*.53f,0), item.Color);
				break;
			case "table":
				Box(root, new Vector3(w, .07f, d), new Vector3(0, h-.035f, 0), item.Color);
				foreach (float x in new[] { -w/2+.08f, w/2-.08f }) foreach (float z in new[] { -d/2+.08f, d/2-.08f })
					Box(root, new Vector3(.07f, Math.Max(.1f,h-.07f), .07f), new Vector3(x, (h-.07f)/2,z), "#5d5047");
				break;
			case "cabinet":
				Box(root, new Vector3(w, h-.04f, d), new Vector3(0, (h-.04f)/2, 0), item.Color);
				Box(root, new Vector3(w+.04f, .04f, d+.04f), new Vector3(0, h-.02f, 0), "#e5dfd4");
				Box(root, new Vector3(w*.94f,h*.08f,d*.88f), new Vector3(0,h*.04f,d*.02f), "#5d5047");
				int doors = Math.Clamp((int)Math.Ceiling(w/.6f), 1, 8);
				float doorWidth = w/doors;
				for (int door = 0; door < doors; door++)
				{
					float x = -w/2 + doorWidth*(door+.5f);
					Box(root, new Vector3(doorWidth*.97f,h*.83f,.018f), new Vector3(x,h*.515f,d/2+.009f), item.Color);
					Box(root, new Vector3(doorWidth*.42f,.014f,.025f), new Vector3(x,h*.83f,d/2+.03f), "#56615e");
				}
				break;
			case "sink":
				Box(root, new Vector3(w, h-.05f, d), new Vector3(0, (h-.05f)/2, 0), item.Color);
				Box(root, new Vector3(w+.03f, .05f, d+.03f), new Vector3(0, h-.025f, 0), "#e5dfd4");
				Box(root, new Vector3(w*.52f, .012f, d*.56f), new Vector3(0,h+.007f,0), "#657477");
				Box(root, new Vector3(w*.43f, .013f, d*.47f), new Vector3(0,h+.015f,0), "#aab8b9");
				Box(root, new Vector3(.025f,.22f,.025f), new Vector3(0,h+.12f,-d*.3f), "#aab8b9");
				Box(root, new Vector3(.025f,.025f,d*.24f), new Vector3(0,h+.22f,-d*.18f), "#aab8b9");
				break;
			case "cooktop":
				Box(root, new Vector3(w,h-.05f,d),new Vector3(0,(h-.05f)/2,0),item.Color);
				Box(root, new Vector3(w+.03f,.05f,d+.03f),new Vector3(0,h-.025f,0),"#e5dfd4");
				Box(root, new Vector3(w*.85f,.012f,d*.78f),new Vector3(0,h+.006f,0),"#333b3b");
				foreach(float x in new[]{-w*.23f,w*.23f})foreach(float z in new[]{-d*.19f,d*.19f})
				{
					var burner=new MeshInstance3D { Mesh=new CylinderMesh { TopRadius=.075f,BottomRadius=.075f,Height=.012f },Position=new Vector3(x,h+.018f,z),MaterialOverride=MakeMaterial("#8b9695") };
					root.AddChild(burner);
				}
				break;
			case "fridge":
				Box(root,new Vector3(w,h,d),new Vector3(0,h/2,0),item.Color);
				Box(root,new Vector3(w-.025f,h*.55f,.012f),new Vector3(0,h*.72f,d/2+.007f),"#dbe0dc");
				Box(root,new Vector3(w-.025f,h*.36f,.012f),new Vector3(0,h*.18f,d/2+.007f),"#dbe0dc");
				Box(root,new Vector3(.018f,h*.17f,.02f),new Vector3(w*.32f,h*.54f,d/2+.025f),"#687677");
				Box(root,new Vector3(.018f,h*.14f,.02f),new Vector3(w*.32f,h*.31f,d/2+.025f),"#687677");
				break;
			case "bed":
				Box(root, new Vector3(w, .25f, d), new Vector3(0,.2f,0), "#9f8f7d");
				Box(root, new Vector3(w-.1f,.14f,d-.1f),new Vector3(0,.4f,0),item.Color);
				Box(root,new Vector3(w,.7f,.1f),new Vector3(0,.44f,-d/2+.05f),"#957a61");
				break;
			case "chair":
				Box(root,new Vector3(w,.07f,d),new Vector3(0,h*.55f,0),item.Color);
				Box(root,new Vector3(w,.38f,.08f),new Vector3(0,h*.8f,-d/2+.04f),item.Color);
				foreach (float x in new[] {-w/2+.06f,w/2-.06f}) foreach(float z in new[] {-d/2+.06f,d/2-.06f})
					Box(root,new Vector3(.06f,h*.55f,.06f),new Vector3(x,h*.275f,z),"#565e57");
				break;
			case "shelf":
				foreach(float x in new[] {-w/2+.04f,w/2-.04f}) Box(root,new Vector3(.08f,h,d),new Vector3(x,h/2,0),item.Color);
				foreach(float y in new[] {.05f,h*.34f,h*.67f,h-.04f}) Box(root,new Vector3(w,.07f,d),new Vector3(0,y,0),item.Color);
				break;
			case "light":
				Box(root,new Vector3(w,.07f,d),new Vector3(0,h-.035f,0),"#e2e3df");
				var bulb = new MeshInstance3D { Mesh = new SphereMesh { Radius = Math.Min(w,d)*.35f, Height = Math.Min(w,d)*.7f }, Position = new Vector3(0,h-.13f,0) };
				bulb.MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(item.Color), EmissionEnabled = _roomLightsEnabled, Emission = new Color(item.Color), EmissionEnergyMultiplier = item.Brightness };
				root.AddChild(bulb);
				var light = new OmniLight3D { Position = new Vector3(0,h-.25f,0), LightColor = new Color(item.Color), LightEnergy = item.Brightness, OmniRange = item.LightRange, ShadowEnabled = item.CastShadows, Visible = _roomLightsEnabled };
				root.AddChild(light);
				break;
			case "wall":
				Box(root,new Vector3(w,h,d),new Vector3(0,h/2,0),item.Color);
				break;
			case "doorway": BuildOpeningWall(root,item,false); break;
			case "slidingdoor": BuildOpeningWall(root,item,false); break;
			case "windowwall": BuildOpeningWall(root,item,true); break;
			case "photo": BuildPhoto(root,item); break;
			case "model": BuildModel(root,item); break;
			default: Box(root,new Vector3(w,h,d),new Vector3(0,h/2,0),item.Color); break;
		}
		var hit = new StaticBody3D(); hit.SetMeta("item_id", item.Id); root.AddChild(hit);
		float centerY = item.Kind == "floorzone" ? -h/2+.015f : item.Kind == "ceilingpanel" ? 0 : h/2;
		var shape = new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(Math.Max(w,.1f),Math.Max(h,.1f),Math.Max(d,.1f)) }, Position = new Vector3(0,centerY,0) };
		hit.AddChild(shape);
		if (_selectedId == item.Id) AddSelection(root,item);
		if (_walkMode && item.Id==_activePersonId) root.Visible=false;
	}

	private void BuildOpeningWall(Node3D root,ItemData item,bool window)
	{
		float w=item.Width,d=item.Depth,h=item.Height;
		float opening=Mathf.Clamp(item.OpeningWidth,.3f,Math.Max(.3f,w-.02f));
		float bottom=window?Mathf.Clamp(item.SillHeight,.15f,Math.Max(.15f,h-.45f)):0;
		float openingHeight=Mathf.Clamp(item.OpeningHeight,.3f,Math.Max(.3f,h-bottom-.15f));
		float side=Math.Max(.01f,(w-opening)/2);
		if (_topView)
		{
			Box(root,new Vector3(side,.12f,d),new Vector3(-(opening+side)/2,.06f,0),item.Color);
			Box(root,new Vector3(side,.12f,d),new Vector3((opening+side)/2,.06f,0),item.Color);
			if (item.Kind=="slidingdoor")
				BuildSlidingPanels(root,item,opening,openingHeight,true);
			else if (window)
				Box(root,new Vector3(opening,.02f,d),new Vector3(0,.03f,0),"#739da8");
			else
			{
				var arc=new ImmediateMesh();
				arc.SurfaceBegin(Mesh.PrimitiveType.LineStrip);
				for(int step=0;step<=24;step++)
				{
					float angle=step*Mathf.Pi/48;
					arc.SurfaceAddVertex(new Vector3(-opening/2+opening*Mathf.Cos(angle),.14f,opening*Mathf.Sin(angle)));
				}
				arc.SurfaceEnd();
				root.AddChild(new MeshInstance3D { Mesh=arc,MaterialOverride=new StandardMaterial3D { AlbedoColor=new Color("#4e5d54"),ShadingMode=BaseMaterial3D.ShadingModeEnum.Unshaded } });
				Box(root,new Vector3(.018f,.02f,opening),new Vector3(-opening/2,.14f,opening/2),"#4e5d54");
			}
			return;
		}
		Box(root,new Vector3(side,h,d),new Vector3(-(opening+side)/2,h/2,0),item.Color);
		Box(root,new Vector3(side,h,d),new Vector3((opening+side)/2,h/2,0),item.Color);
		if(bottom>.001f)Box(root,new Vector3(opening,bottom,d),new Vector3(0,bottom/2,0),item.Color);
		float top=h-bottom-openingHeight;
		if(top>.001f)Box(root,new Vector3(opening,top,d),new Vector3(0,h-top/2,0),item.Color);
		if(window)
		{
			var glass=Box(root,new Vector3(opening-.05f,openingHeight-.05f,.018f),new Vector3(0,bottom+openingHeight/2,0),"#a9c6ce");
			var mat=(StandardMaterial3D)glass.MaterialOverride;
			mat.AlbedoColor=new Color(.55f,.76f,.83f,.35f);
			mat.Transparency=BaseMaterial3D.TransparencyEnum.Alpha;
			Box(root,new Vector3(opening,.04f,d+.025f),new Vector3(0,bottom,0),"#d8d8ce");
			Box(root,new Vector3(opening,.04f,d+.025f),new Vector3(0,bottom+openingHeight,0),"#d8d8ce");
			foreach (float x in new[] { -opening/2, opening/2 })
				Box(root,new Vector3(.035f,openingHeight,d+.025f),new Vector3(x,bottom+openingHeight/2,0),"#d8d8ce");
			if (item.FixedGlassHeight > 0)
			{
				float fixedHeight = Mathf.Clamp(item.FixedGlassHeight,.05f,openingHeight-.05f);
				Box(root,new Vector3(opening,.035f,d+.025f),new Vector3(0,bottom+fixedHeight,0),"#d8d8ce");
			}
		}
		else if(item.Kind=="slidingdoor") BuildSlidingPanels(root,item,opening,openingHeight,false);
	}

	private void BuildSlidingPanels(Node3D root,ItemData item,float width,float height,bool plan)
	{
		const string frameColor="#68746e";
		float half=width/2;
		float slide=Mathf.Clamp(item.SlideAmount,-1,1);
		float frameHeight=plan?.04f:height-.04f;
		float centerY=plan?.07f:height/2;
		for(int panel=0;panel<2;panel++)
		{
			float x=panel==0 ? -width/4+half*Math.Max(0,slide) : width/4-half*Math.Max(0,-slide);
			float z=panel==0 ? -.028f : .028f;
			float panelWidth=half+.015f;
			if(plan)
				Box(root,new Vector3(panelWidth,.025f,.025f),new Vector3(x,centerY,z),"#739da8");
			else
			{
				var glass=Box(root,new Vector3(panelWidth-.06f,frameHeight-.06f,.012f),new Vector3(x,centerY,z),"#a9c6ce");
				var material=(StandardMaterial3D)glass.MaterialOverride;
				material.AlbedoColor=new Color(.55f,.76f,.83f,.25f);
				material.Transparency=BaseMaterial3D.TransparencyEnum.Alpha;
				foreach(float side in new[]{-1f,1f})
					Box(root,new Vector3(.03f,frameHeight,.025f),new Vector3(x+side*panelWidth/2,centerY,z),frameColor);
				Box(root,new Vector3(.018f,.22f,.045f),new Vector3(x+(panel==0?1:-1)*(panelWidth/2-.07f),Math.Min(1.05f,height*.5f),z),frameColor);
			}
			foreach(float side in new[]{-1f,1f})
				Box(root,new Vector3(panelWidth,.025f,.025f),new Vector3(x,centerY+side*frameHeight/2,z),frameColor);
		}
		Box(root,new Vector3(width,.018f,item.Depth),new Vector3(0,.009f,0),frameColor);
		if(!plan) Box(root,new Vector3(width,.025f,item.Depth),new Vector3(0,height-.0125f,0),frameColor);
	}

	private void BuildPhoto(Node3D root, ItemData item)
	{
		if (!System.IO.File.Exists(item.AssetPath)) { Box(root,new Vector3(item.Width,item.Height,Math.Max(item.Depth,.04f)),new Vector3(0,item.Height/2,0),"#deded8"); return; }
		var image = Image.LoadFromFile(item.AssetPath);
		if (image == null || image.IsEmpty()) { Box(root,new Vector3(item.Width,item.Height,Math.Max(item.Depth,.04f)),new Vector3(0,item.Height/2,0),"#deded8"); return; }
		var texture = ImageTexture.CreateFromImage(image);
		if (TryPhotoOutline(image,out var outline,out var triangles))
		{
			var bounds=PhotoOutlineBounds(outline);
			var front = new SurfaceTool();
			front.Begin(Mesh.PrimitiveType.Triangles);
			front.SetMaterial(new StandardMaterial3D { AlbedoTexture=texture,ShadingMode=BaseMaterial3D.ShadingModeEnum.Unshaded,CullMode=BaseMaterial3D.CullModeEnum.Disabled });
			foreach(int index in triangles)
			{
				var point=outline[index];
				front.SetUV(new Vector2(point.X/image.GetWidth(),point.Y/image.GetHeight()));
				front.AddVertex(PhotoVertex(point,item,bounds,item.Depth/2));
			}
			root.AddChild(new MeshInstance3D { Mesh=front.Commit() });
			var back=new SurfaceTool();
			back.Begin(Mesh.PrimitiveType.Triangles);
			back.SetMaterial(new StandardMaterial3D { AlbedoColor=new Color("#b9bcb5"),CullMode=BaseMaterial3D.CullModeEnum.Disabled });
			for(int i=0;i<triangles.Length;i+=3)
			foreach(int index in new[]{triangles[i+2],triangles[i+1],triangles[i]})
				back.AddVertex(PhotoVertex(outline[index],item,bounds,-item.Depth/2));
			back.GenerateNormals();
			root.AddChild(new MeshInstance3D { Mesh=back.Commit() });
			var sides = new SurfaceTool();
			sides.Begin(Mesh.PrimitiveType.Triangles);
			sides.SetMaterial(new StandardMaterial3D { AlbedoColor=new Color("#c7c9c3"),CullMode=BaseMaterial3D.CullModeEnum.Disabled });
			for(int i=0;i<outline.Length;i++)
			{
				var a=PhotoVertex(outline[i],item,bounds,item.Depth/2);
				var b=PhotoVertex(outline[(i+1)%outline.Length],item,bounds,item.Depth/2);
				var c=new Vector3(a.X,a.Y,-item.Depth/2);var d=new Vector3(b.X,b.Y,-item.Depth/2);
				foreach(var vertex in new[]{a,c,b,b,c,d,c,a,d,d,a,b})sides.AddVertex(vertex);
			}
			sides.GenerateNormals();
			root.AddChild(new MeshInstance3D { Mesh=sides.Commit() });
		}
		else
		{
			Box(root,new Vector3(item.Width,item.Height,Math.Max(item.Depth,.04f)),new Vector3(0,item.Height/2,0),"#deded8");
			var face = new MeshInstance3D { Mesh = new QuadMesh { Size = new Vector2(item.Width,item.Height) }, Position = new Vector3(0,item.Height/2,Math.Max(item.Depth,.04f)/2+.002f) };
			face.MaterialOverride = new StandardMaterial3D { AlbedoTexture=texture,ShadingMode=BaseMaterial3D.ShadingModeEnum.Unshaded,CullMode=BaseMaterial3D.CullModeEnum.Disabled };
			root.AddChild(face);
		}
	}

	private static Rect2 PhotoOutlineBounds(Vector2[] outline)
	{
		float minX=outline.Min(p=>p.X),maxX=outline.Max(p=>p.X);
		float minY=outline.Min(p=>p.Y),maxY=outline.Max(p=>p.Y);
		return new Rect2(minX,minY,maxX-minX,maxY-minY);
	}

	private static Vector3 PhotoVertex(Vector2 point, ItemData item, Rect2 bounds, float z)
		=> new(((point.X-bounds.Position.X)/Math.Max(1,bounds.Size.X)-.5f)*item.Width,
			(bounds.End.Y-point.Y)/Math.Max(1,bounds.Size.Y)*item.Height,z);

	private static bool TryPhotoOutline(Image image,out Vector2[] outline,out int[] triangles)
	{
		outline=Array.Empty<Vector2>();triangles=Array.Empty<int>();
		int width=image.GetWidth(),height=image.GetHeight();
		if(width<4||height<4)return false;
		var corners=new[]{image.GetPixel(0,0),image.GetPixel(width-1,0),image.GetPixel(0,height-1),image.GetPixel(width-1,height-1)};
		var background=new Color(corners.Average(c=>c.R),corners.Average(c=>c.G),corners.Average(c=>c.B));
		bool transparent=corners.Any(c=>c.A<.8f);
		float cornerSpread=corners.Max(c=>ColorDistance(c,background));
		if(!transparent&&cornerSpread>.14f)return false;
		int maskWidth=Math.Min(width,256),maskHeight=Math.Max(1,(int)Math.Round((double)height*maskWidth/width));
		if(maskHeight>256){maskHeight=256;maskWidth=Math.Max(1,(int)Math.Round((double)width*maskHeight/height));}
		using var sample=(Image)image.Duplicate();
		if(maskWidth!=width||maskHeight!=height)sample.Resize(maskWidth,maskHeight,Image.Interpolation.Bilinear);
		using var maskImage=Image.CreateEmpty(maskWidth,maskHeight,false,Image.Format.Rgba8);
		int foreground=0,coloredForeground=0;
		float backgroundChroma=ColorChroma(background);
		for(int y=0;y<maskHeight;y++)for(int x=0;x<maskWidth;x++)
		{
			var pixel=sample.GetPixel(x,y);
			if(transparent ? pixel.A>.45f : ColorDistance(pixel,background)>.16f)
			{
				foreground++;
				if(Mathf.Abs(ColorChroma(pixel)-backgroundChroma)>.04f)coloredForeground++;
			}
		}
		bool useColor=!transparent&&coloredForeground>=Math.Max(12,foreground*.25f);
		int selected=0;
		for(int y=0;y<maskHeight;y++)for(int x=0;x<maskWidth;x++)
		{
			var pixel=sample.GetPixel(x,y);
			bool isForeground=transparent?pixel.A>.45f:ColorDistance(pixel,background)>.16f&&
				(!useColor||Mathf.Abs(ColorChroma(pixel)-backgroundChroma)>.04f);
			if(isForeground){maskImage.SetPixel(x,y,Colors.White);selected++;}
		}
		if(selected<12||selected>maskWidth*maskHeight*.93f)return false;
		using var bitmap=new Bitmap();
		bitmap.CreateFromImageAlpha(maskImage,.45f);
		var polygons=bitmap.OpaqueToPolygons(new Rect2I(0,0,maskWidth,maskHeight),1.1f);
		Vector2[]? largest=null;float largestArea=0;
		foreach(var polygon in polygons)
		{
			float area=Mathf.Abs(PolygonArea(polygon));
			if(polygon.Length>=3&&area>largestArea){largest=polygon;largestArea=area;}
		}
		if(largest==null)return false;
		triangles=Geometry2D.TriangulatePolygon(largest);
		if(triangles.Length<3)return false;
		outline=largest.Select(p=>new Vector2(p.X*width/maskWidth,p.Y*height/maskHeight)).ToArray();
		return true;
	}

	private static float PolygonArea(Vector2[] points)
	{
		float twiceArea=0;
		for(int i=0;i<points.Length;i++)twiceArea+=points[i].X*points[(i+1)%points.Length].Y-points[(i+1)%points.Length].X*points[i].Y;
		return twiceArea/2;
	}

	private static float ColorDistance(Color a,Color b)
		=> Mathf.Sqrt(Mathf.Pow(a.R-b.R,2)+Mathf.Pow(a.G-b.G,2)+Mathf.Pow(a.B-b.B,2));

	private static float ColorChroma(Color color)
		=> Mathf.Max(color.R,Mathf.Max(color.G,color.B))-Mathf.Min(color.R,Mathf.Min(color.G,color.B));

	private void BuildModel(Node3D root, ItemData item)
	{
		if (!System.IO.File.Exists(item.AssetPath)) { Box(root,new Vector3(item.Width,item.Height,item.Depth),new Vector3(0,item.Height/2,0),"#b5c2b6"); return; }
		var doc = new GltfDocument(); var state = new GltfState();
		if (doc.AppendFromFile(item.AssetPath,state) != Error.Ok) { Box(root,new Vector3(item.Width,item.Height,item.Depth),new Vector3(0,item.Height/2,0),"#b5c2b6"); return; }
		var model = doc.GenerateScene(state) as Node3D;
		if (model == null) return;
		root.AddChild(model);
		var bounds = Bounds(model);
		if (bounds.Size.LengthSquared() > .0001f)
		{
			model.Scale = new Vector3(item.Width/Math.Max(.001f,bounds.Size.X),item.Height/Math.Max(.001f,bounds.Size.Y),item.Depth/Math.Max(.001f,bounds.Size.Z));
			model.Position = new Vector3(-bounds.GetCenter().X*model.Scale.X,-bounds.Position.Y*model.Scale.Y,-bounds.GetCenter().Z*model.Scale.Z);
		}
	}

	private static Aabb Bounds(Node3D model)
	{
		var has=false;var bounds=new Aabb();
		void Visit(Node3D parent,Transform3D transform)
		{
			foreach(Node child in parent.GetChildren())
			{
				if(child is not Node3D node)continue;
				var relative=transform*node.Transform;
				if(node is MeshInstance3D mesh && mesh.Mesh!=null)
				{
					var box=relative*mesh.Mesh.GetAabb();
					bounds=has?bounds.Merge(box):box;has=true;
				}
				Visit(node,relative);
			}
		}
		Visit(model,Transform3D.Identity);
		return bounds;
	}

	private void AddSelection(Node3D root, ItemData item)
	{
		float centerY = item.Kind == "floorzone" ? -item.Height/2+.015f : item.Kind == "ceilingpanel" ? 0 : item.Height/2;
		var edges = new ImmediateMesh();
		edges.SurfaceBegin(Mesh.PrimitiveType.Lines);
		var half = new Vector3(item.Width+.04f,item.Height+.04f,item.Depth+.04f)/2;
		for (int axis = 0; axis < 3; axis++)
		foreach (float first in new[] { -1f, 1f })
		foreach (float second in new[] { -1f, 1f })
		{
			var start = half;
			start[axis] = -half[axis];
			start[(axis+1)%3] *= first;
			start[(axis+2)%3] *= second;
			var end = start;
			end[axis] = half[axis];
			edges.SurfaceAddVertex(start);
			edges.SurfaceAddVertex(end);
		}
		edges.SurfaceEnd();
		var outline = new MeshInstance3D { Name="SelectionOutline", Mesh=edges, Position=new Vector3(0,centerY,0), CastShadow=GeometryInstance3D.ShadowCastingSetting.Off };
		outline.MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color("#df9c32"), ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded };
		root.AddChild(outline);
	}

	private void Section(VBoxContainer parent, string title, string? description = null)
	{
		parent.AddChild(Text(title, 18, true));
		if (description != null) parent.AddChild(Text(description, 11, false, _muted));
		parent.AddChild(new HSeparator());
	}

	private void ShowRoomControls()
	{
		_leftSection="room";
		Clear(_left);
		_left.AddChild(Text("DESIGN SPACE", 10, true, _green));
		_left.AddChild(Text("Shape your space.", 23, true));
		_left.AddChild(Text("Build to scale, then make it yours.", 11, false, _muted));
		var tabs = new HBoxContainer(); _left.AddChild(tabs);
		tabs.AddChild(Action("Room", ShowRoomControls)); tabs.AddChild(Action("Objects", ShowObjects)); tabs.AddChild(Action("Import", ShowImport));
		Section(_left,"Room dimensions", "Enter measurements in meters.");
		var r = _project.Room;
		if (!r.UseDefaultShell)
		{
			Number(_left,"Ceiling height (m)",r.Height,1.8,8,.01,v=>
			{
				foreach (var item in _project.Items.Where(i=>i.Kind is "wall" or "windowwall" or "doorway" or "slidingdoor" or "column"))
					if (Mathf.IsEqualApprox(item.Height,r.Height)) item.Height=(float)v;
				r.Height=(float)v;
				RebuildRoom(); RebuildItems(); ShowInspector(); UpdateCamera(); MarkDirty();
			});
			_left.AddChild(Text("Select walls, windows, columns and floors to edit their dimensions. All measurements use meters.",12,false,_muted));
			Section(_left,"Plan notes");
			foreach (var note in _project.Notes ?? new List<string>()) _left.AddChild(Text(note,11,false,_muted));
			ShowInspector();
			return;
		}
		Number(_left,"Width",r.Width,1,30,.1,v=>{r.Width=(float)v;RebuildRoom();UpdateCamera();MarkDirty();});
		Number(_left,"Depth",r.Depth,1,30,.1,v=>{r.Depth=(float)v;RebuildRoom();UpdateCamera();MarkDirty();});
		Number(_left,"Ceiling height",r.Height,1.8,8,.1,v=>{r.Height=(float)v;RebuildRoom();UpdateCamera();MarkDirty();});
		Section(_left,"Finishes");
		ColorField(_left,"Floor",r.FloorColor,c=>{r.FloorColor=c;RebuildRoom();MarkDirty();});
		ColorField(_left,"Walls",r.WallColor,c=>{r.WallColor=c;RebuildRoom();MarkDirty();});
		ColorField(_left,"Ceiling",r.CeilingColor,c=>{r.CeilingColor=c;RebuildRoom();MarkDirty();});
		var ceiling = new CheckBox { Text = "Show ceiling", ButtonPressed = r.ShowCeiling };
		ceiling.Toggled += value => { r.ShowCeiling=value;RebuildRoom();MarkDirty(); };
		_left.AddChild(ceiling);
		_left.AddChild(Text("Ceiling is hidden by default to keep the room visible.",10,false,_muted));
		Section(_left,"Exterior wall openings","Set the position and size in meters. Back and left walls stay visible in the 3D editor.");
		_left.AddChild(Action("+ Back wall door",()=>AddRoomOpening("Back",false)));
		_left.AddChild(Action("+ Back wall window",()=>AddRoomOpening("Back",true)));
		_left.AddChild(Action("+ Left wall door",()=>AddRoomOpening("Left",false)));
		_left.AddChild(Action("+ Left wall window",()=>AddRoomOpening("Left",true)));
		foreach(var opening in r.Openings ?? new List<RoomOpeningData>())
		{
			var current=opening;
			Section(_left,$"{current.Wall} wall {(current.IsWindow ? "window" : "door")}");
			Number(_left,"Offset from wall center",current.Center,-15,15,.05,v=>{current.Center=(float)v;RebuildRoom();MarkDirty();});
			Number(_left,"Opening width",current.Width,.3,15,.05,v=>{current.Width=(float)v;RebuildRoom();MarkDirty();});
			Number(_left,"Opening height",current.Height,.3,8,.05,v=>{current.Height=(float)v;RebuildRoom();MarkDirty();});
			if(current.IsWindow)Number(_left,"Sill height",current.SillHeight,.1,7,.05,v=>{current.SillHeight=(float)v;RebuildRoom();MarkDirty();});
			_left.AddChild(Action("Remove opening",()=>{r.Openings?.Remove(current);RebuildRoom();ShowRoomControls();MarkDirty();}));
		}
		ShowInspector();
	}

	private void AddRoomOpening(string wall,bool isWindow)
	{
		_project.Room.Openings ??= new List<RoomOpeningData>();
		_project.Room.Openings.Add(new RoomOpeningData { Wall=wall, IsWindow=isWindow,
			Height=isWindow?1.1f:2.1f, Width=isWindow?1.2f:.9f });
		RebuildRoom();ShowRoomControls();MarkDirty();
	}

	private void ShowObjects()
	{
		_leftSection="objects";
		Clear(_left);
		_left.AddChild(Text("DESIGN SPACE",10,true,_green));
		_left.AddChild(Text("Objects & furniture",23,true));
		var tabs=new HBoxContainer();_left.AddChild(tabs);
		tabs.AddChild(Action("Room",ShowRoomControls));tabs.AddChild(Action("Objects",ShowObjects));tabs.AddChild(Action("Import",ShowImport));
		Section(_left,"My model library","Select an object and save it here for one-click reuse in other projects.");
		var savedModels=Directory.Exists(ModelLibraryDirectory)
			? Directory.EnumerateFiles(ModelLibraryDirectory,"*.glb").OrderBy(Path.GetFileName).ToArray()
			: Array.Empty<string>();
		if(savedModels.Length==0)_left.AddChild(Text("No saved models yet.",11,false,_muted));
		foreach(var path in savedModels)
		{
			var modelPath=path;
			_left.AddChild(Action("+  "+LibraryDisplayName(path),()=>ImportLibraryModel(modelPath)));
		}
		Section(_left,"Add to room","Place a piece, then set its exact size.");
		_left.AddChild(Action("+  Catalog sofa 204 cm",()=>AddItem("catalogsofa","Catalog sofa 204 cm"),true));
		_left.AddChild(Action("+  Person 170 cm",()=>BeginPlacePerson(),draggablePerson:true));
		foreach(var (kind,label) in new[]{("floorzone","Floor area"),("ceilingpanel","Ceiling panel"),("wall","Wall segment"),("doorway","Door opening"),("windowwall","Window wall"),("sofa","Sofa"),("table","Table"),("chair","Chair"),("bed","Bed"),("cabinet","Kitchen cabinet"),("sink","Kitchen sink"),("cooktop","Cooktop"),("fridge","Refrigerator"),("shelf","Shelf"),("light","Ceiling light")})
			_left.AddChild(Action("+  "+label,()=>AddItem(kind,label)));
		Section(_left,$"In this room  ·  {_project.Items.Count}");
		foreach(var item in _project.Items)
		{
			var current=item;
			_left.AddChild(Action(current.Name,()=>SelectItem(current.Id)));
		}
		ShowInspector();
	}

	private void ShowImport()
	{
		_leftSection="import";
		Clear(_left);
		_left.AddChild(Text("DESIGN SPACE",10,true,_green));
		_left.AddChild(Text("Bring your own",23,true));
		var tabs=new HBoxContainer();_left.AddChild(tabs);
		tabs.AddChild(Action("Room",ShowRoomControls));tabs.AddChild(Action("Objects",ShowObjects));tabs.AddChild(Action("Import",ShowImport));
		Section(_left,"Import objects","Use local files from any source.");
		_left.AddChild(Action("Import product photo",()=>OpenDialog("photo"),true));
		_left.AddChild(Text("Creates an extruded silhouette when the background is clear; otherwise a textured 3D size proxy. Edit its dimensions after import.",11,false,_muted));
		_left.AddChild(new HSeparator());
		_left.AddChild(Text("Product page or image URL",12,true));
		_imageUrlInput = new LineEdit { PlaceholderText = "https://…/product" };
		_left.AddChild(_imageUrlInput);
		_left.AddChild(Action("Import from URL",ImportImageUrl));
		_left.AddChild(Text("Paste a product page or a direct PNG, JPEG or WebP address. When available, product measurements set the object's starting size.",10,false,_muted));
		_left.AddChild(new HSeparator());
		_left.AddChild(Action("Import GLB 3D model",()=>OpenDialog("model"),true));
		_left.AddChild(Text("Loads actual geometry and textures from a GLB file.",11,false,_muted));
		_left.AddChild(new HSeparator());
		Section(_left,"Local AI 3D reconstruction");
		_left.AddChild(Action("Choose Modelado CLI",()=>OpenDialog("ai-cli")));
		_left.AddChild(Action("Get Modelado CLI",()=>OS.ShellOpen("https://github.com/alegauss/modelado")));
		_left.AddChild(Text(_aiCliPath == null ? "No generator selected." : "Selected: " + Path.GetFileName(_aiCliPath),11,false,_muted));
		_left.AddChild(Text("After importing a photo, select it and generate a full GLB model from its details. Windows uses DirectML on a suitable GPU; Mac uses the CPU.",10,false,_muted));
		_left.AddChild(new HSeparator());
		_left.AddChild(Text("A single photo cannot reveal hidden surfaces or exact measurements. The photo proxy is editable, but is not a fully reconstructed mesh.",11,false,_muted));
	}

	private void ShowInspector()
	{
		Clear(_right);
		_right.AddChild(Text("DETAILS",10,true,_green));
		var item=_project.Items.FirstOrDefault(x=>x.Id==_selectedId);
		if(item==null)
		{
			_right.AddChild(Text("Nothing selected",20,true));
			_right.AddChild(new HSeparator());
			_right.AddChild(Text("Select an object to adjust its size, position and finish.",12,false,_muted));
			return;
		}
		_right.AddChild(Text(item.Name,20,true));
		_right.AddChild(Text(item.Kind.ToUpperInvariant(),10,true,_green));
		if(item.Kind=="person")
		{
			_right.AddChild(Action("Enter eye-level view",()=>EnterWalk(item),true));
			_right.AddChild(Text("Default height 1.70 m. Eye level is 93% of body height. Place on clear floor before entering.",11,false,_muted));
		}
		_right.AddChild(new HSeparator());
		var name = new LineEdit { Text=item.Name };
		TrackHistoryControl(name);
		name.TextChanged += value=>RunHistoryEdit("name:"+item.Id,()=>{item.Name=value;_right.GetChild<Label>(1).Text=value;MarkDirty();});
		_right.AddChild(Text("Name",11,false,_muted));_right.AddChild(name);
		Section(_right,"Size");
		Number(_right,"Width",item.Width,.1,20,.05,v=>UpdateItem(item,i=>i.Width=(float)v));
		Number(_right,"Depth",item.Depth,.04,20,.05,v=>UpdateItem(item,i=>i.Depth=(float)v));
		Number(_right,item.Kind is "floorzone" or "ceilingpanel" ? "Thickness" : "Height",item.Height,.02,8,.05,v=>UpdateItem(item,i=>i.Height=(float)v));
		Section(_right,"Position");
		Number(_right,"X",item.X,-30,30,.05,v=>UpdateItem(item,i=>i.X=(float)v));
		Number(_right,"Elevation (Y)",item.Y,-2,8,.05,v=>UpdateItem(item,i=>i.Y=(float)v));
		Number(_right,"Z",item.Z,-30,30,.05,v=>UpdateItem(item,i=>i.Z=(float)v));
		Number(_right,"Rotation °",item.Rotation*180/Mathf.Pi,-360,360,5,v=>UpdateItem(item,i=>i.Rotation=(float)v*Mathf.Pi/180));
		if(item.Kind is "doorway" or "windowwall" or "slidingdoor")
		{
			Section(_right,"Opening");
			Number(_right,"Opening width",item.OpeningWidth,.3,10,.05,v=>UpdateItem(item,i=>i.OpeningWidth=(float)v));
			Number(_right,"Opening height",item.OpeningHeight,.3,8,.05,v=>UpdateItem(item,i=>i.OpeningHeight=(float)v));
			if(item.Kind=="slidingdoor")
			{
				_right.AddChild(Text("Slide left / right · 0% is closed",11,false,_muted));
				var slide=new HSlider { MinValue=-100,MaxValue=100,Step=5,Value=item.SlideAmount*100,CustomMinimumSize=new Vector2(0,30) };
				TrackHistoryControl(slide);
				slide.DragStarted+=BreakUndoMerge;
				slide.DragEnded+=_=>BreakUndoMerge();
				slide.ValueChanged+=v=>RunHistoryEdit("slide:"+item.Id,()=>UpdateItem(item,i=>i.SlideAmount=(float)v/100));
				_right.AddChild(slide);
			}
			if(item.Kind=="windowwall")
			{
				Number(_right,"Sill height",item.SillHeight,.15,4,.05,v=>UpdateItem(item,i=>i.SillHeight=(float)v));
				Number(_right,"Fixed lower glass height",item.FixedGlassHeight,0,4,.01,v=>UpdateItem(item,i=>i.FixedGlassHeight=(float)v));
			}
		}
		if(item.Kind=="light")
		{
			Section(_right,"Lighting");
			Number(_right,"Brightness",item.Brightness,0,10,.1,v=>UpdateItem(item,i=>i.Brightness=(float)v));
			Number(_right,"Range (m)",item.LightRange,.5,20,.25,v=>UpdateItem(item,i=>i.LightRange=(float)v));
			ColorField(_right,"Light color",item.Color,c=>UpdateItem(item,i=>i.Color=c));
			var shadows = new CheckBox { Text = "Cast shadows", ButtonPressed = item.CastShadows };
			shadows.Toggled += value=>UpdateItem(item,i=>i.CastShadows=value);
			_right.AddChild(shadows);
			_right.AddChild(Text("Shadows use more GPU time; leave off for faster editing.",10,false,_muted));
		}
		else if(item.Kind!="photo"&&item.Kind!="model") ColorField(_right,"Finish",item.Color,c=>UpdateItem(item,i=>i.Color=c));
		if(item.Kind=="photo")
		{
			_right.AddChild(Action("Generate full 3D with local AI",()=>ConfirmAiGeneration(item.Id)));
			_right.AddChild(Text("Requires the optional Modelado CLI. The generated GLB keeps this object's dimensions and position.",10,false,_muted));
		}
		_right.AddChild(Action("Save to My Library",()=>SaveSelectedToLibrary(item.Id),true));
		_right.AddChild(Action("Export object as GLB",()=>{_pendingExportId=item.Id;OpenDialog("model-export");}));
		_right.AddChild(Action("Remove object",()=>{_project.Items.Remove(item);_selectedId=null;RebuildItems();ShowObjects();MarkDirty();}));
	}

	private void Number(VBoxContainer parent,string title,double value,double min,double max,double step,Action<double> changed)
	{
		parent.AddChild(Text(title,11,false,_muted));
		var input=new SpinBox { MinValue=min,MaxValue=max,Step=Math.Min(step,.01),CustomArrowStep=step,Value=value,CustomMinimumSize=new Vector2(0,34) };
		TrackHistoryControl(input);
		TrackHistoryControl(input.GetLineEdit());
		input.ValueChanged += v=>RunHistoryEdit("number:"+input.GetInstanceId(),()=>changed(v));parent.AddChild(input);
	}

	private void ColorField(VBoxContainer parent,string title,string value,Action<string> changed)
	{
		var row=new HBoxContainer();parent.AddChild(row);
		var label=Text(title,12);label.SizeFlagsHorizontal=SizeFlags.ExpandFill;row.AddChild(label);
		var picker=new ColorPickerButton { Color=new Color(value),CustomMinimumSize=new Vector2(42,27) };
		TrackHistoryControl(picker);
		picker.PopupClosed+=BreakUndoMerge;
		picker.ColorChanged+=c=>RunHistoryEdit("color:"+picker.GetInstanceId(),()=>changed("#"+c.ToHtml(false)));row.AddChild(picker);
	}

	private void AddItem(string kind,string label)
	{
		var dimensions=kind switch {"floorzone"=>new Vector3(2.4f,.04f,2.4f),"ceilingpanel"=>new Vector3(2.4f,.06f,2.4f),"sofa"=>new Vector3(2.0f,.78f,.9f),"table"=>new Vector3(1.2f,.42f,.7f),"chair"=>new Vector3(.55f,.85f,.55f),"bed"=>new Vector3(1.6f,.65f,2f),"cabinet"=>new Vector3(1.8f,.9f,.6f),"sink"=>new Vector3(.9f,.9f,.6f),"cooktop"=>new Vector3(.9f,.9f,.6f),"fridge"=>new Vector3(.7f,1.9f,.7f),"wall" or "doorway" or "windowwall"=>new Vector3(2.4f,_project.Room.Height,.12f),"light"=>new Vector3(.24f,2.7f,.24f),_=>new Vector3(1f,1.8f,.35f)};
		var item=new ItemData { Kind=kind,Name=label,Width=dimensions.X,Height=dimensions.Y,Depth=dimensions.Z,Y=kind=="ceilingpanel"?_project.Room.Height:0 };
		if(kind=="catalogsofa"){item.Width=2.04f;item.Depth=.89f;item.Height=.78f;item.Color="#a18c76";}
		if(kind=="wall"||kind=="doorway"||kind=="windowwall")item.Color=_project.Room.WallColor;
		if(kind=="floorzone")item.Color="#b58f70";
		if(kind=="ceilingpanel")item.Color=_project.Room.CeilingColor;
		if(kind=="windowwall"){item.OpeningWidth=1.2f;item.OpeningHeight=1.1f;item.SillHeight=.85f;}
		_project.Items.Add(item);_selectedId=item.Id;RebuildItems();ShowObjects();MarkDirty();
	}

	private void SelectItem(string? id) { BreakUndoMerge();_selectedId=id;_historySelection=id;RebuildItems();ShowInspector(); }
	private void UpdateItem(ItemData item,Action<ItemData> update) { update(item);if(_walkMode && item.Kind=="floorzone")RebuildRoom();RebuildItems();MarkDirty(); }
	private void MarkDirty() { if(_restoringHistory)return;RecordHistory();_status.Text=_historyState==_savedHistoryState?"Saved":"Unsaved changes"; }
	private void NewBlankProject() => StartProject(new HomeProject { Items=new List<ItemData>() });
	private void NewProject() => StartProject(B9FloorPlan.Create());
	private void StartProject(HomeProject project) { ResetNavigation();_project=project;_projectPath=null;_selectedId=null;_topView=true;_distance=Math.Max(_project.Room.Width,_project.Room.Depth)*1.9f;_projectName.Text=_project.Name;RebuildRoom();RebuildItems();ShowRoomControls();UpdateCamera();ResetHistory();MarkDirty(); }

	private void SetView(bool topView)
	{
		if(_walkMode) ExitWalk();
		_topView=topView;
		RebuildItems();
		UpdateCamera();
	}

	private void UpdateCamera()
	{
		if(_camera==null)return;
		if(_walkMode && ActivePerson is { } person)
		{
			_camera.Projection=Camera3D.ProjectionType.Perspective;
			_camera.Fov=65;
			_camera.Position=new Vector3(person.X,person.Y+person.Height*.93f,person.Z);
			_camera.Rotation=new Vector3(_walkPitch,_walkYaw,0);
			return;
		}
		_camera.Fov=42;
		if(_topView)
		{
			_camera.Projection=Camera3D.ProjectionType.Orthogonal;
			if(_planSize<=0) _planSize=Math.Max(_project.Room.Width,_project.Room.Depth)+2;
			_camera.Size=_planSize;
			_camera.Position=new Vector3(_cameraOffset.X,12,_cameraOffset.Z);
			_camera.Rotation=new Vector3(-Mathf.Pi/2,0,0);
		}
		else
		{
			_camera.Projection=Camera3D.ProjectionType.Perspective;
			var target=new Vector3(_cameraOffset.X,_project.Room.Height*.3f,_cameraOffset.Z);
			_camera.Position=target+new Vector3(Mathf.Sin(_yaw)*Mathf.Cos(_pitch),Mathf.Sin(_pitch),Mathf.Cos(_yaw)*Mathf.Cos(_pitch))*_distance;
			_camera.LookAt(target);
		}
	}

	public override void _Input(InputEvent input)
	{
		if(HandleUndoKey(input)){GetViewport().SetInputAsHandled();return;}
		if(HandleNavigationKey(input)){GetViewport().SetInputAsHandled();return;}
		if (!_dragging && !_orbiting && !_panning) return;
		bool release = input is InputEventMouseButton button && !button.Pressed
			&& (button.ButtonIndex == MouseButton.Left || button.ButtonIndex == MouseButton.Right || button.ButtonIndex == MouseButton.Middle);
		if (input is InputEventMouseMotion || release)
		{
			OnViewportInput(_viewportHost.MakeInputLocal(input));
			GetViewport().SetInputAsHandled();
		}
	}

	public override void _Notification(int what)
	{
		if (what != NotificationApplicationFocusOut) return;
		bool wasDragging = _dragging;
		_dragging = false;
		_orbiting = false;
		_panning = false;
		_movementKeys.Clear();
		_walkPath.Clear();
		BreakUndoMerge();
		if (wasDragging) ShowInspector();
	}

	private void OnViewportInput(InputEvent input)
	{
		if(HandleNavigationPointer(input)) return;
		if(input is InputEventMouseButton button)
		{
			if(button.ButtonIndex==MouseButton.WheelUp && button.Pressed){_distance=Math.Max(2,_distance*.9f);if(_topView)_planSize=Math.Max(2,_camera.Size*.9f);UpdateCamera();return;}
			if(button.ButtonIndex==MouseButton.WheelDown && button.Pressed){_distance=Math.Min(30,_distance*1.1f);if(_topView)_planSize=Math.Min(40,_camera.Size*1.1f);UpdateCamera();return;}
			if(button.ButtonIndex==MouseButton.Right){_orbiting=button.Pressed;_lastMouse=button.Position;return;}
			if(button.ButtonIndex==MouseButton.Left)
			{
				if(!button.Pressed){if(_dragging)ShowInspector();_dragging=false;BreakUndoMerge();return;}
				var origin=_camera.ProjectRayOrigin(button.Position);
				var direction=_camera.ProjectRayNormal(button.Position);
				var query=PhysicsRayQueryParameters3D.Create(origin,origin+direction*100);
				var hit=_viewport.FindWorld3D().DirectSpaceState.IntersectRay(query);
				if(hit.TryGetValue("collider",out var colliderValue) && colliderValue.AsGodotObject() is StaticBody3D collider && collider.HasMeta("item_id"))
				{
					var id=collider.GetMeta("item_id").AsString();SelectItem(id);
					var item=_project.Items.First(x=>x.Id==id);
					if(FloorPoint(button.Position,out var point)){_dragOffset=new Vector3(item.X,0,item.Z)-point;_dragging=true;}
				}
				else SelectItem(null);
			}
		}
		if(input is InputEventMouseMotion motion)
		{
			if(_orbiting && !_topView){var delta=motion.Position-_lastMouse;_yaw-=delta.X*.009f;_pitch=Mathf.Clamp(_pitch+delta.Y*.009f,.12f,1.4f);UpdateCamera();}
			if(_dragging && _selectedId!=null && FloorPoint(motion.Position,out var point))
			{
				var item=_project.Items.FirstOrDefault(x=>x.Id==_selectedId);
					if(item!=null){item.X=Mathf.Clamp(point.X+_dragOffset.X,-_project.Room.Width/2+.1f,_project.Room.Width/2-.1f);item.Z=Mathf.Clamp(point.Z+_dragOffset.Z,-_project.Room.Depth/2+.1f,_project.Room.Depth/2-.1f);_itemNodes[item.Id].Position=new Vector3(item.X,item.Y,item.Z);InvalidateWalkNavigation();MarkDirty();}
			}
			_lastMouse=motion.Position;
		}
	}

	private bool FloorPoint(Vector2 screen,out Vector3 point)
	{
		var origin=_camera.ProjectRayOrigin(screen);var direction=_camera.ProjectRayNormal(screen);
		if(Mathf.Abs(direction.Y)<.0001f){point=Vector3.Zero;return false;}
		var t=-origin.Y/direction.Y;if(t<0){point=Vector3.Zero;return false;}
		point=origin+direction*t;return true;
	}

	private void OpenDialog(string purpose)
	{
		_pendingImport=purpose;
		_fileDialog.FileMode=purpose is "project-save" or "model-export"?FileDialog.FileModeEnum.SaveFile:FileDialog.FileModeEnum.OpenFile;
		_fileDialog.Filters=purpose switch {"photo"=>new[]{"*.png,*.jpg,*.jpeg,*.webp ; Images"},"model" or "model-export"=>new[]{"*.glb ; GLB models"},"ai-cli"=>new[]{"*.exe,*.dll,* ; Modelado CLI"},_=>new[]{"*.homeform.json,*.json ; Homeform projects"}};
		_fileDialog.Title=purpose switch {"photo"=>"Import product photo","model"=>"Import GLB model","model-export"=>"Export selected object as GLB","ai-cli"=>"Choose Modelado CLI executable or DLL","project-open"=>"Open home project",_=>"Save home project"};
		_fileDialog.PopupCentered(new Vector2I(850,600));
	}

	private void OnFileSelected(string path)
	{
		try
		{
			switch(_pendingImport)
			{
				case "photo": ImportAsset(path,"photo");break;
				case "model": ImportAsset(path,"model");break;
				case "ai-cli": ChooseAiCli(path);break;
				case "model-export": if(_pendingExportId!=null)ExportItem(_pendingExportId,path);_pendingExportId=null;break;
				case "project-open": LoadProject(path);break;
				case "project-save": SaveProject(path);break;
			}
		}
		catch(Exception ex){_status.Text="Error: "+ex.Message;GD.PushError(ex.ToString());}
	}

	private void ExportItem(string id,string path)
	{
		if(!_itemNodes.TryGetValue(id,out var source))throw new IOException("Selected object no longer exists.");
		if(!path.EndsWith(".glb",StringComparison.OrdinalIgnoreCase))path+=".glb";
		var scene=new Node3D { Name="HomeformObject" };
		try
		{
			if(CopyVisuals(source,scene)==0)throw new IOException("Selected object has no 3D geometry.");
			var document=new GltfDocument();var state=new GltfState();
			if(document.AppendFromScene(scene,state)!=Error.Ok || document.WriteToFilesystem(state,path)!=Error.Ok)
				throw new IOException("Could not export GLB model.");
			_status.Text="Object exported";
		}
		finally{scene.Free();}
	}

	private static string ModelLibraryDirectory => ProjectSettings.GlobalizePath("user://model-library");

	private string SaveItemToLibrary(string id,string directory)
	{
		var item=_project.Items.FirstOrDefault(x=>x.Id==id)??throw new IOException("Selected object no longer exists.");
		Directory.CreateDirectory(directory);
		var name=new string(item.Name.Where(c=>char.IsLetterOrDigit(c)||c is ' ' or '-' or '_').Take(60).ToArray()).Trim();
		if(name.Length==0)name="Object";
		var suffix=Guid.NewGuid().ToString("N")[..8];
		var path=Path.Combine(directory,$"{name}-{suffix}.glb");
		ExportItem(id,path);
		return path;
	}

	private static string LibraryDisplayName(string path)
	{
		var name=Path.GetFileNameWithoutExtension(path);
		int separator=name.LastIndexOf('-');
		return separator>=0&&name.Length-separator==9&&name[(separator+1)..].All(Uri.IsHexDigit)
			? name[..separator] : name;
	}

	private void SaveSelectedToLibrary(string id)
	{
		try{SaveItemToLibrary(id,ModelLibraryDirectory);ShowObjects();_status.Text="Saved to My Library";}
		catch(Exception ex){_status.Text="Library save failed: "+ex.Message;GD.PushError(ex.ToString());}
	}

	private void ImportLibraryModel(string path)
	{
		try{ImportAsset(path,"model");_project.Items.Last().Name=LibraryDisplayName(path);ShowObjects();}
		catch(Exception ex){_status.Text="Library import failed: "+ex.Message;GD.PushError(ex.ToString());}
	}

	private static int CopyVisuals(Node3D source,Node3D destination)
	{
		int count=0;
		foreach(Node child in source.GetChildren())
		{
			if(child is not Node3D visual || child is StaticBody3D or Light3D or Camera3D || child.Name=="SelectionOutline")continue;
			Node3D copy=visual is MeshInstance3D mesh
				? new MeshInstance3D { Mesh=mesh.Mesh,MaterialOverride=mesh.MaterialOverride }
				: new Node3D();
			copy.Name=visual.Name;copy.Transform=visual.Transform;
			destination.AddChild(copy);
			if(copy is MeshInstance3D)count++;
			count+=CopyVisuals(visual,copy);
		}
		return count;
	}

	private void ImportAsset(string path,string kind)
	{
		if(!System.IO.File.Exists(path))throw new IOException("File does not exist.");
		var item=new ItemData { Kind=kind,Name=Path.GetFileNameWithoutExtension(path),AssetPath=path,Width=1.2f,Depth=kind=="photo"?.12f:1.2f,Height=1.2f };
		if(kind=="photo")
		{
			var image=Image.LoadFromFile(path);
			if(image==null||image.IsEmpty())throw new IOException("Unable to read image.");
			float aspect=image.GetHeight()/Math.Max(1f,image.GetWidth());
			if(TryPhotoOutline(image,out var outline,out _))
			{
				var bounds=PhotoOutlineBounds(outline);
				aspect=bounds.Size.Y/Math.Max(1f,bounds.Size.X);
			}
			item.Height=Mathf.Clamp(item.Width*aspect,.3f,2.5f);
		}
		else if(kind=="model")
		{
			var document=new GltfDocument();var state=new GltfState();
			if(document.AppendFromFile(path,state)!=Error.Ok)throw new IOException("Unable to read GLB model.");
			var scene=document.GenerateScene(state) as Node3D??throw new IOException("GLB model has no 3D scene.");
			try
			{
				var size=Bounds(scene).Size;
				if(!size.IsFinite()||size.LengthSquared()<.0001f)throw new IOException("GLB model has no usable geometry.");
				item.Width=Mathf.Clamp(size.X,.1f,20f);
				item.Height=Mathf.Clamp(size.Y,.02f,8f);
				item.Depth=Mathf.Clamp(size.Z,.04f,20f);
			}
			finally{scene.Free();}
		}
		_project.Items.Add(item);_selectedId=item.Id;RebuildItems();ShowObjects();MarkDirty();
	}

	private void ImportImageUrl()
	{
		if(_pendingImageUrl!=null){_status.Text="An image download is already running.";return;}
		var input = _imageUrlInput?.Text.Trim();
		if (!Uri.TryCreate(input,UriKind.Absolute,out var uri) || (uri.Scheme!="https"&&uri.Scheme!="http"))
		{ _status.Text="Enter an http(s) product page or image URL.";return; }
		var error = _imageRequest.Request(uri.ToString(),new[]{"User-Agent: Mozilla/5.0 (compatible; HomeformStudio/0.1)","Accept: image/webp,image/png,image/jpeg,text/html;q=0.9,*/*;q=0.8"});
		if(error!=Error.Ok){_status.Text="Image download could not start.";return;}
		_pendingImageUrl=uri;
		_downloadingProductImage=false;
		_pendingProductDimensions=null;
		_status.Text="Downloading image…";
	}

	private void DownloadProductImage(Uri imageUri)
	{
		var error=_imageRequest.Request(imageUri.ToString(),new[]{"User-Agent: Mozilla/5.0 (compatible; HomeformStudio/0.1)","Accept: image/webp,image/png,image/jpeg,*/*;q=0.5"});
		if(error==Error.Ok)return;
		_pendingImageUrl=null;_downloadingProductImage=false;_pendingProductDimensions=null;
		_status.Text="Product image download could not start.";
	}

	private void OnImageDownload(long result,long responseCode,string[] headers,byte[] body)
	{
		var source=_pendingImageUrl;
		if(result!=(long)HttpRequest.Result.Success || responseCode<200 || responseCode>=300 || body.Length==0)
		{ _pendingImageUrl=null;_downloadingProductImage=false;_pendingProductDimensions=null;_status.Text="Image download failed. Try a direct image address.";return; }
		var image=new Image();
		Error error=Error.FileUnrecognized;
		if(body.Length>=8&&body[0]==137&&body[1]==80&&body[2]==78&&body[3]==71)error=image.LoadPngFromBuffer(body);
		else if(body.Length>=3&&body[0]==255&&body[1]==216&&body[2]==255)error=image.LoadJpgFromBuffer(body);
		else if(body.Length>=12&&body[0]==82&&body[1]==73&&body[2]==70&&body[3]==70&&body[8]==87&&body[9]==69&&body[10]==66&&body[11]==80)error=image.LoadWebpFromBuffer(body);
		if(error!=Error.Ok||image.IsEmpty())
		{
			if(!_downloadingProductImage&&source!=null&&ProductImagePage.TryFindImageUrl(source,body,out var imageUri))
			{
				_pendingProductDimensions=ProductImagePage.TryFindDimensions(body,out var dimensions)?dimensions:null;
				_downloadingProductImage=true;
				_status.Text="Found product image; downloading…";
				Callable.From(()=>DownloadProductImage(imageUri)).CallDeferred();
				return;
			}
			_pendingImageUrl=null;_downloadingProductImage=false;_pendingProductDimensions=null;
			_status.Text="No supported product image found. Try a direct PNG, JPEG or WebP address.";
			return;
		}
		var productDimensions=_pendingProductDimensions;
		_pendingImageUrl=null;_downloadingProductImage=false;_pendingProductDimensions=null;
		var directory=ProjectSettings.GlobalizePath("user://imports");
		if(DirAccess.MakeDirRecursiveAbsolute(directory)!=Error.Ok){_status.Text="Cannot create image cache.";return;}
		var path=Path.Combine(directory,Guid.NewGuid().ToString("N")+".png");
		if(image.SavePng(path)!=Error.Ok){_status.Text="Cannot save downloaded image.";return;}
		RunHistoryEdit("image-url:"+path,()=>
		{
			ImportAsset(path,"photo");
			if(productDimensions is { } dimensions)
			{
				var imported=_project.Items.Last();
				imported.Width=Mathf.Clamp(dimensions.Width,.1f,20f);
				imported.Height=Mathf.Clamp(dimensions.Height,.02f,8f);
				imported.Depth=Mathf.Clamp(dimensions.Depth,.04f,20f);
				RebuildItems();
			}
			var name=source==null?"Imported image":Path.GetFileNameWithoutExtension(source.AbsolutePath);
			_project.Items.Last().Name=string.IsNullOrWhiteSpace(name)?"Imported image":Uri.UnescapeDataString(name);
			MarkDirty();
		});
		ShowObjects();
		_status.Text=productDimensions.HasValue?"Image imported with product dimensions":"Image imported";
	}

	private void SaveProjectWithDialog()
	{
		if(_projectPath==null)OpenDialog("project-save");else SaveProject(_projectPath);
	}

	private void SaveProject(string path)
	{
		BreakUndoMerge();
		if(!path.EndsWith(".json",StringComparison.OrdinalIgnoreCase))path+=".homeform.json";
		_project.Name=string.IsNullOrWhiteSpace(_projectName.Text)?"My home":_projectName.Text.Trim();
		RecordHistory();
		var folder=Path.GetDirectoryName(path)!;
		var assetFolder=Path.Combine(folder,Path.GetFileNameWithoutExtension(path)+"_assets");
		Directory.CreateDirectory(assetFolder);
		var clone=JsonSerializer.Deserialize<HomeProject>(JsonSerializer.Serialize(_project))!;
		foreach(var item in clone.Items)
		{
			if(string.IsNullOrWhiteSpace(item.AssetPath))continue;
			if(!System.IO.File.Exists(item.AssetPath))continue;
			var target=Path.Combine(assetFolder,item.Id+Path.GetExtension(item.AssetPath));
			if(!Path.GetFullPath(item.AssetPath).Equals(Path.GetFullPath(target),StringComparison.OrdinalIgnoreCase))System.IO.File.Copy(item.AssetPath,target,true);
			item.AssetPath=Path.GetRelativePath(folder,target);
		}
		System.IO.File.WriteAllText(path,JsonSerializer.Serialize(clone,new JsonSerializerOptions{WriteIndented=true}));
		_projectPath=path;_savedHistoryState=JsonSerializer.Serialize(_project);_status.Text="Saved";
	}

	private void LoadProject(string path)
	{
		var data=JsonSerializer.Deserialize<HomeProject>(System.IO.File.ReadAllText(path))??throw new IOException("Invalid project.");
		if(data.Version!=1||data.Room==null||data.Items==null||data.Room.Width<1||data.Room.Width>30||data.Room.Depth<1||data.Room.Depth>30||data.Room.Height<1.8f||data.Room.Height>8)
			throw new IOException("Unsupported or invalid project.");
		if(data.Items.Any(i=>i.Width<=0||i.Depth<=0||i.Height<=0||i.Width>30||i.Depth>30||i.Height>8))
			throw new IOException("Project contains an invalid object.");
		var folder=Path.GetDirectoryName(path)!;
		foreach(var item in data.Items)if(!string.IsNullOrWhiteSpace(item.AssetPath)&&!Path.IsPathRooted(item.AssetPath))item.AssetPath=Path.GetFullPath(Path.Combine(folder,item.AssetPath));
		ResetNavigation();_project=data;_projectPath=path;_selectedId=null;_projectName.Text=data.Name;RebuildRoom();RebuildItems();ShowRoomControls();UpdateCamera();ResetHistory(true);_status.Text="Opened";
	}
}
