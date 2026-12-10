using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Homeform;

// A stylized 170 cm figure in a dark suit with shoulder-length hair and a greying beard.
// Body parts are lofted from elliptical cross-sections so surfaces are smooth instead of blocky.
// Dimensions are meters; the front of the character faces local -Z.
public static class PortraitCharacter
{
    // One horizontal cross-section: height, center offset, half-width, half-depth.
    private readonly record struct Ring(float Y,float Cz,float Rx,float Rz,float Cx=0);
    private static readonly Dictionary<string,ArrayMesh> Meshes=new();
    private const float Front=270;

    private static readonly Ring[] Head=
    {
        new(1.452f,-.034f,.026f,.026f),new(1.466f,-.024f,.046f,.052f),new(1.492f,-.014f,.060f,.074f),new(1.530f,-.007f,.070f,.088f),
        new(1.575f,-.001f,.074f,.094f),new(1.625f,.002f,.074f,.097f),new(1.665f,.006f,.067f,.089f),new(1.692f,.008f,.048f,.066f),new(1.706f,.008f,.018f,.026f)
    };
    private static readonly Ring[] Hair=
    {
        new(1.385f,.018f,.064f,.066f),new(1.405f,.014f,.076f,.080f),new(1.430f,.008f,.083f,.088f),new(1.480f,.003f,.083f,.096f),new(1.540f,.001f,.084f,.103f),
        new(1.600f,.002f,.084f,.107f),new(1.655f,.005f,.080f,.105f)
    };
    private static readonly Ring[] Torso=
    {
        new(.800f,0,.186f,.120f),new(.900f,0,.180f,.118f),new(1.050f,0,.166f,.108f),new(1.250f,0,.180f,.116f),new(1.350f,0,.204f,.110f),
        new(1.392f,0,.184f,.094f),new(1.430f,0,.104f,.074f),new(1.448f,.004f,.064f,.062f)
    };

