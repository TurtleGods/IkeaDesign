using Godot;
using Homeform;
using System;
using System.IO;
using System.Linq;
using System.Reflection;

// Installed model packs can be removed from the import panel; kitchen appliances are listed under Kitchen.
public partial class PackRemoval : Node
{
    public override async void _Ready()
    {
        var temp=ProjectSettings.GlobalizePath("res://../.tools/pack-removal-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(temp);
        try
        {
            const BindingFlags flags=BindingFlags.Instance|BindingFlags.NonPublic;
            var storage=Path.Combine(temp,"installed");
            foreach(var zip in new[]{ModelPackFixtures.Lounge("1.4.0",temp),ModelPackFixtures.Lounge("1.9.0",temp),ModelPackFixtures.Starter(temp)})
                ModelPackStore.Install(zip,storage,ModelPackStore.Inspect(zip).Sha256);
            var editor=GD.Load<PackedScene>("res://Main.tscn").Instantiate<Main>();
            typeof(Main).GetField("_modelPackRoot",flags)!.SetValue(editor,storage);
            AddChild(editor);
            T Field<T>(string name)=>(T)typeof(Main).GetField(name,flags)!.GetValue(editor)!;
            object? Invoke(string name,params object?[] args)=>typeof(Main).GetMethod(name,flags)!.Invoke(editor,args);
            await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);

            Invoke("ShowObjects");
            var left=Field<VBoxContainer>("_left");
            foreach(string id in new[]{"espresso-machine-steel-23","microwave-black-47","oven-black-46","kettle-white-23"})
            {
                var tile=left.FindChildren("*","Button",true,false).Cast<Button>().Single(b=>b.HasMeta("catalog_model_id") && b.GetMeta("catalog_model_id").AsString()==id);
                if(tile.GetParent().GetMeta("catalog_category").AsString()!="廚房") throw new Exception(id+" should be listed under Kitchen.");
            }

            var lounge=ModelPackStore.List(storage).Last(p=>p.Manifest.Id=="homeform-lounge");
            var model=lounge.Manifest.Models.First(m=>m.Id=="oven-black-46");
            var placed=(ItemData)Invoke("PreparePackModel",lounge,model)!;
            Field<HomeProject>("_project").Items.Add(placed); Invoke("RebuildItems");

            Invoke("ShowImport");
            var buttons=left.FindChildren("*","Button",true,false).Cast<Button>().Where(b=>b.HasMeta("remove_pack")).ToArray();
            if(buttons.Length!=2 || buttons.Count(b=>b.GetMeta("remove_pack").AsString()=="homeform-lounge")!=1)
                throw new Exception("Each installed pack should be listed once with a remove button.");
            buttons.Single(b=>b.GetMeta("remove_pack").AsString()=="homeform-lounge").EmitSignal(BaseButton.SignalName.Pressed);
            var dialog=Field<ConfirmationDialog>("_packRemoveDialog");
            if(!dialog.Visible || !dialog.DialogText.Contains("1 個物件")) throw new Exception("Removal must be confirmed and name the affected objects.");
            if(!Directory.Exists(Path.Combine(storage,"homeform-lounge"))) throw new Exception("Nothing may be deleted before confirmation.");
            dialog.GetOkButton().EmitSignal(BaseButton.SignalName.Pressed);
            await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
            if(Directory.Exists(Path.Combine(storage,"homeform-lounge")) || ModelPackStore.List(storage).Any(p=>p.Manifest.Id=="homeform-lounge"))
                throw new Exception("Every version of the pack should be removed.");
            if(ModelPackStore.List(storage).Count()!=1) throw new Exception("Other packs must stay installed.");
            if(left.FindChildren("*","Button",true,false).Cast<Button>().Count(b=>b.HasMeta("remove_pack"))!=1)
                throw new Exception("The import panel should refresh after removal.");
            if(!Field<HomeProject>("_project").Items.Contains(placed) || !Field<System.Collections.Generic.Dictionary<string,Node3D>>("_itemNodes").ContainsKey(placed.Id))
                throw new Exception("Objects from a removed pack stay in the project as placeholders.");
            Invoke("ShowObjects");
            if(left.FindChildren("*","Button",true,false).Cast<Button>().Any(b=>b.HasMeta("catalog_model_id") && b.GetMeta("catalog_model_id").AsString()=="oven-black-46"))
                throw new Exception("Removed models must leave the catalog.");
            foreach(string bad in new[]{"..","../installed","","a/b"})
            {
                try { ModelPackStore.Remove(storage,bad); } catch(InvalidDataException) { continue; }
                throw new Exception("An unsafe pack id was accepted: "+bad);
            }
            GD.Print("Pack removal verified.");
            GetTree().Quit();
        }
        catch(Exception error){GD.PushError(error.ToString());GetTree().Quit(1);}
        finally{ try{Directory.Delete(temp,true);}catch(IOException){} }
    }
}
