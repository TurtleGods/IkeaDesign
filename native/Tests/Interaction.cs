using Godot;
using Homeform;
using System;
using System.Linq;
using System.Reflection;

public partial class Interaction : Node
{
    public override async void _Ready()
    {
        try
        {
            var editor = GD.Load<PackedScene>("res://Main.tscn").Instantiate<Main>();
            typeof(Main).GetField("_project",BindingFlags.Instance|BindingFlags.NonPublic)!.SetValue(editor,new HomeProject());
            typeof(Main).GetField("_topView",BindingFlags.Instance|BindingFlags.NonPublic)!.SetValue(editor,false);
            AddChild(editor);
            for (int frame = 0; frame < 4; frame++) await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
            var camera = Field<Camera3D>(editor,"_camera");
            var host = Field<SubViewportContainer>(editor,"_viewportHost");
            var data = Field<HomeProject>(editor,"_project");
            var floorScreen=host.GetGlobalTransformWithCanvas()*camera.UnprojectPosition(new Vector3(2.3f,0,1.5f));
            GetViewport().PushInput(new InputEventMouseButton { Position=floorScreen,GlobalPosition=floorScreen,ButtonIndex=MouseButton.Left,Pressed=true },true);
            if(Field<string>(editor,"_selectedRoomSurface")!="Floor")
                throw new Exception("Clicking the empty floor did not open its surface controls.");
            GetViewport().PushInput(new InputEventMouseButton { Position=floorScreen,GlobalPosition=floorScreen,ButtonIndex=MouseButton.Left,Pressed=false },true);
            for(int frame=0;frame<2;frame++) await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
            var wallScreen=host.GetGlobalTransformWithCanvas()*camera.UnprojectPosition(new Vector3(0,1.45f,-data.Room.Depth/2));
            GetViewport().PushInput(new InputEventMouseButton { Position=wallScreen,GlobalPosition=wallScreen,ButtonIndex=MouseButton.Left,Pressed=true },true);
            if(Field<string>(editor,"_selectedRoomSurface")!="Back")
                throw new Exception("Clicking the back wall did not open its surface controls.");
            float depthBefore=data.Room.Depth;
            var wallDrag=wallScreen+new Vector2(0,18);
            GetViewport().PushInput(new InputEventMouseMotion { Position=wallDrag,GlobalPosition=wallDrag,Relative=wallDrag-wallScreen,ButtonMask=MouseButtonMask.Left },true);
            GetViewport().PushInput(new InputEventMouseButton { Position=wallDrag,GlobalPosition=wallDrag,ButtonIndex=MouseButton.Left,Pressed=false },true);
            if(Math.Abs(data.Room.Depth-depthBefore)<.01f)
                throw new Exception("Dragging the wall did not resize the room.");
            for(int frame=0;frame<2;frame++) await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
            var item = data.Items.First(x=>x.Kind=="sofa");
            var point = camera.UnprojectPosition(new Vector3(item.X,item.Height*.6f,item.Z));
            var screen = host.GetGlobalTransformWithCanvas()*point;
            GD.Print($"Testing pick at {screen}, viewport {host.Size}");
            GetViewport().PushInput(new InputEventMouseButton { Position=screen,GlobalPosition=screen,ButtonIndex=MouseButton.Left,Pressed=true },true);
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            if(Field<string>(editor,"_selectedId")!=item.Id)throw new Exception("Mouse click did not select the sofa.");
            float initialX=item.X,initialZ=item.Z;
            // Drag away from the room center so this sofa cannot overlap the catalog sofa picked next.
            var destination = screen+new Vector2(-60,25);
            GetViewport().PushInput(new InputEventMouseMotion { Position=destination,GlobalPosition=destination,Relative=destination-screen,ButtonMask=MouseButtonMask.Left },true);
            GetViewport().PushInput(new InputEventMouseButton { Position=destination,GlobalPosition=destination,ButtonIndex=MouseButton.Left,Pressed=false },true);
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            if(Math.Abs(item.X-initialX)+Math.Abs(item.Z-initialZ)<.01f)throw new Exception("Mouse drag did not move the sofa.");
            if(Field<bool>(editor,"_dragging"))throw new Exception("Mouse release did not stop dragging.");
            typeof(Main).GetMethod("AddItem",BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(editor,new object[]{"catalogsofa","Catalog sofa"});
            for (int frame = 0; frame < 3; frame++) await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
            var catalog = data.Items.Last();
            point=camera.UnprojectPosition(new Vector3(catalog.X,.44f,catalog.Z));
            screen=host.GetGlobalTransformWithCanvas()*point;
            GetViewport().PushInput(new InputEventMouseButton { Position=screen,GlobalPosition=screen,ButtonIndex=MouseButton.Left,Pressed=true },true);
            if(Field<string>(editor,"_selectedId")!=catalog.Id || !Field<bool>(editor,"_dragging"))throw new Exception("Catalog sofa pick failed.");
            var outside = new Vector2(host.GlobalPosition.X+host.Size.X+50,screen.Y);
            GetViewport().PushInput(new InputEventMouseMotion { Position=outside,GlobalPosition=outside,Relative=outside-screen,ButtonMask=MouseButtonMask.Left },true);
            GetViewport().PushInput(new InputEventMouseButton { Position=outside,GlobalPosition=outside,ButtonIndex=MouseButton.Left,Pressed=false },true);
            if(Field<bool>(editor,"_dragging"))throw new Exception("Release outside the viewport left dragging active.");
            var nodes=Field<System.Collections.Generic.Dictionary<string,Node3D>>(editor,"_itemNodes");
            var outline=nodes[catalog.Id].GetNode<MeshInstance3D>("SelectionOutline");
            if(outline.Mesh is not ImmediateMesh || ((StandardMaterial3D)outline.MaterialOverride).Transparency!=BaseMaterial3D.TransparencyEnum.Disabled)
                throw new Exception("Selection must use opaque edges without covering the sofa.");
            catalog.X=1.75f;
            catalog.Z=1.65f;
            typeof(Main).GetMethod("RebuildItems",BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(editor,null);
            typeof(Main).GetField("_topView",BindingFlags.Instance|BindingFlags.NonPublic)!.SetValue(editor,true);
            typeof(Main).GetMethod("UpdateCamera",BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(editor,null);
            for (int frame = 0; frame < 3; frame++) await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
            point=camera.UnprojectPosition(new Vector3(catalog.X,.44f,catalog.Z));
            screen=host.GetGlobalTransformWithCanvas()*point;
            GetViewport().PushInput(new InputEventMouseButton { Position=screen,GlobalPosition=screen,ButtonIndex=MouseButton.Left,Pressed=true },true);
            if(!Field<bool>(editor,"_dragging") || Field<string>(editor,"_selectedId")!=catalog.Id)
                throw new Exception("Floor plan selection failed.");
            destination=screen+new Vector2(-15,0);
            float beforePlanX=catalog.X,beforePlanZ=catalog.Z;
            GetViewport().PushInput(new InputEventMouseMotion { Position=destination,GlobalPosition=destination,Relative=destination-screen,ButtonMask=MouseButtonMask.Left },true);
            GetViewport().PushInput(new InputEventMouseButton { Position=destination,GlobalPosition=destination,ButtonIndex=MouseButton.Left,Pressed=false },true);
            if(Math.Abs(catalog.X-beforePlanX)+Math.Abs(catalog.Z-beforePlanZ)<.01f)
                throw new Exception("Floor plan drag failed.");
            typeof(Main).GetField("_topView",BindingFlags.Instance|BindingFlags.NonPublic)!.SetValue(editor,false);
            typeof(Main).GetMethod("UpdateCamera",BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(editor,null);
            var viewport=Field<SubViewport>(editor,"_viewport");
            var lighting=editor.FindChildren("*","CheckBox",true,false).OfType<CheckBox>().Single(x=>x.Text=="室內燈光");
            var lightId=data.Items.First(x=>x.Kind=="light").Id;
            void VerifyLighting(bool enabled)
            {
                if(viewport.DebugDraw!=Viewport.DebugDrawEnum.Disabled)
                    throw new Exception("Room lighting must preserve shaded materials.");
                var fixture=nodes[lightId];
                if(fixture.GetChildren().OfType<OmniLight3D>().Single().Visible!=enabled)
                    throw new Exception("Room light toggle did not update fixture illumination.");
                if(!viewport.FindChildren("*","DirectionalLight3D",true,false).OfType<DirectionalLight3D>().Any(x=>x.Visible && x.LightEnergy>0))
                    throw new Exception("Soft editor illumination must remain on.");
                var bulb=fixture.GetChildren().OfType<MeshInstance3D>().Single(x=>x.Mesh is SphereMesh);
                if(((StandardMaterial3D)bulb.MaterialOverride).EmissionEnabled!=enabled)
                    throw new Exception("Room light toggle did not update bulb emission.");
            }
            VerifyLighting(false);
            lighting.ButtonPressed=true;
            VerifyLighting(true);
            if(DisplayServer.GetName()!="headless")
            {
                for(int frame=0;frame<3;frame++) await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                GetViewport().GetTexture().GetImage().SavePng(ProjectSettings.GlobalizePath("res://../.tools/room-lights-on.png"));
            }
            lighting.ButtonPressed=false;
            VerifyLighting(false);
            if(DisplayServer.GetName()!="headless")
            {
                for (int frame = 0; frame < 3; frame++) await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                GetViewport().GetTexture().GetImage().SavePng(ProjectSettings.GlobalizePath("res://../.tools/interaction-preview.png"));
            }
            GD.Print($"Interaction passed. Sofa moved from ({initialX},{initialZ}) to ({item.X},{item.Z}).");
            GetTree().Quit();
        }
        catch(Exception error){GD.PushError(error.ToString());GetTree().Quit(1);}
    }

    private static T Field<T>(Main editor,string name)
        => (T)typeof(Main).GetField(name,BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(editor)!;
}
