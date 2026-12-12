using Godot;
using Homeform;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

// Objects that rest on surfaces land on the table under the pointer; others stay on the floor.
public partial class TabletopPlacement : Node
{
    public override async void _Ready()
    {
        try
        {
            const BindingFlags flags=BindingFlags.Instance|BindingFlags.NonPublic;
            var table=new ItemData { Kind="table",Name="桌子",X=.4f,Z=-.3f,Width=1.2f,Depth=.7f,Height=.75f,Rotation=.4f };
            var editor=GD.Load<PackedScene>("res://Main.tscn").Instantiate<Main>();
            typeof(Main).GetField("_project",flags)!.SetValue(editor,new HomeProject { Items=new List<ItemData> { table } });
            AddChild(editor);
            T Field<T>(string name)=>(T)typeof(Main).GetField(name,flags)!.GetValue(editor)!;
            object? Invoke(string name,params object[] args)=>typeof(Main).GetMethod(name,flags)!.Invoke(editor,args);
            Invoke("SetView",false);
            for(int frame=0;frame<4;frame++) await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
            var camera=Field<Camera3D>("_camera");
            string path=ProjectSettings.GlobalizePath("res://../model-packs/lounge/models/espresso-machine-steel-23.glb");
            ItemData Place(Vector3 world,bool rests)
            {
                var item=(ItemData)Invoke("PrepareAsset",path,"model")!;
                if(Math.Abs(item.Width-.228f)>.001f || Math.Abs(item.Height-.294f)>.001f || Math.Abs(item.Depth-.27f)>.001f || item.Properties?.RestsOnSurfaces!=true)
                    throw new Exception($"Espresso machine is {item.Width} x {item.Height} x {item.Depth} or lacks its surface property.");
                item.Properties.RestsOnSurfaces=rests;
                Invoke("BeginItemPlacement",item,false);
                Invoke("ConfirmItemPlacement",camera.UnprojectPosition(world));
                return Field<HomeProject>("_project").Items.Single(i=>i.Id==item.Id);
            }
            var top=new Vector3(table.X+.15f,table.Height,table.Z+.05f);
            var onTable=Place(top,true);
            if(Math.Abs(onTable.Y-.75f)>.001f || new Vector2(onTable.X-top.X,onTable.Z-top.Z).Length()>.01f)
                throw new Exception($"The machine landed at {onTable.X}, {onTable.Y}, {onTable.Z} instead of on the table at {top}.");
            var onFloor=Place(new Vector3(-1.5f,0,1f),true);
            if(Math.Abs(onFloor.Y)>.001f || new Vector2(onFloor.X+1.5f,onFloor.Z-1f).Length()>.01f) throw new Exception("Away from furniture the machine should stand on the floor.");
            var ordinary=Place(top,false);
            if(Math.Abs(ordinary.Y)>.001f) throw new Exception("An object without the surface property climbed onto the table.");
            GD.Print("Tabletop placement verified.");
            GetTree().Quit();
        }
        catch(Exception error){GD.PushError(error.ToString());GetTree().Quit(1);}
    }
}
