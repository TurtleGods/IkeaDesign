using Godot;
using Homeform;
using System;
using System.IO;
using System.Linq;
using System.Reflection;

public partial class AirConditionerModels : Node
{
    public override void _Ready()
    {
        string temp=ProjectSettings.GlobalizePath("res://../.tools/ac-test-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(temp);
        try
        {
            var zip=ModelPackFixtures.AirConditioning(temp);
            var preview=ModelPackStore.Inspect(zip);
            var installed=ModelPackStore.Install(zip,Path.Combine(temp,"installed"),preview.Sha256);
            if(installed.Manifest.Models.Count!=2) throw new Exception("The AC pack must contain two variants.");
            var editor=GD.Load<PackedScene>("res://Main.tscn").Instantiate<Main>();
            const BindingFlags flags=BindingFlags.Instance|BindingFlags.NonPublic;
            typeof(Main).GetField("_modelPackRoot",flags)!.SetValue(editor,Path.Combine(temp,"installed"));
            AddChild(editor);
            foreach(var model in installed.Manifest.Models)
            {
                float width=model.Id.EndsWith("840") ? .84f : .735f;
                var path=Path.Combine(installed.Directory,model.File);
                if(FurnitureProperties.ReadGlb(path) is not { Type:"object",CanSit:false }) throw new Exception("Standalone AC properties missing.");
                var doc=new GltfDocument(); var state=new GltfState();
                if(doc.AppendFromFile(path,state)!=Error.Ok) throw new Exception("AC GLB import failed.");
                var scene=doc.GenerateScene(state) as Node3D ?? throw new Exception("AC has no geometry.");
                try
                {
                    var bounds=(Aabb)typeof(Main).GetMethod("Bounds",BindingFlags.Static|BindingFlags.NonPublic)!.Invoke(null,new object[]{scene})!;
                    if(Math.Abs(bounds.Size.X-width)>.0005f || Math.Abs(bounds.Size.Y-.315f)>.0005f || Math.Abs(bounds.Size.Z-.27f)>.0005f
                        || Math.Abs(bounds.Position.Y)>.0005f || Math.Abs(bounds.GetCenter().X)>.0005f || Math.Abs(bounds.GetCenter().Z)>.0005f)
                        throw new Exception($"Incorrect AC dimensions/origin: {model.Id}, {bounds}");
                    var meshes=scene.FindChildren("*","MeshInstance3D",true,false).OfType<MeshInstance3D>().ToArray();
                    foreach(var detail in new[]{"front_cover","outlet_cavity","direction_flap","display_window","intake_slot"})
                        if(!meshes.Any(mesh=>mesh.Name.ToString().Contains(detail))) throw new Exception("AC detail missing: "+detail);
                }
                finally { scene.Free(); }
            }
            typeof(Main).GetMethod("ShowObjects",flags)!.Invoke(editor,null);
            if(editor.FindChildren("*","Button",true,false).OfType<Button>().Count(b=>b.HasMeta("catalog_model_id")
                && b.GetMeta("catalog_model_id").AsString().StartsWith("wall-ac-white-"))!=2)
                throw new Exception("Both AC variants must appear in the catalog.");
            GD.Print("Air conditioner models passed: pack install, exact external geometry sizes, origin, details and standalone metadata.");
            GetTree().Quit();
        }
        catch(Exception error) { GD.PushError(error.ToString()); GetTree().Quit(1); }
        finally { Directory.Delete(temp,true); }
    }
}
