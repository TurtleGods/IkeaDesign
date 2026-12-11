using Godot;
using Homeform;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

public partial class B9FloorPlanPreview : Node
{
    public override async void _Ready()
    {
        try
        {
            var editor = GD.Load<PackedScene>("res://Main.tscn").Instantiate<Main>();
            AddChild(editor);
            var data=Field<HomeProject>(editor,"_project");
            if(data.Name!="B9 平面圖" || data.Room.UseDefaultShell || data.Room.Height!=3.30f)
                throw new Exception("Default B9 plan was not loaded.");
            if(data.Items.Count(x=>x.Kind=="column")!=4 || data.Items.Count(x=>x.Kind=="windowwall")!=6)
                throw new Exception("Plan columns or windows are missing.");
            if(data.Items.Single(x=>x.Name=="B9 右上東牆 328 cm").Kind!="wall")
                throw new Exception("Bedroom 3's right-side wall must be solid.");
            foreach(var window in data.Items.Where(x=>x.Kind=="windowwall"))
                if(window.SillHeight!=.56f || window.OpeningHeight!=1.66f || window.FixedGlassHeight!=.50f)
                    throw new Exception("Window elevation does not match the supplied dimensions.");
            if(data.Items.Where(x=>x.Kind=="doorway").Any(x=>x.OpeningHeight!=2.30f))
                throw new Exception("Door height does not match the supplied dimensions.");
            var sliding=data.Items.Single(x=>x.Kind=="slidingdoor");
            if(sliding.OpeningHeight!=2.20f || sliding.OpeningWidth!=2.15f || sliding.SillHeight!=0 || sliding.FixedGlassHeight!=0)
                throw new Exception("Living balcony door must be a 220 cm floor-level sliding glass door.");
            static Vector2 At(float x,float z) => new(x-3.8f,z-3.75f);
            using(var walk=new WalkNavigation(data,.224f,1.70f))
            {
                foreach(var (room,destination) in new[]{("臥室一",At(1.5f,1.5f)),("臥室二",At(1.5f,4.0f)),("臥室三",At(5.5f,1.5f)),("上方浴室",At(4.0f,.7f)),("下方浴室",At(5.0f,4.8f)),("廚房",At(7.5f,5.0f)),("玄關",At(7.8f,7.5f)),("工作陽台",At(7.5f,2.0f))})
                    if(walk.FindPath(At(2.0f,7.0f),destination).Length==0) throw new Exception($"DWG room {room} cannot be reached.");
            }
            var inside=new Vector2(-3.30f,sliding.Z-sliding.OpeningWidth/4);
            var balcony=new Vector2(-4.40f,inside.Y);
            using(var closed=new WalkNavigation(data,.224f,1.70f))
                if(closed.CanTravel(inside,balcony)) throw new Exception("A closed sliding door must block walking.");
            sliding.SlideAmount=1;
            using(var open=new WalkNavigation(data,.224f,1.70f))
                if(!open.CanTravel(inside,balcony)) throw new Exception("An open sliding door must allow access to the balcony.");
            sliding.SlideAmount=-1;
            inside.Y=sliding.Z+sliding.OpeningWidth/4;
            balcony.Y=inside.Y;
            using(var reverse=new WalkNavigation(data,.224f,1.70f))
                if(!reverse.CanTravel(inside,balcony)) throw new Exception("Sliding in the opposite direction must open the opposite passage.");
            sliding.SlideAmount=0;
            if(Field<Node3D>(editor,"_roomRoot").GetChildCount()!=0)
                throw new Exception("The old rectangular room overlaps the plan.");
            var nodes=Field<Dictionary<string,Node3D>>(editor,"_itemNodes");
            Invoke(editor,"SetView",false);
            Invoke(editor,"SelectItem",sliding.Id);
            var slider=editor.FindChildren("*","HSlider",true,false).OfType<HSlider>().Single();
            foreach(double position in new[]{100.0,-100.0})
            {
                slider.Value=position;
                var panels=nodes[sliding.Id].GetChildren().OfType<MeshInstance3D>()
                    .Where(x=>x.MaterialOverride is StandardMaterial3D material && material.Transparency==BaseMaterial3D.TransparencyEnum.Alpha).ToArray();
                if(panels.Length!=2 || panels.Any(x=>Math.Abs(x.Position.X-sliding.OpeningWidth/4*Math.Sign(position))>.001f))
                    throw new Exception("Sliding panels did not move onto separate tracks using the inspector control.");
            }
            slider.Value=0;
            var westWindow=data.Items.Single(x=>x.Name=="B9 左上西窗 180 cm");
            var windowMeshes=nodes[westWindow.Id].GetChildren().OfType<MeshInstance3D>().ToArray();
            if(!windowMeshes.Any(x=>x.Mesh is BoxMesh box && Math.Abs(box.Size.X-1.80f)<.001f && Math.Abs(x.Position.Y-1.06f)<.001f))
                throw new Exception("The 180 cm window or 50 cm lower fixed glass divider is incorrect.");
            var output=ProjectSettings.GlobalizePath("res://../.tools/B9-verified.homeform.json");
            System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(output)!);
            Invoke(editor,"SaveProject",output);
            Invoke(editor,"LoadProject",output);
            data=Field<HomeProject>(editor,"_project");
            if(data.Room.UseDefaultShell || data.Notes.Count<4 || data.Items.Single(x=>x.Id==westWindow.Id).FixedGlassHeight!=.50f)
                throw new Exception("B9 plan metadata did not survive saving and loading.");
            Invoke(editor,"SetView",true);
            for(int frame=0;frame<3;frame++) await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
            var column=data.Items.Single(x=>x.Name=="B9 玄關柱 120 x 80 cm");
            var camera=Field<Camera3D>(editor,"_camera");
            var host=Field<SubViewportContainer>(editor,"_viewportHost");
            var point=host.GetGlobalTransformWithCanvas()*camera.UnprojectPosition(new Vector3(column.X,1,column.Z));
            GetViewport().PushInput(new InputEventMouseButton { Position=point,GlobalPosition=point,ButtonIndex=MouseButton.Left,Pressed=true },true);
            GetViewport().PushInput(new InputEventMouseButton { Position=point,GlobalPosition=point,ButtonIndex=MouseButton.Left,Pressed=false },true);
            if(Field<string>(editor,"_selectedId")!=column.Id)throw new Exception("Plan column cannot be selected by mouse.");
            Invoke(editor,"SelectItem",new object?[]{null}!);
            if(DisplayServer.GetName()!="headless")
            {
                Invoke(editor,"SetView",true);
                for(int frame=0;frame<4;frame++) await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                var viewport=Field<SubViewport>(editor,"_viewport");
                viewport.GetTexture().GetImage().SavePng(ProjectSettings.GlobalizePath("res://../.tools/B9-plan-preview.png"));
                Invoke(editor,"SetView",false);
                for(int frame=0;frame<4;frame++) await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                viewport.GetTexture().GetImage().SavePng(ProjectSettings.GlobalizePath("res://../.tools/B9-3d-preview.png"));
            }
            GD.Print($"B9 plan passed: {data.Items.Count} architectural objects, 330 cm walls, 230 cm doors, two-section windows, save/reopen.");
            GetTree().Quit();
        }
        catch(Exception error){GD.PushError(error.ToString());GetTree().Quit(1);}
    }

    private static T Field<T>(Main editor,string name)
        => (T)typeof(Main).GetField(name,BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(editor)!;
    private static void Invoke(Main editor,string name,params object[] args)
        => typeof(Main).GetMethod(name,BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(editor,args);
}
