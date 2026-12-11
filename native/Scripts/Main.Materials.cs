using Godot;
using Homeform;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

public partial class Main
{
    private const string StarterMaterials="res://Materials/Starter";
    private string MaterialPackDirectory => ProjectSettings.GlobalizePath("user://material-packs");
    private CatalogMaterial[]? _surfaceCatalog;
    private readonly Dictionary<string,Texture2D> _surfaceTextures=new();
    private readonly Dictionary<string,ShaderMaterial> _surfaceMaterials=new();
    private CatalogMaterial[] SurfaceCatalog() => _surfaceCatalog ??= MaterialPackStore.Entries(
        MaterialPackStore.Parse(Godot.FileAccess.GetFileAsString(StarterMaterials+"/catalog.json")),StarterMaterials)
        .Concat(MaterialPackStore.Catalog(MaterialPackDirectory)).DistinctBy(m=>m.Key).OrderBy(m=>m.Entry.Name).ToArray();
    private Texture2D SurfaceTexture(string path)
    {
        if(_surfaceTextures.TryGetValue(path,out var texture)) return texture;
        if(path.StartsWith("res://")) texture=GD.Load<Texture2D>(path);
        else
        {
            var image=Image.LoadFromFile(path);
            if(image==null || image.IsEmpty() || image.GetWidth()>4096 || image.GetHeight()>4096)
                throw new InvalidDataException("材質貼圖無效，或超過 4K。");
            image.GenerateMipmaps(); texture=ImageTexture.CreateFromImage(image);
        }
        return _surfaceTextures[path]=texture;
    }
    private ShaderMaterial SurfaceMaterial(CatalogMaterial entry)
    {
        if(_surfaceMaterials.TryGetValue(entry.Key,out var material)) return material;
        var data=entry.Entry;
        material=new ShaderMaterial { Shader=GD.Load<Shader>("res://Materials/Surface.gdshader") };
        material.SetShaderParameter("color_map",SurfaceTexture(entry.Directory+"/"+data.Color));
        material.SetShaderParameter("normal_map",SurfaceTexture(entry.Directory+"/"+data.Normal));
        material.SetShaderParameter("roughness_map",SurfaceTexture(entry.Directory+"/"+data.Roughness));
        material.SetShaderParameter("normal_depth",data.NormalDepth);
        material.SetShaderParameter("roughness_scale",data.RoughnessScale);
        material.SetShaderParameter("mirror_repeat",data.MirrorRepeat);
        var r=data.SampleRegion; material.SetShaderParameter("sample_region",new Vector4(r[0],r[1],r[2],r[3]));
        return _surfaceMaterials[entry.Key]=material;
    }
    // Local metres, including fragment offsets: resizing does not stretch texels.
    public static Vector2 SurfaceUv(Vector3 point,Vector3 normal,SurfaceStyle style)
    {
        Vector2 uv=Math.Abs(normal.Y)>.5f ? new Vector2(point.X,point.Z)
            : Math.Abs(normal.X)>.5f ? new Vector2(point.Z,-point.Y) : new Vector2(point.X,-point.Y);
        float angle=float.IsFinite(style.RotationDegrees) ? Mathf.DegToRad(style.RotationDegrees%360) : 0;
        uv=uv.Rotated(-angle);
        float width=float.IsFinite(style.Width) ? Mathf.Clamp(style.Width,.05f,20) : 1;
        float height=float.IsFinite(style.Height) ? Mathf.Clamp(style.Height,.05f,20) : 1;
        return uv/new Vector2(width,height);
    }
    private void ApplySurface(MeshInstance3D mesh,SurfaceStyle? style)
    {
        if(style==null || string.IsNullOrEmpty(style.Material) || mesh.Mesh is not BoxMesh box) return;
        var entry=SurfaceCatalog().FirstOrDefault(m=>m.Key==style.Material);
        if(entry==null) return;
        try
        {
            var arrays=box.GetMeshArrays();
            var vertices=arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
            var normals=arrays[(int)Mesh.ArrayType.Normal].AsVector3Array();
            var uvs=new Vector2[vertices.Length];
            for(int index=0;index<uvs.Length;index++) uvs[index]=SurfaceUv(vertices[index]+mesh.Position,normals[index],style);
            arrays[(int)Mesh.ArrayType.TexUV]=uvs;
            var mapped=new ArrayMesh(); mapped.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles,arrays);
            var surface=new SurfaceTool(); surface.CreateFrom(mapped,0); surface.GenerateTangents();
            mesh.Mesh=surface.Commit(); mesh.MaterialOverride=SurfaceMaterial(entry);
        }
        catch(Exception error) { GD.PushWarning("材質載入失敗，保留純色："+error.Message); }
    }
    private static bool HasSurface(ItemData item) => item.Kind is "floorzone" or "wall" or "column" or "ceilingpanel" or "doorway" or "windowwall" or "slidingdoor";
    private void ApplyItemSurface(Node3D root,ItemData item)
    {
        if(!HasSurface(item) || item.Surface==null || string.IsNullOrEmpty(item.Surface.Material)) return;
        foreach(var mesh in root.FindChildren("*","MeshInstance3D",true,false).OfType<MeshInstance3D>())
            if(mesh.MaterialOverride is BaseMaterial3D material && material.AlbedoColor==new Color(item.Color)
                && material.Transparency==BaseMaterial3D.TransparencyEnum.Disabled)
                ApplySurface(mesh,item.Surface);
    }
    private void ShowSurfaceControls(Container parent,SurfaceStyle style,Action changed,string title="材質")
    {
        Section(parent,title);
        var catalog=SurfaceCatalog();
        var select=new OptionButton { SizeFlagsHorizontal=SizeFlags.ExpandFill,CustomMinimumSize=new Vector2(0,32) };
        select.SetMeta("surface_selector",true);
        select.AddItem("純色（不使用貼圖）");
        foreach(var material in catalog) select.AddItem(material.Entry.Name);
        int selected=Array.FindIndex(catalog,m=>m.Key==style.Material);
        if(selected>=0) select.Select(selected+1);
        else if(!string.IsNullOrEmpty(style.Material)) { select.AddItem("材質包未安裝（保留設定）"); select.Select(select.ItemCount-1); }
        select.ItemSelected+=index=>
        {
            if(index>catalog.Length) return;
            BreakUndoMerge();
            style.Material=index==0 ? "" : catalog[(int)index-1].Key;
            if(index>0) style.Width=style.Height=catalog[(int)index-1].Entry.DefaultSize;
            changed(); ShowInspector();
            if(parent==_left) ShowRoomControls();
        };
        Field(parent,"表面材質",select);
        var size=Row(parent);
        Number(size,"紋理寬",style.Width,.05,20,.05,v=> { style.Width=(float)v; changed(); }).SetMeta("surface_width",true);
        Number(size,"紋理長／高",style.Height,.05,20,.05,v=> { style.Height=(float)v; changed(); }).SetMeta("surface_height",true);
        var rotation=Row(parent);
        Number(rotation,"紋理方向",style.RotationDegrees,-360,360,5,v=> { style.RotationDegrees=(float)v; changed(); },"°").SetMeta("surface_rotation",true);
        parent.AddChild(Note("尺寸為每次紋理重複的實際公尺數。瓷面連續無填縫，不顯示切割線。"));
    }
    private void InstallMaterialPack(string path)
    {
        var pack=MaterialPackStore.Install(path,MaterialPackDirectory);
        _surfaceCatalog=null;
        RebuildRoom(); RebuildItems(); ShowInspector(); ShowImport();
        _status.Text=$"已安裝材質包「{pack.Name}」{pack.Version}，共 {pack.Materials.Count} 種材質。";
    }
}
