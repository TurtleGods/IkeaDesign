using Godot;

namespace Homeform;

public static class PersonModel
{
    public static Node3D Create(ItemData person)
    {
        var root=new Node3D { Name="Person170",Scale=new Vector3(person.Width/.56f,person.Height/1.70f,person.Depth/.32f) };
        var shirt=new StandardMaterial3D { AlbedoColor=new Color(person.Color),Roughness=.9f };
        var skin=new StandardMaterial3D { AlbedoColor=new Color("#bb9678"),Roughness=.9f };
        var trousers=new StandardMaterial3D { AlbedoColor=new Color("#37474d"),Roughness=1 };
        void Part(Mesh mesh,Vector3 position,Material material)
            => root.AddChild(new MeshInstance3D { Mesh=mesh,Position=position,MaterialOverride=material });
        Part(new SphereMesh { Radius=.11f,Height=.22f },new Vector3(0,1.59f,0),skin);
        Part(new CylinderMesh { TopRadius=.055f,BottomRadius=.055f,Height=.12f },new Vector3(0,1.43f,0),skin);
        Part(new CapsuleMesh { Radius=.15f,Height=.59f },new Vector3(0,1.10f,0),shirt);
        Part(new BoxMesh { Size=new Vector3(.32f,.15f,.23f) },new Vector3(0,.79f,0),trousers);
        foreach(float side in new[]{-1f,1f})
        {
            Part(new CapsuleMesh { Radius=.05f,Height=.53f },new Vector3(side*.23f,1.08f,0),shirt);
            Part(new SphereMesh { Radius=.05f,Height=.10f },new Vector3(side*.23f,.80f,0),skin);
            Part(new CapsuleMesh { Radius=.07f,Height=.78f },new Vector3(side*.10f,.39f,0),trousers);
            Part(new BoxMesh { Size=new Vector3(.12f,.08f,.24f) },new Vector3(side*.10f,.04f,.045f),trousers);
        }
        return root;
    }
}
