using Godot;
using Homeform;
using System;
using System.Linq;

// Checks the person model the editor places and, with a window, saves review renders to .tools/.
public partial class CharacterPreview : Node3D
{
    public override async void _Ready()
    {
        try
        {
            var person=new ItemData { Kind="person",Width=.56f,Depth=.32f,Height=1.70f,Color="#161c24" };
            var character=PersonModel.Create(person);
            AddChild(character);
            if(character.Name!="RealisticSuit170") throw new Exception("The realistic character scene was not loaded.");
            var meshes=character.FindChildren("*","MeshInstance3D",true,false).OfType<MeshInstance3D>().ToArray();
            var bounds=meshes.Select(mesh=>mesh.GlobalTransform*mesh.Mesh.GetAabb()).Aggregate((a,b)=>a.Merge(b));
            if(meshes.Length<6 || Math.Abs(bounds.Size.Y-1.70f)>.02f || Math.Abs(bounds.Size.X-.56f)>.02f || Math.Abs(bounds.Size.Z-.32f)>.02f || Math.Abs(bounds.Position.Y)>.01f)
                throw new Exception($"Unexpected character: {meshes.Length} meshes, bounds {bounds}");
            GD.Print($"Character verified: {meshes.Length} meshes, bounds {bounds.Size}");
            if(DisplayServer.GetName()=="headless"){GetTree().Quit();return;}

            AddChild(new WorldEnvironment { Environment=new Godot.Environment {
                BackgroundMode=Godot.Environment.BGMode.Color,BackgroundColor=new Color("#e7e4df"),
                AmbientLightSource=Godot.Environment.AmbientSource.Color,AmbientLightColor=Colors.White,AmbientLightEnergy=.6f } });
            AddChild(new DirectionalLight3D { RotationDegrees=new Vector3(-35,-28,0),LightEnergy=1.1f });
            var camera=new Camera3D { Current=true,Fov=30 };
            AddChild(camera);
            foreach(var view in new (string Name,Vector3 From,Vector3 At)[]
            {
                ("face",new Vector3(.12f,1.6f,.95f),new Vector3(0,1.56f,0)),("full",new Vector3(.7f,1.3f,4.2f),new Vector3(0,.86f,0)),
                ("back",new Vector3(-.9f,1.5f,-3.4f),new Vector3(0,.95f,0)),("head-side",new Vector3(1.0f,1.6f,.25f),new Vector3(0,1.56f,-.02f)),("head-back",new Vector3(-.45f,1.62f,-.95f),new Vector3(0,1.54f,-.02f))
            })
            {
                camera.Position=view.From;
                camera.LookAt(view.At);
                for(int frame=0;frame<5;frame++) await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                GetViewport().GetTexture().GetImage().SavePng(ProjectSettings.GlobalizePath($"res://../.tools/character-{view.Name}.png"));
            }
            GetTree().Quit();
        }
        catch(Exception error){GD.PushError(error.ToString());GetTree().Quit(1);}
    }
}
