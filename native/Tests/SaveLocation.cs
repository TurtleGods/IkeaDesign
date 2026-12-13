using Godot;
using Homeform;
using System;
using System.IO;
using System.Reflection;

// File dialogs start in a folder the user owns, and nothing is saved inside a macOS application bundle.
public partial class SaveLocation : Node
{
    public override async void _Ready()
    {
        var temp=Path.GetFullPath(ProjectSettings.GlobalizePath("res://../.tools/save-location-"+Guid.NewGuid().ToString("N")));
        try
        {
            var bundle=Path.Combine(temp,"Homeform.app","Contents","MacOS"); var documents=Path.Combine(temp,"Documents");
            Directory.CreateDirectory(bundle); Directory.CreateDirectory(documents);
            if(!PackLocations.InsideBundle(Path.Combine(bundle,"home.homeform.json")) || !PackLocations.InsideBundle(Path.Combine(temp,"Homeform.APP","a.json"))
                || PackLocations.InsideBundle(Path.Combine(documents,"home.homeform.json")) || PackLocations.InsideBundle(Path.Combine(temp,"my.app.json")))
                throw new Exception("Bundle detection is wrong.");
            if(PackLocations.DialogDirectory(null,null,documents)!=documents) throw new Exception("A new project should open the dialog in Documents.");
            if(PackLocations.DialogDirectory(bundle,Path.Combine(bundle,"a.json"),documents)!=documents) throw new Exception("The dialog must not start inside the bundle.");
            if(PackLocations.DialogDirectory(null,Path.Combine(temp,"a.json"),documents)!=temp) throw new Exception("An open project's folder should be offered.");
            if(PackLocations.DialogDirectory(documents,Path.Combine(temp,"a.json"),bundle)!=documents) throw new Exception("The last folder used comes first.");
            if(PackLocations.DialogDirectory(Path.Combine(temp,"missing"),null,documents)!=documents) throw new Exception("A missing folder falls back to Documents.");

            const BindingFlags flags=BindingFlags.Instance|BindingFlags.NonPublic;
            var editor=GD.Load<PackedScene>("res://Main.tscn").Instantiate<Main>();
            AddChild(editor);
            await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
            T Field<T>(string name)=>(T)typeof(Main).GetField(name,flags)!.GetValue(editor)!;
            void Choose(string purpose,string path)
            {
                typeof(Main).GetField("_pendingImport",flags)!.SetValue(editor,purpose);
                typeof(Main).GetMethod("OnFileSelected",flags)!.Invoke(editor,new object[]{path});
            }
            Choose("project-save",Path.Combine(bundle,"home.homeform.json"));
            if(File.Exists(Path.Combine(bundle,"home.homeform.json")) || Directory.Exists(Path.Combine(bundle,"home.homeform_assets")) || !Field<Label>("_status").Text.Contains(".app"))
                throw new Exception("Saving inside the bundle must be refused with an explanation.");
            if(Field<string?>("_projectPath")!=null) throw new Exception("A refused save must not become the project path.");
            Choose("project-save",Path.Combine(documents,"home.homeform.json"));
            if(!File.Exists(Path.Combine(documents,"home.homeform.json")) || Field<string?>("_dialogDirectory")!=documents)
                throw new Exception("Saving to Documents should work and be remembered.");
            GD.Print("Save location verified.");
            GetTree().Quit();
        }
        catch(Exception error){GD.PushError(error.ToString());GetTree().Quit(1);}
        finally{ try{Directory.Delete(temp,true);}catch(IOException){} }
    }
}
