using Godot;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Homeform;

public partial class Main : Control
{
    private HomeProject _project = new();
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
    private HttpRequest _imageRequest = null!;
    private LineEdit? _imageUrlInput;
    private Uri? _pendingImageUrl;
    private bool _topView;
    private bool _dragging;
    private bool _orbiting;
    private Vector2 _lastMouse;
    private Vector3 _dragOffset;
    private float _yaw = .7f;
    private float _pitch = .58f;
    private float _distance = 10.5f;

    public override void _Ready()
    {
        BuildUi();
        BuildWorld();
        RebuildRoom();
        RebuildItems();
        ShowRoomControls();
        UpdateCamera();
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

    private Button Action(string text, Action callback, bool primary = false)
    {
        var button = new Button { Text = text, CustomMinimumSize = new Vector2(0, 37) };
        button.AddThemeStyleboxOverride("normal", Style(primary ? _green : _paper, 7, primary ? null : _line));
        button.AddThemeStyleboxOverride("hover", Style(primary ? new Color("#2f5e50") : new Color("#f1f6f1"), 7, primary ? null : new Color("#b5d1bc")));
        button.AddThemeStyleboxOverride("pressed", Style(new Color("#dceadf"), 7));
        button.AddThemeColorOverride("font_color", primary ? Colors.White : _ink);
        button.AddThemeColorOverride("font_hover_color", primary ? Colors.White : _green);
        button.Pressed += callback;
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
        _projectName.TextChanged += _ => MarkDirty(); headerRow.AddChild(_projectName);
        _status = Text("Local draft", 11, false, _muted); _status.AutowrapMode = TextServer.AutowrapMode.Off; _status.CustomMinimumSize = new Vector2(92, 0); headerRow.AddChild(_status);
        var spacer = new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill }; headerRow.AddChild(spacer);
        headerRow.AddChild(Action("New", NewProject));
        headerRow.AddChild(Action("Open", () => OpenDialog("project-open")));
        headerRow.AddChild(Action("Save project", () => SaveProjectWithDialog(), true));

        var body = new HBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        body.AddThemeConstantOverride("separation", 0); root.AddChild(body);
        _left = Sidebar(body, 294);
        var center = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ExpandFill };
        center.AddThemeConstantOverride("separation", 0); body.AddChild(center);
        var tools = new PanelContainer { CustomMinimumSize = new Vector2(0, 55) };
        tools.AddThemeStyleboxOverride("panel", Style(new Color("#edf0ec"))); center.AddChild(tools);
        var toolsMargin = new MarginContainer(); Pad(toolsMargin, 16, 8, 16, 8); tools.AddChild(toolsMargin);
        var toolsRow = new HBoxContainer(); toolsRow.AddThemeConstantOverride("separation", 8); toolsMargin.AddChild(toolsRow);
        toolsRow.AddChild(Action("3D view", () => { _topView = false; UpdateCamera(); }));
        toolsRow.AddChild(Action("Floor plan", () => { _topView = true; UpdateCamera(); }));
        var hint = Text("Drag objects · Right drag to orbit · Scroll to zoom", 11, false, _muted);
        hint.AutowrapMode = TextServer.AutowrapMode.Off;
        hint.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        toolsRow.AddChild(hint);
        _viewportHost = new SubViewportContainer { Stretch = true, SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ExpandFill };
        _viewportHost.GuiInput += OnViewportInput;
        center.AddChild(_viewportHost);
        _viewport = new SubViewport { Size = new Vector2I(800, 600) };
        _viewportHost.AddChild(_viewport);
        _right = Sidebar(body, 276);