    public static Node3D Create(ItemData person)
    {
        var root=new Node3D { Name="LongHairSuit170",Rotation=new Vector3(0,Mathf.Pi,0),Scale=new Vector3(person.Width/.56f,person.Height/1.70f,person.Depth/.32f) };
        static StandardMaterial3D Mat(string hex,float roughness=.92f,bool twoSided=false)
            => new() { AlbedoColor=new Color(hex),Roughness=roughness,CullMode=twoSided ? BaseMaterial3D.CullModeEnum.Disabled : BaseMaterial3D.CullModeEnum.Back };
        var skin=Mat("#c39a80",.78f);
        var skinShade=Mat("#a8705f",.7f);
        var hair=Mat("#1b1816",.62f,true);
        var hairLight=Mat("#2c2723",.62f,true);
        var beard=Mat("#2e2a27",.95f,true);
        var beardGrey=Mat("#8a847e",.95f,true);
        var eyeWhite=Mat("#e6ddd3",.4f);
        var iris=Mat("#4a2f1e",.25f);
        var jacket=Mat(string.IsNullOrWhiteSpace(person.Color) ? "#161c24" : person.Color,.86f);
        var lapel=new StandardMaterial3D { AlbedoColor=jacket.AlbedoColor.Lightened(.07f),Roughness=.8f,CullMode=BaseMaterial3D.CullModeEnum.Disabled };
        var trousers=new StandardMaterial3D { AlbedoColor=jacket.AlbedoColor.Darkened(.12f),Roughness=.9f };
        var shirt=Mat("#e8e5df",.8f,true);
        var tie=Mat("#0f1013",.95f,true);
        var leather=Mat("#0c0c0e",.35f);

        MeshInstance3D Part(string name,Mesh mesh,Material material,Vector3? position=null,Vector3? rotation=null,Vector3? scale=null)
        {
            var part=new MeshInstance3D { Name=name,Mesh=mesh,MaterialOverride=material,Position=position ?? Vector3.Zero,RotationDegrees=rotation ?? Vector3.Zero,Scale=scale ?? Vector3.One };
            root.AddChild(part);
            return part;
        }
        void Blob(string name,Vector3 position,Vector3 size,Material material,Vector3? rotation=null)
            => Part(name,Cached("blob",()=>Sphere()),material,position,rotation,size);

        // Suit: jacket body, sleeves, shirt front, lapels, tie and trousers.
        Part("Jacket",Cached("jacket",()=>Loft(Torso,squareness:.72f)),jacket);
        Part("Shirt",Cached("shirt",()=>Patch(Torso,.72f,1.13f,1.444f,.004f,t=>(Front-1-19*t,Front+1+19*t))),shirt);
        Part("Tie",Cached("tie",()=>Patch(Torso,.72f,1.165f,1.425f,.010f,t=>(Front-5.5f+2f*t,Front+5.5f-2f*t))),tie);
        Blob("TieKnot",new Vector3(0,1.424f,-.074f),new Vector3(.026f,.024f,.018f),tie);
        Part("ShirtCollar",Cached("collar",()=>Loft(new Ring[]{ new(1.428f,.004f,.058f,.058f),new(1.468f,.004f,.054f,.055f) },capTop:false,capBottom:false)),shirt);
        foreach(float side in new[]{-1f,1f})
        {
            Part("Lapel",Cached("lapel"+side,()=>Patch(Torso,.72f,1.13f,1.442f,.009f,t=>side<0 ? (Front-13-20*t,Front-1-19*t) : (Front+1+19*t,Front+13+20*t))),lapel);
            var sleeve=new Ring[]{ new(.855f,0,.041f,.044f),new(.95f,0,.044f,.047f),new(1.15f,0,.049f,.054f),new(1.30f,0,.052f,.060f),new(1.352f,0,.046f,.054f),new(1.376f,0,.020f,.026f) };
            Part("Sleeve",Cached("sleeve",()=>Loft(sleeve)),jacket,new Vector3(side*.205f,0,.004f));
            Part("Cuff",Cached("cuff",()=>Loft(new Ring[]{ new(.842f,0,.037f,.039f),new(.858f,0,.039f,.041f) })),shirt,new Vector3(side*.205f,0,.004f));
            var hand=new Ring[]{ new(.752f,-.006f,.012f,.018f),new(.775f,-.004f,.019f,.034f),new(.812f,0,.021f,.038f),new(.845f,0,.022f,.030f) };
            Part("Hand",Cached("hand",()=>Loft(hand)),skin,new Vector3(side*.205f,0,0));
            var leg=new Ring[]{ new(.060f,.004f,.055f,.064f),new(.120f,.004f,.054f,.062f),new(.500f,.002f,.066f,.074f),new(.800f,0,.080f,.096f),new(.900f,0,.078f,.098f),new(.925f,0,.055f,.07f) };
            Part("TrouserLeg",Cached("leg",()=>Loft(leg,squareness:.85f)),trousers,new Vector3(side*.092f,0,0));
            Blob("Shoe",new Vector3(side*.092f,.038f,-.052f),new Vector3(.098f,.076f,.262f),leather);
            Blob("ShoeToe",new Vector3(side*.092f,.030f,-.128f),new Vector3(.094f,.058f,.116f),leather);
        }
        foreach(float y in new[]{1.07f,.985f})
            Blob("Button",new Vector3(0,y,-(Sample(Torso,y).Rz+.004f)),new Vector3(.016f,.016f,.008f),leather);

        // Head: skin, facial features, greying beard and shoulder-length centre-parted hair.
        Part("Neck",Cached("neck",()=>Loft(new Ring[]{ new(1.36f,.006f,.052f,.054f),new(1.47f,.002f,.047f,.05f) },capTop:false,capBottom:false)),skin);
        Part("Head",Cached("head",()=>Loft(Head,32)),skin);
        Blob("Nose",new Vector3(0,1.558f,-.093f),new Vector3(.017f,.050f,.024f),skin,new Vector3(-14,0,0));
        Blob("NoseTip",new Vector3(0,1.537f,-.099f),new Vector3(.023f,.017f,.020f),skin);
        Blob("Lips",new Vector3(0,1.495f,-.094f),new Vector3(.040f,.010f,.014f),skinShade);
        Blob("Moustache",new Vector3(0,1.511f,-.096f),new Vector3(.060f,.013f,.016f),beard);
        foreach(float side in new[]{-1f,1f})
        {
            Blob("Ear",new Vector3(side*.073f,1.565f,.008f),new Vector3(.016f,.046f,.028f),skin);
            Blob("EyeWhite",new Vector3(side*.031f,1.584f,-.084f),new Vector3(.030f,.011f,.014f),eyeWhite);
            Blob("BrownEye",new Vector3(side*.031f,1.584f,-.089f),new Vector3(.011f,.011f,.008f),iris);
            Blob("Eyebrow",new Vector3(side*.032f,1.606f,-.087f),new Vector3(.040f,.011f,.013f),hair,new Vector3(0,side*14,-side*6));
            Blob("MoustacheEnd",new Vector3(side*.027f,1.503f,-.091f),new Vector3(.018f,.026f,.014f),beard,new Vector3(0,0,side*18));
            Part("Sideburn",Cached("sideburn"+side,()=>Patch(Head,1,1.50f,1.585f,.004f,t=>side<0 ? (Front-104+6*t,Front-70-10*t) : (Front+70+10*t,Front+104-6*t))),beard);
            Part("GreyTemple",Cached("grey"+side,()=>Patch(Head,1,1.456f,1.505f,.008f,t=>side<0 ? (Front-36,Front-14-6*t) : (Front+14+6*t,Front+36))),beardGrey);
            Part("HairLock",Cached("lock"+side,()=>Patch(Hair,1,1.39f,1.655f,.006f,t=>side<0 ? (Front-84+14*t,Front-64+26*t) : (Front+64-26*t,Front+84-14*t))),hairLight);
        }
        Part("Beard",Cached("beard",()=>Patch(Head,1,1.447f,1.508f,.005f,t=>(Front-106,Front+106))),beard);
        Part("ChinBeard",Cached("chin",()=>Patch(Head,1,1.449f,1.486f,.007f,t=>(Front-13,Front+13))),beard);
        Part("HairCurtain",Cached("curtain",()=>Patch(Hair,1,1.385f,1.655f,0,t=>(Front+60-18*t,Front+300+18*t),40)),hair);
        var crown=new Ring[]{ new(1.640f,.024f,.082f,.092f),new(1.680f,.020f,.074f,.090f),new(1.706f,.014f,.054f,.072f),new(1.718f,.010f,.020f,.03f) };
        Part("HairCrown",Cached("crown",()=>Loft(crown,32,capBottom:false)),hair);
        return root;
    }

