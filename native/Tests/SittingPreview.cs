using Godot;
using Homeform;
using System;
using System.Collections.Generic;
using System.Reflection;

// Renders people seated on a chair, a stool and a sofa so the seat-height fit can be reviewed in .tools/.
public partial class SittingPreview : Node
{
    public override async void _Ready()
    {
        try
        {
            var editor=GD.Load<PackedScene>("res://Main.tscn").Instantiate<Main>();
            var items=new List<ItemData>
            {
                new() { Id="chair",Kind="chair",Name="椅子",X=-1.6f,Width=.55f,Depth=.55f,Height=.85f,Color="#8a7f70" },
                new() { Id="stool",Kind="chair",Name="高腳椅",X=-.6f,Width=.45f,Depth=.45f,Height=1.15f,Color="#8a7f70" },
                new() { Id="sofa",Kind="sofa",Name="沙發",X=1.1f,Width=2f,Depth=.9f,Height=.78f,Color="#a18c76" }
            };
            foreach(var (seat,offset) in new[]{("chair",0f),("stool",0f),("sofa",-.5f)})
                items.Add(new ItemData { Kind="person",Name="人物",Width=.56f,Depth=.32f,Height=1.70f,SeatId=seat,SeatOffset=offset });
            typeof(Main).GetField("_project",BindingFlags.Instance|BindingFlags.NonPublic)!.SetValue(editor,new HomeProject { Items=items });
            typeof(Main).GetField("_topView",BindingFlags.Instance|BindingFlags.NonPublic)!.SetValue(editor,false);
            AddChild(editor);
            if(DisplayServer.GetName()=="headless"){GetTree().Quit();return;}
            for(int frame=0;frame<6;frame++) await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
            var camera=(Camera3D)typeof(Main).GetField("_camera",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(editor)!;
            var viewport=(SubViewport)typeof(Main).GetField("_viewport",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(editor)!;
            foreach(var (name,from) in new[]{("front",new Vector3(.2f,1.3f,4.6f)),("side",new Vector3(-5.2f,1.1f,1.2f))})
            {
                camera.Position=from;
                camera.LookAt(new Vector3(-.2f,.7f,0));
                for(int frame=0;frame<4;frame++) await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                viewport.GetTexture().GetImage().SavePng(ProjectSettings.GlobalizePath($"res://../.tools/sitting-{name}.png"));
            }
            GetTree().Quit();
        }
        catch(Exception error){GD.PushError(error.ToString());GetTree().Quit(1);}
    }
}
