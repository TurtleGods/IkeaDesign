using Godot;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Homeform;

public partial class Main : Control
{
	private static readonly HashSet<string> SupportedItemKinds = new(StringComparer.Ordinal)
	{
		"box", "person", "floorzone", "ceilingpanel", "sofa", "table", "cabinet", "sink", "cooktop",
		"fridge", "bed", "chair", "shelf", "light", "lightstrip", "wall", "column", "doorway", "slidingdoor", "windowwall", "model"
	};
	private HomeProject _project = B9FloorPlan.Create();
	private string? _projectPath;
	private string? _selectedId;
	private string _pendingImport = "";
	private readonly Dictionary<string, Node3D> _itemNodes = new();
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
	private string? _dialogDirectory;
	private string? _pendingExportId;
	private bool _topView = true;
	private bool _roomLightsEnabled;
	private bool _dragging;
	private bool _orbiting;
	private Vector2 _lastMouse;
	private Vector3 _dragOffset;
	private float _yaw = .7f;
	private float _pitch = .58f;
	private float _distance = 10.5f;
	private string? _selectedRoomSurface;
	private string? _draggingRoomSurface;
	private Vector3 _roomDragStart;
	private float _roomDragInitialSize;

	public override void _Ready()
	{
		_roomLightsEnabled=_project.RoomLightsEnabled;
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
		InitializeUpdates();
		InitializeGraphics();
	}

	private void BuildWorld()
	{
		var world = new Node3D(); _viewport.AddChild(world);
		_roomRoot = new Node3D(); world.AddChild(_roomRoot);
		_itemRoot = new Node3D(); world.AddChild(_itemRoot);
		_camera = new Camera3D { Current = true, Fov = 42, Near = .05f, Far = 100 };
		world.AddChild(_camera);
		var environment = new WorldEnvironment();
		environment.Environment = new Godot.Environment { BackgroundMode = Godot.Environment.BGMode.Color, BackgroundColor = new Color("#e9e6df"), AmbientLightSource = Godot.Environment.AmbientSource.Color, AmbientLightColor = Colors.White, AmbientLightEnergy = .78f };
		world.AddChild(environment); _lightingEnvironment=environment;
		var sun = new DirectionalLight3D { RotationDegrees = new Vector3(-75, -30, 0), LightEnergy = .17f, ShadowEnabled = true, ShadowOpacity = .5f, DirectionalShadowMaxDistance = 28 };
		world.AddChild(sun); _editorSun=sun; ApplyLightingEnvironment();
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
		RefreshStructureLock();
		InvalidateWalkNavigation();
		Clear(_roomRoot);
		var r = _project.Room;
		_roomRoot.Position=r.UseDefaultShell ? new Vector3(r.CenterX,0,r.CenterZ) : Vector3.Zero;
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
		BuildWorkspaceGrid();
		RoomSurfaceBox(new Vector3(r.Width, .08f, r.Depth), new Vector3(0, -.04f, 0), r.FloorColor, "Floor");
		BuildRoomWall(r, "Back");
		BuildRoomWall(r, "Left");
		// Every project type draws its ceiling only in walk mode; the other views look into the room from above.
		if (_walkMode)
		{
			var ceiling = Box(_roomRoot, new Vector3(r.Width, .06f, r.Depth), new Vector3(0, r.Height, 0), r.CeilingColor);
			ceiling.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
			var material = (StandardMaterial3D)ceiling.MaterialOverride;
			material.CullMode = BaseMaterial3D.CullModeEnum.Front;
		}
		if(_topView && string.IsNullOrEmpty(r.FloorSurface?.Material)) for (float x = -r.Width/2; x <= r.Width/2 + .01f; x += .5f)
			Box(_roomRoot, new Vector3(.006f, .002f, r.Depth), new Vector3(x, .005f, 0), "#b5b3aa");
		if(_topView && string.IsNullOrEmpty(r.FloorSurface?.Material)) for (float z = -r.Depth/2; z <= r.Depth/2 + .01f; z += .5f)
			Box(_roomRoot, new Vector3(r.Width, .002f, .006f), new Vector3(0, .005f, z), "#b5b3aa");
	}

