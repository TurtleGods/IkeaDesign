using Godot;
using Homeform;
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;

public partial class Resize : Node
{
    public override async void _Ready()
    {
        try
        {
            var floor=new ItemData { Kind="floorzone",Name="測試地板",Width=2,Depth=1.4f,Height=.04f,X=.2f,Z=.3f,Rotation=.4f };
            var editor=GD.Load<PackedScene>("res://Main.tscn").Instantiate<Main>();
            typeof(Main).GetField("_project",BindingFlags.Instance|BindingFlags.NonPublic)!.SetValue(editor,new HomeProject { Items=new List<ItemData> { floor } });
            AddChild(editor);
            for(int frame=0;frame<4;frame++) await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
            HomeProject Project() => Field<HomeProject>(editor,"_project");
            int Steps() => ((ICollection)Field<object>(editor,"_undoSteps")).Count;
            var host=Field<SubViewportContainer>(editor,"_viewportHost");
            var camera=Field<Camera3D>(editor,"_camera");
            ResizeHandleOverlay.Handle[] Handles()
                => ((IEnumerable<ResizeHandleOverlay.Handle>)Invoke(editor,"ResizeHandles")!).ToArray();
            void MouseButton(Vector2 point,bool pressed)
            {
                var screen=host.GetGlobalTransformWithCanvas()*point;
                GetViewport().PushInput(new InputEventMouseButton { Position=screen,GlobalPosition=screen,ButtonIndex=Godot.MouseButton.Left,Pressed=pressed },true);
            }
            void Drag(int axis,int sign,Vector3 center,Vector3 direction,float distance,bool outsideRelease=false)
            {
                var handle=Handles().Single(h=>h.Axis==axis && h.Sign==sign);
                var args=new object[]{handle.Position,center,direction,0f};
                if(!(bool)typeof(Main).GetMethod("ResizeParameter",BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(editor,args)!)
                    throw new Exception("Resize handle could not establish its drag axis.");
                float start=(float)args[3];
                MouseButton(handle.Position,true);
                if(Field<object?>(editor,"_resizeDrag")==null) throw new Exception("Clicking the arrow did not start resizing.");
                var previous=handle.Position;
                for(int motion=1;motion<=4;motion++)
                {
                    var local=camera.UnprojectPosition(center+direction*(start+distance*motion/4));
                    var screen=host.GetGlobalTransformWithCanvas()*local;
                    GetViewport().PushInput(new InputEventMouseMotion { Position=screen,GlobalPosition=screen,Relative=local-previous,ButtonMask=MouseButtonMask.Left },true);
                    previous=local;
                }
                MouseButton(outsideRelease ? new Vector2(host.Size.X+25,previous.Y) : previous,false);
                if(Field<object?>(editor,"_resizeDrag")!=null) throw new Exception("Releasing the arrow did not stop resizing.");
            }
            void Undo() => GetViewport().PushInput(new InputEventKey { Keycode=Key.Z,PhysicalKeycode=Key.Z,CtrlPressed=true,Pressed=true },true);
            Vector3 Center(ItemData item) => new(item.X,item.Y+(item.Kind=="floorzone" ? .02f : item.Height/2),item.Z);
            Vector3 Direction(ItemData item,int axis)
            {
                var direction=Vector3.Zero;
                direction[axis]=1;
                return direction.Rotated(Vector3.Up,item.Rotation);
            }
            Invoke(editor,"SelectItem",floor.Id);
            if(Handles().Length!=4) throw new Exception("Floor selection must display four edge arrows.");
            var x=Direction(floor,0);
            var opposite=Center(floor)-x*floor.Width/2;
            Drag(0,1,Center(floor),x,.8f,true);
            if(Math.Abs(floor.Width-2.8f)>.002f || (Center(floor)-x*floor.Width/2).DistanceTo(opposite)>.002f || Steps()!=1)
                throw new Exception("Rotated floor resize did not preserve the opposite edge or one-step undo.");
            var z=Direction(floor,2);
            opposite=Center(floor)+z*floor.Depth/2;
            Drag(2,-1,Center(floor),z,-.4f);
            if(Math.Abs(floor.Depth-1.8f)>.002f || (Center(floor)+z*floor.Depth/2).DistanceTo(opposite)>.002f)
                throw new Exception("Floor depth resize did not preserve the opposite edge.");
            Undo();
            Undo();
            floor=Project().Items.Single();
            if(Math.Abs(floor.Width-2)>.002f || Math.Abs(floor.Depth-1.4f)>.002f || Math.Abs(floor.X-.2f)>.002f || Math.Abs(floor.Z-.3f)>.002f)
                throw new Exception("Repeated undo did not restore the floor dimensions and position.");
            Drag(0,-1,Center(floor),Direction(floor,0),20);
            if(Math.Abs(floor.Width-.1f)>.002f) throw new Exception("Floor resize did not enforce a positive minimum size.");
            Undo();

            var wall=new ItemData { Kind="wall",Name="測試牆面",Width=2,Depth=.12f,Height=2.8f,Rotation=.6f };
            Project().Items.Clear();
            Project().Items.Add(wall);
            Invoke(editor,"SelectItem",wall.Id);
            Invoke(editor,"SetView",false);
            Invoke(editor,"ResetHistory",false);
            if(Handles().Length!=4) throw new Exception("3D wall selection must display width and height arrows.");
            Drag(1,1,Center(wall),Vector3.Up,.5f);
            if(Math.Abs(wall.Height-3.3f)>.002f || Math.Abs(wall.Y)>.002f) throw new Exception("Top arrow did not extend the wall from its fixed base.");
            float top=wall.Y+wall.Height;
            Drag(1,-1,Center(wall),Vector3.Up,.3f);
            if(Math.Abs(wall.Height-3.0f)>.002f || Math.Abs(wall.Y-.3f)>.002f || Math.Abs(wall.Y+wall.Height-top)>.002f)
                throw new Exception("Bottom arrow did not shorten the wall while preserving its top.");
            Undo();Undo();
            wall=Project().Items.Single();
            if(DisplayServer.GetName()!="headless")
            {
                var previewFolder=ProjectSettings.GlobalizePath("res://../.tools/resize");
                Directory.CreateDirectory(previewFolder);
                for(int frame=0;frame<4;frame++) await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                GetViewport().GetTexture().GetImage().SavePng(Path.Combine(previewFolder,"wall-arrows.png"));
            }
            Invoke(editor,"SetView",true);
            opposite=Center(wall)-Direction(wall,2)*wall.Depth/2;
            Drag(2,1,Center(wall),Direction(wall,2),.08f);
            if(Math.Abs(wall.Depth-.20f)>.002f || (Center(wall)-Direction(wall,2)*wall.Depth/2).DistanceTo(opposite)>.002f)
                throw new Exception("Plan-view wall thickness did not resize from the selected edge.");

            Project().Room.UseDefaultShell=false;
            Project().Items.Clear();
            Project().Items.Add(new ItemData { Kind="floorzone",Width=12,Depth=2,Height=.04f,X=3 });
            using(var extended=new WalkNavigation(Project(),.224f,1.7f))
                if(extended.FindPath(new Vector2(5.5f,0),new Vector2(8.5f,0)).Length==0)
                    throw new Exception("Navigation bounds did not expand with a custom floor.");

            Project().Items.Clear();
            Project().Room=new RoomData();
            Invoke(editor,"SelectRoomSurface","Floor");
            Invoke(editor,"UpdateCamera");
            Invoke(editor,"ResetHistory",false);
            var room=Project().Room;
            var cameraPosition=camera.Position;
            Drag(0,1,new Vector3(0,.02f,0),Vector3.Right,1);
            if(Math.Abs(room.Width-6.8f)>.002f || Math.Abs(room.CenterX-.5f)>.002f || Math.Abs(room.CenterX-room.Width/2+2.9f)>.002f)
                throw new Exception("Room floor resizing did not anchor the opposite edge.");
            Drag(2,-1,new Vector3(room.CenterX,.02f,room.CenterZ),Vector3.Back,-.6f);
            if(Math.Abs(room.Depth-5)>.002f || Math.Abs(room.CenterZ+.3f)>.002f || camera.Position.DistanceTo(cameraPosition)>.002f)
                throw new Exception("Room depth resizing moved the camera or failed to move its edge.");
            using(var navigation=new WalkNavigation(Project(),.224f,1.7f))
                if(!navigation.CanStand(new Vector2(3.5f,0))) throw new Exception("Navigation ignored the extended room floor.");
            var folder=ProjectSettings.GlobalizePath("res://../.tools/resize");
            Directory.CreateDirectory(folder);
            var saved=Path.Combine(folder,"room.homeform.json");
            Invoke(editor,"SaveProject",saved);
            Undo();Undo();
            if(Math.Abs(Project().Room.CenterX)>.002f || Math.Abs(Project().Room.CenterZ)>.002f || Field<string>(editor,"_selectedRoomSurface")!="Floor")
                throw new Exception("Room resize undo did not restore its origin and selection.");
            Invoke(editor,"LoadProject",saved);
            if(Math.Abs(Project().Room.CenterX-.5f)>.002f || Math.Abs(Project().Room.CenterZ+.3f)>.002f)
                throw new Exception("Room origin did not survive save/reopen.");
            Invoke(editor,"SelectRoomSurface","Floor");
            if(DisplayServer.GetName()!="headless")
            {
                for(int frame=0;frame<4;frame++) await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                GetViewport().GetTexture().GetImage().SavePng(Path.Combine(folder,"floor-arrows.png"));
            }
            GD.Print("Resize passed: four floor and wall arrows, rotated edges, fixed opposite edges, height and thickness, minimum sizes, outside release, grouped undo, room origin, navigation, save/reopen.");
            GetTree().Quit();
        }
        catch(Exception error){GD.PushError(error.ToString());GetTree().Quit(1);}
    }

    private static T Field<T>(Main editor,string name)
        => (T)typeof(Main).GetField(name,BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(editor)!;
    private static object? Invoke(Main editor,string name,params object[] args)
        => typeof(Main).GetMethod(name,BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(editor,args);
}
