using Godot;
using Homeform;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

// Standard quality stands in for bounced light with a few soft fills where a lamp's beam lands.
public partial class BounceLights : Node
{
    public override async void _Ready()
    {
        try
        {
            const BindingFlags flags=BindingFlags.Instance|BindingFlags.NonPublic;
            var project=new HomeProject { RoomLightsEnabled=true };
            var lamp=project.Items.Single(i=>i.Kind=="light");
            var editor=GD.Load<PackedScene>("res://Main.tscn").Instantiate<Main>();
            typeof(Main).GetField("_project",flags)!.SetValue(editor,project);
            AddChild(editor);
            T Field<T>(string name)=>(T)typeof(Main).GetField(name,flags)!.GetValue(editor)!;
            object? Invoke(string name,params object?[] args)=>typeof(Main).GetMethod(name,flags)!.Invoke(editor,args);
            await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
            OmniLight3D[] Fills(ItemData item)=>Field<Node3D>("_bounceRoot").GetChildren().Cast<OmniLight3D>()
                .Where(fill=>fill.Name.ToString().StartsWith("BounceLight_"+item.Id+"_")).ToArray();
            var room=project.Room;

            var floorFill=Fills(lamp);
            if(floorFill.Length!=1 || floorFill[0].GlobalPosition.Y>1 || floorFill[0].LightEnergy<=0 || floorFill[0].LightEnergy>=lamp.Brightness
                || floorFill[0].LightSpecular!=0 || floorFill[0].ShadowEnabled)
                throw new Exception("A ceiling lamp should get one soft fill above the floor.");
            var floor=new Color(room.FloorColor);
            var tint=Field<Dictionary<string,Node3D>>("_itemNodes")[lamp.Id].FindChildren("*","OmniLight3D",true,false).Cast<OmniLight3D>().Single().LightColor;
            if(!floorFill[0].LightColor.IsEqualApprox(new Color(tint.R*floor.R,tint.G*floor.G,tint.B*floor.B)))
                throw new Exception("The fill should take on the floor colour.");

            var channel=(ItemData)Invoke("PrepareAsset",ProjectSettings.GlobalizePath("res://../model-packs/lounge/models/light-channel-up-wall-100.glb"),"model")!;
            channel.X=room.CenterX; channel.Z=room.CenterZ-room.Depth/2+.04f+channel.Depth/2; channel.Width=5;
            project.Items.Add(channel); Invoke("RebuildItems");
            var fills=Fills(channel);
            float emitted=channel.Brightness*channel.Width;
            if(fills.Length!=4 || fills.Sum(f=>f.LightEnergy)<=0 || fills.Sum(f=>f.LightEnergy)>emitted*.5f)
                throw new Exception($"A 5 m channel should share four fills, found {fills.Length}.");
            foreach(var fill in fills)
            {
                var p=fill.GlobalPosition;
                if(p.Y>room.Height-.4f || p.Y<room.Height-1.2f || p.Z<room.CenterZ-room.Depth/2+.6f || Math.Abs(p.X-room.CenterX)>room.Width/2-.6f)
                    throw new Exception("A fill sits too close to a wall or ceiling: "+p);
            }
            if(fills.Last().GlobalPosition.X-fills.First().GlobalPosition.X<2.5f) throw new Exception("Fills should spread along the channel.");

            channel.LightEnabled=false; Invoke("RebuildItems");
            if(Fills(channel).Length!=0) throw new Exception("A switched-off lamp must not bounce light.");
            channel.LightEnabled=true; project.LightsOnly=true; Invoke("RebuildItems");
            if(Fills(channel).Any(f=>!f.ShadowEnabled)) throw new Exception("Lights-only fills must be blocked by walls.");
            project.LightsOnly=false; project.RoomLightsEnabled=false;
            typeof(Main).GetField("_roomLightsEnabled",flags)!.SetValue(editor,false); Invoke("RebuildItems");
            if(Fills(channel).Length+Fills(lamp).Length!=0) throw new Exception("The master switch must turn the fills off.");

            // A wall segment in the beam's way becomes the bouncing surface.
            typeof(Main).GetField("_roomLightsEnabled",flags)!.SetValue(editor,true);
            var spot=(ItemData)Invoke("PrepareAsset",ProjectSettings.GlobalizePath("res://../model-packs/lounge/models/light-channel-down-corner-100.glb"),"model")!;
            spot.X=0; spot.Z=.5f; spot.Rotation=0;
            var panel=new ItemData { Kind="ceilingpanel",X=0,Z=.5f,Y=1.2f,Width=3,Depth=3,Height=.06f,Color="#2040ff" };
            project.Items.Add(panel); project.Items.Add(spot); Invoke("RebuildItems");
            var blocked=Fills(spot);
            if(blocked.Length!=1 || blocked[0].GlobalPosition.Y<1.2f || blocked[0].LightColor.B<=blocked[0].LightColor.R)
                throw new Exception("A panel under the lamp should catch and tint its light.");
            // High quality bounces light for real only when walking in lights-only mode.
            var environment=Field<WorldEnvironment>("_lightingEnvironment").Environment;
            void Mode(bool high,bool walk,bool lightsOnly)
            {
                typeof(Main).GetField("_highQualityOverride",flags)!.SetValue(editor,(bool?)high);
                typeof(Main).GetField("_walkMode",flags)!.SetValue(editor,walk); project.LightsOnly=lightsOnly;
                Invoke("ClearBounceLights");
                foreach(var item in project.Items.Where(i=>i.Id==lamp.Id || i.Id==spot.Id))
                    Invoke("AddBounceLights",Field<Dictionary<string,Node3D>>("_itemNodes")[item.Id],item);
            }
            foreach(var (high,walk,lightsOnly) in new[]{(true,false,false),(true,false,true),(true,true,false),(false,true,true),(false,true,false)})
            {
                Mode(high,walk,lightsOnly);
                if(environment.SdfgiEnabled || Fills(lamp).Length!=1) throw new Exception($"Fills expected for high={high} walk={walk} lightsOnly={lightsOnly}.");
                if(Math.Abs(environment.AmbientLightEnergy-(lightsOnly ? 0 : .78f))>.001f) throw new Exception("Quality and walk mode must not change the daylight.");
            }
            Mode(true,true,true);
            if(!environment.SdfgiEnabled || Field<Node3D>("_bounceRoot").GetChildCount()!=0 || environment.AmbientLightEnergy!=0)
                throw new Exception("Walking in lights-only mode should bounce light for real, without fills.");
            Mode(false,false,false);
            GD.Print("Bounce lights verified.");
            GetTree().Quit();
        }
        catch(Exception error){GD.PushError(error.ToString());GetTree().Quit(1);}
    }
}
