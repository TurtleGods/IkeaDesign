using Godot;
using Homeform;
using System;
using System.IO;
using System.Linq;
using System.Reflection;

public partial class KenneyFurniture : Node
{
    public override async void _Ready()
    {
        string temp = ProjectSettings.GlobalizePath("res://../.tools/kenney-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(temp);
        try
        {
            var zip = ProjectSettings.GlobalizePath("res://../model-packs/kenney/Homeform-Kenney-1.0.0.zip");
            var preview = ModelPackStore.Inspect(zip);
            var pack = ModelPackStore.Install(zip, temp, preview.Sha256);
            if (pack.Manifest.Models.Count != 140) throw new Exception("Incomplete Kenney catalog.");
            const BindingFlags flags = BindingFlags.NonPublic | BindingFlags.Instance;
            var editor = GD.Load<PackedScene>("res://Main.tscn").Instantiate<Main>();
            typeof(Main).GetField("_modelPackRoot", flags)!.SetValue(editor, temp);
            AddChild(editor);
            object? Invoke(string name, params object[] args) => typeof(Main).GetMethod(name, flags)!.Invoke(editor, args);
            T Field<T>(string name) => (T)typeof(Main).GetField(name, flags)!.GetValue(editor)!;
            foreach (var entry in pack.Manifest.Models)
            {
                var item = (ItemData)Invoke("PreparePackModel", pack, entry)!;
                item.Properties!.Validate();
                var document = new GltfDocument(); var state = new GltfState();
                if (document.AppendFromFile(item.AssetPath, state) != Error.Ok) throw new Exception("Cannot load " + entry.Id);
                var scene = (Node3D)document.GenerateScene(state);
                var bounds = (Aabb)typeof(Main).GetMethod("Bounds", BindingFlags.Static | BindingFlags.NonPublic)!.Invoke(null, new object[] { scene })!;
                var expected = new Vector3(entry.Dimensions[0], entry.Dimensions[1], entry.Dimensions[2]);
                // Godot uses transformed local bounding boxes, which can slightly exceed exact vertex bounds.
                if ((bounds.Size - expected).Length() > .12f || Math.Abs(bounds.Position.Y) > .015f)
                    throw new Exception($"Incorrect normalized bounds: {entry.Id}: {bounds} vs {expected}");
                scene.Free();
            }
            Invoke("ShowObjects");
            var left = Field<Control>("_left");
            var grids = left.FindChildren("*", "GridContainer", true, false).OfType<GridContainer>().ToArray();
            foreach (var entry in pack.Manifest.Models)
            {
                var tile = left.FindChildren("*", "Button", true, false).OfType<Button>()
                    .Single(b => b.HasMeta("catalog_model_id") && b.GetMeta("catalog_model_id").AsString() == entry.Id);
                if (entry.Properties!.Type == "chair" && tile.GetParent().GetMeta("catalog_subcategory").AsString() != "椅子")
                    throw new Exception("Chair in wrong category.");
            }
            var chairs = grids.Single(g => g.HasMeta("catalog_subcategory") && g.GetMeta("catalog_subcategory").AsString() == "椅子");
            var header = (Button)left.GetChild(chairs.GetIndex() - 1);
            header.EmitSignal(BaseButton.SignalName.Pressed);
            Invoke("ShowObjects");
            chairs = Field<Control>("_left").FindChildren("*", "GridContainer", true, false).OfType<GridContainer>()
                .Single(g => g.HasMeta("catalog_subcategory") && g.GetMeta("catalog_subcategory").AsString() == "椅子");
            if (chairs.Visible) throw new Exception("Collapsed category state was lost.");
            foreach (string id in new[] { "kenney-chair", "kenney-lounge-sofa", "kenney-bed-single" })
            {
                var entry = pack.Manifest.Models.Single(e => e.Id == id);
                var seat = (ItemData)Invoke("PreparePackModel", pack, entry)!;
                var project = Field<HomeProject>("_project"); project.Items.Clear(); project.Items.Add(seat);
                var person = new ItemData { Kind = "person", Height = 1.7f, Width = .56f, Depth = .32f };
                project.Items.Add(person);
                Invoke("SitOnNearestSeat", person);
                if (person.SeatId != seat.Id) throw new Exception("Cannot sit on " + id);
                Invoke("SyncSeatedPeople");
                var model = (Node3D)Invoke("BuildPerson", person)!; model.Free();
                Invoke("StandUp", person, false);
                if (person.SeatId != "") throw new Exception("Cannot stand from " + id);
            }
            for (int i = 0; i < 3; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            GD.Print("Kenney verified: 140 GLBs, ZIP install, geometry, metadata, category assignment/state, chair/sofa/bed sitting and standing.");
            GetTree().Quit();
        }
        catch (Exception error) { GD.PushError(error.ToString()); GetTree().Quit(1); }
        finally { Directory.Delete(temp, true); }
    }
}
