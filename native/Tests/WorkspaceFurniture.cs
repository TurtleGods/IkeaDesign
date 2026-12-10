using Godot;
using Homeform;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;

public partial class WorkspaceFurniture : Node
{
    public override async void _Ready()
    {
        var temp = ProjectSettings.GlobalizePath("res://../.tools/workspace-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(temp);
        try
        {
            var source = ProjectSettings.GlobalizePath("res://../model-packs/lounge");
            InstalledModelPack Install(string version)
            {
                var zip = Path.Combine(source, $"Homeform-Lounge-{version}.zip");
                var preview = ModelPackStore.Inspect(zip);
                return ModelPackStore.Install(zip, Path.Combine(temp, "installed"), preview.Sha256);
            }
            Install("1.3.0"); var pack = Install("1.4.0");
            var catalog = ModelPackStore.Catalog(Path.Combine(temp, "installed"));
            if (catalog.Length != 14 || catalog.Any(c => c.Pack.Manifest.Version != "1.4.0")) throw new Exception("Fourteen-model catalog/latest version check failed.");
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            var editor = GD.Load<PackedScene>("res://Main.tscn").Instantiate<Main>();
            void Set(string name, object value) => typeof(Main).GetField(name, flags)!.SetValue(editor, value);
            T Field<T>(string name) => (T)typeof(Main).GetField(name, flags)!.GetValue(editor)!;
            object? Invoke(string name, params object[] args) => typeof(Main).GetMethod(name, flags)!.Invoke(editor, args);
            Set("_project", new HomeProject { Items = new(), Room = new RoomData { Width = 8, Depth = 6 } });
            Set("_modelPackRoot", Path.Combine(temp, "installed")); AddChild(editor);
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            var project = Field<HomeProject>("_project");
            var ids = new[] { "drawer-cabinet-white-wall-69", "storage-cabinet-white-doors-70", "open-shelf-black-63", "desk-white-two-drawers-142", "wall-shelf-oak-black-101", "office-chair-cognac-64", "rug-blue-black-striped-60x90" };
            foreach (var id in ids)
            {
                var entry = pack.Manifest.Models.Single(m => m.Id == id);
                Invoke("ImportPackModel", pack, entry);
                var item = project.Items.Last();
                if (item.Properties?.Type != entry.Properties?.Type || Math.Abs(item.Width - entry.Dimensions[0]) > .0001f
                    || Math.Abs(item.Height - entry.Dimensions[1]) > .0001f || Math.Abs(item.Depth - entry.Dimensions[2]) > .0001f)
                    throw new Exception("Dimensions/type lost for " + id);
                var state = new GltfState(); var doc = new GltfDocument();
                if (doc.AppendFromFile(item.AssetPath, state) != Error.Ok) throw new Exception("GLB cannot be imported: " + id);
                var scene = (Node3D)doc.GenerateScene(state);
                var bounds = (Aabb)typeof(Main).GetMethod("Bounds", BindingFlags.NonPublic | BindingFlags.Static)!.Invoke(null, new object[] { scene })!;
                scene.Free();
                if ((bounds.Size - new Vector3(item.Width, item.Height, item.Depth)).Length() > .0001f) throw new Exception("GLB bounds differ from catalog: " + id);
                var tile = Field<Control>("_left").FindChildren("*", "Button", true, false).OfType<Button>()
                    .Single(b => b.HasMeta("catalog_model_id") && b.GetMeta("catalog_model_id").AsString() == id);
                if (tile.GetParent().GetMeta("catalog_category").AsString() != "家具") throw new Exception("Storage/workspace item placed outside furniture: " + id);
                item.X = 3;
            }
            var chair = project.Items.Single(i => i.Properties?.Type == "chair");
            var rug = project.Items.Single(i => i.Properties?.Type == "rug");
            if (Math.Abs(rug.Height - .008f) > .000001f || Math.Abs(rug.Y - .05f) > .000001f) throw new Exception("Small rug thickness/default elevation failed.");
            if (Math.Abs(chair.Height * chair.Properties!.SeatHeightRatio - .56f) > .0001f) throw new Exception("Office chair seat height is not 56 cm.");
            chair.X = 0; chair.Z = 0; rug.X = 0; rug.Z = .1f;
            var person = new ItemData { Kind = "person", X = 0, Z = 1, Width = .56f, Depth = .32f, Height = 1.7f };
            project.Items.Add(person); Invoke("RebuildItems"); Invoke("EnterWalk", person);
            GetViewport().PushInput(new InputEventKey { Keycode = Key.X, PhysicalKeycode = Key.X, Pressed = true }, true);
            if (person.SeatId != chair.Id || Math.Abs(Field<Camera3D>("_camera").Position.Y - 1.21f) > .003f) throw new Exception("Office chair seating/camera failed.");
            if (DisplayServer.GetName() != "headless")
            {
                Field<Dictionary<string, Node3D>>("_itemNodes")[person.Id].Visible = true;
                var camera = Field<Camera3D>("_camera"); camera.Fov = 40; camera.Position = new Vector3(1.6f, 1.3f, 2.2f); camera.LookAt(new Vector3(0, .75f, 0));
                for (int i = 0; i < 6; i++) await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                Field<SubViewport>("_viewport").GetTexture().GetImage().SavePng(Path.Combine(source, "previews/office-chair-cognac-64/seated.png"));
            }
            GetViewport().PushInput(new InputEventKey { Keycode = Key.X, PhysicalKeycode = Key.X, Pressed = true }, true);
            if (person.SeatId != "") throw new Exception("Office chair stand-up failed.");
            Invoke("ExitWalk");
            var saved = Path.Combine(temp, "workspace.homeform.json"); Invoke("SaveProject", saved); Invoke("LoadProject", saved);
            if (Field<HomeProject>("_project").Items.Count(i => i.Properties != null) != 7) throw new Exception("New furniture properties did not survive save/load.");
            GD.Print("Workspace furniture verified: fourteen-model installation/deduplication, seven new GLBs and exact bounds, furniture categories, 56 cm office seating, rug thickness/elevation and saved properties.");
            GetTree().Quit();
        }
        catch (Exception error) { GD.PushError(error.ToString()); GetTree().Quit(1); }
        finally { Directory.Delete(temp, true); }
    }
}
