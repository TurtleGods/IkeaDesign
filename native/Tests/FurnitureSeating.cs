using Godot;
using Homeform;
using System;
using System.IO;
using System.Linq;
using System.Reflection;

public partial class FurnitureSeating : Node
{
    public override async void _Ready()
    {
        var temp = ProjectSettings.GlobalizePath("res://../.tools/furniture-seating-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(temp);
        try
        {
            var zip = ProjectSettings.GlobalizePath("res://../model-packs/lounge/Homeform-Lounge-1.1.0.zip");
            var preview = ModelPackStore.Inspect(zip);
            var pack = ModelPackStore.Install(zip, Path.Combine(temp, "packs"), preview.Sha256);
            var entry = pack.Manifest.Models.Single();
            if (entry.Properties is not { Type: "sofa", CanSit: true }) throw new Exception("Manifest lost sofa properties.");
            try { new FurnitureProperties { SeatWidthRatio = 2 }.Validate(); throw new Exception("Invalid width was accepted."); }
            catch (InvalidDataException) { }
            var editor = GD.Load<PackedScene>("res://Main.tscn").Instantiate<Main>();
            AddChild(editor);
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            object? Invoke(string method, params object[] args) => typeof(Main).GetMethod(method, flags)!.Invoke(editor, args);
            T Field<T>(string name) => (T)typeof(Main).GetField(name, flags)!.GetValue(editor)!;
            Invoke("ImportPackModel", pack, entry);
            var sofa = Field<HomeProject>("_project").Items.Last();
            if (sofa.Kind != "model" || sofa.Properties?.CanSit != true || ReferenceEquals(sofa.Properties, entry.Properties))
                throw new Exception("Pack import lost properties or reused mutable catalog data.");
            // Keep the real imported model, remove unrelated B9 furniture for deterministic walking.
            var project = Field<HomeProject>("_project");
            project.Room = new RoomData();
            project.Items.Clear(); project.Items.Add(sofa);
            sofa.X = 0; sofa.Z = 0;
            var person = new ItemData { Kind = "person", Name = "Test person", Width = .56f, Depth = .32f, Height = 1.70f, Z = 1.4f };
            project.Items.Add(person);
            Invoke("RebuildRoom");
            Invoke("RebuildItems");
            Invoke("EnterWalk", person);
            var camera = Field<Camera3D>("_camera");
            var standingEye = camera.Position.Y;
            void Press(Key key) => GetViewport().PushInput(new InputEventKey { Keycode = key, PhysicalKeycode = key, Pressed = true }, true);
            Press(Key.X);
            if (person.SeatId != sofa.Id || Math.Abs(camera.Position.Y - (.435f + .65f)) > .005f)
                throw new Exception($"Imported sofa did not seat the person at its declared height: seat={person.SeatId}, expected={sofa.Id}, eye={camera.Position.Y}, status={Field<Label>("_status").Text}, walk={Field<bool>("_walkMode")}, focus={Field<Control>("_viewportHost").HasFocus()}.");
            if (DisplayServer.GetName() != "headless")
            {
                var personNode = Field<System.Collections.Generic.Dictionary<string, Node3D>>("_itemNodes")[person.Id];
                personNode.Visible = true; // First-person walking normally hides the active person's mesh.
                camera.Fov = 45;
                camera.Position = new Vector3(2.7f, 1.6f, 3.2f);
                camera.LookAt(new Vector3(0, .65f, 0));
                for (int frame = 0; frame < 6; frame++) await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                Field<SubViewport>("_viewport").GetTexture().GetImage().SavePng(ProjectSettings.GlobalizePath("res://../.tools/sofa-sitting.png"));
                personNode.Visible = false;
                Invoke("UpdateCamera");
            }
            var seated = new Vector2(person.X, person.Z);
            Press(Key.W); editor._PhysicsProcess(1.0 / 60);
            if (new Vector2(person.X, person.Z).DistanceTo(seated) > .001f) throw new Exception("Person walked while seated.");
            sofa.X = 1; sofa.Rotation = Mathf.Pi / 2; sofa.Height *= 1.5f;
            Invoke("RebuildItems"); Invoke("UpdateCamera");
            if (person.Rotation != sofa.Rotation || Math.Abs(camera.Position.Y - (.435f * 1.5f + .65f)) > .005f)
                throw new Exception("Seat movement, rotation or height scaling failed.");
            Press(Key.X);
            if (person.SeatId != "" || Math.Abs(camera.Position.Y - standingEye) > .005f) throw new Exception("Could not stand up.");
            Invoke("ExitWalk");
            Invoke("SelectItem", sofa.Id);
            var inspector = Field<VBoxContainer>("_right");
            var type = inspector.FindChildren("*", "OptionButton", true, false).OfType<OptionButton>().Single(b => b.GetItemText(0) == "一般物件");
            type.EmitSignal(OptionButton.SignalName.ItemSelected, 4L);
            if (sofa.Properties!.Type != "table" || sofa.Properties.CanSit) throw new Exception("Furniture type UI did not disable seating for a table.");
            type = inspector.FindChildren("*", "OptionButton", true, false).OfType<OptionButton>().Single(b => b.GetItemText(0) == "一般物件");
            type.EmitSignal(OptionButton.SignalName.ItemSelected, 1L);
            if (sofa.Properties.Type != "sofa" || !sofa.Properties.CanSit) throw new Exception("Furniture type UI did not enable sofa seating.");
            var toggle = inspector.FindChildren("*", "CheckBox", true, false).OfType<CheckBox>().Single(c => c.Text == "可坐下");
            toggle.EmitSignal(BaseButton.SignalName.Toggled, false);
            if (sofa.Properties.CanSit) throw new Exception("Can-sit checkbox failed.");
            Invoke("SitOnNearestSeat", person);
            if (person.SeatId != "") throw new Exception("Disabled model remained a seat.");
            toggle = inspector.FindChildren("*", "CheckBox", true, false).OfType<CheckBox>().Single(c => c.Text == "可坐下");
            toggle.EmitSignal(BaseButton.SignalName.Toggled, true);
            if (DisplayServer.GetName() != "headless")
            {
                for (int frame = 0; frame < 4; frame++) await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                GetViewport().GetTexture().GetImage().SavePng(ProjectSettings.GlobalizePath("res://../.tools/sofa-properties.png"));
            }
            var saved = Path.Combine(temp, "room.homeform.json");
            Invoke("SaveProject", saved); Invoke("LoadProject", saved);
            var restored = Field<HomeProject>("_project").Items.Single(i => i.Id == sofa.Id);
            if (restored.Properties is not { CanSit: true, Type: "sofa" }) throw new Exception("Saved room lost furniture properties.");
            var library = (string)Invoke("SaveItemToLibrary", restored.Id, Path.Combine(temp, "library"))!;
            Invoke("ImportAsset", library, "model");
            var reused = Field<HomeProject>("_project").Items.Last();
            if (reused.Properties is not { CanSit: true, Type: "sofa" }
                || Math.Abs(reused.Properties.SeatHeightRatio - sofa.Properties.SeatHeightRatio) > .0001f)
                throw new Exception("GLB export/library round-trip lost furniture properties.");
            Invoke("ImportAsset", Path.Combine(pack.Directory, entry.File), "model");
            if (Field<HomeProject>("_project").Items.Last().Properties?.CanSit != true) throw new Exception("Standalone GLB did not carry seating metadata.");
            GD.Print("Furniture seating verified: pack install, X sit/stand, camera height, blocked seated movement, transform/scale, property UI, save/load and standalone/library GLB round-trip.");
            GetTree().Quit();
        }
        catch (Exception error) { GD.PushError(error.ToString()); GetTree().Quit(1); }
        finally { Directory.Delete(temp, true); }
    }
}
