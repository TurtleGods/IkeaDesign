using Godot;
using Homeform;
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;

public partial class ItemPlacement : Node
{
    public override async void _Ready()
    {
        string temp=ProjectSettings.GlobalizePath("res://../.tools/placement-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(temp);
        try
        {
            var editor=GD.Load<PackedScene>("res://Main.tscn").Instantiate<Main>();
            const BindingFlags flags=BindingFlags.Instance|BindingFlags.NonPublic;
            var rug=new ItemData { Kind="model",Name="地毯",X=1,Z=-.5f,Width=1.8f,Depth=1.4f,Height=.006f,Y=.05f,Properties=new FurnitureProperties { Type="rug" } };
            var project=new HomeProject { Room=new RoomData { Width=6,Depth=6 },Items=new(){rug} };
            typeof(Main).GetField("_project",flags)!.SetValue(editor,project);
            AddChild(editor);
            object? Invoke(string name,params object[] args)=>typeof(Main).GetMethod(name,flags)!.Invoke(editor,args);
            T Field<T>(string name)=>(T)typeof(Main).GetField(name,flags)!.GetValue(editor)!;
            Invoke("SetView",true); Invoke("ShowObjects");
            for(int i=0;i<4;i++) await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
            int baseline=project.Items.Count;
            var history=Field<System.Collections.IList>("_undoSteps");
            int baselineHistory=history.Count;
            Button Tile(string name)=>Field<Control>("_left").FindChildren("*","Button",true,false).OfType<Button>().Single(b=>b.Text==name && b.ThemeTypeVariation=="TileButton");
            void Move(Vector3 world)
            {
                var screen=PlacementTestInput.Screen(editor,world);
                GetViewport().PushInput(new InputEventMouseMotion { Position=screen,GlobalPosition=screen },true);
            }
            void Press(Key key)=>GetViewport().PushInput(new InputEventKey { Keycode=key,PhysicalKeycode=key,Pressed=true },true);
            Tile("椅子").EmitSignal(BaseButton.SignalName.Pressed);
            Move(new Vector3(1,.056f,-.5f));
            var ghost=Field<Node3D>("_placementPreview");
            if(project.Items.Count!=baseline || history.Count!=baselineHistory || !ghost.Visible || ghost.FindChildren("*","CollisionObject3D",true,false).Count!=0)
                throw new Exception("Preview modified the room/history or introduced collision geometry.");
            var meshes=ghost.FindChildren("*","MeshInstance3D",true,false).OfType<MeshInstance3D>();
            if(!meshes.All(m=>m.GetActiveMaterial(0) is BaseMaterial3D mat && mat.AlbedoColor.A<.5f && mat.Transparency==BaseMaterial3D.TransparencyEnum.Alpha))
                throw new Exception("The preview is not translucent.");
            Invoke("SaveProject",Path.Combine(temp,"pending.homeform.json"));
            var pending=JsonSerializer.Deserialize<HomeProject>(File.ReadAllText(Path.Combine(temp,"pending.homeform.json")))!;
            if(pending.Items.Count!=baseline) throw new Exception("Saving included an unconfirmed preview.");
            if(DisplayServer.GetName()!="headless")
            {
                Invoke("SetView",false);
                Move(new Vector3(1,.056f,-.5f));
                for(int i=0;i<5;i++)
                {
                    Move(new Vector3(1,.056f,-.5f));
                    await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                }
                if(!Field<Node3D>("_placementPreview").Visible) throw new Exception("The perspective preview became hidden while the cursor was inside the scene.");
                GetViewport().GetTexture().GetImage().SavePng(ProjectSettings.GlobalizePath("res://../.tools/item-placement.png"));
                Invoke("SetView",true);
            }
            PlacementTestInput.Confirm(editor,new Vector3(1,.056f,-.5f));
            var chair=project.Items.Last();
            if(project.Items.Count!=baseline+1 || Math.Abs(chair.X-1)>.01f || Math.Abs(chair.Z+.5f)>.01f || Math.Abs(chair.Y-.056f)>.001f || history.Count!=baselineHistory+1)
                throw new Exception("Placement did not retain the cursor location, rug height or single undo step.");
            var nodes=Field<System.Collections.Generic.Dictionary<string,Node3D>>("_itemNodes");
            if(nodes[chair.Id].FindChildren("*","MeshInstance3D",true,false).OfType<MeshInstance3D>().Any(m=>m.GetActiveMaterial(0) is BaseMaterial3D mat && mat.AlbedoColor.A<1))
                throw new Exception("Preview transparency leaked into a placed object.");
            Tile("桌子").EmitSignal(BaseButton.SignalName.Pressed);
            Tile("層架").EmitSignal(BaseButton.SignalName.Pressed);
            if(project.Items.Count!=baseline+1 || Field<ItemData>("_placementItem").Kind!="shelf") throw new Exception("Switching catalog choices created objects.");
            Press(Key.Escape);
            if(Field<ItemData?>("_placementItem")!=null || project.Items.Count!=baseline+1) throw new Exception("Escape did not cancel cleanly.");
            Tile("桌子").EmitSignal(BaseButton.SignalName.Pressed); Press(Key.Delete);
            if(project.Items.Count!=baseline+1) throw new Exception("Cancel deleted the previous selection.");
            Tile("桌子").EmitSignal(BaseButton.SignalName.Pressed);
            var host=Field<Control>("_viewportHost");
            var outside=host.GlobalPosition-new Vector2(20,0);
            GetViewport().PushInput(new InputEventMouseMotion { Position=outside,GlobalPosition=outside },true);
            if(Field<Node3D>("_placementPreview").Visible) throw new Exception("Preview remains visible over UI panels.");
            Invoke("ConfirmItemPlacement",new Vector2(-100,-100));
            if(project.Items.Count!=baseline+1) throw new Exception("An outside click placed an object.");
            Invoke("SetView",false);
            PlacementTestInput.Confirm(editor,new Vector3(-1.1f,0,.8f));
            if(Math.Abs(project.Items.Last().X+1.1f)>.02f) throw new Exception("Perspective placement failed.");
            Invoke("Undo");
            if(Field<HomeProject>("_project").Items.Count!=baseline+1) throw new Exception("One undo did not remove one confirmed object.");
            var fixture=ProjectSettings.GlobalizePath("res://../model-packs/starter/models/micke-white-80354276-approx.glb");
            Invoke("BeginLibraryPlacement",fixture);
            PlacementTestInput.Confirm(editor,Vector3.Zero);
            if(Field<HomeProject>("_project").Items.Last().Kind!="model") throw new Exception("Model-library placement failed.");
            Tile("椅子").EmitSignal(BaseButton.SignalName.Pressed);
            Invoke("NewBlankProject");
            if(Field<ItemData?>("_placementItem")!=null) throw new Exception("Starting a new project retained the preview.");
            GD.Print("Item placement verified: translucent preview, cursor tracking, no collisions/history/save changes before confirmation, rug height, perspective, cancel/switch, model import, undo and project reset.");
            GetTree().Quit();
        }
        catch(Exception error) { GD.PushError(error.ToString()); GetTree().Quit(1); }
        finally { Directory.Delete(temp,true); }
    }
}
