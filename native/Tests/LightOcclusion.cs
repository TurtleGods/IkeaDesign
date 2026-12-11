using Godot;
using Homeform;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

public partial class LightOcclusion : Node
{
    private bool _finished;
    public override async void _Ready()
    {
        try
        {
            const BindingFlags flags=BindingFlags.Instance|BindingFlags.NonPublic;
            var wall=new ItemData { Kind="wall",Name="8 cm 隔間實牆",X=0,Width=4,Depth=.08f,Height=3,Rotation=Mathf.Pi/2 };
            var ceiling=new ItemData { Kind="light",Name="吸頂燈",X=-1.5f,Width=.2f,Depth=.2f,Height=2.7f,Brightness=2,LightRange=8,CastShadows=false };
            var strip=new ItemData { Kind="lightstrip",Name="燈條",X=-1.5f,Y=2.75f,Width=2,Height=.03f,Depth=.035f,Rotation=Mathf.Pi/2,
                StripLedsPerMeter=60,StripLumensPerMeter=800,LightRange=8,CastShadows=false };
            var imported=new ItemData { Kind="model",Name="匯入燈具",X=-1.5f,Y=2.4f,Height=.1f,Width=.1f,Depth=.1f,EmitsLight=true,
                Brightness=2,LightRange=8,CastShadows=false,Properties=new FurnitureProperties { Type="lamp",Light=new FurnitureLightProperties {
                    Kind="spot",SpotAngleDegrees=60,PositionRatio=new[]{0f,-.2f,0f} } } };
            var project=new HomeProject { LightsOnly=true,RoomLightsEnabled=true,
                Room=new RoomData { Width=6,Depth=4,Height=3,UseDefaultShell=false },Items=new(){
                    new ItemData { Kind="floorzone",Name="兩間房地板",Width=6,Depth=4,Height=.04f,Color="#777777" },wall,ceiling,strip,imported } };
            var editor=GD.Load<PackedScene>("res://Main.tscn").Instantiate<Main>();
            typeof(Main).GetField("_project",flags)!.SetValue(editor,project);
            AddChild(editor);
            GetTree().CreateTimer(30).Timeout+=()=> { if(!_finished) { GD.PushError("Light occlusion rendering test timed out."); GetTree().Quit(1); } };
            for(int frame=0;frame<4;frame++) await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
            object? Invoke(string name,params object[] args)=>typeof(Main).GetMethod(name,flags)!.Invoke(editor,args);
            T Field<T>(string name)=>(T)typeof(Main).GetField(name,flags)!.GetValue(editor)!;
            Invoke("SetView",true); Invoke("ResetRoomView");
            var camera=Field<Camera3D>("_camera");
            var viewport=Field<SubViewport>("_viewport");
            if(viewport.PositionalShadowAtlasSize<2048) throw new Exception("Positional shadow atlas is not configured.");
            var fixtures=new[]{ceiling,strip,imported};
            Light3D[] Lights(ItemData item)=>Field<Dictionary<string,Node3D>>("_itemNodes")[item.Id]
                .FindChildren("*","Light3D",true,false).OfType<Light3D>().ToArray();
            if(fixtures.Any(item=>Lights(item).Any(light=>!light.ShadowEnabled)))
                throw new Exception("Dark-room mode did not override legacy disabled shadows.");
            if(Lights(strip).Any(light=>light is not SpotLight3D || (-light.Basis.Z).Dot(Vector3.Down)<.99f))
                throw new Exception("Strip samples are not directed downwards.");
            float energy=Lights(strip).Sum(light=>light.LightEnergy);
            strip.Width=4; Invoke("RebuildItems");
            if(strip.StripLedCount!=240 || strip.StripTotalLumens!=3200 || Math.Abs(Lights(strip).Sum(light=>light.LightEnergy)-energy*2)>.001f)
                throw new Exception("Doubling length failed to double LED count and total output.");
            strip.Width=2; strip.StripLedsPerMeter=120; Invoke("RebuildItems");
            if(strip.StripLedCount!=240 || Math.Abs(Lights(strip).Sum(light=>light.LightEnergy)-energy)>.001f)
                throw new Exception("Density changed the explicitly specified per-meter flux.");

            if(DisplayServer.GetName()!="headless")
            {
                async System.Threading.Tasks.Task<Image> Capture()
                {
                    for(int frame=0;frame<10;frame++) await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                    return viewport.GetTexture().GetImage();
                }
                double Patch(Image image,float x)
                {
                    var point=camera.UnprojectPosition(new Vector3(x,.02f,0));
                    double sum=0; int count=0;
                    for(int dy=-5;dy<=5;dy++) for(int dx=-5;dx<=5;dx++)
                    {
                        var color=image.GetPixel(Math.Clamp((int)point.X+dx,0,image.GetWidth()-1),Math.Clamp((int)point.Y+dy,0,image.GetHeight()-1));
                        sum+=(color.R+color.G+color.B)/3; count++;
                    }
                    return sum/count;
                }
                foreach(bool topView in new[]{true,false})
                {
                Invoke("SetView",topView);
                if(!topView) { camera.Position=new Vector3(0,10,0); camera.LookAt(Vector3.Zero,Vector3.Forward); }
                foreach(var active in fixtures)
                {
                    foreach(var item in fixtures) item.LightEnabled=item==active;
                    void RebuildIsolatedFixture()
                    {
                        Invoke("RebuildItems");
                        // Fixtures share a test location; inactive housings must not occlude the active lamp.
                        foreach(var item in fixtures)
                            Field<Dictionary<string,Node3D>>("_itemNodes")[item.Id].Visible=item==active;
                    }
                    wall.Kind="wall"; wall.X=0; RebuildIsolatedFixture();
                    var blocked=await Capture();
                    wall.X=20; RebuildIsolatedFixture();
                    var unobstructed=await Capture();
                    double near=Patch(blocked,-1.4f),far=Patch(blocked,1.4f),open=Patch(unobstructed,1.4f);
                    GD.Print($"{active.Kind} {(topView ? "plan" : "3D")} wall test: near={near:0.000}, blocked={far:0.000}, wall removed={open:0.000}");
                    if(open<.015)
                    {
                        foreach(var light in Lights(active)) GD.Print($"Diagnostic {light.GetType().Name} visible={light.Visible} energy={light.LightEnergy} position={light.GlobalPosition} forward={-light.GlobalBasis.Z}");
                        unobstructed.SavePng(ProjectSettings.GlobalizePath("res://../.tools/occlusion-unlit-diagnostic.png"));
                        foreach(var light in Lights(active)) light.ShadowEnabled=false;
                        var withoutShadows=await Capture();
                        GD.Print($"Diagnostic shadows disabled: near={Patch(withoutShadows,-1.4f):0.000}, far={Patch(withoutShadows,1.4f):0.000}");
                        withoutShadows.SavePng(ProjectSettings.GlobalizePath("res://../.tools/occlusion-no-shadow-diagnostic.png"));
                    }
                    if(near<.02 || open<.015 || far>open*.15+.002)
                        throw new Exception("Rendered light crossed an opaque wall, or the open control was unlit: "+active.Kind);
                    wall.X=0; wall.Kind="doorway"; wall.OpeningWidth=1.5f; wall.OpeningHeight=2.5f;
                    RebuildIsolatedFixture();
                    var doorway=await Capture();
                    if(Patch(doorway,1.4f)<open*.35) throw new Exception("The genuine door opening was blocked.");
                    if(active==strip && topView)
                    {
                        blocked.SavePng(ProjectSettings.GlobalizePath("res://../.tools/strip-wall-blocked.png"));
                        unobstructed.SavePng(ProjectSettings.GlobalizePath("res://../.tools/strip-wall-open.png"));
                        doorway.SavePng(ProjectSettings.GlobalizePath("res://../.tools/strip-wall-doorway.png"));
                    }
                }
                }
            }
            wall.X=0; wall.Kind="windowwall"; Invoke("SetView",true);
            var wallRoot=Field<Dictionary<string,Node3D>>("_itemNodes")[wall.Id];
            if(!wallRoot.FindChildren("*","MeshInstance3D",true,false).OfType<MeshInstance3D>()
                .Any(mesh=>mesh.CastShadow==GeometryInstance3D.ShadowCastingSetting.ShadowsOnly && mesh.Mesh.GetAabb().Size.Y>2))
                throw new Exception("Floor-plan wall geometry lost full-height shadow occluders.");
            GD.Print("Light occlusion passed: all fixture shadows, downward strip sampling, length/density/flux calculations, wall/open-door rendering and full-height plan occluders.");
            _finished=true;
            GetTree().Quit();
        }
        catch(Exception error) { GD.PushError(error.ToString()); GetTree().Quit(1); }
    }
}