    private static ArrayMesh Cached(string key,Func<ArrayMesh> build)
        => Meshes.TryGetValue(key,out var mesh) ? mesh : Meshes[key]=build();

    private static Ring Sample(Ring[] rings,float y)
    {
        if(y<=rings[0].Y) return rings[0] with { Y=y };
        for(int index=1;index<rings.Length;index++)
        {
            if(y>rings[index].Y) continue;
            var a=rings[index-1];var b=rings[index];
            float t=(y-a.Y)/Math.Max(.0001f,b.Y-a.Y);
            return new Ring(y,Mathf.Lerp(a.Cz,b.Cz,t),Mathf.Lerp(a.Rx,b.Rx,t),Mathf.Lerp(a.Rz,b.Rz,t),Mathf.Lerp(a.Cx,b.Cx,t));
        }
        return rings[^1] with { Y=y };
    }

    private static Vector3 Point(Ring ring,float degrees,float squareness,float offset)
    {
        float angle=Mathf.DegToRad(degrees);
        float c=Mathf.Cos(angle),s=Mathf.Sin(angle);
        float x=Mathf.Sign(c)*Mathf.Pow(Mathf.Abs(c),squareness),z=Mathf.Sign(s)*Mathf.Pow(Mathf.Abs(s),squareness);
        return new Vector3(ring.Cx+(ring.Rx+offset)*x,ring.Y,ring.Cz+(ring.Rz+offset)*z);
    }

