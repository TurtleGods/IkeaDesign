using Godot;
using System;

public partial class LightSourceOverlay : Control
{
    public sealed record Marker(Vector2 Position,string Text);
    public Func<Marker?>? Source { get; set; }
    public Font LabelFont { get; set; } = null!;
    public override void _Process(double delta) => QueueRedraw();
    public override void _Draw()
    {
        var marker=Source?.Invoke();
        if(marker==null || LabelFont==null || !new Rect2(Vector2.Zero,Size).HasPoint(marker.Position)) return;
        var ink=new Color("#b5791d");
        var start=marker.Position;
        var end=start+new Vector2(28,-30);
        DrawCircle(start,7,new Color("#fff7dc")); DrawArc(start,7,0,Mathf.Tau,24,ink,1.5f,true);
        DrawLine(start-new Vector2(3,0),start+new Vector2(3,0),ink,1.5f,true);
        DrawLine(start-new Vector2(0,3),start+new Vector2(0,3),ink,1.5f,true);
        DrawLine(start+new Vector2(5,-5),end,ink,1.5f,true);
        var size=LabelFont.GetStringSize(marker.Text,HorizontalAlignment.Left,-1,12)+new Vector2(12,8);
        var box=new Rect2(end-new Vector2(0,size.Y/2),size);
        DrawRect(box,new Color("#fff7dc")); DrawRect(box,ink,false,1);
        DrawString(LabelFont,box.Position+new Vector2(6,4+LabelFont.GetAscent(12)),marker.Text,HorizontalAlignment.Left,-1,12,ink);
    }
}
