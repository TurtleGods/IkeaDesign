using Godot;
using Homeform;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

public partial class FloorLampEmitter : Node
{
    public override async void _Ready()
    {
        try
        {
            const BindingFlags flags=BindingFlags.Instance|BindingFlags.NonPublic;
            var editor=GD.Load<PackedScene>("res://Main.tscn").Instantiate<Main>();
            typeof(Main).GetField("_project",flags)!.SetValue(editor,new HomeProject { RoomLightsEnabled=true,LightsOnly=true,Items=new() });
            AddChild(editor);
            object? Invoke(string name,params object[] args)=>typeof(Main).GetMethod(name,flags)!.Invoke(editor,args);
            T Field<T>(string name)=>(T)typeof(Main).GetField(name,flags)!.GetValue(editor)!;
            HomeProject Project()=>Field<HomeProject>("_project");
            var path=ProjectSettings.GlobalizePath("res://../model-packs/lounge/models/floor-lamp-blue-182.glb");
            Invoke("ImportAsset",path,"model");
            var first=Project().Items.Last(); first.Name="立燈（開啟）";
            first.Rotation=Mathf.Pi/3; first.Height*=.8f; first.Width*=1.2f; first.Y=.1f;
            first.ColorTemperatureKelvin=2700;
            var originalPosition=(float[])first.Properties!.Light!.PositionRatio.Clone();
            Invoke("ImportAsset",path,"model");
            var second=Project().Items.Last(); second.X=1.4f; second.LightEnabled=false;
            Invoke("RebuildItems");
            Node3D Root(ItemData item)=>Field<Dictionary<string,Node3D>>("_itemNodes")[item.Id];
            MeshInstance3D Bulb(ItemData item)=>Root(item).FindChildren("*","MeshInstance3D",true,false).OfType<MeshInstance3D>().Single(m=>m.Name=="RecessedWarmBulb");
            BaseMaterial3D Material(ItemData item)=>(BaseMaterial3D)Bulb(item).GetActiveMaterial(0);
            var bulb=Bulb(first);
            var light=Root(first).FindChildren("*","Light3D",true,false).OfType<Light3D>().Single();
            var expected=bulb.GlobalTransform*bulb.Mesh.GetAabb().GetCenter();
            if(light.GlobalPosition.DistanceTo(expected)>.0001f || light.Position.Y<first.Height*.9f || bulb.CastShadow!=GeometryInstance3D.ShadowCastingSetting.Off)
                throw new Exception("Emitter did not follow the bulb under rotation, resizing and elevation, or the bulb blocked itself.");
            if(!Material(first).EmissionEnabled || Material(second).EmissionEnabled || ReferenceEquals(Material(first),Material(second)))
                throw new Exception("Bulb emission did not follow individual switches or leaked across instances.");
            if(!first.Properties.Light.PositionRatio.SequenceEqual(originalPosition)) throw new Exception("Binding the bulb rewrote saved asset metadata.");
            if(Material(first).Emission!=LightTemperature.ColorFor(2700)) throw new Exception("Visible bulb color did not follow color temperature.");
            Field<CheckBox>("_roomLightsToggle").ButtonPressed=false;
            if(Material(first).EmissionEnabled || Root(first).FindChildren("*","Light3D",true,false).OfType<Light3D>().Any(l=>l.Visible))
                throw new Exception("Master switch did not extinguish the bulb and light.");
            Field<CheckBox>("_roomLightsToggle").ButtonPressed=true;
            first.Brightness=0; Invoke("RebuildItems");
            if(Material(first).EmissionEnabled) throw new Exception("A zero-lumen bulb still glows.");
            first.Brightness=.75f;
            // Preview at the original dimensions from below the shade, where a real bulb is visible.
            first.Height=1.82f; first.Width=.806f; first.Rotation=0; first.Y=0;
            Invoke("RebuildItems"); Invoke("SelectItem",first.Id); Invoke("ShowLightSwitches"); Invoke("SetView",false);
            for(int frame=0;frame<4;frame++) await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
            var camera=Field<Camera3D>("_camera");
            light=Root(first).FindChildren("*","Light3D",true,false).OfType<Light3D>().Single();
            var marker=(LightSourceOverlay.Marker)Invoke("SelectedLightSource")!;
            if(marker.Position.DistanceTo(camera.UnprojectPosition(light.GlobalPosition))>.01f)
                throw new Exception("The source marker does not indicate the actual emitter.");
            if(DisplayServer.GetName()!="headless")
            {
                camera.Position=new Vector3(.1f,.85f,.75f);
                camera.LookAt(light.GlobalPosition+new Vector3(0,.015f,0));
                for(int frame=0;frame<8;frame++) await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                var image=GetViewport().GetTexture().GetImage();
                image.SavePng(ProjectSettings.GlobalizePath("res://../.tools/floor-lamp-light-head.png"));
                var view=Field<SubViewport>("_viewport");
                var sample=camera.UnprojectPosition(light.GlobalPosition);
                double Patch(Image picture)
                {
                    double sum=0;
                    for(int dy=-3;dy<=3;dy++) for(int dx=-3;dx<=3;dx++)
                    { var c=picture.GetPixel((int)sample.X+dx,(int)sample.Y+dy); sum+=c.R+c.G+c.B; }
                    return sum/49;
                }
                double on=Patch(view.GetTexture().GetImage());
                Invoke("SetLightEnabled",first,false);
                for(int frame=0;frame<8;frame++) await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                double off=Patch(view.GetTexture().GetImage());
                if(on<off+.1) throw new Exception($"The rendered bulb is not visibly brighter when switched on: {on} vs {off}");
                // A glowing bulb alone does not prove that light escapes the shade.
                // Check the floor directly below the authored emitter with real shadows.
                camera.Position=new Vector3(2.5f,2.6f,3.5f);
                camera.LookAt(new Vector3(0,.85f,0));
                async System.Threading.Tasks.Task<Image> FloorCapture(bool enabled)
                {
                    Invoke("SetLightEnabled",first,enabled);
                    for(int frame=0;frame<8;frame++) await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                    return view.GetTexture().GetImage();
                }
                var floorOff=await FloorCapture(false);
                var floorOn=await FloorCapture(true);
                light=Root(first).FindChildren("*","Light3D",true,false).OfType<Light3D>().Single();
                sample=camera.UnprojectPosition(new Vector3(light.GlobalPosition.X,.02f,light.GlobalPosition.Z));
                double floorBrightness=Patch(floorOn),darkFloor=Patch(floorOff);
                GD.Print($"Floor lamp floor illumination: on={floorBrightness:0.000}, off={darkFloor:0.000}, source={light.GlobalPosition}");
                GetViewport().GetTexture().GetImage().SavePng(ProjectSettings.GlobalizePath("res://../.tools/floor-lamp-full-preview.png"));
                if(floorBrightness<darkFloor+.05) throw new Exception("The shade blocks the lamp's light from reaching the floor.");
            }
            GD.Print("Floor lamp emitter passed: bulb-bound source, transforms, isolated materials, color temperature, master/individual switches, zero brightness and visible rendered bulb.");
            GetTree().Quit();
        }
        catch(Exception error) { GD.PushError(error.ToString()); GetTree().Quit(1); }
    }
}
