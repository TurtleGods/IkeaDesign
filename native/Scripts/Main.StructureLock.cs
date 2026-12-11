using Godot;
using Homeform;
using System.Linq;

public partial class Main
{
    private Button? _structureLockButton;
    private static bool IsStructure(ItemData item) => item.Kind is
        "floorzone" or "ceilingpanel" or "wall" or "column" or "doorway" or "slidingdoor" or "windowwall";
    private bool IsItemLocked(ItemData item) => item.Locked || (_project.StructuresLocked && IsStructure(item));

    private void RefreshStructureLock()
    {
        _structureLockButton?.SetPressedNoSignal(_project.StructuresLocked);
    }

    private void SetStructuresLocked(bool locked)
    {
        if (_project.StructuresLocked == locked) return;
        BreakUndoMerge();
        CancelItemPlacement();
        _dragging = false; _draggingRoomSurface = null; _resizeDrag = null;
        _project.StructuresLocked = locked;
        if (locked) { _selectedRoomSurface = null; _historyRoomSurface = null; }
        RefreshStructureLock();
        RebuildRoom(); RebuildItems();
        if (_leftSection == "room") ShowRoomControls(); else ShowInspector();
        MarkDirty();
        _status.Text = locked ? "結構已全部鎖定，可安心配置家具。" : "已解除全域結構鎖定，個別鎖定仍保留。";
    }

    // Ignore locked geometry only for editing picks. It still blocks walking and light.
    private Godot.Collections.Dictionary PickEditable(Vector2 screen)
    {
        var origin = _camera.ProjectRayOrigin(screen);
        var query = PhysicsRayQueryParameters3D.Create(origin, origin + _camera.ProjectRayNormal(screen) * 100);
        var excluded = new Godot.Collections.Array<Rid>();
        while (true)
        {
            var hit = _viewport.FindWorld3D().DirectSpaceState.IntersectRay(query);
            if (!hit.TryGetValue("collider", out var value) || value.AsGodotObject() is not StaticBody3D body) return hit;
            var item = body.HasMeta("item_id") ? _project.Items.FirstOrDefault(i => i.Id == body.GetMeta("item_id").AsString()) : null;
            if (!(item != null && IsItemLocked(item)) && !(_project.StructuresLocked && body.HasMeta("room_surface"))) return hit;
            excluded.Add(body.GetRid()); query.Exclude = excluded;
        }
    }
}
