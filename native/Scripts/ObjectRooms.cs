using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Homeform;

public sealed record ObjectRoom(string Id, string Name);
public sealed record ObjectRoomGroup(ObjectRoom Room, ItemData[] Items);

public static class ObjectRooms
{
    public const string MainRoom = "main";
    public const string Unassigned = "unassigned";

    public static ObjectRoom[] Rooms(HomeProject project)
    {
        var rooms = project.Items.Where(i => i.Kind == "floorzone").Select(floor => new ObjectRoom(floor.Id,
            string.IsNullOrWhiteSpace(floor.PlanLabel) ? floor.Name.Replace("B9 ", "").Replace("地板", "") : floor.PlanLabel.Replace('\n', ' '))).ToList();
        if (project.Room.UseDefaultShell) rooms.Insert(0, new ObjectRoom(MainRoom, "主要房間"));
        rooms.Add(new ObjectRoom(Unassigned, "未分配／共用物件"));
        return rooms.ToArray();
    }

    public static string RoomOf(HomeProject project, ItemData item)
    {
        if (item.Kind == "floorzone") return item.Id;
        if (item.RoomId == Unassigned) return Unassigned;
        if (!string.IsNullOrEmpty(item.RoomId) && (item.RoomId == MainRoom && project.Room.UseDefaultShell
            || project.Items.Any(i => i.Kind == "floorzone" && i.Id == item.RoomId))) return item.RoomId;
        float tolerance = item.Kind is "wall" or "column" or "doorway" or "windowwall" or "slidingdoor" ? .1f : .001f;
        var floor = project.Items.Where(i => i.Kind == "floorzone").Where(floor =>
        {
            var local = new Vector2(item.X - floor.X, item.Z - floor.Z).Rotated(floor.Rotation);
            return Math.Abs(local.X) <= floor.Width / 2 + tolerance && Math.Abs(local.Y) <= floor.Depth / 2 + tolerance;
        }).OrderBy(f => Math.Abs(item.Y - f.Y)).ThenBy(f => f.Width * f.Depth).ThenBy(f => f.Id, StringComparer.Ordinal).FirstOrDefault();
        return floor?.Id ?? (project.Room.UseDefaultShell ? MainRoom : Unassigned);
    }

    public static ObjectRoomGroup[] Groups(HomeProject project)
    {
        var items = project.Items.GroupBy(i => RoomOf(project, i)).ToDictionary(g => g.Key, g => g.ToArray());
        return Rooms(project).Select(room => new ObjectRoomGroup(room, items.GetValueOrDefault(room.Id) ?? Array.Empty<ItemData>())).ToArray();
    }
}
