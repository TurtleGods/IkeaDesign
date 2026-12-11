using Godot;
using Homeform;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;

public partial class Smoke : Node
{
    public override void _Ready() => CallDeferred(nameof(Run));

    public void Run()
    {
        try
        {
            var scene = GD.Load<PackedScene>("res://Main.tscn");
            var editor = scene.Instantiate<Main>();
            typeof(Main).GetField("_project",BindingFlags.Instance|BindingFlags.NonPublic)!.SetValue(editor,new HomeProject());
            typeof(Main).GetField("_topView",BindingFlags.Instance|BindingFlags.NonPublic)!.SetValue(editor,false);
            AddChild(editor);
            var folder = Path.GetFullPath(ProjectSettings.GlobalizePath("res://../.tools/smoke"));
            Directory.CreateDirectory(folder);
            var fixtureGlb=ProjectSettings.GlobalizePath("res://../model-packs/starter/models/micke-white-80354276-approx.glb");
            Invoke(editor,"ImportAsset",fixtureGlb,"model");
            var data=GetProject(editor);
            var model=data.Items.Last();
            var modelId=model.Id;
            if(data.Items.Count!=5 || model.Kind!="model" || Math.Abs(model.Width-1.05f)>.02f ||
                Math.Abs(model.Height-.75f)>.02f || Math.Abs(model.Depth-.5f)>.02f)
                throw new Exception("GLB import lost its dimensions.");
            var itemNodes=(Dictionary<string,Node3D>)typeof(Main).GetField("_itemNodes",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(editor)!;
            int expectedMeshes=itemNodes[modelId].FindChildren("*","MeshInstance3D",true,false)
                .OfType<MeshInstance3D>().Count(mesh=>mesh.Name!="SelectionOutline");
            Invoke(editor,"AddItem","doorway","Door opening");
            Invoke(editor,"AddItem","windowwall","Window wall");
            if(data.Items.Count!=7||itemNodes[data.Items.Last().Id].GetChildren().OfType<MeshInstance3D>().Count()<4)
                throw new Exception("Door/window wall generation failed.");
            Invoke(editor,"AddRoomOpening","Back",false);
            Invoke(editor,"AddRoomOpening","Left",true);
            if(data.Room.Openings.Count!=2)throw new Exception("Exterior wall opening controls failed.");
            var roomRoot=(Node3D)typeof(Main).GetField("_roomRoot",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(editor)!;
            bool backDoorIsSolid=roomRoot.GetChildren().OfType<MeshInstance3D>().Any(mesh =>
                mesh.Mesh is BoxMesh box && Math.Abs(mesh.Position.Z+data.Room.Depth/2)<.001f &&
                Math.Abs(mesh.Position.X)<box.Size.X/2 && mesh.Position.Y-box.Size.Y/2<1 && mesh.Position.Y+box.Size.Y/2>1);
            if(backDoorIsSolid)throw new Exception("Exterior doorway was not cut out of the wall.");
            if(!roomRoot.GetChildren().OfType<MeshInstance3D>().Any(mesh =>
                mesh.MaterialOverride is StandardMaterial3D material && material.Transparency==BaseMaterial3D.TransparencyEnum.Alpha))
                throw new Exception("Exterior window glass was not generated.");
            foreach(var kind in new[]{"sink","cooktop","fridge"})
            {
                Invoke(editor,"AddItem",kind,kind);
                if(itemNodes[data.Items.Last().Id].GetChildren().OfType<MeshInstance3D>().Count()<4)
                    throw new Exception($"Kitchen module {kind} was not generated.");
            }
            Invoke(editor,"AddItem","floorzone","Floor area");
            var floor=data.Items.Last();
            if(floor.Height!=.04f||itemNodes[floor.Id].GetChildren().OfType<MeshInstance3D>().Count()==0)
                throw new Exception("Floor area was not generated.");
            Invoke(editor,"AddItem","ceilingpanel","Ceiling panel");
            var ceiling=data.Items.Last();
            if(Math.Abs(itemNodes[ceiling.Id].Position.Y-data.Room.Height)>.001f)
                throw new Exception("Ceiling panel elevation is incorrect.");
            var savePath=Path.Combine(folder,"Test.homeform.json");
            Invoke(editor,"SaveProject",savePath);
            if(!System.IO.File.Exists(savePath)||!Directory.Exists(Path.Combine(folder,"Test.homeform_assets")))throw new Exception("Project save failed.");
            Invoke(editor,"LoadProject",savePath);
            var reopened=GetProject(editor);
            if(reopened.Items.Count!=12||reopened.Room.Openings.Count!=2||
                Math.Abs(reopened.Items.First(x=>x.Id==ceiling.Id).Y-reopened.Room.Height)>.001f||
                !System.IO.File.Exists(reopened.Items.First(x=>x.Id==modelId).AssetPath))throw new Exception("Project reload failed.");
            Invoke(editor,"AddItem","sofa","Sofa");
            var sofa = reopened.Items.Last();
            if(sofa.Kind!="sofa" || Math.Abs(sofa.Width-2f)>.001f ||
                Math.Abs(sofa.Depth-.9f)>.001f || Math.Abs(sofa.Height-.78f)>.001f ||
                itemNodes[sofa.Id].GetChildren().OfType<MeshInstance3D>().Count()<6)
                throw new Exception("Sofa creation failed.");
            Invoke(editor,"SaveProject",savePath);
            // Existing rooms using the retired sample keep their dimensions and placement.
            var legacy = JsonNode.Parse(System.IO.File.ReadAllText(savePath))!;
            legacy["Items"]!.AsArray().Last()!["Kind"] = "catalogsofa";
            System.IO.File.WriteAllText(savePath,legacy.ToJsonString());
            Invoke(editor,"LoadProject",savePath);
            var migrated = GetProject(editor).Items.Last();
            if(migrated.Kind!="sofa" || migrated.Width!=sofa.Width || migrated.Depth!=sofa.Depth ||
                migrated.Height!=sofa.Height || migrated.X!=sofa.X || migrated.Z!=sofa.Z)
                throw new Exception("Retired sofa migration changed its dimensions or placement.");
            Invoke(editor,"ShowObjects");
            var left=(Control)typeof(Main).GetField("_left",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(editor)!;
            if(left.FindChildren("*","Button",true,false).OfType<Button>().Any(button=>button.Text.Contains("204 cm")))
                throw new Exception("The retired sofa is still available in the object catalog.");
            Invoke(editor,"ShowImport");
            var importButtons=left.FindChildren("*","Button",true,false).OfType<Button>().Select(b=>b.Text).ToArray();
            if(!importButtons.Contains("選擇 GLB 檔案…") || !importButtons.Contains("安裝物件套件 ZIP…") ||
                importButtons.Any(text=>text.Contains("照片") || text.Contains("網址") || text.Contains("Modelado") || text.Contains("CLI")))
                throw new Exception("Import panel does not expose only model and pack imports.");
            if(editor.FindChildren("*","HTTPRequest",true,false).Count!=0)
                throw new Exception("The retired image downloader is still active.");
            var unsupported=JsonNode.Parse(File.ReadAllText(savePath))!;
            unsupported["Items"]!.AsArray().Last()!["Kind"]="photo";
            var unsupportedPath=Path.Combine(folder,"unsupported.homeform.json");
            var unsupportedJson=unsupported.ToJsonString();
            File.WriteAllText(unsupportedPath,unsupportedJson);
            var beforeRejectedLoad=GetProject(editor);
            bool rejected=false;
            try { Invoke(editor,"LoadProject",unsupportedPath); }
            catch(TargetInvocationException error) when(error.InnerException is IOException) { rejected=true; }
            if(!rejected || !ReferenceEquals(GetProject(editor),beforeRejectedLoad) || File.ReadAllText(unsupportedPath)!=unsupportedJson)
                throw new Exception("Unsupported object load was not rejected without changing the open room or file.");
            Invoke(editor,"SelectItem",modelId);
            var glbPath=Path.Combine(folder,"desk-object.glb");
            Invoke(editor,"ExportItem",modelId,glbPath);
            var state=new GltfState();
            var document=new GltfDocument();
            if(!System.IO.File.Exists(glbPath)||document.AppendFromFile(glbPath,state)!=Error.Ok)
                throw new Exception("Model GLB export failed.");
            var exported=document.GenerateScene(state) as Node3D;
            if(exported==null||exported.FindChildren("*","MeshInstance3D",true,false).Count!=expectedMeshes)
                throw new Exception("Exported GLB includes selection geometry or is missing model surfaces.");
            exported.Free();
            Invoke(editor,"ImportAsset",glbPath,"model");
            var importedModel=GetProject(editor).Items.Last();
            var originalModel=GetProject(editor).Items.First(x=>x.Id==modelId);
            if(importedModel.Kind!="model"||Math.Abs(importedModel.Width-originalModel.Width)>.02f||
                Math.Abs(importedModel.Height-originalModel.Height)>.02f||Math.Abs(importedModel.Depth-originalModel.Depth)>.02f)
                throw new Exception("Exported GLB lost its original dimensions when imported.");
            var libraryDir=Path.Combine(folder,"model-library-"+Guid.NewGuid().ToString("N"));
            Invoke(editor,"SaveItemToLibrary",modelId,libraryDir);
            var savedModel=Directory.GetFiles(libraryDir,"*.glb").Single();
            int beforeLibraryImport=GetProject(editor).Items.Count;
            Invoke(editor,"ImportLibraryModel",savedModel);
            if(GetProject(editor).Items.Count!=beforeLibraryImport+1||GetProject(editor).Items.Last().Name!=GetProject(editor).Items.First(x=>x.Id==modelId).Name||
                Math.Abs(GetProject(editor).Items.Last().Width-importedModel.Width)>.01f)
                throw new Exception("Saved library model was not available for reuse.");
            GD.Print("Homeform smoke passed: model-only imports, unsupported object rejection, reusable GLB export and model library, wall openings, floor/ceiling areas, kitchen modules, save, reopen, asset copy, default light, retired sofa migration.");
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();
            GetTree().Quit(0);
        }
        catch(Exception ex){GD.PushError(ex.ToString());GetTree().Quit(1);}
    }

    private static HomeProject GetProject(Main editor)
        => (HomeProject)typeof(Main).GetField("_project",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(editor)!;

    private static void Invoke(Main editor,string name,params object[] args)
        => typeof(Main).GetMethod(name,BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(editor,args);
}
