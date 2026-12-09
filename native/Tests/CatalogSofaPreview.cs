using Godot;
using Homeform;
using System;
using System.IO;

public partial class CatalogSofaPreview : Node3D
{
    public override async void _Ready()
    {
        try
        {
            var sofa = CatalogSofa.Create();
            AddChild(sofa);
            var bounds = new Aabb();
            bool first = true;
            foreach (Node child in sofa.GetChildren())
            {
                if (child is not MeshInstance3D mesh) continue;
                var box = mesh.Transform * mesh.Mesh.GetAabb();
                bounds = first ? box : bounds.Merge(box);
                first = false;
            }
            if (Math.Abs(bounds.Size.X-2.04f)>.01f || Math.Abs(bounds.Size.Y-.78f)>.01f || Math.Abs(bounds.Size.Z-.89f)>.01f)
                throw new Exception($"Unexpected sofa dimensions {bounds.Size}");
            var output = ProjectSettings.GlobalizePath("res://Assets/catalog-sofa-204.glb");
            Directory.CreateDirectory(Path.GetDirectoryName(output)!);
            var document = new GltfDocument();
            var state = new GltfState();
            if (document.AppendFromScene(sofa,state)!=Error.Ok || document.WriteToFilesystem(state,output)!=Error.Ok)
                throw new Exception("GLB export failed");
            var imported = new GltfState();
            if (new GltfDocument().AppendFromFile(output, imported)!=Error.Ok)
                throw new Exception("GLB round trip failed");
            GD.Print($"Catalog sofa verified and exported. Bounds {bounds.Size}");
            if (DisplayServer.GetName()=="headless") { GetTree().Quit(); return; }

            var environment = new WorldEnvironment
            {
                Environment = new Godot.Environment
                {
                    BackgroundMode = Godot.Environment.BGMode.Color,
                    BackgroundColor = new Color("#e7e2d9"),
                    AmbientLightSource = Godot.Environment.AmbientSource.Color,
                    AmbientLightColor = Colors.White, AmbientLightEnergy = .4f
                }
            };
            AddChild(environment);
            AddChild(new DirectionalLight3D { RotationDegrees = new Vector3(-48,-30,0), LightEnergy = .65f, ShadowEnabled = true });
            var ground = new MeshInstance3D
            {
                Position = new Vector3(0,-.012f,0),
                Mesh = new BoxMesh { Size = new Vector3(200,.02f,200) },
                MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color("#bdb7ad"), Roughness = 1 }
            };
            AddChild(ground);
            var camera = new Camera3D { Position = new Vector3(2.6f,1.65f,3.6f), Current = true, Fov = 35 };
            AddChild(camera);
            camera.LookAt(new Vector3(0,.38f,0));
            for (int frame = 0; frame < 5; frame++) await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            var preview = ProjectSettings.GlobalizePath("res://../.tools/catalog-sofa-preview.png");
            Directory.CreateDirectory(Path.GetDirectoryName(preview)!);
            GetViewport().GetTexture().GetImage().SavePng(preview);
            GD.Print($"Preview saved to {preview}");
            GetTree().Quit();
        }
        catch (Exception error) { GD.PushError(error.ToString()); GetTree().Quit(1); }
    }
}