	private void BuildWorkspaceGrid()
	{
		if(_topView || _walkMode || _project.LightsOnly) return;
		var ground=Box(_roomRoot,new Vector3(40,.02f,40),new Vector3(0,-.12f,0),"#e8e5df");
		ground.CastShadow=GeometryInstance3D.ShadowCastingSetting.Off;
		var lines=new ImmediateMesh();
		lines.SurfaceBegin(Mesh.PrimitiveType.Lines);
		for(float coordinate=-20;coordinate<=20;coordinate+=1f)
		{
			lines.SurfaceAddVertex(new Vector3(coordinate,-.104f,-20));
			lines.SurfaceAddVertex(new Vector3(coordinate,-.104f,20));
			lines.SurfaceAddVertex(new Vector3(-20,-.104f,coordinate));
			lines.SurfaceAddVertex(new Vector3(20,-.104f,coordinate));
		}
		lines.SurfaceEnd();
		_roomRoot.AddChild(new MeshInstance3D { Mesh=lines,CastShadow=GeometryInstance3D.ShadowCastingSetting.Off,
			MaterialOverride=new StandardMaterial3D { AlbedoColor=new Color(.76f,.73f,.68f,.45f),Transparency=BaseMaterial3D.TransparencyEnum.Alpha,ShadingMode=BaseMaterial3D.ShadingModeEnum.Unshaded } });
	}

	private MeshInstance3D RoomSurfaceBox(Vector3 size,Vector3 position,string color,string surface)
	{
		var mesh=Box(_roomRoot,size,position,color);
		if(surface=="Floor") ApplySurface(mesh,_project.Room.FloorSurface);
		else if(color==_project.Room.WallColor) ApplySurface(mesh,_project.Room.WallSurface);
		var body=new StaticBody3D();
		body.SetMeta("room_surface",surface);
		body.Position=position;
		body.AddChild(new CollisionShape3D { Shape=new BoxShape3D { Size=size } });
		_roomRoot.AddChild(body);
		if(_selectedRoomSurface==surface)
		{
			var outlineRoot=new Node3D { Position=position };
			_roomRoot.AddChild(outlineRoot);
			AddSelection(outlineRoot,new ItemData { Kind="ceilingpanel",Width=size.X,Height=size.Y,Depth=size.Z });
		}
		return mesh;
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
			? RoomSurfaceBox(new Vector3(length, height, thickness), new Vector3(along, elevation, -room.Depth / 2), color, "Back")
			: RoomSurfaceBox(new Vector3(thickness, height, length), new Vector3(-room.Width / 2, elevation, along), color, "Left");

	private void RebuildItems()
	{
		InvalidateWalkNavigation();
		SyncSeatedPeople();
		// Walk mode ends before the items are built when its person is gone: lighting depends on the mode.
		bool walking=_walkMode;
		if(walking && ActivePerson==null) _walkMode=false;
		Clear(_itemRoot); _itemNodes.Clear(); ClearBounceLights();
		foreach (var item in _project.Items) CreateItem(item);
		if(walking)
		{
			if(!_walkMode)
			{
				_walkPath.Clear();
				_movementKeys.Clear();
				RebuildRoom();
				UpdateNavigationHint();
			}
			UpdateCamera();
		}
	}

	private Node3D CreateItem(ItemData item,bool preview=false)
	{
		var root = new Node3D { Name = item.Id, Position = new Vector3(item.X, item.Y, item.Z), Rotation = new Vector3(0, item.Rotation, 0) };
		if(preview) _itemRoot.GetParent().AddChild(root);
		else { _itemRoot.AddChild(root); _itemNodes[item.Id] = root; }
		var w = item.Width; var d = item.Depth; var h = item.Height;
		switch (item.Kind)
		{
			case "person": root.AddChild(BuildPerson(item)); break;
			case "floorzone":
				Box(root, new Vector3(w,h,d), new Vector3(0,-h/2+.015f,0), item.Color);
				if (_topView && !string.IsNullOrWhiteSpace(item.PlanLabel))
				{
					root.AddChild(new Label3D { Text=item.PlanLabel, Font=_fontRegular, FontSize=48, PixelSize=.0035f, Modulate=new Color("#333b35"), OutlineSize=0, Position=new Vector3(0,.08f,0), RotationDegrees=new Vector3(-90,0,0) });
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
				var lightColor=LightTemperature.ColorFor(LightTemperature.Resolve(item));
				Box(root,new Vector3(w,.07f,d),new Vector3(0,h-.035f,0),"#e2e3df");
				var bulb = new MeshInstance3D { Name="CeilingBulb",Mesh = new SphereMesh { Radius = Math.Min(w,d)*.35f, Height = Math.Min(w,d)*.7f }, Position = new Vector3(0,h-.13f,0),CastShadow=GeometryInstance3D.ShadowCastingSetting.Off };
				bulb.MaterialOverride = new StandardMaterial3D { AlbedoColor = lightColor, EmissionEnabled = _roomLightsEnabled && item.LightEnabled, Emission = lightColor, EmissionEnergyMultiplier = item.Brightness };
				root.AddChild(bulb);
				var light = new OmniLight3D { Position = bulb.Position, LightColor = lightColor, LightEnergy = item.Brightness, OmniRange = item.LightRange, ShadowEnabled = item.CastShadows, Visible = _roomLightsEnabled && item.LightEnabled };
				ConfigureFixtureShadows(light,item);
				root.AddChild(light);
				break;
			case "lightstrip": BuildLightStrip(root,item); break;
			case "wall":
				Box(root,new Vector3(w,h,d),new Vector3(0,h/2,0),item.Color);
				break;
			case "doorway": BuildOpeningWall(root,item,false); break;
			case "slidingdoor": BuildOpeningWall(root,item,false); break;
			case "windowwall": BuildOpeningWall(root,item,true); break;
			case "model": BuildModel(root,item); AddFixtureLight(root,item); break;
			default: Box(root,new Vector3(w,h,d),new Vector3(0,h/2,0),item.Color); break;
		}
		ApplyItemSurface(root,item);
		if(preview) return root;
		AddBounceLights(root,item);
		var hit = new StaticBody3D(); hit.SetMeta("item_id", item.Id); root.AddChild(hit);
		float centerY = item.Kind == "floorzone" ? -h/2+.015f : item.Kind == "ceilingpanel" ? 0 : h/2;
		var shape = new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(Math.Max(w,.1f),Math.Max(h,.1f),Math.Max(d,.1f)) }, Position = new Vector3(0,centerY,0) };
		hit.AddChild(shape);
		if (_selectedId == item.Id) AddSelection(root,item);
		if (_walkMode && item.Id==_activePersonId) root.Visible=false;
		return root;
	}

