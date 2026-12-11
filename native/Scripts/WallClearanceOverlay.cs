using Godot;
using System;
using System.Collections.Generic;

public partial class WallClearanceOverlay : Control
{
    public sealed record Guide(Vector2 From,Vector2 To,string Text,bool Overlap);
    public Func<IReadOnlyList<Guide>>? Guides { get; set; }
    public Font LabelFont { get; set; } = null!;
    public override void _Process(double delta) => QueueRedraw();
    public override void _Draw()
    {
        if(Guides==null || LabelFont==null) return;
        foreach(var guide in Guides())
        {
            var ink=new Color(guide.Overlap ? "#ad4539" : "#376b94");
            var direction=(guide.To-guide.From).Normalized();
            if(direction.LengthSquared()<.01f) direction=Vector2.Right;
            var normal=new Vector2(-direction.Y,direction.X);
            DrawLine(guide.From,guide.To,ink,1.5f,true);
            foreach(var point in new[]{guide.From,guide.To}) DrawLine(point-normal*5,point+normal*5,ink,1.5f,true);
            var size=LabelFont.GetStringSize(guide.Text,HorizontalAlignment.Left,-1,12)+new Vector2(12,8);
            var background=new Rect2((guide.From+guide.To)/2+normal*15-size/2,size);
            DrawRect(background,new Color(1,1,1,.96f)); DrawRect(background,ink,false,1);
            DrawString(LabelFont,background.Position+new Vector2(6,4+LabelFont.GetAscent(12)),guide.Text,HorizontalAlignment.Left,-1,12,ink);
        }
    }
}
