using Godot;
using Homeform;
using System;
using System.Collections.Generic;
using System.Linq;

public partial class Main
{
    private readonly HashSet<string> _expandedObjectRooms = new();
    private readonly Dictionary<string, VBoxContainer> _objectRoomBodies = new();
    private readonly Dictionary<string, Button> _objectRoomHeaders = new();
    private readonly Dictionary<string, string> _objectRowRooms = new();
    private string _objectRowsFingerprint = "";

    private string ObjectRowsFingerprint() => string.Join('\n', ObjectRooms.Groups(_project).SelectMany(group =>
        group.Items.Select(item => $"{group.Room.Id}\t{group.Room.Name}\t{item.Id}\t{item.Name}\t{item.Kind}\t{item.Properties?.Type}\t{IsItemLocked(item)}")));

    private void RefreshObjectGroups()
    {
        if (_objectRows == null || !_objectRows.IsInsideTree()) return;
        if (_objectRowsFingerprint == ObjectRowsFingerprint()) return;
        FillObjectRows();
        RevealSelectedRow();
    }

    private void SetObjectRoomExpanded(string id, bool expanded)
    {
        if (expanded) _expandedObjectRooms.Add(id); else _expandedObjectRooms.Remove(id);
        if (_objectRoomBodies.TryGetValue(id, out var body)) body.Visible = expanded;
        if (_objectRoomHeaders.TryGetValue(id, out var header))
            header.Text = (expanded ? "▾  " : "▸  ") + header.GetMeta("room_caption").AsString();
    }

    private void ShowRoomAssignment(ItemData item)
    {
        if (item.Kind == "floorzone") return;
        var rooms = ObjectRooms.Rooms(_project);
        var input = new OptionButton { CustomMinimumSize = new Vector2(0, 32), SizeFlagsHorizontal = SizeFlags.ExpandFill, ClipText = true };
        input.SetMeta("room_assignment", true);
        input.AddItem("自動依位置");
        foreach (var room in rooms) input.AddItem(room.Name);
        int selected = Array.FindIndex(rooms, r => r.Id == item.RoomId);
        input.Select(selected < 0 ? 0 : selected + 1);
        input.ItemSelected += index =>
        {
            BreakUndoMerge();
            UpdateItem(item, i => i.RoomId = index == 0 ? "" : rooms[(int)index - 1].Id);
            RevealSelectedRow();
        };
        Field(_right, "所屬房間", input);
    }
}
