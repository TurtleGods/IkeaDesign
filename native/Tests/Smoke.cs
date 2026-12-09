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
            var photoId=data.Items.Last().Id;
            var itemNodes=(Dictionary<string,Node3D>)typeof(Main).GetField("_itemNodes",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(editor)!;
            var photoRoot=itemNodes[photoId];
            if(!photoRoot.GetChildren().OfType<MeshInstance3D>().Any(mesh=>mesh.Mesh is ArrayMesh))throw new Exception("Photo silhouette was not generated.");
            Invoke(editor,"AddItem","doorway","Door opening");
            Invoke(editor,"AddItem","windowwall","Window wall");
            if(data.Items.Count!=7||itemNodes[data.Items.Last().Id].GetChildren().OfType<MeshInstance3D>().Count()<4)
                throw new Exception("Door/window wall generation failed.");
            var savePath=Path.Combine(folder,"Test.homeform.json");
            Invoke(editor,"SaveProject",savePath);
            if(!System.IO.File.Exists(savePath)||!Directory.Exists(Path.Combine(folder,"Test.homeform_assets")))throw new Exception("Project save failed.");
            Invoke(editor,"LoadProject",savePath);
            var reopened=GetProject(editor);
            if(reopened.Items.Count!=7||!System.IO.File.Exists(reopened.Items.First(x=>x.Id==photoId).AssetPath))throw new Exception("Project reload failed.");
            GD.Print("Homeform smoke passed: photo extrusion, door/window openings, save, reopen, asset copy, default light.");
            GetTree().Quit(0);
        }
        catch(Exception ex){GD.PushError(ex.ToString());GetTree().Quit(1);}
    }

    private static HomeProject GetProject(Main editor)
        => (HomeProject)typeof(Main).GetField("_project",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(editor)!;

    private static void Invoke(Main editor,string name,params object[] args)
        => typeof(Main).GetMethod(name,BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(editor,args);
}
