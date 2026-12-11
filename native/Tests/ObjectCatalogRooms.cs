using Godot;
using Homeform;
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Text.Json;

public partial class ObjectCatalogRooms : Node
{
    public override async void _Ready()
    {
        var temp = ProjectSettings.GlobalizePath("res://../.tools/catalog-rooms-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(temp);
        try
        {
            var original = ModelPackFixtures.Lounge("1.2.0", temp);
            var storage = Path.Combine(temp, "installed");
            var preview = ModelPackStore.Inspect(original);
            ModelPackStore.Install(original, storage, preview.Sha256);
            void InstallVersion(string version, string prefix)
            {
                var manifest = JsonSerializer.Deserialize<ModelPackManifest>(JsonSerializer.Serialize(preview.Manifest))!;
                manifest.Version = version;
                foreach (var entry in manifest.Models) entry.Name = prefix + entry.Name;
                var zip = Path.Combine(temp, version + ".zip");
                using (var source = ZipFile.OpenRead(original))
                using (var archive = ZipFile.Open(zip, ZipArchiveMode.Create))
                {
                    using (var stream = archive.CreateEntry("catalog.json").Open()) JsonSerializer.Serialize(stream, manifest);
                    foreach (var model in manifest.Models)
                    {
                        using var input = source.GetEntry(model.File)!.Open();
                        using var output = archive.CreateEntry(model.File).Open(); input.CopyTo(output);
                    }
                }
                var inspected = ModelPackStore.Inspect(zip); ModelPackStore.Install(zip, storage, inspected.Sha256);
            }
            InstallVersion("1.9.0", "舊版 "); InstallVersion("1.10.0", "新版 ");
            var catalog = ModelPackStore.Catalog(storage);
            if (catalog.Length != 4 || catalog.Any(c => c.Pack.Manifest.Version != "1.10.0")) throw new Exception("Catalog duplicates or numeric version ordering failed.");
            if (ModelPackStore.List(storage).Count() != 3) throw new Exception("Historical versions were removed.");
            if (ModelPackStore.CompareVersions("2.0.0", "2.0.0-rc.10") <= 0 || ModelPackStore.CompareVersions("2.0.0-rc.10", "2.0.0-rc.2") <= 0)
                throw new Exception("Prerelease version ordering failed.");
            var bedroom = new ItemData { Kind = "floorzone", Name = "臥室地板", PlanLabel = "臥室", X = -2, Width = 3, Depth = 4, Height = .04f };
            var living = new ItemData { Kind = "floorzone", Name = "客廳地板", PlanLabel = "客廳", X = 2, Width = 3, Depth = 4, Height = .04f };
            var chair = new ItemData { Kind = "chair", Name = "臥室椅子", X = -2, Width = .6f, Depth = .6f, Height = .8f };
            var lamp = new ItemData { Kind = "light", Name = "客廳燈", X = 2, Height = 2.3f };
            var pinned = new ItemData { Kind = "table", Name = "指定到客廳的桌子", X = -2, RoomId = living.Id };
            var shared = new ItemData { Kind = "person", Name = "共用人物", X = 0, Width = .56f, Height = 1.7f, Depth = .32f };
            var project = new HomeProject { Room = new RoomData { UseDefaultShell = false, Width = 8, Depth = 5 }, Items = new() { bedroom, living, chair, lamp, pinned, shared } };
            if (ObjectRooms.RoomOf(project, chair) != bedroom.Id || ObjectRooms.RoomOf(project, pinned) != living.Id || ObjectRooms.RoomOf(project, shared) != ObjectRooms.Unassigned)
                throw new Exception("Automatic/manual room assignment failed.");
            var rotated = new ItemData { Kind = "floorzone", Width = 2, Depth = 1, Rotation = Mathf.Pi / 2 };
            var rotatedProject = new HomeProject { Room = new RoomData { UseDefaultShell = false }, Items = new() { rotated } };
            if (ObjectRooms.RoomOf(rotatedProject, new ItemData { X = .4f, Z = .8f }) != rotated.Id
                || ObjectRooms.RoomOf(rotatedProject, new ItemData { X = .8f, Z = .4f }) != ObjectRooms.Unassigned)
                throw new Exception("Rotated room boundaries failed.");
            var editor = GD.Load<PackedScene>("res://Main.tscn").Instantiate<Main>();
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            void Set(string name, object value) => typeof(Main).GetField(name, flags)!.SetValue(editor, value);
            T Field<T>(string name) => (T)typeof(Main).GetField(name, flags)!.GetValue(editor)!;
            object? Invoke(string name, params object[] args) => typeof(Main).GetMethod(name, flags)!.Invoke(editor, args);
            Set("_project", project); Set("_modelPackRoot", storage); AddChild(editor);
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            Invoke("ShowObjects");
            var bodies = Field<Dictionary<string, VBoxContainer>>("_objectRoomBodies");
            if (bodies.Count != 3 || bodies.Values.Any(body => body.Visible)) throw new Exception("Room groups must start collapsed.");
            var headers = Field<Dictionary<string, Button>>("_objectRoomHeaders");
            headers[bedroom.Id].EmitSignal(BaseButton.SignalName.Pressed);
            if (!bodies[bedroom.Id].Visible) throw new Exception("Could not expand room.");
            headers[bedroom.Id].EmitSignal(BaseButton.SignalName.Pressed);
            if (bodies[bedroom.Id].Visible) throw new Exception("Could not collapse room.");
            Invoke("SelectItem", chair.Id);
            if (!bodies[bedroom.Id].Visible) throw new Exception("Scene selection did not reveal its room.");
            Invoke("SelectItem", pinned.Id);
            var assignment = Field<Control>("_right").FindChildren("*", "OptionButton", true, false).OfType<OptionButton>().Single(b => b.HasMeta("room_assignment"));
            assignment.EmitSignal(OptionButton.SignalName.ItemSelected, 1L);
            if (pinned.RoomId != bedroom.Id || Field<Dictionary<string, string>>("_objectRowRooms")[pinned.Id] != bedroom.Id)
                throw new Exception("Room selector did not regroup the object.");
            chair.X = 2; Invoke("MarkDirty");
            if (Field<Dictionary<string, string>>("_objectRowRooms")[chair.Id] != living.Id) throw new Exception("Moving objects did not update automatic room groups.");
            Set("_objectFilter", "臥室"); Invoke("FillObjectRows");
            if (!Field<Dictionary<string, VBoxContainer>>("_objectRoomBodies")[bedroom.Id].Visible
                || !new HashSet<string>(Field<Dictionary<string, Button>>("_objectRowButtons").Keys).SetEquals(new[] { bedroom.Id, pinned.Id, chair.Id }))
                throw new Exception("Room search did not reveal matching room contents.");
            Set("_objectFilter", ""); Invoke("FillObjectRows");
            Button[] Tiles() => Field<Control>("_left").FindChildren("*", "Button", true, false).OfType<Button>().Where(b => b.HasMeta("catalog_model_id")).ToArray();
            if (Tiles().Length != 4 || Tiles().Any(b => b.GetMeta("catalog_version").AsString() != "1.10.0")) throw new Exception("UI shows duplicate or outdated catalog entries.");
            foreach (var tile in Tiles())
            {
                bool isLamp = tile.GetMeta("catalog_model_id").AsString() == "floor-lamp-blue-182";
                if (tile.GetParent().GetMeta("catalog_category").AsString() != (isLamp ? "燈光" : "家具")) throw new Exception("Pack model appeared in the wrong built-in category.");
            }
            if (Field<Control>("_left").FindChildren("*", "Label", true, false).OfType<Label>().Any(l => l.Text == "已安裝套件"))
                throw new Exception("A separate installed-pack section remains.");
            Tiles().Single(b => b.GetMeta("catalog_model_id").AsString() == "striped-rug-black-white-240x170").EmitSignal(BaseButton.SignalName.Pressed);
            PlacementTestInput.Confirm(editor,new Vector3(bedroom.X,0,bedroom.Z));
            var rug = project.Items.Last();
            if (Math.Abs(rug.Y - .05f) > .000001f || Math.Abs(rug.Height - .006f) > .000001f) throw new Exception("Rug catalog placement lost elevation/thickness.");
            using (var navigation = new WalkNavigation(new HomeProject { Items = new() { rug } }, .224f, 1.70f))
                if (!navigation.CanStand(new Vector2(rug.X,rug.Z))) throw new Exception("Elevated rug blocks walking.");
            rug.Y = .08f;
            var saved = Path.Combine(temp, "room.homeform.json"); Invoke("SaveProject", saved); Invoke("LoadProject", saved);
            var restored = Field<HomeProject>("_project");
            if (restored.Items.Single(i => i.Id == pinned.Id).RoomId != bedroom.Id || Math.Abs(restored.Items.Single(i => i.Id == rug.Id).Y - .08f) > .000001f)
                throw new Exception("Save/load lost explicit room assignment or a custom rug elevation.");
            if (DisplayServer.GetName() != "headless")
            {
                Invoke("ShowObjects"); Invoke("SetObjectRoomExpanded", bedroom.Id, true); Invoke("SetObjectRoomExpanded", living.Id, true);
                for (int frame = 0; frame < 5; frame++) await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                var scroll = Field<Control>("_left").GetParent().GetParent<ScrollContainer>(); scroll.ScrollVertical = 10000;
                for (int frame = 0; frame < 3; frame++) await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                GetViewport().GetTexture().GetImage().SavePng(ProjectSettings.GlobalizePath("res://../.tools/object-room-groups.png"));
            }
            GD.Print("Object catalog/rooms verified: collapsible groups, scene reveal, rotated/automatic/manual assignment, live regroup/search, four deduplicated latest-version catalog tiles, native categories, 0.05 m rugs, walking and persistent custom values.");
            GetTree().Quit();
        }
        catch (Exception error) { GD.PushError(error.ToString()); GetTree().Quit(1); }
        finally { Directory.Delete(temp, true); }
    }
}