	private void BuildOpeningWall(Node3D root,ItemData item,bool window,bool shadowGeometry=false)
	{
		float w=item.Width,d=item.Depth,h=item.Height;
		float opening=Mathf.Clamp(item.OpeningWidth,.3f,Math.Max(.3f,w-.02f));
		float bottom=window?Mathf.Clamp(item.SillHeight,.15f,Math.Max(.15f,h-.45f)):0;
		float openingHeight=Mathf.Clamp(item.OpeningHeight,.3f,Math.Max(.3f,h-bottom-.15f));
		float side=Math.Max(.01f,(w-opening)/2);
		if (_topView && !shadowGeometry)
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
			var occluder=new Node3D { Name="FullHeightWallOccluder" }; root.AddChild(occluder);
			BuildOpeningWall(occluder,item,window,true);
			foreach(var mesh in occluder.FindChildren("*","MeshInstance3D",true,false).OfType<MeshInstance3D>())
			{
				if(mesh.MaterialOverride is BaseMaterial3D material && material.Transparency!=BaseMaterial3D.TransparencyEnum.Disabled)
					mesh.Visible=false;
				else mesh.CastShadow=GeometryInstance3D.ShadowCastingSetting.ShadowsOnly;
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

	private void BuildModel(Node3D root, ItemData item)
	{
		if (!System.IO.File.Exists(item.AssetPath)) { Box(root,new Vector3(item.Width,item.Height,item.Depth),new Vector3(0,item.Height/2,0),"#b5c2b6"); return; }
		var doc = new GltfDocument(); var state = new GltfState();
		if (doc.AppendFromFile(item.AssetPath,state) != Error.Ok) { Box(root,new Vector3(item.Width,item.Height,item.Depth),new Vector3(0,item.Height/2,0),"#b5c2b6"); return; }
		var model = doc.GenerateScene(state) as Node3D;
		if (model == null) return;
		root.AddChild(model);
		if (IsHanging(item)) { LayoutHangingModel(model,item); return; }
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
		outline.MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color("#2875c7"), ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded };
		root.AddChild(outline);
	}

	private void AddRoomOpening(string wall,bool isWindow)
	{
		_project.Room.Openings ??= new List<RoomOpeningData>();
		_project.Room.Openings.Add(new RoomOpeningData { Wall=wall, IsWindow=isWindow,
			Height=isWindow?1.1f:2.1f, Width=isWindow?1.2f:.9f });
		RebuildRoom();ShowRoomControls();MarkDirty();
	}

	private void AddItem(string kind,string label)
		=> CommitPlacedItem(CreateBuiltinItem(kind,label));

	private ItemData CreateBuiltinItem(string kind,string label)
	{
		if(kind=="lightstrip") return new ItemData { Kind=kind,Name=label,Width=2,Height=.03f,Depth=.035f,Y=Math.Max(0,_project.Room.Height-.05f),ColorTemperatureKelvin=LightTemperature.DefaultKelvin,Brightness=2,LightRange=5 };
		var dimensions=kind switch {"floorzone"=>new Vector3(2.4f,.04f,2.4f),"ceilingpanel"=>new Vector3(2.4f,.06f,2.4f),"sofa"=>new Vector3(2.0f,.78f,.9f),"table"=>new Vector3(1.2f,.42f,.7f),"chair"=>new Vector3(.55f,.85f,.55f),"bed"=>new Vector3(1.6f,.65f,2f),"cabinet"=>new Vector3(1.8f,.9f,.6f),"sink"=>new Vector3(.9f,.9f,.6f),"cooktop"=>new Vector3(.9f,.9f,.6f),"fridge"=>new Vector3(.7f,1.9f,.7f),"wall" or "doorway" or "windowwall"=>new Vector3(2.4f,_project.Room.Height,.12f),"light"=>new Vector3(.24f,_project.Room.Height,.24f),_=>new Vector3(1f,1.8f,.35f)};
		var item=new ItemData { Kind=kind,Name=label,Width=dimensions.X,Height=dimensions.Y,Depth=dimensions.Z,Y=kind=="ceilingpanel"?_project.Room.Height:0 };
		if(kind=="light") item.ColorTemperatureKelvin=LightTemperature.DefaultKelvin;
		if(kind=="wall"||kind=="doorway"||kind=="windowwall")item.Color=_project.Room.WallColor;
		if(kind=="floorzone")item.Color=_project.Room.FloorColor;
		if(kind=="ceilingpanel")item.Color=_project.Room.CeilingColor;
		if(kind=="windowwall"){item.OpeningWidth=1.2f;item.OpeningHeight=1.1f;item.SillHeight=.85f;}
		return item;
	}

	private void SelectItem(string? id) { CancelItemPlacement();BreakUndoMerge();bool hadRoomSurface=_selectedRoomSurface!=null;_selectedRoomSurface=null;_historyRoomSurface=null;_selectedId=id;_historySelection=id;if(hadRoomSurface)RebuildRoom();RebuildItems();ShowInspector();RevealSelectedRow(); }
	private void SelectRoomSurface(string surface)
	{
		CancelItemPlacement();
		BreakUndoMerge();
		_selectedId=null;
		_historySelection=null;
		_selectedRoomSurface=surface;
		_historyRoomSurface=surface;
		RebuildItems();
		RebuildRoom();
		ShowRoomControls();
	}
	private void UpdateItem(ItemData item,Action<ItemData> update) { if(IsItemLocked(item))return;update(item);if(_walkMode && item.Kind=="floorzone")RebuildRoom();RebuildItems();MarkDirty(); }
	private void MarkDirty() { if(_restoringHistory)return;RecordHistory();RefreshObjectGroups();_status.Text=_historyState==_savedHistoryState?"已儲存":"尚未儲存"; }
	private void NewBlankProject() => StartProject(new HomeProject { Items=new List<ItemData>() });
	private void NewProject() => StartProject(B9FloorPlan.Create());
	private void StartProject(HomeProject project) { ResetNavigation();_project=project;RestoreLightingState();_projectPath=null;_selectedId=null;_selectedRoomSurface=null;_topView=true;_distance=Math.Max(_project.Room.Width,_project.Room.Depth)*1.9f;_projectName.Text=_project.Name;RebuildRoom();RebuildItems();ShowRoomControls();UpdateCamera();ResetHistory();MarkDirty(); }

	private void SetView(bool topView)
	{
		if(_walkMode) ExitWalk();
		_topView=topView;
		RebuildRoom();
		RebuildItems();
		UpdateCamera();
		BuildPlacementPreview();
	}

	private void UpdateCamera()
	{
		if(_camera==null)return;
		UpdateViewButtons();
		if(_walkMode && ActivePerson is { } person)
		{
			_camera.Projection=Camera3D.ProjectionType.Perspective;
			_camera.Fov=65;
			float eyeHeight = SeatOf(person) is { } seat
				? SeatTop(seat) + .65f * person.Height / 1.70f
				: person.Height * .93f;
			_camera.Position=new Vector3(person.X,person.Y+eyeHeight,person.Z);
			if (SeatOf(person) is { } tiltedSeat && Math.Abs(SeatTilt(tiltedSeat)) > .0001f)
			{
				float scale = person.Height / 1.70f, tilt = SeatTilt(tiltedSeat);
				var offset = new Vector3(0, HipSurfaceHeight(tiltedSeat, scale) + .65f * scale * Mathf.Cos(tilt),
					-PersonModel.HipsBack * scale - .65f * scale * Mathf.Sin(tilt)).Rotated(Vector3.Up, tiltedSeat.Rotation);
				_camera.Position = new Vector3(person.X, person.Y, person.Z) + offset;
			}
			_camera.Rotation=new Vector3(_walkPitch,_walkYaw,0);
			return;
		}
		_camera.Fov=42;
		if(_topView)
		{
			_camera.Projection=Camera3D.ProjectionType.Orthogonal;
			if(_planSize<=0) _planSize=Math.Max(_project.Room.Width,_project.Room.Depth)+2;
			_camera.Size=_planSize;
			_camera.Position=new Vector3(_cameraOffset.X+_project.Room.CenterX,12,_cameraOffset.Z+_project.Room.CenterZ);
			_camera.Rotation=new Vector3(-Mathf.Pi/2,0,0);
		}
		else
		{
			_camera.Projection=Camera3D.ProjectionType.Perspective;
			var target=new Vector3(_cameraOffset.X+_project.Room.CenterX,_project.Room.Height*.3f,_cameraOffset.Z+_project.Room.CenterZ);
			_camera.Position=target+new Vector3(Mathf.Sin(_yaw)*Mathf.Cos(_pitch),Mathf.Sin(_pitch),Mathf.Cos(_yaw)*Mathf.Cos(_pitch))*_distance;
			_camera.LookAt(target);
		}
		if(_placementScreen is { } screen) UpdatePlacementAt(screen);
	}

	public override void _Input(InputEvent input)
	{
		if(HandlePlacementInput(input)){GetViewport().SetInputAsHandled();return;}
		if(HandleUndoKey(input)){GetViewport().SetInputAsHandled();return;}
		if(HandleSaveKey(input)){GetViewport().SetInputAsHandled();return;}
		if(HandleDeleteKey(input)){GetViewport().SetInputAsHandled();return;}
		if(HandleNavigationKey(input)){GetViewport().SetInputAsHandled();return;}
		if (!_dragging && _draggingRoomSurface==null && _resizeDrag==null && !_orbiting && !_panning) return;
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
		bool wasDraggingRoom = _draggingRoomSurface!=null;
		if(_resizeDrag!=null) EndResize();
		_dragging = false;
		_draggingRoomSurface = null;
		_orbiting = false;
		_panning = false;
		_movementKeys.Clear();
		_walkPath.Clear();
		BreakUndoMerge();
		if (wasDraggingRoom) ShowRoomControls();
		else if (wasDragging) ShowInspector();
	}

	private void OnViewportInput(InputEvent input)
	{
		if(HandleResizeInput(input)) return;
		if(HandleNavigationPointer(input)) return;
		if(input is InputEventMouseButton button)
		{
			if(button.ButtonIndex==MouseButton.WheelUp && button.Pressed){_distance=Math.Max(2,_distance*.9f);if(_topView)_planSize=Math.Max(2,_camera.Size*.9f);UpdateCamera();return;}
			if(button.ButtonIndex==MouseButton.WheelDown && button.Pressed){_distance=Math.Min(30,_distance*1.1f);if(_topView)_planSize=Math.Min(40,_camera.Size*1.1f);UpdateCamera();return;}
			if(button.ButtonIndex==MouseButton.Right){_orbiting=button.Pressed;_lastMouse=button.Position;return;}
			if(button.ButtonIndex==MouseButton.Left)
			{
				if(!button.Pressed)
				{
					if(_draggingRoomSurface!=null) ShowRoomControls();
					else if(_dragging) ShowInspector();
					_dragging=false;_draggingRoomSurface=null;BreakUndoMerge();return;
				}
				var hit=PickEditable(button.Position);
				if(hit.TryGetValue("collider",out var colliderValue) && colliderValue.AsGodotObject() is StaticBody3D collider && collider.HasMeta("item_id"))
				{
					var id=collider.GetMeta("item_id").AsString();SelectItem(id);
					var item=_project.Items.First(x=>x.Id==id);
					if(FloorPoint(button.Position,out var point)){_dragOffset=new Vector3(item.X,0,item.Z)-point;_dragging=true;}
				}
				else if(hit.TryGetValue("collider",out colliderValue) && colliderValue.AsGodotObject() is StaticBody3D roomCollider && roomCollider.HasMeta("room_surface"))
				{
					var surface=roomCollider.GetMeta("room_surface").AsString();
					SelectRoomSurface(surface);
					if(surface!="Floor" && FloorPoint(button.Position,out var start))
					{
						_draggingRoomSurface=surface;
						_roomDragStart=start;
						_roomDragInitialSize=surface=="Back" ? _project.Room.Depth : _project.Room.Width;
					}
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
					if(item!=null && !IsItemLocked(item))
					{
						var bounds=WalkNavigation.FloorBounds(_project);
						item.X=Mathf.Clamp(point.X+_dragOffset.X,bounds.Position.X+.1f,bounds.End.X-.1f);
						item.Z=Mathf.Clamp(point.Z+_dragOffset.Z,bounds.Position.Y+.1f,bounds.End.Y-.1f);
						_itemNodes[item.Id].Position=new Vector3(item.X,item.Y,item.Z);
						InvalidateWalkNavigation();
						MarkDirty();
					}
			}
			if(!_project.StructuresLocked && _draggingRoomSurface is { } surface && FloorPoint(motion.Position,out var roomPoint))
			{
				var delta=surface=="Back" ? roomPoint.Z-_roomDragStart.Z : roomPoint.X-_roomDragStart.X;
				var size=Mathf.Clamp(_roomDragInitialSize-delta*2,1,30);
				if(surface=="Back" && !Mathf.IsEqualApprox(size,_project.Room.Depth)) _project.Room.Depth=size;
				else if(surface=="Left" && !Mathf.IsEqualApprox(size,_project.Room.Width)) _project.Room.Width=size;
				else { _lastMouse=motion.Position;return; }
				RebuildRoom();UpdateCamera();MarkDirty();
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
		_fileDialog.Filters=purpose switch {"material-pack"=>new[]{"*.zip ; Homeform 材質套件"},"model-pack"=>new[]{"*.zip ; Homeform 物件套件"},"model" or "model-export"=>new[]{"*.glb ; GLB 模型"},_=>new[]{"*.homeform.json,*.json ; Homeform 專案"}};
		_fileDialog.Title=purpose switch {"material-pack"=>"安裝材質套件 ZIP","model-pack"=>"安裝物件套件 ZIP","model"=>"匯入 GLB 模型","model-export"=>"將選取的物件匯出為 GLB","project-open"=>"開啟專案",_=>"儲存專案"};
		// Without this the dialog opens in the process folder, which on macOS is inside the .app bundle.
		_fileDialog.CurrentDir=PackLocations.DialogDirectory(_dialogDirectory,_projectPath,OS.GetSystemDir(OS.SystemDir.Documents));
		if(purpose=="project-save") _fileDialog.CurrentFile=(string.IsNullOrWhiteSpace(_projectName.Text)?"我的家":_projectName.Text.Trim())+".homeform.json";
		_fileDialog.PopupCentered(new Vector2I(850,600));
	}

	private void OnFileSelected(string path)
	{
		try
		{
			if(_pendingImport is "project-save" or "model-export" && PackLocations.InsideBundle(path))
				throw new IOException("不能儲存在應用程式（.app）內部，更新時會被刪除。請改選「文件」等其他資料夾。");
			_dialogDirectory=Path.GetDirectoryName(Path.GetFullPath(path));
			switch(_pendingImport)
			{
				case "model": BeginItemPlacement(PrepareAsset(path,"model"));break;
				case "model-pack": _ = PreviewModelPack(path);break;
				case "material-pack": InstallMaterialPack(path);break;
				case "model-export": if(_pendingExportId!=null)ExportItem(_pendingExportId,path);_pendingExportId=null;break;
				case "project-open": LoadProject(path);break;
				case "project-save": SaveProject(path);break;
			}
		}
		catch(Exception ex){_status.Text="錯誤："+ex.Message;GD.PushError(ex.ToString());}
	}

	private void ExportItem(string id,string path)
	{
		if(!_itemNodes.TryGetValue(id,out var source))throw new IOException("選取的物件已不存在。");
		if(!path.EndsWith(".glb",StringComparison.OrdinalIgnoreCase))path+=".glb";
		var scene=new Node3D { Name="HomeformObject" };
		try
		{
			if(CopyVisuals(source,scene)==0)throw new IOException("選取的物件沒有 3D 幾何。");
			var document=new GltfDocument();var state=new GltfState();
			if(document.AppendFromScene(scene,state)!=Error.Ok || document.WriteToFilesystem(state,path)!=Error.Ok)
				throw new IOException("無法匯出 GLB 模型。");
			if (_project.Items.FirstOrDefault(i => i.Id == id)?.Properties is { } properties)
			{
				var exported = properties.Copy();
				var item = _project.Items.First(i => i.Id == id);
				if (exported.Light is { } light)
				{
					light.Enabled = item.EmitsLight; light.Lumens = item.Brightness * LumensPerEnergy;
					light.Range = item.LightRange; light.ColorTemperatureKelvin = LightTemperature.Resolve(item);
				}
				FurnitureProperties.WriteGlb(path, exported);
			}
			_status.Text="物件已匯出";
		}
		finally{scene.Free();}
	}

	private static string ModelLibraryDirectory => ProjectSettings.GlobalizePath("user://model-library");

	private string SaveItemToLibrary(string id,string directory)
	{
		var item=_project.Items.FirstOrDefault(x=>x.Id==id)??throw new IOException("選取的物件已不存在。");
		Directory.CreateDirectory(directory);
		var name=new string(item.Name.Where(c=>char.IsLetterOrDigit(c)||c is ' ' or '-' or '_').Take(60).ToArray()).Trim();
		if(name.Length==0)name="物件";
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
		try{SaveItemToLibrary(id,ModelLibraryDirectory);ShowObjects();_status.Text="已存入我的模型庫";}
		catch(Exception ex){_status.Text="存入模型庫失敗："+ex.Message;GD.PushError(ex.ToString());}
	}

	private void ImportLibraryModel(string path)
	{
		try{ImportAsset(path,"model");_project.Items.Last().Name=LibraryDisplayName(path);ShowObjects();}
		catch(Exception ex){_status.Text="從模型庫匯入失敗："+ex.Message;GD.PushError(ex.ToString());}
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
		=> CommitPlacedItem(PrepareAsset(path,kind));

	private ItemData PrepareAsset(string path,string kind)
	{
		if(kind!="model" || !Path.GetExtension(path).Equals(".glb",StringComparison.OrdinalIgnoreCase))
			throw new IOException("僅支援匯入 GLB 模型。");
		if(!System.IO.File.Exists(path))throw new IOException("檔案不存在。");
		var item=new ItemData { Kind=kind,Name=Path.GetFileNameWithoutExtension(path),AssetPath=path,Width=1.2f,Depth=1.2f,Height=1.2f };
		if(kind=="model") item.ColorTemperatureKelvin=LightTemperature.DefaultKelvin;
		if(kind=="model")
		{
			var document=new GltfDocument();var state=new GltfState();
			if(document.AppendFromFile(path,state)!=Error.Ok)throw new IOException("無法讀取 GLB 模型。");
			var scene=document.GenerateScene(state) as Node3D??throw new IOException("GLB 模型沒有 3D 場景。");
			try
			{
				var size=Bounds(scene).Size;
				if(!size.IsFinite()||size.LengthSquared()<.0001f)throw new IOException("GLB 模型沒有可用的幾何。");
				item.Width=Mathf.Clamp(size.X,.1f,20f);
				item.Height=Mathf.Clamp(size.Y,.001f,8f);
				item.Depth=Mathf.Clamp(size.Z,.04f,20f);
			}
			finally{scene.Free();}
		}
		if (kind == "model") item.Properties = FurnitureProperties.ReadGlb(path);
		MountHanging(item);
		ApplyFurnitureDefaults(item);
		PlaceFloorCovering(item);
		return item;
	}

	private bool HandleSaveKey(InputEvent input)
	{
		if(input is not InputEventKey key || !key.Pressed || key.Echo || !key.CtrlPressed || key.ShiftPressed || _fileDialog.Visible) return false;
		if(key.Keycode!=Key.S && key.PhysicalKeycode!=Key.S) return false;
		BreakUndoMerge();
		SaveProjectWithDialog();
		return true;
	}

	private void SaveProjectWithDialog()
	{
		if(_projectPath==null)OpenDialog("project-save");else SaveProject(_projectPath);
	}

	private void SaveProject(string path)
	{
		BreakUndoMerge();
		if(!path.EndsWith(".json",StringComparison.OrdinalIgnoreCase))path+=".homeform.json";
		_project.Name=string.IsNullOrWhiteSpace(_projectName.Text)?"我的家":_projectName.Text.Trim();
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
		_projectPath=path;_savedHistoryState=JsonSerializer.Serialize(_project);_status.Text="已儲存";
	}

	private void LoadProject(string path)
	{
		var data=JsonSerializer.Deserialize<HomeProject>(System.IO.File.ReadAllText(path))??throw new IOException("專案檔無效。");
		if(data.Version!=1||data.Room==null||data.Items==null||data.Room.Width<1||data.Room.Width>30||data.Room.Depth<1||data.Room.Depth>30||data.Room.Height<1.8f||data.Room.Height>8)
			throw new IOException("不支援或無效的專案檔。");
		if(data.Items.Any(i=>i.Width<=0||i.Depth<=0||i.Height<=0||i.Width>30||i.Depth>30||i.Height>8))
			throw new IOException("專案含有無效的物件。");
		if(data.Items.Any(item=>item.Kind=="lightstrip" && (item.StripLedsPerMeter<1 || item.StripLedsPerMeter>1000
			|| !float.IsFinite(item.StripLumensPerMeter) || item.StripLumensPerMeter<0 || item.StripLumensPerMeter>10000
			|| !float.IsFinite(item.StripDimmer) || item.StripDimmer<0 || item.StripDimmer>1)))
			throw new IOException("專案含有無效的燈條規格。");
		foreach (var item in data.Items)
		{
			// Older rooms may still reference the retired, hard-coded catalog sample.
			if (item.Kind == "catalogsofa") item.Kind = "sofa";
			item.Properties?.Validate();
		}
		if(data.Items.Any(item=>!SupportedItemKinds.Contains(item.Kind)))
			throw new IOException("專案含有不支援的物件類型，無法開啟。請使用 GLB 模型。");
		var folder=Path.GetDirectoryName(path)!;
		foreach(var item in data.Items)if(!string.IsNullOrWhiteSpace(item.AssetPath)&&!Path.IsPathRooted(item.AssetPath))item.AssetPath=Path.GetFullPath(Path.Combine(folder,item.AssetPath));
		foreach (var item in data.Items) FurnitureProperties.RestoreMissing(item);
		LightTemperature.Normalize(data);
		ResetNavigation();_project=data;RestoreLightingState();_projectPath=path;_selectedId=null;_selectedRoomSurface=null;_draggingRoomSurface=null;_projectName.Text=data.Name;RebuildRoom();RebuildItems();ShowRoomControls();UpdateCamera();ResetHistory(true);_status.Text="已開啟";
	}
}