    // Closed tube through the rings, optionally capped at both ends.
    private static ArrayMesh Loft(Ring[] rings,int segments=24,bool capTop=true,bool capBottom=true,float squareness=1)
    {
        var vertices=new List<Vector3>();var indices=new List<int>();
        foreach(var ring in rings)
            for(int step=0;step<segments;step++) vertices.Add(Point(ring,step*360f/segments,squareness,0));
        for(int row=0;row<rings.Length-1;row++)
        for(int step=0;step<segments;step++)
        {
            int a=row*segments+step,b=row*segments+(step+1)%segments,c=a+segments,d=b+segments;
            indices.AddRange(new[]{a,c,b,b,c,d});
        }
        void Cap(int row,bool top)
        {
            int center=vertices.Count;
            vertices.Add(new Vector3(rings[row].Cx,rings[row].Y,rings[row].Cz));
            for(int step=0;step<segments;step++)
            {
                int a=row*segments+step,b=row*segments+(step+1)%segments;
                indices.AddRange(top ? new[]{a,center,b} : new[]{a,b,center});
            }
        }
        if(capBottom) Cap(0,false);
        if(capTop) Cap(rings.Length-1,true);
        return Build(vertices,indices);
    }

    // Open shell that follows the rings between two heights; span gives the covered angles at t = 0..1.
    private static ArrayMesh Patch(Ring[] rings,float squareness,float bottom,float top,float offset,Func<float,(float From,float To)> span,int segments=14)
    {
        const int rows=12;
        var vertices=new List<Vector3>();var indices=new List<int>();
        for(int row=0;row<=rows;row++)
        {
            float t=row/(float)rows;
            var ring=Sample(rings,Mathf.Lerp(bottom,top,t));
            var (from,to)=span(t);
            for(int step=0;step<=segments;step++) vertices.Add(Point(ring,Mathf.Lerp(from,to,step/(float)segments),squareness,offset));
        }
        int width=segments+1;
        for(int row=0;row<rows;row++)
        for(int step=0;step<segments;step++)
        {
            int a=row*width+step,b=a+1,c=a+width,d=c+1;
            indices.AddRange(new[]{a,c,b,b,c,d});
        }
        return Build(vertices,indices);
    }

    private static ArrayMesh Sphere()
    {
        var rings=new List<Ring>();
        for(int step=1;step<12;step++)
        {
            float angle=Mathf.Pi*step/12;
            float radius=.5f*Mathf.Sin(angle);
            rings.Add(new Ring(-.5f*Mathf.Cos(angle),0,radius,radius));
        }
        return Loft(rings.ToArray(),20);
    }

    private static ArrayMesh Build(List<Vector3> vertices,List<int> indices)
    {
        // Godot treats clockwise triangles as front faces; flip everything if a mid-surface face points inward.
        var center=vertices.Aggregate(Vector3.Zero,(sum,v)=>sum+v)/vertices.Count;
        for(int index=indices.Count/6*3;index<indices.Count;index+=3)
        {
            Vector3 a=vertices[indices[index]],b=vertices[indices[index+1]],c=vertices[indices[index+2]];
            var normal=(c-a).Cross(b-a);
            if(normal.LengthSquared()<1e-12f) continue;
            if(normal.Dot((a+b+c)/3-center)<0)
                for(int flip=0;flip<indices.Count;flip+=3) (indices[flip+1],indices[flip+2])=(indices[flip+2],indices[flip+1]);
            break;
        }
        var tool=new SurfaceTool();
        tool.Begin(Mesh.PrimitiveType.Triangles);
        tool.SetSmoothGroup(0);
        foreach(var vertex in vertices) tool.AddVertex(vertex);
        foreach(int index in indices) tool.AddIndex(index);
        tool.GenerateNormals();
        return tool.Commit();
    }
}
