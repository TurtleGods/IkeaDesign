using Godot;
using Homeform;
using System;
using System.Linq;

// Builds the suit character, writes it to .tools/portrait-stylized.glb and, with a window, saves review renders.
public partial class PortraitCharacterExport : Node3D
{
    public override async void _Ready()
    {
        try
        {
            var person=new ItemData { Kind="person",Width=.56f,Depth=.32f,Height=1.70f,Color="#161c24" };
            var character=PortraitCharacter.Create(person);
            AddChild(character);
            var meshes=character.GetChildren().OfType<MeshInstance3D>().ToArray();
            var bounds=meshes.Select(mesh=>mesh.Transform*mesh.Mesh.GetAabb()).Aggregate((a,b)=>a.Merge(b));
            if(Math.Abs(bounds.Size.Y-1.70f)>.03f || bounds.Size.X>.60f || bounds.Size.Z>.34f || bounds.Position.Y<-.01f)
                throw new Exception($"Unexpected character bounds {bounds}");
            var output=ProjectSettings.GlobalizePath("res://../.tools/portrait-stylized.glb");
            var document=new GltfDocument();var state=new GltfState();
            if(document.AppendFromScene(character,state)!=Error.Ok || document.WriteToFilesystem(state,output)!=Error.Ok)
                throw new Exception("GLB export failed");
            if(new GltfDocument().AppendFromFile(output,new GltfState())!=Error.Ok) throw new Exception("GLB round trip failed");
            int triangles=meshes.Sum(mesh=>((ArrayMesh)mesh.Mesh).SurfaceGetArrayIndexLen(0)/3);
            GD.Print($"Portrait character exported: {meshes.Length} parts, {triangles} triangles, bounds {bounds.Size}");
            if(DisplayServer.GetName()=="headless"){GetTree().Quit();return;}

            AddChild(new WorldEnvironment { Environment=new Godot.Environment {
                BackgroundMode=Godot.Environment.BGMode.Color,BackgroundColor=new Color("#e7e4df"),
                AmbientLightSource=Godot.Environment.AmbientSource.Color,AmbientLightColor=Colors.White,AmbientLightEnergy=.55f } });
            AddChild(new DirectionalLight3D { RotationDegrees=new Vector3(-35,-28,0),LightEnergy=1.1f });
            var camera=new Camera3D { Current=true,Fov=30 };
            AddChild(camera);
            var views=new (string Name,Vector3 From,Vector3 At)[]
            {
                ("face",new Vector3(.12f,1.58f,.95f),new Vector3(0,1.55f,0)),("full",new Vector3(.7f,1.3f,4.2f),new Vector3(0,.86f,0)),
                ("side",new Vector3(3.4f,1.3f,1.6f),new Vector3(0,.95f,0)),("back",new Vector3(-.9f,1.5f,-3.4f),new Vector3(0,.95f,0)),
                ("bust",new Vector3(-.45f,1.5f,1.25f),new Vector3(0,1.4f,0))
            };
            foreach(var view in views)
            {
                camera.Position=view.From;
                camera.LookAt(view.At);
                for(int frame=0;frame<5;frame++) await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                GetViewport().GetTexture().GetImage().SavePng(ProjectSettings.GlobalizePath($"res://../.tools/portrait-{view.Name}.png"));
            }
            GetTree().Quit();
        }
        catch(Exception error){GD.PushError(error.ToString());GetTree().Quit(1);}
    }
}
