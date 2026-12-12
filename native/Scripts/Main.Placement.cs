using System.Linq;
using Godot;
using Homeform;
using System;

public partial class Main
{
    private ItemData? _placementItem;
    private Node3D? _placementPreview;
    private bool _placementValid;
    private float _placementBaseY;
    private Vector2? _placementScreen;

    private void CommitPlacedItem(ItemData item)
    {
        BreakUndoMerge();
        _project.Items.Add(item); _selectedId=item.Id;
        RebuildItems(); ShowObjects(); MarkDirty();
    }

    private void BeginLibraryPlacement(string path)
    {
        try { var item=PrepareAsset(path,"model"); item.Name=LibraryDisplayName(path); BeginItemPlacement(item); }
        catch(Exception error) { _status.Text="模型預覽失敗："+error.Message; }
    }

    private void BeginPackPlacement(InstalledModelPack pack,ModelPackEntry model)
    {
        try { BeginItemPlacement(PreparePackModel(pack,model)); }
        catch(Exception error) { _status.Text="套件物件預覽失敗："+error.Message; }
    }

    private void BeginItemPlacement(ItemData item,bool enterWalk=false)
    {
        if(_walkMode) ExitWalk();
        CancelItemPlacement();
        if(_resizeDrag!=null) EndResize();
        _dragging=false; _draggingRoomSurface=null; _panning=false; _orbiting=false;
        _placementItem=item; _placementBaseY=item.Y;
        _placingPerson=item.Kind=="person"; _walkAfterPlacement=enterWalk;
        BuildPlacementPreview();
        UpdateNavigationHint();
        _status.Text=$"正在放置「{item.Name}」：移動滑鼠預覽，左鍵放下，右鍵／Esc 取消。";
    }

    private void BuildPlacementPreview()
    {
        if(_placementItem is not { } item) return;
        if(_placementPreview!=null)
        {
            _placementPreview.GetParent()?.RemoveChild(_placementPreview);
            _placementPreview.QueueFree();
        }
        _placementPreview=CreateItem(item,true);
        _placementPreview.Name="PlacementPreview";
        _placementPreview.Visible=false;
        foreach(var child in _placementPreview.FindChildren("*","Light3D",true,false))
            ((Light3D)child).Visible=false;
        foreach(var child in _placementPreview.FindChildren("*","MeshInstance3D",true,false))
        {
            var mesh=(MeshInstance3D)child;
            mesh.CastShadow=GeometryInstance3D.ShadowCastingSetting.Off;
            for(int surface=0;surface<mesh.Mesh.GetSurfaceCount();surface++)
            {
                var original=mesh.GetActiveMaterial(surface) as BaseMaterial3D;
                var material=original?.Duplicate() as BaseMaterial3D ?? new StandardMaterial3D();
                material.Transparency=BaseMaterial3D.TransparencyEnum.Alpha;
                var color=material.AlbedoColor; color.A*=.42f; material.AlbedoColor=color;
                mesh.SetSurfaceOverrideMaterial(surface,material);
            }
            // Surface overrides must take precedence over built-in MaterialOverride.
            mesh.MaterialOverride=null;
        }
        if(_placementScreen is { } screen) UpdatePlacementAt(screen);
    }

    private void CancelItemPlacement()
    {
        if(_placementPreview!=null && GodotObject.IsInstanceValid(_placementPreview))
        {
            _placementPreview.GetParent()?.RemoveChild(_placementPreview);
            _placementPreview.QueueFree();
        }
        _placementPreview=null; _placementItem=null; _placementValid=false; _placementScreen=null;
        _placingPerson=false; _walkAfterPlacement=false;
        if(_navigationHint!=null) UpdateNavigationHint();
    }

