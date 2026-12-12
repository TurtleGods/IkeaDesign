using Godot;
using Homeform;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

// Light channels mount below the ceiling and spread their light along the item's width.
public partial class LightChannels : Node
{
    public override async void _Ready()
    {
        try
        {
            const BindingFlags flags=BindingFlags.Instance|BindingFlags.NonPublic;
            var editor=GD.Load<PackedScene>("res://Main.tscn").Instantiate<Main>();
            AddChild(editor);
            T Field<T>(string name)=>(T)typeof(Main).GetField(name,flags)!.GetValue(editor)!;
            object? Invoke(string name,params object?[] args)=>typeof(Main).GetMethod(name,flags)!.Invoke(editor,args);
            Invoke("NewBlankProject"); Invoke("SetView",false);
            await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
            float ceiling=Field<HomeProject>("_project").Room.Height;
            var expected=new Dictionary<string,(float Offset,float Height,float Depth,bool Up)>
            {
                ["light-channel-up-wall-100"]=(.15f,.04f,.04f,true), ["light-channel-up-curved-100"]=(.25f,.11f,.05f,true),
                ["light-channel-down-corner-100"]=(0,.0636f,.1101f,false), ["light-channel-up-corner-100"]=(0,.1101f,.0636f,true)
            };
            foreach(var (id,want) in expected)
            {
                var item=(ItemData)Invoke("PrepareAsset",ProjectSettings.GlobalizePath($"res://../model-packs/lounge/models/{id}.glb"),"model")!;
                if(Math.Abs(item.Width-1)>.001f || Math.Abs(item.Height-want.Height)>.001f || Math.Abs(item.Depth-want.Depth)>.001f)
                    throw new Exception($"{id} is {item.Width} x {item.Height} x {item.Depth}.");
                if(Math.Abs(item.Y+item.Height+want.Offset-ceiling)>.001f) throw new Exception($"{id} is mounted at {item.Y}, not below the ceiling.");
                if(item.Properties?.Type!="lamp" || item.Properties.Light?.Line!=true || !item.EmitsLight) throw new Exception(id+" should be a line light.");
                float mounted=item.Y;
                Invoke("BeginItemPlacement",item,false);
                Invoke("ConfirmItemPlacement",Field<Camera3D>("_camera").UnprojectPosition(new Vector3(.3f,0,.2f)));
                var placed=Field<HomeProject>("_project").Items.Single(i=>i.Id==item.Id);
                if(Math.Abs(placed.Y-mounted)>.001f) throw new Exception(id+" dropped to the floor when placed.");
                foreach(float width in new[]{1f,3f})
                {
                    placed.Width=width; Invoke("RebuildItems");
                    var root=Field<Dictionary<string,Node3D>>("_itemNodes")[placed.Id];
                    var lights=root.FindChildren("*","SpotLight3D",true,false).Cast<SpotLight3D>().ToArray();
                    if(lights.Length!=(int)Math.Ceiling(width/.2f)) throw new Exception($"{id} at {width} m has {lights.Length} samples.");
                    if(Math.Abs(lights.Sum(l=>l.LightEnergy)-placed.Brightness*width)>.001f) throw new Exception(id+" should emit its lumens per metre.");
                    if(lights.Any(l=>(-l.Basis.Z).Y>0!=want.Up)) throw new Exception(id+" points the wrong way.");
                    if(Math.Abs(lights.First().Position.X+lights.Last().Position.X)>.001f || lights.Last().Position.X-lights.First().Position.X<width*.7f)
                        throw new Exception(id+" samples should span its width.");
                    if(root.FindChildren("*","MeshInstance3D",true,false).Cast<MeshInstance3D>().Any(m=>m.CastShadow!=GeometryInstance3D.ShadowCastingSetting.Off))
                        throw new Exception(id+" must not shadow its own light.");
                }
            }
            GD.Print("Light channels verified.");
            GetTree().Quit();
        }
        catch(Exception error){GD.PushError(error.ToString());GetTree().Quit(1);}
    }
}
