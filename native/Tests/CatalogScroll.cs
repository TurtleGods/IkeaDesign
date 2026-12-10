using Godot;
using Homeform;
using System;
using System.IO;
using System.Linq;
using System.Reflection;

public partial class CatalogScroll : Node
{
    public override async void _Ready()
    {
        var temp = ProjectSettings.GlobalizePath("res://../.tools/catalog-scroll-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(temp);
        try
        {
            var zip = ProjectSettings.GlobalizePath("res://../model-packs/lounge/Homeform-Lounge-1.3.0.zip");
            var preview = ModelPackStore.Inspect(zip);
            ModelPackStore.Install(zip, temp, preview.Sha256);
            var editor = GD.Load<PackedScene>("res://Main.tscn").Instantiate<Main>();
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            T Field<T>(string name) => (T)typeof(Main).GetField(name, flags)!.GetValue(editor)!;
            object? Invoke(string name, params object[] args) => typeof(Main).GetMethod(name, flags)!.Invoke(editor, args);
            typeof(Main).GetField("_modelPackRoot", flags)!.SetValue(editor, temp);
            AddChild(editor); Invoke("ShowObjects");
            async System.Threading.Tasks.Task Layout() { for (int i = 0; i < 4; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); }
            await Layout();
            var scroll = Field<Control>("_left").GetParent().GetParent<ScrollContainer>();
            scroll.ScrollVertical = 200; await Layout();
            var position = scroll.ScrollVertical;
            if (position < 100) throw new Exception("Catalog did not overflow; scroll test is not meaningful.");
            foreach (var id in new[] { "round-table-oak-black-105", "shell-chair-oak-black-52", "tv-stand-white-open-160" })
            {
                var tile = Field<Control>("_left").FindChildren("*", "Button", true, false).OfType<Button>()
                    .Single(b => b.HasMeta("catalog_model_id") && b.GetMeta("catalog_model_id").AsString() == id);
                tile.EmitSignal(BaseButton.SignalName.Pressed); await Layout();
                if (Math.Abs(scroll.ScrollVertical - position) > 1) throw new Exception($"Adding {id} moved catalog from {position} to {scroll.ScrollVertical}.");
            }
            Invoke("AddItem", "chair", "另一張椅子"); await Layout();
            if (Math.Abs(scroll.ScrollVertical - position) > 1) throw new Exception("Adding built-in furniture moved the catalog.");
            var selected = Field<HomeProject>("_project").Items.Last();
            Invoke("SelectItem", selected.Id); await Layout();
            if (Math.Abs(scroll.ScrollVertical - position) > 1) throw new Exception("Selecting scene furniture scrolled to its room row.");
            Invoke("ShowObjects"); await Layout();
            if (Math.Abs(scroll.ScrollVertical - position) > 1) throw new Exception("Refreshing the object panel lost its scroll position.");
            GD.Print("Catalog scroll verified: repeated pack/native furniture placement, scene selection and panel refresh preserve the browsing position.");
            GetTree().Quit();
        }
        catch (Exception error) { GD.PushError(error.ToString()); GetTree().Quit(1); }
        finally { Directory.Delete(temp, true); }
    }
}