        _fileDialog = new FileDialog { Access = FileDialog.AccessEnum.Filesystem, UseNativeDialog = true };
        _fileDialog.FileSelected += OnFileSelected;
        AddChild(_fileDialog);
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
        environment.Environment = new Godot.Environment { BackgroundMode = Godot.Environment.BGMode.Color, BackgroundColor = new Color("#e9ece9"), AmbientLightSource = Godot.Environment.AmbientSource.Color, AmbientLightColor = Colors.White, AmbientLightEnergy = .65f };
        world.AddChild(environment);
        var sun = new DirectionalLight3D { RotationDegrees = new Vector3(-55, -30, 0), LightEnergy = 1.4f, ShadowEnabled = true };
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
        Clear(_roomRoot);
        var r = _project.Room;
        Box(_roomRoot, new Vector3(r.Width, .08f, r.Depth), new Vector3(0, -.04f, 0), r.FloorColor);
        BuildRoomWall(r, "Back");
        BuildRoomWall(r, "Left");
        if (r.ShowCeiling)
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
        Clear(_itemRoot); _itemNodes.Clear();
        foreach (var item in _project.Items) CreateItem(item);
    }

    private void CreateItem(ItemData item)
    {
        var root = new Node3D { Name = item.Id, Position = new Vector3(item.X, item.Y, item.Z), Rotation = new Vector3(0, item.Rotation, 0) };
        _itemRoot.AddChild(root); _itemNodes[item.Id] = root;
        var w = item.Width; var d = item.Depth; var h = item.Height;
        switch (item.Kind)
        {
            case "floorzone":
                Box(root, new Vector3(w,h,d), new Vector3(0,-h/2+.015f,0), item.Color);
                break;
            case "ceilingpanel":
                Box(root, new Vector3(w,h,d), Vector3.Zero, item.Color);
                break;
            case "sofa":
                Box(root, new Vector3(w, .22f, d), new Vector3(0, .23f, 0), "#59625b");
                Box(root, new Vector3(w-.12f, .28f, d-.15f), new Vector3(0, .49f, .03f), item.Color);
                Box(root, new Vector3(w, .52f, .18f), new Vector3(0, .66f, -d/2+.09f), item.Color);
                Box(root, new Vector3(.16f, .45f, d), new Vector3(-w/2+.08f, .56f, 0), item.Color);
                Box(root, new Vector3(.16f, .45f, d), new Vector3(w/2-.08f, .56f, 0), item.Color);
                break;
            case "table":
                Box(root, new Vector3(w, .07f, d), new Vector3(0, h-.035f, 0), item.Color);
                foreach (float x in new[] { -w/2+.08f, w/2-.08f }) foreach (float z in new[] { -d/2+.08f, d/2-.08f })
                    Box(root, new Vector3(.07f, Math.Max(.1f,h-.07f), .07f), new Vector3(x, (h-.07f)/2,z), "#5d5047");
                break;
            case "cabinet":
                Box(root, new Vector3(w, h-.04f, d), new Vector3(0, (h-.04f)/2, 0), item.Color);
                Box(root, new Vector3(w+.04f, .04f, d+.04f), new Vector3(0, h-.02f, 0), "#e5dfd4");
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
                bulb.MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(item.Color), EmissionEnabled = true, Emission = new Color(item.Color), EmissionEnergyMultiplier = item.Brightness };
                root.AddChild(bulb);
                var light = new OmniLight3D { Position = new Vector3(0,h-.25f,0), LightColor = new Color(item.Color), LightEnergy = item.Brightness, OmniRange = item.LightRange, ShadowEnabled = item.CastShadows };
                root.AddChild(light);
                break;
            case "wall":
                Box(root,new Vector3(w,h,d),new Vector3(0,h/2,0),item.Color);
                break;
            case "doorway": BuildOpeningWall(root,item,false); break;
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
    }

    private void BuildOpeningWall(Node3D root,ItemData item,bool window)
    {
        float w=item.Width,d=item.Depth,h=item.Height;
        float opening=Mathf.Clamp(item.OpeningWidth,.3f,Math.Max(.3f,w-.2f));
        float bottom=window?Mathf.Clamp(item.SillHeight,.15f,Math.Max(.15f,h-.45f)):0;
        float openingHeight=Mathf.Clamp(item.OpeningHeight,.3f,Math.Max(.3f,h-bottom-.15f));
        float side=Math.Max(.01f,(w-opening)/2);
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
        }
    }

    private void BuildPhoto(Node3D root, ItemData item)
    {
        if (!System.IO.File.Exists(item.AssetPath)) { Box(root,new Vector3(item.Width,item.Height,Math.Max(item.Depth,.04f)),new Vector3(0,item.Height/2,0),"#deded8"); return; }
        var image = Image.LoadFromFile(item.AssetPath);
        if (image == null || image.IsEmpty()) { Box(root,new Vector3(item.Width,item.Height,Math.Max(item.Depth,.04f)),new Vector3(0,item.Height/2,0),"#deded8"); return; }
        var texture = ImageTexture.CreateFromImage(image);
        if (TryPhotoOutline(image,out var outline,out var triangles))
        {
            var front = new SurfaceTool();
            front.Begin(Mesh.PrimitiveType.Triangles);
            front.SetMaterial(new StandardMaterial3D { AlbedoTexture=texture,ShadingMode=BaseMaterial3D.ShadingModeEnum.Unshaded,CullMode=BaseMaterial3D.CullModeEnum.Disabled });
            foreach(int index in triangles)
            {
                var point=outline[index];
                front.SetUV(new Vector2(point.X/image.GetWidth(),point.Y/image.GetHeight()));
                front.AddVertex(PhotoVertex(point,item,image.GetWidth(),image.GetHeight(),item.Depth/2));
            }
            root.AddChild(new MeshInstance3D { Mesh=front.Commit() });
            var sides = new SurfaceTool();
            sides.Begin(Mesh.PrimitiveType.Triangles);
            sides.SetMaterial(new StandardMaterial3D { AlbedoColor=new Color("#c7c9c3"),CullMode=BaseMaterial3D.CullModeEnum.Disabled });
            for(int i=0;i<outline.Length;i++)
            {
                var a=PhotoVertex(outline[i],item,image.GetWidth(),image.GetHeight(),item.Depth/2);
                var b=PhotoVertex(outline[(i+1)%outline.Length],item,image.GetWidth(),image.GetHeight(),item.Depth/2);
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

    private static Vector3 PhotoVertex(Vector2 point, ItemData item, int pixelsWide, int pixelsHigh, float z)
        => new((point.X/pixelsWide-.5f)*item.Width,(1-point.Y/pixelsHigh)*item.Height,z);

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
        int foreground=0;
        for(int y=0;y<maskHeight;y++)for(int x=0;x<maskWidth;x++)
        {
            var pixel=sample.GetPixel(x,y);
            bool isForeground=transparent?pixel.A>.45f:ColorDistance(pixel,background)>.16f;
            if(isForeground){maskImage.SetPixel(x,y,Colors.White);foreground++;}
        }
        if(foreground<12||foreground>maskWidth*maskHeight*.93f)return false;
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
        var has = false; var bounds = new Aabb();
        foreach (var node in Traverse(model)) if (node is MeshInstance3D mesh && mesh.Mesh != null)
        {
            var relative = model.GlobalTransform.AffineInverse() * mesh.GlobalTransform;
            var box = relative * mesh.Mesh.GetAabb();
            bounds = has ? bounds.Merge(box) : box; has = true;
        }
        return bounds;
    }

    private static IEnumerable<Node> Traverse(Node node)
    {
        foreach(Node child in node.GetChildren()) { yield return child; foreach(var descendant in Traverse(child)) yield return descendant; }
    }

    private void AddSelection(Node3D root, ItemData item)
    {
        float centerY = item.Kind == "floorzone" ? -item.Height/2+.015f : item.Kind == "ceilingpanel" ? 0 : item.Height/2;
        var outline = new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(item.Width+.04f,item.Height+.04f,item.Depth+.04f) }, Position = new Vector3(0,centerY,0) };
        outline.MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(.1f,.65f,.45f,.15f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, CullMode = BaseMaterial3D.CullModeEnum.Disabled };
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
        Clear(_left);
        _left.AddChild(Text("DESIGN SPACE", 10, true, _green));
        _left.AddChild(Text("Shape your space.", 23, true));
        _left.AddChild(Text("Build to scale, then make it yours.", 11, false, _muted));
        var tabs = new HBoxContainer(); _left.AddChild(tabs);
        tabs.AddChild(Action("Room", ShowRoomControls)); tabs.AddChild(Action("Objects", ShowObjects)); tabs.AddChild(Action("Import", ShowImport));
        Section(_left,"Room dimensions", "Enter measurements in meters.");
        var r = _project.Room;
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
        Clear(_left);
        _left.AddChild(Text("DESIGN SPACE",10,true,_green));
        _left.AddChild(Text("Objects & furniture",23,true));
        var tabs=new HBoxContainer();_left.AddChild(tabs);
        tabs.AddChild(Action("Room",ShowRoomControls));tabs.AddChild(Action("Objects",ShowObjects));tabs.AddChild(Action("Import",ShowImport));
        Section(_left,"Add to room","Place a piece, then set its exact size.");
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
        Clear(_left);
        _left.AddChild(Text("DESIGN SPACE",10,true,_green));
        _left.AddChild(Text("Bring your own",23,true));
        var tabs=new HBoxContainer();_left.AddChild(tabs);
        tabs.AddChild(Action("Room",ShowRoomControls));tabs.AddChild(Action("Objects",ShowObjects));tabs.AddChild(Action("Import",ShowImport));
        Section(_left,"Import objects","Use local files from any source.");
        _left.AddChild(Action("Import product photo",()=>OpenDialog("photo"),true));
        _left.AddChild(Text("Creates an extruded silhouette when the background is clear; otherwise a textured 3D size proxy. Set its dimensions after import.",11,false,_muted));
        _left.AddChild(new HSeparator());
        _left.AddChild(Text("Direct image URL",12,true));
        _imageUrlInput = new LineEdit { PlaceholderText = "https://…/product.jpg" };
        _left.AddChild(_imageUrlInput);
        _left.AddChild(Action("Import image URL",ImportImageUrl));
        _left.AddChild(Text("Use the image address from IKEA or another site. Product page URLs do not contain the image itself.",10,false,_muted));
        _left.AddChild(new HSeparator());
        _left.AddChild(Action("Import GLB 3D model",()=>OpenDialog("model"),true));
        _left.AddChild(Text("Loads actual geometry and textures from a GLB file.",11,false,_muted));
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
        _right.AddChild(new HSeparator());
        var name = new LineEdit { Text=item.Name };
        name.TextChanged += value=>{item.Name=value;_right.GetChild<Label>(1).Text=value;MarkDirty();};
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
        if(item.Kind=="doorway"||item.Kind=="windowwall")
        {
            Section(_right,"Opening");
            Number(_right,"Opening width",item.OpeningWidth,.3,10,.05,v=>UpdateItem(item,i=>i.OpeningWidth=(float)v));
            Number(_right,"Opening height",item.OpeningHeight,.3,8,.05,v=>UpdateItem(item,i=>i.OpeningHeight=(float)v));
            if(item.Kind=="windowwall")Number(_right,"Sill height",item.SillHeight,.15,4,.05,v=>UpdateItem(item,i=>i.SillHeight=(float)v));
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
        _right.AddChild(Action("Remove object",()=>{_project.Items.Remove(item);_selectedId=null;RebuildItems();ShowObjects();MarkDirty();}));
    }

    private void Number(VBoxContainer parent,string title,double value,double min,double max,double step,Action<double> changed)
    {
        parent.AddChild(Text(title,11,false,_muted));
        var input=new SpinBox { MinValue=min,MaxValue=max,Step=step,Value=value,CustomMinimumSize=new Vector2(0,34) };
        input.ValueChanged += v=>changed(v);parent.AddChild(input);
    }

    private void ColorField(VBoxContainer parent,string title,string value,Action<string> changed)
    {
        var row=new HBoxContainer();parent.AddChild(row);
        var label=Text(title,12);label.SizeFlagsHorizontal=SizeFlags.ExpandFill;row.AddChild(label);
        var picker=new ColorPickerButton { Color=new Color(value),CustomMinimumSize=new Vector2(42,27) };
        picker.ColorChanged+=c=>changed("#"+c.ToHtml(false));row.AddChild(picker);
    }

    private void AddItem(string kind,string label)
    {
        var dimensions=kind switch {"floorzone"=>new Vector3(2.4f,.04f,2.4f),"ceilingpanel"=>new Vector3(2.4f,.06f,2.4f),"sofa"=>new Vector3(2.0f,.78f,.9f),"table"=>new Vector3(1.2f,.42f,.7f),"chair"=>new Vector3(.55f,.85f,.55f),"bed"=>new Vector3(1.6f,.65f,2f),"cabinet"=>new Vector3(1.8f,.9f,.6f),"sink"=>new Vector3(.9f,.9f,.6f),"cooktop"=>new Vector3(.9f,.9f,.6f),"fridge"=>new Vector3(.7f,1.9f,.7f),"wall" or "doorway" or "windowwall"=>new Vector3(2.4f,_project.Room.Height,.12f),"light"=>new Vector3(.24f,2.7f,.24f),_=>new Vector3(1f,1.8f,.35f)};
        var item=new ItemData { Kind=kind,Name=label,Width=dimensions.X,Height=dimensions.Y,Depth=dimensions.Z,Y=kind=="ceilingpanel"?_project.Room.Height:0 };
        if(kind=="wall"||kind=="doorway"||kind=="windowwall")item.Color=_project.Room.WallColor;
        if(kind=="floorzone")item.Color="#b58f70";
        if(kind=="ceilingpanel")item.Color=_project.Room.CeilingColor;
        if(kind=="windowwall"){item.OpeningWidth=1.2f;item.OpeningHeight=1.1f;item.SillHeight=.85f;}
        _project.Items.Add(item);_selectedId=item.Id;RebuildItems();ShowObjects();MarkDirty();
    }

    private void SelectItem(string? id) { _selectedId=id;RebuildItems();ShowInspector(); }
    private void UpdateItem(ItemData item,Action<ItemData> update) { update(item);RebuildItems();MarkDirty(); }
    private void MarkDirty() { _status.Text="Unsaved changes"; }
    private void NewProject() { _project=new HomeProject();_projectPath=null;_selectedId=null;_projectName.Text=_project.Name;RebuildRoom();RebuildItems();ShowRoomControls();MarkDirty(); }

    private void UpdateCamera()
    {
        if(_camera==null)return;
        if(_topView)
        {
            _camera.Projection=Camera3D.ProjectionType.Orthogonal;
            _camera.Size=Math.Max(_project.Room.Width,_project.Room.Depth)+2;
            _camera.Position=new Vector3(0,12,0);
            _camera.Rotation=new Vector3(-Mathf.Pi/2,0,0);
        }
        else
        {
            _camera.Projection=Camera3D.ProjectionType.Perspective;
            var target=new Vector3(0,_project.Room.Height*.3f,0);
            _camera.Position=target+new Vector3(Mathf.Sin(_yaw)*Mathf.Cos(_pitch),Mathf.Sin(_pitch),Mathf.Cos(_yaw)*Mathf.Cos(_pitch))*_distance;
            _camera.LookAt(target);
        }
    }

    private void OnViewportInput(InputEvent input)
    {
        if(input is InputEventMouseButton button)
        {
            if(button.ButtonIndex==MouseButton.WheelUp && button.Pressed){_distance=Math.Max(2,_distance*.9f);if(_topView)_camera.Size=Math.Max(2,_camera.Size*.9f);else UpdateCamera();return;}
            if(button.ButtonIndex==MouseButton.WheelDown && button.Pressed){_distance=Math.Min(30,_distance*1.1f);if(_topView)_camera.Size=Math.Min(40,_camera.Size*1.1f);else UpdateCamera();return;}
            if(button.ButtonIndex==MouseButton.Right){_orbiting=button.Pressed;_lastMouse=button.Position;return;}
            if(button.ButtonIndex==MouseButton.Left)
            {
                if(!button.Pressed){if(_dragging)ShowInspector();_dragging=false;return;}
                var origin=_camera.ProjectRayOrigin(button.Position);
                var direction=_camera.ProjectRayNormal(button.Position);
                var query=PhysicsRayQueryParameters3D.Create(origin,origin+direction*100);
                var hit=_viewport.World3D.DirectSpaceState.IntersectRay(query);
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
                if(item!=null){item.X=Mathf.Clamp(point.X+_dragOffset.X,-_project.Room.Width/2+.1f,_project.Room.Width/2-.1f);item.Z=Mathf.Clamp(point.Z+_dragOffset.Z,-_project.Room.Depth/2+.1f,_project.Room.Depth/2-.1f);_itemNodes[item.Id].Position=new Vector3(item.X,item.Y,item.Z);MarkDirty();}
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
        _fileDialog.FileMode=purpose=="project-save"?FileDialog.FileModeEnum.SaveFile:FileDialog.FileModeEnum.OpenFile;
        _fileDialog.Filters=purpose switch {"photo"=>new[]{"*.png,*.jpg,*.jpeg,*.webp ; Images"},"model"=>new[]{"*.glb ; GLB models"},_=>new[]{"*.homeform.json,*.json ; Homeform projects"}};
        _fileDialog.Title=purpose switch {"photo"=>"Import product photo","model"=>"Import GLB model","project-open"=>"Open home project",_=>"Save home project"};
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
                case "project-open": LoadProject(path);break;
                case "project-save": SaveProject(path);break;
            }
        }
        catch(Exception ex){_status.Text="Error: "+ex.Message;GD.PushError(ex.ToString());}
    }

    private void ImportAsset(string path,string kind)
    {
        if(!System.IO.File.Exists(path))throw new IOException("File does not exist.");
        var item=new ItemData { Kind=kind,Name=Path.GetFileNameWithoutExtension(path),AssetPath=path,Width=1.2f,Depth=kind=="photo"?.12f:1.2f,Height=1.2f };
        if(kind=="photo")
        {
            var image=Image.LoadFromFile(path);
            if(image==null||image.IsEmpty())throw new IOException("Unable to read image.");
            item.Height=Mathf.Clamp(item.Width*image.GetHeight()/Math.Max(1f,image.GetWidth()),.3f,2.5f);
        }
        _project.Items.Add(item);_selectedId=item.Id;RebuildItems();ShowObjects();MarkDirty();
    }

    private void ImportImageUrl()
    {
        var input = _imageUrlInput?.Text.Trim();
        if (!Uri.TryCreate(input,UriKind.Absolute,out var uri) || (uri.Scheme!="https"&&uri.Scheme!="http"))
        { _status.Text="Enter a direct http(s) image URL.";return; }
        var error = _imageRequest.Request(uri.ToString());
        if(error!=Error.Ok){_status.Text="Image download could not start.";return;}
        _pendingImageUrl=uri;
        _status.Text="Downloading image…";
    }

    private void OnImageDownload(long result,long responseCode,string[] headers,byte[] body)
    {
        var source=_pendingImageUrl;
        _pendingImageUrl=null;
        if(result!=(long)HttpRequest.Result.Success || responseCode<200 || responseCode>=300 || body.Length==0)
        { _status.Text="Image download failed. Use a direct image address.";return; }
        var image=new Image();
        Error error=Error.FileUnrecognized;
        if(body.Length>=8&&body[0]==137&&body[1]==80&&body[2]==78&&body[3]==71)error=image.LoadPngFromBuffer(body);
        else if(body.Length>=3&&body[0]==255&&body[1]==216&&body[2]==255)error=image.LoadJpgFromBuffer(body);
        else if(body.Length>=12&&body[0]==82&&body[1]==73&&body[2]==70&&body[3]==70&&body[8]==87&&body[9]==69&&body[10]==66&&body[11]==80)error=image.LoadWebpFromBuffer(body);
        if(error!=Error.Ok||image.IsEmpty()) { _status.Text="The URL did not return a PNG, JPEG or WebP image.";return; }
        var directory=ProjectSettings.GlobalizePath("user://imports");
        if(DirAccess.MakeDirRecursiveAbsolute(directory)!=Error.Ok){_status.Text="Cannot create image cache.";return;}
        var path=Path.Combine(directory,Guid.NewGuid().ToString("N")+".png");
        if(image.SavePng(path)!=Error.Ok){_status.Text="Cannot save downloaded image.";return;}
        ImportAsset(path,"photo");
        var name=source==null?"Imported image":Path.GetFileNameWithoutExtension(source.AbsolutePath);
        _project.Items.Last().Name=string.IsNullOrWhiteSpace(name)?"Imported image":Uri.UnescapeDataString(name);
        ShowObjects();
        _status.Text="Image imported";
    }

    private void SaveProjectWithDialog()
    {
        if(_projectPath==null)OpenDialog("project-save");else SaveProject(_projectPath);
    }

    private void SaveProject(string path)
    {
        if(!path.EndsWith(".json",StringComparison.OrdinalIgnoreCase))path+=".homeform.json";
        _project.Name=string.IsNullOrWhiteSpace(_projectName.Text)?"My home":_projectName.Text.Trim();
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
        _projectPath=path;_status.Text="Saved";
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
        _project=data;_projectPath=path;_selectedId=null;_projectName.Text=data.Name;RebuildRoom();RebuildItems();ShowRoomControls();UpdateCamera();_status.Text="Opened";
    }
}
