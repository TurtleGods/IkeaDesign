using Godot;
using Homeform;
using System;
using System.Linq;

public partial class Main
{
    // Authored component names bind the existing hanging lamp to its actual bulb.
    // This also works for saved copies, without replacing assets in personal rooms.
    private Vector3? ConfigureFixtureEmitter(Node3D root,ItemData item)
    {
        var meshes=root.FindChildren("*","MeshInstance3D",true,false).OfType<MeshInstance3D>().ToArray();
        var bulb=meshes.FirstOrDefault(mesh=>mesh.Name=="RecessedWarmBulb");
        if(bulb?.Mesh==null) return null;
        var relative=root.GlobalTransform.AffineInverse()*bulb.GlobalTransform;
        var origin=relative*bulb.Mesh.GetAabb().GetCenter();
        bool on=_roomLightsEnabled && item.LightEnabled && item.Brightness>0;
        var tint=LightTemperature.ColorFor(LightTemperature.Resolve(item));
        // Glow* meshes are translucent shades around the bulb: they light up and let its light through.
        foreach(var mesh in meshes.Where(mesh=>mesh==bulb || mesh.Name=="WhiteShadeInterior" || mesh.Name.ToString().StartsWith("Glow",StringComparison.Ordinal)))
        {
            bool isBulb=mesh==bulb,glows=!isBulb && mesh.Name!="WhiteShadeInterior";
            if(isBulb || glows) mesh.CastShadow=GeometryInstance3D.ShadowCastingSetting.Off;
            for(int surface=0;surface<mesh.Mesh.GetSurfaceCount();surface++)
            {
                var material=(mesh.GetActiveMaterial(surface) as BaseMaterial3D)?.Duplicate() as BaseMaterial3D ?? new StandardMaterial3D();
                material.EmissionEnabled=on;
                // A shade passes the tint through its own colour, so ribs and folds stay visible.
                material.Emission=glows ? tint*material.AlbedoColor : tint;
                material.EmissionEnergyMultiplier=isBulb ? Mathf.Clamp(item.Brightness*3,.25f,4)
                    : glows ? Mathf.Clamp(item.Brightness*.5f,.2f,1.6f) : Mathf.Clamp(item.Brightness*.15f,0,.25f);
                mesh.SetSurfaceOverrideMaterial(surface,material);
            }
            mesh.MaterialOverride=null;
        }
        return origin;
    }

    private LightSourceOverlay.Marker? SelectedLightSource()
    {
        if(_walkMode || _placementItem!=null || _camera==null || _selectedId==null
            || !_itemNodes.TryGetValue(_selectedId,out var root)) return null;
        var item=_project.Items.FirstOrDefault(item=>item.Id==_selectedId);
        if(item==null || !IsLightFixture(item) || item.Kind=="lightstrip") return null;
        var source=root.FindChildren("*","Light3D",true,false).OfType<Light3D>().FirstOrDefault();
        if(source==null || _camera.IsPositionBehind(source.GlobalPosition)) return null;
        return new(_camera.UnprojectPosition(source.GlobalPosition),source.Visible ? "光源 · 開啟" : "光源 · 關閉");
    }
}
