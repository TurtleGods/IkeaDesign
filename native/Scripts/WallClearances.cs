using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Homeform;

// Translation to first contact between oriented footprints, including wall thickness.
// Openings are measured as the wall footprint, irrespective of vertical elevation.
public static class WallClearances
{
    public sealed record Measurement(int Side,string WallName,float Distance,Vector2 Direction,Vector2 From,Vector2 To);
    private sealed record Footprint(Vector2 Center,float Width,float Depth,float Rotation,string Name);
    public static readonly string[] SideNames={ "左側 −X","右側 +X","上側 −Z","下側 +Z" };
    private static readonly Vector2[] Directions={ Vector2.Left,Vector2.Right,Vector2.Up,Vector2.Down };

    public static IReadOnlyList<Measurement> Measure(HomeProject project,ItemData item)
    {
        var result=new List<Measurement>();
        var shape=new Footprint(new(item.X,item.Z),item.Width,item.Depth,item.Rotation,item.Name);
        var walls=new List<Footprint>();
        var room=project.Room;
        if(room.UseDefaultShell)
        {
            walls.Add(new(new(room.CenterX,room.CenterZ-room.Depth/2),room.Width,.08f,0,"房間後牆"));
            walls.Add(new(new(room.CenterX-room.Width/2,room.CenterZ),.08f,room.Depth,0,"房間左牆"));
        }
        foreach(var wall in project.Items.Where(w=>w.Id!=item.Id && w.Kind is "wall" or "doorway" or "windowwall" or "slidingdoor"))
            walls.Add(new(new(wall.X,wall.Z),wall.Width,wall.Depth,wall.Rotation,wall.Name));
        var corners=Corners(shape);
        for(int side=0;side<4;side++)
        {
            var direction=Directions[side];
            Measurement? best=null;
            foreach(var wall in walls)
            {
                var other=Corners(wall);
                if(!ContactDistance(corners,other,shape.Rotation,wall.Rotation,direction,out float distance)) continue;
                if(best!=null && distance>=best.Distance) continue;
                var contact=ContactPoint(corners.Select(p=>p+direction*distance).ToArray(),other);
                best=new(side,wall.Name,distance,direction,contact-direction*distance,contact);
            }
            if(best!=null) result.Add(best);
        }
        return result;
    }

    private static Vector2[] Corners(Footprint shape)
        => new[]{new Vector2(-1,-1),new Vector2(1,-1),new Vector2(1,1),new Vector2(-1,1)}
            .Select(c=>shape.Center+(c*new Vector2(shape.Width,shape.Depth)/2).Rotated(-shape.Rotation)).ToArray();

    private static bool ContactDistance(Vector2[] a,Vector2[] b,float rotationA,float rotationB,Vector2 direction,out float distance)
    {
        float enter=float.NegativeInfinity,exit=float.PositiveInfinity;
        foreach(float rotation in new[]{rotationA,rotationB})
        foreach(var local in new[]{Vector2.Right,Vector2.Down})
        {
            var axis=local.Rotated(-rotation);
            float amin=a.Min(p=>p.Dot(axis)),amax=a.Max(p=>p.Dot(axis));
            float bmin=b.Min(p=>p.Dot(axis)),bmax=b.Max(p=>p.Dot(axis));
            float speed=direction.Dot(axis);
            if(Math.Abs(speed)<.00001f)
            {
                if(amax<bmin-.00001f || bmax<amin-.00001f) { distance=0; return false; }
                continue;
            }
            float first=(bmin-amax)/speed,last=(bmax-amin)/speed;
            enter=Math.Max(enter,Math.Min(first,last)); exit=Math.Min(exit,Math.Max(first,last));
            if(enter>exit+.00001f) { distance=0; return false; }
        }
        distance=Math.Abs(enter)<.00001f ? 0 : enter;
        return float.IsFinite(distance) && exit>=-.00001f && (enter+exit)/2>=-.00001f;
    }

    private static Vector2 ContactPoint(Vector2[] a,Vector2[] b)
    {
        float best=float.PositiveInfinity;
        var contact=Vector2.Zero;
        void Visit(Vector2[] points,Vector2[] edges)
        {
            foreach(var point in points)
            for(int i=0;i<edges.Length;i++)
            {
                var start=edges[i]; var segment=edges[(i+1)%edges.Length]-start;
                var nearest=start+segment*Mathf.Clamp((point-start).Dot(segment)/segment.LengthSquared(),0,1);
                float error=point.DistanceSquaredTo(nearest);
                if(error<best) { best=error; contact=(point+nearest)/2; }
            }
        }
        Visit(a,b); Visit(b,a);
        return contact;
    }
}
