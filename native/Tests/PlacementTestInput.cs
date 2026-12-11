using Godot;
using Homeform;
using System;
using System.Linq;
using System.Reflection;

internal static class PlacementTestInput
{
    public static Vector2 Screen(Main editor,Vector3 point)
    {
        const BindingFlags flags=BindingFlags.Instance|BindingFlags.NonPublic;
        var host=(Control)typeof(Main).GetField("_viewportHost",flags)!.GetValue(editor)!;
        var camera=(Camera3D)typeof(Main).GetField("_camera",flags)!.GetValue(editor)!;
        return host.GetGlobalTransformWithCanvas()*camera.UnprojectPosition(point);
    }

    public static void Confirm(Main editor,Vector3? point=null)
    {
        const BindingFlags flags=BindingFlags.Instance|BindingFlags.NonPublic;
        var project=(HomeProject)typeof(Main).GetField("_project",flags)!.GetValue(editor)!;
        var floor=project.Items.FirstOrDefault(i=>i.Kind=="floorzone");
        var world=point??(!project.Room.UseDefaultShell && floor!=null ? new Vector3(floor.X,0,floor.Z)
            : new Vector3(project.Room.CenterX,0,project.Room.CenterZ));
        var screen=Screen(editor,world);
        editor.GetViewport().PushInput(new InputEventMouseMotion { Position=screen,GlobalPosition=screen },true);
        foreach(bool pressed in new[]{true,false})
            editor.GetViewport().PushInput(new InputEventMouseButton { Position=screen,GlobalPosition=screen,ButtonIndex=MouseButton.Left,Pressed=pressed },true);
        if(typeof(Main).GetField("_placementItem",flags)!.GetValue(editor)!=null)
            throw new Exception("The placement click did not confirm the pending object.");
    }
}
