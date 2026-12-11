using Godot;
using Homeform;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.Json;

public partial class Navigation : Node
{
    public override async void _Ready()
    {
        try
        {
            var editor=GD.Load<PackedScene>("res://Main.tscn").Instantiate<Main>();
            AddChild(editor);
            for(int frame=0;frame<4;frame++) await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
            var host=Field<SubViewportContainer>(editor,"_viewportHost");
            var camera=Field<Camera3D>(editor,"_camera");
            var data=Field<HomeProject>(editor,"_project");
            void Button(Vector2 position,MouseButton button,bool pressed)
                => GetViewport().PushInput(new InputEventMouseButton { Position=position,GlobalPosition=position,ButtonIndex=button,Pressed=pressed },true);
            void Motion(Vector2 from,Vector2 to,MouseButtonMask mask)
                => GetViewport().PushInput(new InputEventMouseMotion { Position=to,GlobalPosition=to,Relative=to-from,ButtonMask=mask },true);
            void KeyInput(Key key,bool pressed)
                => GetViewport().PushInput(new InputEventKey { Keycode=key,PhysicalKeycode=key,Pressed=pressed },true);
            Vector2 Screen(Vector3 point) => host.GetGlobalTransformWithCanvas()*camera.UnprojectPosition(point);
            var center=host.GlobalPosition+host.Size/2;
            float size=camera.Size;
            Button(center,MouseButton.WheelUp,true);
            Button(center,MouseButton.WheelUp,false);
            float zoomed=camera.Size;
            if(zoomed>=size) throw new Exception("Wheel zoom failed.");
            Button(center,MouseButton.Middle,true);
            Motion(center,center+new Vector2(55,30),MouseButtonMask.Middle);
            Button(new Vector2(host.GlobalPosition.X+host.Size.X+20,center.Y),MouseButton.Middle,false);
            if(Field<Vector3>(editor,"_cameraOffset").Length()<.1f || Field<bool>(editor,"_panning") || Math.Abs(camera.Size-zoomed)>.001f)
                throw new Exception("Middle pan failed or reset floor-plan zoom.");
            Invoke(editor,"SetView",false);
            var before=camera.Position;
            Button(center,MouseButton.Middle,true);
            Motion(center,center+new Vector2(-30,15),MouseButtonMask.Middle);
            Button(center+new Vector2(-30,15),MouseButton.Middle,false);
            if(camera.Position.DistanceTo(before)<.05f || Math.Abs(camera.Position.Y-before.Y)>.001f)
                throw new Exception("Perspective horizontal pan failed.");

            var reset=editor.FindChildren("*","Button",true,false).OfType<Button>().Single(button=>button.Text=="回到房間");
            var roomBeforeReset=JsonSerializer.Serialize(data);
            int historyBeforeReset=Field<System.Collections.IList>(editor,"_undoSteps").Count;
            void LoseView()
            {
                typeof(Main).GetField("_cameraOffset",BindingFlags.Instance|BindingFlags.NonPublic)!.SetValue(editor,new Vector3(200,0,-200));
                typeof(Main).GetField("_planSize",BindingFlags.Instance|BindingFlags.NonPublic)!.SetValue(editor,2f);
                typeof(Main).GetField("_distance",BindingFlags.Instance|BindingFlags.NonPublic)!.SetValue(editor,2f);
                Invoke(editor,"UpdateCamera");
            }
            void AssertRoomVisible()
            {
                var bounds=WalkNavigation.FloorBounds(data);
                foreach(float x in new[]{bounds.Position.X,bounds.End.X})
                foreach(float z in new[]{bounds.Position.Y,bounds.End.Y})
                foreach(float y in new[]{0,data.Room.Height})
                {
                    var point=new Vector3(x,y,z);
                    if(camera.IsPositionBehind(point) || !new Rect2(Vector2.Zero,host.Size).HasPoint(camera.UnprojectPosition(point)))
                        throw new Exception("Reset view did not fit the entire room inside the viewport.");
                }
                if(JsonSerializer.Serialize(data)!=roomBeforeReset || Field<System.Collections.IList>(editor,"_undoSteps").Count!=historyBeforeReset)
                    throw new Exception("Reset view changed room data or undo history.");
            }
            LoseView();
            reset.EmitSignal(BaseButton.SignalName.Pressed);
            if(Field<bool>(editor,"_topView")) throw new Exception("Reset view unexpectedly switched to the floor plan.");
            AssertRoomVisible();
            Invoke(editor,"SetView",true);
            LoseView();
            Field<LineEdit>(editor,"_projectName").GrabFocus();
            KeyInput(Key.Home,true); KeyInput(Key.Home,false);
            if(camera.Size!=2) throw new Exception("Home in a text field reset the scene.");
            host.GrabFocus();
            KeyInput(Key.Home,true); KeyInput(Key.Home,false);
            if(!Field<bool>(editor,"_topView")) throw new Exception("Home unexpectedly changed the view mode.");
            AssertRoomVisible();

            Invoke(editor,"BeginPlacePerson",false);
            var floorPoint=new Vector3(3.2f-3.8f,0,6.8f-3.75f);
            var placement=Screen(floorPoint);
            Button(placement,MouseButton.Left,true);
            Button(placement,MouseButton.Left,false);
            var person=data.Items.Single(x=>x.Kind=="person");
            if(Math.Abs(person.Height-1.70f)>.001f || new Vector2(person.X-floorPoint.X,person.Z-floorPoint.Z).Length()>.02f)
                throw new Exception("Person placement did not match the clicked floor position.");
            var nodes=Field<Dictionary<string,Node3D>>(editor,"_itemNodes");
            if(nodes[person.Id].GetChild<Node3D>(0).FindChildren("*","MeshInstance3D",true,false).Count<6) throw new Exception("Humanoid geometry is missing.");
            Invoke(editor,"EnterWalk",person);
            if(!Field<bool>(editor,"_walkMode") || nodes[person.Id].Visible || Math.Abs(camera.Position.Y-1.581f)>.001f)
                throw new Exception("Eye-level mode failed.");
            var beforeWalkReset=JsonSerializer.Serialize(data);
            reset.EmitSignal(BaseButton.SignalName.Pressed);
            if(Field<bool>(editor,"_walkMode") || !nodes[person.Id].Visible || JsonSerializer.Serialize(data)!=beforeWalkReset)
                throw new Exception("Reset from walking did not restore editor visibility without moving the person.");
            Invoke(editor,"EnterWalk",person);
            var start=new Vector2(person.X,person.Z);
            KeyInput(Key.W,true);
            for(int frame=0;frame<12;frame++) editor._PhysicsProcess(1.0/60);
            KeyInput(Key.W,false);
            if(new Vector2(person.X,person.Z).DistanceTo(start)<.20f) throw new Exception("W key did not move the person.");
            start=new Vector2(person.X,person.Z);
            KeyInput(Key.Right,true);
            for(int frame=0;frame<6;frame++) editor._PhysicsProcess(1.0/60);
            KeyInput(Key.Right,false);
            if(new Vector2(person.X,person.Z).DistanceTo(start)<.10f) throw new Exception("Arrow strafing failed.");
            Button(center,MouseButton.Right,true);
            Motion(center,center+new Vector2(0,95),MouseButtonMask.Right);
            Button(center+new Vector2(0,95),MouseButton.Right,false);
            if(camera.Rotation.X>-.5f) throw new Exception("Right-drag look failed.");
            var destination=new Vector3(person.X+.10f,0,7.95f-3.75f);
            var click=Screen(destination);
            Button(click,MouseButton.Left,true);
            Button(click,MouseButton.Left,false);
            if(Field<Queue<Vector2>>(editor,"_walkPath").Count==0) throw new Exception($"Click-to-walk route was not created at {click}.");
            for(int frame=0;frame<240;frame++) editor._PhysicsProcess(1.0/60);
            if(new Vector2(person.X-destination.X,person.Z-destination.Z).Length()>.03f)
                throw new Exception("Person did not reach clicked destination.");
            KeyInput(Key.W,true);
            for(int frame=0;frame<240;frame++) editor._PhysicsProcess(1.0/60);
            KeyInput(Key.W,false);
            using(var navigation=new WalkNavigation(data,.224f,1.70f))
            {
                if(!navigation.CanStand(new Vector2(person.X,person.Z))) throw new Exception("Keyboard movement crossed a wall or floor edge.");
                var route=navigation.FindPath(new Vector2(-.6f,3.0f),new Vector2(-2.5f,-2.5f));
                if(route.Length<3) throw new Exception("Navigation could not route through the B9 bedroom door.");
                var previous=new Vector2(-.6f,3.0f);
                foreach(var point in route)
                {
                    if(!navigation.CanTravel(previous,point)) throw new Exception("A walking path crosses an obstacle.");
                    previous=point;
                }
            }
            KeyInput(Key.Escape,true);
            if(Field<bool>(editor,"_walkMode") || !nodes[person.Id].Visible) throw new Exception("Escape did not restore editor mode.");
            var save=ProjectSettings.GlobalizePath("res://../.tools/navigation.homeform.json");
            Invoke(editor,"SaveProject",save);
            Invoke(editor,"LoadProject",save);
            if(Field<HomeProject>(editor,"_project").Items.Single(x=>x.Kind=="person").Height!=1.70f)
                throw new Exception("Person did not survive project reload.");
            Invoke(editor,"SetView",true);
            await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
            var personButton=editor.FindChildren("*","Button",true,false).OfType<Button>().Single(x=>x.Text=="放置人物");
            var dragStart=personButton.GlobalPosition+personButton.Size/2;
            var dropWorld=new Vector3(1.5f-3.8f,0,6.9f-3.75f);
            var drop=Screen(dropWorld);
            void DragInput(InputEvent input){GetViewport().PushInput(input,true);}
            DragInput(new InputEventMouseMotion { Position=dragStart,GlobalPosition=dragStart });
            DragInput(new InputEventMouseButton { Position=dragStart,GlobalPosition=dragStart,ButtonIndex=MouseButton.Left,Pressed=true,ButtonMask=MouseButtonMask.Left });
            DragInput(new InputEventMouseMotion { Position=dragStart+new Vector2(10,15),GlobalPosition=dragStart+new Vector2(10,15),Relative=new Vector2(10,15),ButtonMask=MouseButtonMask.Left });
            await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
            if(!GetViewport().GuiIsDragging()) throw new Exception("Person drag did not start.");
            DragInput(new InputEventMouseMotion { Position=drop,GlobalPosition=drop,Relative=drop-dragStart-new Vector2(10,15),ButtonMask=MouseButtonMask.Left });
            await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
            // Synthetic engine events leave the native OS cursor unchanged. Deliver the
            // drop callback at the simulated event position without moving the OS cursor.
            var surface=host.GetChildren().OfType<SceneInputSurface>().Single();
            var localDrop=surface.GetGlobalTransformWithCanvas().AffineInverse()*drop;
            var dragData=GetViewport().GuiGetDragData();
            if(!surface._CanDropData(localDrop,dragData)) throw new Exception("Person drop target was rejected.");
            surface._DropData(localDrop,dragData);
            DragInput(new InputEventMouseButton { Position=drop,GlobalPosition=drop,ButtonIndex=MouseButton.Left,Pressed=false });
            await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
            var loaded=Field<HomeProject>(editor,"_project");
            if(loaded.Items.Count(x=>x.Kind=="person")!=2 || Field<bool>(editor,"_placingPerson"))
                throw new Exception($"Dragging a person from the toolbar onto the floor failed. Count {loaded.Items.Count(x=>x.Kind=="person")}, placing {Field<bool>(editor,"_placingPerson")}");
            if(DisplayServer.GetName()!="headless")
            {
                for(int frame=0;frame<4;frame++) await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                Field<SubViewport>(editor,"_viewport").GetTexture().GetImage().SavePng(ProjectSettings.GlobalizePath("res://../.tools/person-placement-preview.png"));
                person=loaded.Items.Last(x=>x.Kind=="person");
                person.X=3.7f-3.8f;
                person.Z=7.1f-3.75f;
                person.Rotation=Mathf.Pi;
                Invoke(editor,"EnterWalk",person);
                if(Field<Node3D>(editor,"_roomRoot").GetChildCount()==0) throw new Exception("Interior ceiling is missing.");
                for(int frame=0;frame<4;frame++) await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                Field<SubViewport>(editor,"_viewport").GetTexture().GetImage().SavePng(ProjectSettings.GlobalizePath("res://../.tools/walk-mode-preview.png"));
                var remove=editor.FindChildren("*","Button",true,false).OfType<Button>().Single(x=>x.Text=="移除物件");
                remove.EmitSignal(Godot.Button.SignalName.Pressed);
                if(Field<bool>(editor,"_walkMode") || Field<Node3D>(editor,"_roomRoot").GetChildCount()!=0)
                    throw new Exception("Removing the active person did not restore editor mode and ceiling visibility.");
            }
            GD.Print("Navigation passed: pan/zoom, room framing reset by button/Home, text-field focus, unchanged room/history, 170 cm person placement, eye level, keyboard/click movement, collision, routing, exit, save/reopen.");
            GetTree().Quit();
        }
        catch(Exception error){GD.PushError(error.ToString());GetTree().Quit(1);}
    }

    private static T Field<T>(Main editor,string name)
        => (T)typeof(Main).GetField(name,BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(editor)!;
    private static void Invoke(Main editor,string name,params object[] args)
        => typeof(Main).GetMethod(name,BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(editor,args);
}
