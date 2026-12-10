using Godot;
using System.Collections.Generic;
using System.Linq;

namespace Homeform;

public static class PersonModel
{
    // Built by tools/build_character.py from MakeHuman CC0 assets, facing +Z.
    // Standing: 0.578 x 1.70 x 0.324 m. Seated: soles at 0, underside of the thighs at SeatUnderside,
    // back of the hips HipsBack behind the origin.
    private const string StandingPath="res://Assets/character-suit-170.glb";
    private const string SeatedPath="res://Assets/character-suit-170-sit.glb";
    public const float SeatUnderside=.406f;
    public const float HipsBack=.104f;
    private static readonly Dictionary<string,PackedScene?> Scenes=new();

    public static Node3D Create(ItemData person)
    {
        // The lofted stand-in keeps people visible if the imported model is unavailable.
        if(Load(StandingPath) is not { } root) return PortraitCharacter.Create(person);
        root.Name="RealisticSuit170";
        root.Scale=new Vector3(person.Width/.578f,person.Height/1.70f,person.Depth/.324f);
        return root;
    }

    // Seated figure placed so the underside of the thighs rests at seatTop (meters above the person's own origin).
    public static Node3D CreateSeated(ItemData person,float seatTop,float tilt=0)
    {
        if(Load(SeatedPath) is not { } root) return Create(person);
        float scale=person.Height/1.70f;
        root.Name="RealisticSuit170Seated";
        root.Scale=Vector3.One*scale;
        root.Rotation = new Vector3(-tilt, 0, 0);
        var contact = new Vector3(0, SeatUnderside * scale, -HipsBack * scale);
        root.Position = new Vector3(0, seatTop, -HipsBack * scale) - contact.Rotated(Vector3.Right, -tilt);
        return root;
    }

    private static Node3D? Load(string path)
    {
        if(!Scenes.TryGetValue(path,out var scene))
            Scenes[path]=scene=ResourceLoader.Exists(path) ? GD.Load<PackedScene>(path) : null;
        if(scene?.Instantiate() is not Node3D root) return null;
        foreach(var mesh in root.FindChildren("*","MeshInstance3D",true,false).OfType<MeshInstance3D>())
        {
            bool strands=mesh.Name.ToString() is "Hair" or "Eyebrows" or "Eyelashes";
            for(int surface=0;surface<mesh.Mesh.GetSurfaceCount();surface++)
            {
                if(mesh.Mesh.SurfaceGetMaterial(surface) is not BaseMaterial3D material) continue;
                // Alpha blending sorts badly on hair cards and is not needed on skin or cloth.
                material.Transparency=strands ? BaseMaterial3D.TransparencyEnum.AlphaScissor : BaseMaterial3D.TransparencyEnum.Disabled;
                if(strands){material.AlphaScissorThreshold=.35f;material.CullMode=BaseMaterial3D.CullModeEnum.Disabled;}
            }
        }
        return root;
    }
}
