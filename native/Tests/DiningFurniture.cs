using Godot;
using Homeform;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;

public partial class DiningFurniture : Node
{
    public override async void _Ready()
    {
        var temp = ProjectSettings.GlobalizePath("res://../.tools/dining-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(temp);
        try
        {
            var root = ProjectSettings.GlobalizePath("res://../model-packs/lounge");
            InstalledModelPack Install(string version)
            {
                string zip = Path.Combine(root, $"Homeform-Lounge-{version}.zip");
                var preview = ModelPackStore.Inspect(zip);
                return ModelPackStore.Install(zip, Path.Combine(temp, "installed"), preview.Sha256);
            }
            Install("1.2.0"); var pack = Install("1.3.0");
            var catalog = ModelPackStore.Catalog(Path.Combine(temp, "installed"));
            if (catalog.Length != 7 || catalog.Any(c => c.Pack.Manifest.Version != "1.3.0")) throw new Exception("Seven-model collection did not replace duplicate older catalog entries.");
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            var editor = GD.Load<PackedScene>("res://Main.tscn").Instantiate<Main>();
            void Set(string name, object value) => typeof(Main).GetField(name, flags)!.SetValue(editor, value);
            T Field<T>(string name) => (T)typeof(Main).GetField(name, flags)!.GetValue(editor)!;
            object? Invoke(string name, params object[] args) => typeof(Main).GetMethod(name, flags)!.Invoke(editor, args);
            Set("_project", new HomeProject { Items = new(), Room = new RoomData { Width = 7, Depth = 6 } });
            Set("_modelPackRoot", Path.Combine(temp, "installed")); AddChild(editor);
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            var project = Field<HomeProject>("_project");
            var additions = new[] { "round-table-oak-black-105", "shell-chair-oak-black-52", "tv-stand-white-open-160" };
            foreach (var id in additions) Invoke("ImportPackModel", pack, pack.Manifest.Models.Single(m => m.Id == id));
            var table = project.Items[0]; var chair = project.Items[1]; var tv = project.Items[2];
            if (table.Properties is not { Type: "table", CanSit: false } || Math.Abs(table.Width - 1.05f) > .0001f || Math.Abs(table.Height - .75f) > .0001f)
                throw new Exception("Round table dimensions/properties are incorrect.");
            if (chair.Properties is not { Type: "chair", CanSit: true } || Math.Abs(chair.Height - .85f) > .0001f
                || Math.Abs(chair.Height * chair.Properties.SeatHeightRatio - .44f) > .0001f)
                throw new Exception("Dining chair lost confirmed total/seat heights.");
            if (tv.Properties is not { Type: "tvstand", CanSit: false } || Math.Abs(tv.Width - 1.6f) > .0001f || Math.Abs(tv.Depth - .35f) > .0001f || Math.Abs(tv.Height - .36f) > .0001f)
                throw new Exception("TV stand dimensions/type are incorrect.");
            var tiles = Field<Control>("_left").FindChildren("*", "Button", true, false).OfType<Button>().Where(b => b.HasMeta("catalog_model_id")).ToArray();
            foreach (var id in additions)
                if (tiles.Single(b => b.GetMeta("catalog_model_id").AsString() == id).GetParent().GetMeta("catalog_category").AsString() != "家具")
                    throw new Exception("Dining furniture/TV stand appeared outside the furniture category.");
            table.X = 1.2f; table.Z = .1f; chair.X = 1.2f; chair.Z = 1.15f; chair.Rotation = Mathf.Pi;
            tv.X = -.5f; tv.Z = -1.65f;
            var person = new ItemData { Kind = "person", Width = .56f, Depth = .32f, Height = 1.70f, X = 1.2f, Z = 1.9f };
            project.Items.Add(person); Invoke("RebuildItems"); Invoke("EnterWalk", person);
            GetViewport().PushInput(new InputEventKey { Keycode = Key.X, PhysicalKeycode = Key.X, Pressed = true }, true);
            if (person.SeatId != chair.Id || Math.Abs(Field<Camera3D>("_camera").Position.Y - 1.09f) > .002f)
                throw new Exception("Could not sit on the dining chair at 44 cm.");
            if (DisplayServer.GetName() != "headless")
            {
                Field<Dictionary<string, Node3D>>("_itemNodes")[person.Id].Visible = true;
                var camera = Field<Camera3D>("_camera"); camera.Fov = 45;
                camera.Position = new Vector3(4.2f, 2.45f, 4.5f); camera.LookAt(new Vector3(.4f, .6f, -.1f));
                for (int frame = 0; frame < 6; frame++) await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                Field<SubViewport>("_viewport").GetTexture().GetImage().SavePng(Path.Combine(root, "previews/dining-furniture.png"));
            }
            GetViewport().PushInput(new InputEventKey { Keycode = Key.X, PhysicalKeycode = Key.X, Pressed = true }, true);
            if (person.SeatId != "") throw new Exception("Could not stand from dining chair.");
            Invoke("ExitWalk");
            var saved = Path.Combine(temp, "dining.homeform.json"); Invoke("SaveProject", saved); Invoke("LoadProject", saved);
            if (Field<HomeProject>("_project").Items.Single(i => i.Id == tv.Id).Properties?.Type != "tvstand")
                throw new Exception("TV stand type did not survive save/load.");
            GD.Print("Dining furniture verified: seven-model pack, latest-version deduplication, exact table/chair/TV dimensions, furniture categories, 44 cm seated interaction and saved properties.");
            GetTree().Quit();
        }
        catch (Exception error) { GD.PushError(error.ToString()); GetTree().Quit(1); }
        finally { Directory.Delete(temp, true); }
    }
}
