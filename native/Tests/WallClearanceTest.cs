using Godot;
using Homeform;
using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using System.Text.Json;

public partial class WallClearanceTest : Node
{
    public override async void _Ready()
    {
        try
        {
            void Near(float actual,float expected,string message)
            { if(Math.Abs(actual-expected)>.001f) throw new Exception($"{message}: {actual} != {expected}"); }
            float Gap(HomeProject room,ItemData item,int side)=>WallClearances.Measure(room,item).Single(g=>g.Side==side).Distance;
            var column=new ItemData { Kind="column",Width=.4f,Depth=.6f,Height=3.3f };
            var room=new HomeProject { Room=new RoomData { Width=6,Depth=6,Height=3.3f },Items=new(){column} };
            Near(Gap(room,column,0),2.76f,"Shell wall thickness was ignored");
            Near(Gap(room,column,2),2.66f,"Object depth was ignored");
            if(WallClearances.Measure(room,column).Count!=2) throw new Exception("Open room sides acquired imaginary walls.");
            room.Items.Add(new ItemData { Kind="wall",Name="右牆",X=2,Width=6,Depth=.3f,Height=3.3f,Rotation=Mathf.Pi/2 });
            room.Items.Add(new ItemData { Kind="wall",Name="下牆",Z=2,Width=6,Depth=.2f,Height=3.3f });
            Near(Gap(room,column,1),1.65f,"Rotated wall face was ignored");
            Near(Gap(room,column,3),1.6f,"Nearest wall clearance failed");

            var wall=new ItemData { Kind="wall",Z=-3,Width=8,Depth=.2f,Height=3.3f };
            var rotated=new ItemData { Kind="column",Width=.4f,Depth=.8f,Height=3.3f,Rotation=Mathf.Pi/4 };
            var custom=new HomeProject { Room=new RoomData { UseDefaultShell=false },Items=new(){wall,rotated} };
            Near(Gap(custom,rotated,2),2.9f-.6f/Mathf.Sqrt(2),"Rotated object clearance failed");
            wall.Rotation=Mathf.Pi/4;
            Near(Gap(custom,rotated,2),3-.5f/Mathf.Cos(Mathf.Pi/4),"Angled wall clearance failed");
            foreach(var measurement in WallClearances.Measure(custom,rotated))
                Near(measurement.From.DistanceTo(measurement.To),Math.Abs(measurement.Distance),"Guide endpoints disagree with the measured gap");
            wall.Rotation=0; rotated.Rotation=0; rotated.Z=-2.85f; rotated.Depth=.4f;
            Near(Gap(custom,rotated,2),-.15f,"Overlap was not reported as negative");
            rotated.X=10;
            if(WallClearances.Measure(custom,rotated).Any(g=>g.Side==2)) throw new Exception("An imaginary extension of a finite wall was measured.");
            custom.Items.Remove(rotated);
            if(WallClearances.Measure(custom,wall).Count!=0) throw new Exception("The selected wall measured itself.");

            const BindingFlags flags=BindingFlags.Instance|BindingFlags.NonPublic;
            var editor=GD.Load<PackedScene>("res://Main.tscn").Instantiate<Main>();
            var beam=new ItemData { Kind="ceilingpanel",Name="橫梁",Width=2,Depth=.3f,Height=.4f,Y=3.1f,Color="#d7d1c8" };
            var project=new HomeProject { Room=new RoomData { Width=6,Depth=6,Height=3.3f },Items=new(){beam} };
            typeof(Main).GetField("_project",flags)!.SetValue(editor,project);
            AddChild(editor);
            object? Invoke(string name,params object[] args)=>typeof(Main).GetMethod(name,flags)!.Invoke(editor,args);
            T Field<T>(string name)=>(T)typeof(Main).GetField(name,flags)!.GetValue(editor)!;
            HomeProject Current()=>Field<HomeProject>("_project");
            SpinBox Input(int side)=>Field<Control>("_right").FindChildren("*","SpinBox",true,false).OfType<SpinBox>()
                .Single(input=>input.HasMeta("clearance_side") && input.GetMeta("clearance_side").AsInt32()==side);
            Invoke("SelectItem",beam.Id);
            for(int frame=0;frame<4;frame++) await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
            Near((float)Input(0).Value,196,"Inspector cm conversion failed");
            if(Input(1).Visible) throw new Exception("The no-wall field is editable.");
            Input(0).Value=0;
            Near(beam.X,-1.96f,"Zero clearance did not align with the wall face");
            Input(0).Value=20;
            Near(beam.X,-1.76f,"Clearance entry did not position the beam");
            Near(beam.Y,3.1f,"Clearance changed elevation");
            Near(beam.Width,2,"Clearance changed object dimensions");
            Input(2).Value=10;
            Near(beam.Z,-2.71f,"Second-axis clearance failed");
            Invoke("Undo");
            Near(Current().Items.Single().Z,0,"Clearance undo did not restore position");
            Near(Current().Items.Single().X,-1.76f,"Clearance undo reverted the wrong axis");
            int history=((IList)Field<object>("_undoSteps")).Count;
            string state=JsonSerializer.Serialize(Current());
            Invoke("ClearanceGuides"); Invoke("RefreshWallClearances");
            if(((IList)Field<object>("_undoSteps")).Count!=history || JsonSerializer.Serialize(Current())!=state)
                throw new Exception("Reading measurements changed the project/history.");
            Invoke("BeginItemPlacement",new ItemData { Kind="chair",Width=.5f,Depth=.5f,Height=.8f },false);
            var camera=Field<Camera3D>("_camera");
            Invoke("UpdatePlacementAt",camera.UnprojectPosition(Vector3.Zero));
            var previewGuides=(System.Collections.Generic.IReadOnlyList<WallClearanceOverlay.Guide>)Invoke("ClearanceGuides")!;
            if(previewGuides.Count!=2 || Current().Items.Count!=1) throw new Exception("Unconfirmed placement has no wall guides or changed the room.");
            Invoke("CancelItemPlacement");
            if(DisplayServer.GetName()!="headless")
            {
                Invoke("ResetRoomView");
                for(int frame=0;frame<5;frame++) await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                GetViewport().GetTexture().GetImage().SavePng(ProjectSettings.GlobalizePath("res://../.tools/wall-clearance-preview.png"));
            }
            GD.Print("Wall clearances passed: wall thickness, rotated objects/walls, finite segments, overlap, cm inputs, beam alignment/elevation, undo, read-only measurements and placement previews.");
            GetTree().Quit();
        }
        catch(Exception error) { GD.PushError(error.ToString()); GetTree().Quit(1); }
    }
}