    private void UpdatePlacementAt(Vector2 screen)
    {
        if(_placementItem is not { } item || _placementPreview==null) return;
        _placementScreen=screen;
        _placementValid=false;
        if(!new Rect2(Vector2.Zero,_viewportHost.Size).HasPoint(screen) || !FloorPoint(screen,out var point))
        { _placementPreview.Visible=false; return; }
        var navigation=Navigation();
        bool anchored=item.Kind is "floorzone" or "ceilingpanel" or "light" or "lightstrip" or "wall" or "doorway" or "windowwall" || FurnitureProperties.IsRug(item) || IsHanging(item) || MountsBelowCeiling(item);
        var origin=_camera.ProjectRayOrigin(screen); var ray=_camera.ProjectRayNormal(screen);
        float elevation=_placementBaseY;
        bool resting=!anchored && item.Properties?.RestsOnSurfaces==true && SupportUnder(item,origin,ray,out point);
        for(int step=0;step<2 && !anchored && !resting;step++)
        {
            elevation=_placementBaseY+navigation.SurfaceHeight(new Vector2(point.X,point.Z));
            if(Math.Abs(ray.Y)>.0001f) point=origin+ray*((elevation-origin.Y)/ray.Y);
        }
        var flat=new Vector2(point.X,point.Z);
        _placementValid=item.Kind=="person" ? navigation.CanStand(flat)
            : item.Kind=="floorzone" ? WalkNavigation.FloorBounds(_project).HasPoint(flat) : navigation.OnFloor(flat);
        item.X=point.X; item.Z=point.Z;
        item.Y=resting ? point.Y : anchored ? _placementBaseY : _placementBaseY+navigation.SurfaceHeight(flat);
        _placementPreview.Position=new Vector3(item.X,item.Y+.025f,item.Z);
        _placementPreview.Visible=true;
    }

    private static bool SupportsObjects(ItemData item) => item.Kind is "table" or "cabinet" or "shelf" or "fridge" or "box"
        || item.Kind=="model" && item.Properties?.Type is "table" or "cabinet" or "tvstand" or "storage" or "shelf";

    // The nearest furniture top the pointer is over, for objects that sit on tables and cabinets.
    private bool SupportUnder(ItemData item,Vector3 origin,Vector3 ray,out Vector3 point)
    {
        point=Vector3.Zero;
        if(Math.Abs(ray.Y)<.0001f) return false;
        float nearest=float.MaxValue;
        foreach(var support in _project.Items.Where(other=>other.Id!=item.Id && SupportsObjects(other)))
        {
            float top=support.Y+support.Height,distance=(top-origin.Y)/ray.Y;
            if(distance<=0 || distance>=nearest) continue;
            var hit=origin+ray*distance;
            var local=new Vector2(hit.X-support.X,hit.Z-support.Z).Rotated(support.Rotation);
            if(Math.Abs(local.X)>support.Width/2 || Math.Abs(local.Y)>support.Depth/2) continue;
            nearest=distance; point=hit;
        }
        return nearest<float.MaxValue;
    }

    private void ConfirmItemPlacement(Vector2 screen)
    {
        UpdatePlacementAt(screen);
        if(_placementItem is not { } item || !_placementValid)
        { _status.Text="請選擇房間內的地板位置；人物需要空的地板。"; return; }
        bool walk=_walkAfterPlacement;
        CancelItemPlacement();
        CommitPlacedItem(item);
        UpdateNavigationHint();
        _status.Text=$"已放置「{item.Name}」。";
        if(walk) EnterWalk(item);
    }

    private bool HandlePlacementInput(InputEvent input)
    {
        if(_placementItem==null || _fileDialog.Visible || _packDialog?.Visible==true) return false;
        if(input is InputEventKey key && key.Pressed && !key.Echo)
        {
            var code=key.PhysicalKeycode!=Key.None ? key.PhysicalKeycode : key.Keycode;
            if(code is Key.Escape or Key.Delete || (key.CtrlPressed && code==Key.Z))
            { CancelItemPlacement(); _status.Text="已取消放置。"; return true; }
        }
        if(input is InputEventMouseMotion)
        {
            var motion=(InputEventMouseMotion)_viewportHost.MakeInputLocal(input);
            UpdatePlacementAt(motion.Position);
            return new Rect2(Vector2.Zero,_viewportHost.Size).HasPoint(motion.Position);
        }
        if(input is InputEventMouseButton { Pressed:true } && _viewportHost.MakeInputLocal(input) is InputEventMouseButton button
            && new Rect2(Vector2.Zero,_viewportHost.Size).HasPoint(button.Position))
        {
            if(button.ButtonIndex==MouseButton.Left) { ConfirmItemPlacement(button.Position); return true; }
            if(button.ButtonIndex==MouseButton.Right) { CancelItemPlacement(); _status.Text="已取消放置。"; return true; }
        }
        return false;
    }
}
