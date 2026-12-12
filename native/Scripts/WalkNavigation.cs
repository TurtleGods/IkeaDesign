using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Homeform;

// A floor-level navigation grid built from the same editable room and furniture data.
public sealed class WalkNavigation : IDisposable
{
    private const float CellSize = .12f;
    private readonly HomeProject _project;
    private readonly float _radius;
    private readonly float _height;
    private readonly AStarGrid2D _grid;
    private readonly ItemData[] _floors;
    private readonly ItemData[] _obstacles;

    public WalkNavigation(HomeProject project, float radius, float height)
    {
        _project=project;
        _radius=radius;
        _height=height;
        _floors=project.Items.Where(i=>i.Kind=="floorzone" && Math.Abs(i.Y)<.1f).ToArray();
        _obstacles=project.Items.Where(i=>i.Kind is not ("person" or "floorzone" or "ceilingpanel" or "light" or "lightstrip") && i.Properties?.Hanging==null && i.Properties?.CeilingOffset==null).ToArray();
        var bounds=FloorBounds(project);
        _grid=new AStarGrid2D
        {
            Region=new Rect2I(0,0,(int)Math.Ceiling(bounds.Size.X/CellSize)+1,(int)Math.Ceiling(bounds.Size.Y/CellSize)+1),
            CellSize=Vector2.One*CellSize,
            Offset=bounds.Position,
            DiagonalMode=AStarGrid2D.DiagonalModeEnum.OnlyIfNoObstacles
        };
        _grid.Update();
        for(int y=0;y<_grid.Region.Size.Y;y++)
        for(int x=0;x<_grid.Region.Size.X;x++)
        {
            var cell=new Vector2I(x,y);
            _grid.SetPointSolid(cell,!CanStand(_grid.GetPointPosition(cell)));
        }
    }

    public static Rect2 FloorBounds(HomeProject project)
    {
        var room=project.Room;
        var bounds=new Rect2(room.CenterX-room.Width/2,room.CenterZ-room.Depth/2,room.Width,room.Depth);
        if(room.UseDefaultShell) return bounds;
        foreach(var floor in project.Items.Where(item=>item.Kind=="floorzone"))
        {
            float cosine=Math.Abs(Mathf.Cos(floor.Rotation));
            float sine=Math.Abs(Mathf.Sin(floor.Rotation));
            var size=new Vector2(floor.Width*cosine+floor.Depth*sine,floor.Width*sine+floor.Depth*cosine);
            bounds=bounds.Merge(new Rect2(new Vector2(floor.X,floor.Z)-size/2,size));
        }
        return bounds;
    }

    private static Vector2 LocalPoint(Vector2 point,ItemData item)
        => (point-new Vector2(item.X,item.Z)).Rotated(item.Rotation);

    public float SurfaceHeight(Vector2 point)
    {
        float elevation = 0;
        foreach (var rug in _project.Items.Where(i => FurnitureProperties.IsRug(i) && i.Height <= .03f && i.Y <= .1f))
        {
            var local = LocalPoint(point, rug);
            if (Math.Abs(local.X) <= rug.Width / 2 && Math.Abs(local.Y) <= rug.Depth / 2)
                elevation = Math.Max(elevation, rug.Y + rug.Height);
        }
        return elevation;
    }

    public bool OnFloor(Vector2 point)
    {
        if(_project.Room.UseDefaultShell)
            return Math.Abs(point.X-_project.Room.CenterX)<=_project.Room.Width/2 && Math.Abs(point.Y-_project.Room.CenterZ)<=_project.Room.Depth/2;
        return _floors.Any(f=>
        {
            var local=LocalPoint(point,f);
            return Math.Abs(local.X)<=f.Width/2+.001f && Math.Abs(local.Y)<=f.Depth/2+.001f;
        });
    }

    public bool CanStand(Vector2 point)
    {
        if(!OnFloor(point)) return false;
        for(int direction=0;direction<8;direction++)
            if(!OnFloor(point+Vector2.FromAngle(direction*Mathf.Tau/8)*_radius)) return false;
        foreach(var item in _obstacles)
        {
            if (FurnitureProperties.IsRug(item) && item.Height <= .03f && item.Y <= .1f) continue;
            if(item.Y>=_height || item.Y+item.Height<=.04f) continue;
            var local=LocalPoint(point,item);
            var half=new Vector2(item.Width/2,item.Depth/2);
            var nearest=local.Clamp(-half,half);
            if(local.DistanceSquaredTo(nearest)>=_radius*_radius) continue;
            if(item.Kind=="doorway" && item.Y<=.04f && item.OpeningHeight>=_height
                && Math.Abs(local.X)+_radius<Math.Min(item.OpeningWidth,item.Width-.02f)/2) continue;
            if(item.Kind=="slidingdoor" && item.Y<=.04f && item.OpeningHeight>=_height)
            {
                float width=Math.Min(item.OpeningWidth,item.Width-.02f);
                float slide=Mathf.Clamp(item.SlideAmount,-1,1);
                float start=slide>=0 ? -width/2 : width/2-width/2*Math.Abs(slide);
                float end=slide>=0 ? -width/2+width/2*slide : width/2;
                if(local.X-_radius>start+.04f && local.X+_radius<end-.04f) continue;
            }
            return false;
        }
        return true;
    }

    public bool CanTravel(Vector2 from,Vector2 to)
    {
        int steps=Math.Max(1,(int)Math.Ceiling(from.DistanceTo(to)/.04f));
        for(int step=1;step<=steps;step++)
            if(!CanStand(from.Lerp(to,(float)step/steps))) return false;
        return true;
    }

    private Vector2I? NearestCell(Vector2 point)
    {
        var center=new Vector2I((int)Math.Round((point.X-_grid.Offset.X)/CellSize),(int)Math.Round((point.Y-_grid.Offset.Y)/CellSize));
        Vector2I? best=null;
        float distance=float.PositiveInfinity;
        for(int y=-2;y<=2;y++)
        for(int x=-2;x<=2;x++)
        {
            var cell=center+new Vector2I(x,y);
            if(!_grid.Region.HasPoint(cell) || _grid.IsPointSolid(cell)) continue;
            var position=_grid.GetPointPosition(cell);
            float candidate=point.DistanceSquaredTo(position);
            if(candidate<distance && CanTravel(point,position)){best=cell;distance=candidate;}
        }
        return best;
    }

    public Vector2[] FindPath(Vector2 from,Vector2 to)
    {
        if(!CanStand(to)) return Array.Empty<Vector2>();
        if(CanTravel(from,to)) return new[]{to};
        var start=NearestCell(from);
        var end=NearestCell(to);
        if(start==null || end==null) return Array.Empty<Vector2>();
        var path=_grid.GetPointPath(start.Value,end.Value);
        if(path.Length==0) return path;
        var result=new List<Vector2>(path){to};
        return result.ToArray();
    }

    public void Dispose() => _grid.Dispose();
}
