using Godot;
using Homeform;
using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

public partial class ModelPacks : Node
{
    public override async void _Ready()
    {
        var temp = ProjectSettings.GlobalizePath("res://../.tools/pack-test-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(temp);
        try
        {
            var zip = ProjectSettings.GlobalizePath("res://../model-packs/starter/Homeform-Starter-Model-Pack.zip");
            var preview = ModelPackStore.Inspect(zip);
            var storage = Path.Combine(temp,"installed");
            var installed = ModelPackStore.Install(zip,storage,preview.Sha256);
            if (ModelPackStore.List(storage).Count()!=1 || !File.Exists(Path.Combine(installed.Directory,preview.Manifest.Models[0].File)))
                throw new Exception("The complete pack was not installed persistently.");
            ModelPackStore.Install(zip,storage,preview.Sha256);
            if (ModelPackStore.List(storage).Count()!=1) throw new Exception("Reinstall created duplicate models.");
            void Reject(Action action)
            {
                try { action(); } catch (Exception error) when (error is IOException or InvalidDataException or JsonException) { return; }
                throw new Exception("An invalid pack was accepted.");
            }
            Reject(() => ModelPackStore.Install(zip,storage,new string('0',64)));
            byte[] glb = File.ReadAllBytes(Path.Combine(installed.Directory,preview.Manifest.Models[0].File));
            string Fixture(string name, Action<ModelPackManifest>? mutate=null, string? extra=null, bool corrupt=false)
            {
                var manifest = JsonSerializer.Deserialize<ModelPackManifest>(JsonSerializer.Serialize(preview.Manifest))!;
                manifest.Id="test-pack";
                mutate?.Invoke(manifest);
                var path=Path.Combine(temp,name+".zip");
                using var archive=ZipFile.Open(path,ZipArchiveMode.Create);
                void Add(string file,byte[] bytes) { using var output=archive.CreateEntry(file).Open(); output.Write(bytes); }
                Add("catalog.json",JsonSerializer.SerializeToUtf8Bytes(manifest));
                Add(preview.Manifest.Models[0].File,corrupt ? Encoding.UTF8.GetBytes("invalid glb") : glb);
                if(extra!=null) Add(extra,new byte[]{1});
                return path;
            }
            foreach(var entry in new[]{"../escaped.txt","/absolute.txt","C:/outside.txt","folder\\outside.txt","tool.exe","MODELS/"+Path.GetFileName(preview.Manifest.Models[0].File)})
            {
                var fixture=Fixture("unsafe-"+Guid.NewGuid().ToString("N"),extra:entry);
                Reject(()=>ModelPackStore.Inspect(fixture));
            }
            var missing=Fixture("missing",m=>m.Models[0].File="models/missing.glb");
            Reject(()=>ModelPackStore.Inspect(missing));
            var badSize=Fixture("bad-size",m=>m.Models[0].Dimensions=new[]{-1f,.75f,.5f});
            Reject(()=>ModelPackStore.Inspect(badSize));
            var corrupt=Fixture("corrupt",corrupt:true);
            Reject(()=>ModelPackStore.Install(corrupt,storage,ModelPackStore.Inspect(corrupt).Sha256));
            if(ModelPackStore.List(storage).Count()!=1 || Directory.EnumerateDirectories(storage,".install-*").Any())
                throw new Exception("A failed install published a partial pack or left staging files.");
            var multiple=Fixture("multiple",m=>m.Models.Add(new ModelPackEntry { Id="second-desk", Name="第二張桌子", File=m.Models[0].File, Dimensions=new[]{1.05f,.75f,.5f} }));
            ModelPackStore.Install(multiple,storage,ModelPackStore.Inspect(multiple).Sha256);
            var updated=Fixture("updated",m=>m.Version="1.1.0");
            ModelPackStore.Install(updated,storage,ModelPackStore.Inspect(updated).Sha256);
            if(ModelPackStore.List(storage).Count()!=3 || !Directory.Exists(installed.Directory))
                throw new Exception("Installing a new version removed the previous version.");

            var editor=GD.Load<PackedScene>("res://Main.tscn").Instantiate<Main>();
            var uiRoot=Path.Combine(temp,"ui-installed");
            typeof(Main).GetField("_modelPackRoot",BindingFlags.Instance|BindingFlags.NonPublic)!.SetValue(editor,uiRoot);
            AddChild(editor);
            await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
            object? Invoke(string method,params object[] args)=>typeof(Main).GetMethod(method,BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(editor,args);
            T Field<T>(string name)=>(T)typeof(Main).GetField(name,BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(editor)!;
            Invoke("ShowImport");
            var button=Field<Control>("_left").FindChildren("*","Button",true,false).OfType<Button>().Single(b=>b.Text=="安裝物件套件 ZIP…");
            button.EmitSignal(BaseButton.SignalName.Pressed);
            var picker=Field<FileDialog>("_fileDialog");
            if(!picker.Filters.Any(f=>f.Contains("*.zip"))) throw new Exception("ZIP picker is not connected.");
            picker.Hide();
            Invoke("OnFileSelected",zip);
            var deadline=DateTime.UtcNow.AddSeconds(15);
            while(Field<bool>("_packBusy") && DateTime.UtcNow<deadline) await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
            var dialog=Field<ConfirmationDialog>("_packDialog");
            if(!dialog.Visible || !dialog.DialogText.Contains(preview.Manifest.Name)) throw new Exception("Install confirmation did not appear.");
            dialog.EmitSignal(ConfirmationDialog.SignalName.Canceled); dialog.Hide();
            if(ModelPackStore.List(uiRoot).Any()) throw new Exception("Cancel installed the pack.");
            await (Task)Invoke("PreviewModelPack",zip)!;
            dialog.Hide();
            await (Task)Invoke("InstallPendingModelPack")!;
            var project=Field<HomeProject>("_project");
            int count=project.Items.Count;
            var modelButton=Field<Control>("_left").FindChildren("*","Button",true,false).OfType<Button>().Single(b=>b.Text==preview.Manifest.Models[0].Name);
            modelButton.EmitSignal(BaseButton.SignalName.Pressed);
            var desk=project.Items.Last();
            if(project.Items.Count!=count+1 || desk.Kind!="model" || Math.Abs(desk.Width-1.05f)>.001f || Math.Abs(desk.Height-.75f)>.001f || Math.Abs(desk.Depth-.5f)>.001f)
                throw new Exception("Pack model placement lost its dimensions.");
            var saved=Path.Combine(temp,"room.homeform.json");
            Invoke("SaveProject",saved);
            Directory.Move(uiRoot,uiRoot+"-removed");
            Invoke("LoadProject",saved);
            if(!File.Exists(Field<HomeProject>("_project").Items.Last().AssetPath)) throw new Exception("Saved room depends on the installed pack folder.");
            if(DisplayServer.GetName()!="headless")
            {
                Directory.Move(uiRoot+"-removed",uiRoot);
                Invoke("ShowImport");
                for(int frame=0;frame<5;frame++) await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                GetViewport().GetTexture().GetImage().SavePng(ProjectSettings.GlobalizePath("res://../.tools/model-pack-install.png"));
            }
            GD.Print("Model packs verified: ZIP validation, rollback, batch install, versions, confirmation, placement dimensions, and portable saved rooms.");
            GetTree().Quit();
        }
        catch(Exception error) { GD.PushError(error.ToString()); GetTree().Quit(1); }
        finally { Directory.Delete(temp,true); }
    }
}
