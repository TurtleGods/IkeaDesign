using Godot;
using Homeform;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;

public partial class LoungeCollection : Node
{
    public override async void _Ready()
    {
        var temp = ProjectSettings.GlobalizePath("res://../.tools/lounge-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(temp);
        try
        {
            var zip = ModelPackFixtures.Lounge("1.2.0", temp);
            var preview = ModelPackStore.Inspect(zip);
            var pack = ModelPackStore.Install(zip, Path.Combine(temp, "installed"), preview.Sha256);
            if (pack.Manifest.Models.Count != 4) throw new Exception("Expected four furniture models.");
            var editor = GD.Load<PackedScene>("res://Main.tscn").Instantiate<Main>();
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            object? Invoke(string method, params object[] args) => typeof(Main).GetMethod(method, flags)!.Invoke(editor, args);
            T Field<T>(string name) => (T)typeof(Main).GetField(name, flags)!.GetValue(editor)!;
            void Set(string name, object value) => typeof(Main).GetField(name, flags)!.SetValue(editor, value);
            Set("_project", new HomeProject { Items = new(), Room = new RoomData { Width = 7, Depth = 5 } });
            AddChild(editor);
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            var project = Field<HomeProject>("_project");
            foreach (var entry in pack.Manifest.Models) Invoke("ImportPackModel", pack, entry);
            ItemData Find(string type) => project.Items.Single(i => i.Properties?.Type == type);
            var chair = Find("chair"); var rug = Find("rug"); var lamp = Find("lamp"); var sofa = Find("sofa");
            if (Math.Abs(chair.Height - .68f) > .0001f || Math.Abs(chair.Width - .63f) > .0001f || Math.Abs(chair.Depth - .75f) > .0001f)
                throw new Exception("Chair dimensions changed.");
            if (Math.Abs(rug.Height - .006f) > .000001f || Math.Abs(rug.Width * rug.Depth - 4.08f) > .0001f)
                throw new Exception("Rug lost its 6 mm thickness or area.");
            // Verify standalone import also preserves thin geometry, not only catalog overrides.
            Invoke("ImportAsset", rug.AssetPath, "model");
            var directRug = project.Items.Last();
            if (Math.Abs(directRug.Height - .006f) > .000001f) throw new Exception($"Standalone rug inflated to {directRug.Height} m.");
            project.Items.Remove(directRug);
            using (var navigation = new WalkNavigation(new HomeProject { Items = new() { rug } }, .224f, 1.70f))
                if (!navigation.CanStand(Vector2.Zero) || !navigation.CanTravel(new Vector2(0, -1.4f), new Vector2(0, 1.4f)))
                    throw new Exception("Rug blocked walking.");
            var floor = new ItemData { Kind = "floorzone", Width = 6, Depth = 4, Height = .04f };
            project.Items.Add(floor); Invoke("PlaceFloorCovering", rug);
            if (Math.Abs(rug.Y - .05f) > .000001f) throw new Exception("Rug did not use the 0.05 m default elevation.");
            project.Items.Remove(floor); Invoke("PlaceFloorCovering", rug);
            chair.X = 0; chair.Z = .1f; rug.X = 0; rug.Z = .1f;
            sofa.X = -2.0f; sofa.Z = -1; lamp.X = 1.2f; lamp.Z = -.3f;
            var person = new ItemData { Kind = "person", Name = "Test person", Width = .56f, Depth = .32f, Height = 1.70f, Z = 1.4f };
            project.Items.Add(person);
            Set("_roomLightsEnabled", true); Invoke("RebuildItems");
            var lampNode = Field<Dictionary<string, Node3D>>("_itemNodes")[lamp.Id];
            var light = lampNode.GetNode<SpotLight3D>("FixtureLight");
            var bulb=lampNode.FindChildren("*","MeshInstance3D",true,false).OfType<MeshInstance3D>().Single(mesh=>mesh.Name=="RecessedWarmBulb");
            var bulbCenter=bulb.GlobalTransform*bulb.Mesh.GetAabb().GetCenter();
            if (!lamp.EmitsLight || !light.Visible || light.GlobalPosition.DistanceTo(bulbCenter) > .001f || Math.Abs(light.LightEnergy - .625f) > .001f)
                throw new Exception("Floor lamp light defaults/position failed.");
            lamp.EmitsLight = false; Invoke("RebuildItems");
            if (Field<Dictionary<string, Node3D>>("_itemNodes")[lamp.Id].HasNode("FixtureLight")) throw new Exception("Lamp off switch failed.");
            var exported = Path.Combine(temp, "lamp-off.glb");
            Invoke("ExportItem", lamp.Id, exported);
            if (FurnitureProperties.ReadGlb(exported)?.Light?.Enabled != false) throw new Exception("Export lost the lamp off state.");
            lamp.EmitsLight = true; Invoke("RebuildItems");
            Invoke("EnterWalk", person);
            GetViewport().PushInput(new InputEventKey { Keycode = Key.X, PhysicalKeycode = Key.X, Pressed = true }, true);
            if (person.SeatId != chair.Id) throw new Exception("Could not sit on the reclining chair.");
            var figure = Field<Dictionary<string, Node3D>>("_itemNodes")[person.Id].GetChild<Node3D>(0);
            if (Math.Abs(figure.Rotation.X + Mathf.DegToRad(8)) > .001f) throw new Exception("Seated figure did not follow seat tilt.");
            var camera = Field<Camera3D>("_camera");
            float expectedEye = .43f - .47f * Mathf.Sin(Mathf.DegToRad(8)) + .65f * Mathf.Cos(Mathf.DegToRad(8));
            if (Math.Abs(camera.Position.Y - expectedEye) > .003f) throw new Exception("Tilted seated eye position is incorrect.");
            chair.Height *= 1.1f; chair.Depth *= .9f; Invoke("RebuildItems");
            figure = Field<Dictionary<string, Node3D>>("_itemNodes")[person.Id].GetChild<Node3D>(0);
            float expectedTilt = Mathf.Atan(Mathf.Tan(Mathf.DegToRad(8)) * 1.1f / .9f);
            if (Math.Abs(figure.Rotation.X + expectedTilt) > .001f) throw new Exception("Nonuniform chair resizing lost seat tilt.");
            chair.Height = .68f; chair.Depth = .75f; Invoke("RebuildItems");
            if (DisplayServer.GetName() != "headless")
            {
                var personNode = Field<Dictionary<string, Node3D>>("_itemNodes")[person.Id]; personNode.Visible = true;
                camera.Fov = 40; camera.Position = new Vector3(2, 1.6f, 2.8f); camera.LookAt(new Vector3(0, .60f, .1f));
                for (int frame = 0; frame < 6; frame++) await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                Field<SubViewport>("_viewport").GetTexture().GetImage().SavePng(ProjectSettings.GlobalizePath("res://../model-packs/lounge/previews/chair-orange-63/seated.png"));
                camera.Fov = 48; camera.Position = new Vector3(4.3f, 3.2f, 5.2f); camera.LookAt(new Vector3(-.5f, .65f, -.2f));
                for (int frame = 0; frame < 4; frame++) await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                Field<SubViewport>("_viewport").GetTexture().GetImage().SavePng(ProjectSettings.GlobalizePath("res://../model-packs/lounge/previews/collection.png"));
            }
            GetViewport().PushInput(new InputEventKey { Keycode = Key.X, PhysicalKeycode = Key.X, Pressed = true }, true);
            if (person.SeatId != "") throw new Exception("Could not stand from reclining chair.");
            Invoke("ExitWalk");
            var saved = Path.Combine(temp, "room.homeform.json"); Invoke("SaveProject", saved); Invoke("LoadProject", saved);
            var restored = Field<HomeProject>("_project").Items;
            if (restored.Single(i => i.Id == chair.Id).Properties?.SeatTiltDegrees != 8
                || Math.Abs(restored.Single(i => i.Id == rug.Id).Height - .006f) > .000001f
                || !restored.Single(i => i.Id == lamp.Id).EmitsLight)
                throw new Exception("Collection properties did not survive save/load.");
            GD.Print("Lounge collection verified: 4-model pack install, exact dimensions, 6 mm standalone rug, walking/floor placement, chair tilt and X sit/stand, scaled pose/camera, lamp source/switch, GLB export and save/load.");
            GetTree().Quit();
        }
        catch (Exception error) { GD.PushError(error.ToString()); GetTree().Quit(1); }
        finally { Directory.Delete(temp, true); }
    }
}
