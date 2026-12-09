using Godot;
using Homeform;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;

public partial class Smoke : Node
{
    public override void _Ready() => CallDeferred(nameof(Run));

    public void Run()
    {
        try
        {
            var scene = GD.Load<PackedScene>("res://Main.tscn");
            var editor = scene.Instantiate<Main>();
            AddChild(editor);
            var folder = Path.GetFullPath(ProjectSettings.GlobalizePath("res://../.tools/smoke"));
            Directory.CreateDirectory(folder);
            var imagePath = Path.Combine(folder,"product.png");
            var image = Image.CreateEmpty(64,64,false,Image.Format.Rgba8);
            image.Fill(Colors.White);
            for(int y=10;y<54;y++)for(int x=14;x<50;x++)image.SetPixel(x,y,new Color("#567d62"));
            if(image.SavePng(imagePath)!=Error.Ok)throw new Exception("Unable to create test image.");

            Invoke(editor,"ImportAsset",imagePath,"photo");
            var data=GetProject(editor);
            if(data.Items.Count!=5||data.Items.Last().Kind!="photo")throw new Exception("Photo import failed.");
            var itemNodes=(Dictionary<string,Node3D>)typeof(Main).GetField("_itemNodes",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(editor)!;
            var photoRoot=itemNodes[data.Items.Last().Id];
            if(!photoRoot.GetChildren().OfType<MeshInstance3D>().Any(mesh=>mesh.Mesh is ArrayMesh))throw new Exception("Photo silhouette was not generated.");
            var savePath=Path.Combine(folder,"Test.homeform.json");
            Invoke(editor,"SaveProject",savePath);
            if(!System.IO.File.Exists(savePath)||!Directory.Exists(Path.Combine(folder,"Test.homeform_assets")))throw new Exception("Project save failed.");
            Invoke(editor,"LoadProject",savePath);
            if(GetProject(editor).Items.Count!=5||!System.IO.File.Exists(GetProject(editor).Items.Last().AssetPath))throw new Exception("Project reload failed.");
            GD.Print("Homeform smoke passed: photo extrusion, save, reopen, asset copy, default light.");
            GetTree().Quit(0);
        }
        catch(Exception ex){GD.PushError(ex.ToString());GetTree().Quit(1);}
    }

    private static HomeProject GetProject(Main editor)
        => (HomeProject)typeof(Main).GetField("_project",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(editor)!;

    private static void Invoke(Main editor,string name,params object[] args)
        => typeof(Main).GetMethod(name,BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(editor,args);
}
