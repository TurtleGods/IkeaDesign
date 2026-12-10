using Godot;
using System;
using System.Collections.Generic;

public partial class ResizeHandleOverlay : Control
{
    public readonly record struct Handle(Vector2 Position,Vector2 Direction,Vector2 Edge,int Axis,int Sign);
    public Func<IReadOnlyList<Handle>>? Handles { get; set; }

    public override void _Process(double delta) => QueueRedraw();

    public override void _Draw()
    {
        if(Handles==null) return;
        var ink=new Color("#277b69");
        foreach(var handle in Handles())
        {
            var direction=handle.Direction;
            var normal=new Vector2(-direction.Y,direction.X);
            DrawLine(handle.Edge,handle.Position,ink,2,true);
            DrawCircle(handle.Position,14,new Color("#f4faf7"));
            DrawArc(handle.Position,14,0,Mathf.Tau,32,ink,1.5f,true);
            DrawLine(handle.Position-direction*7,handle.Position+direction*7,ink,2,true);
            DrawColoredPolygon(new[]{handle.Position+direction*9,handle.Position+normal*5,handle.Position-normal*5},ink);
        }
    }
}
