using Godot;
using Homeform;
using System;
using System.Linq;

public partial class Main
{
    private const float MinimumCord=.06f;

    private static bool IsHanging(ItemData item) => item.Kind=="model" && item.Properties?.Hanging!=null;

    // Light channels and cornices keep the height they were mounted at instead of dropping to the floor.
    private static bool MountsBelowCeiling(ItemData item) => item.Kind=="model" && item.Properties?.CeilingOffset!=null;

    // The shade keeps its proportions when its diameter changes.
    private static float HangingShadeHeight(ItemData item)
        => item.Properties!.Hanging!.ShadeHeight*item.Width/item.Properties.Hanging.ShadeDiameter;

    // Ceiling to the top of the lamp; the item's height is this cord plus the shade.
    private static float HangingCord(ItemData item) => item.Height-HangingShadeHeight(item);

    // A new pendant hangs from the room's ceiling rather than standing on the floor.
    private void MountHanging(ItemData item)
    {
        if(IsHanging(item)) item.Y=Math.Max(0,_project.Room.Height-item.Height);
        else if(MountsBelowCeiling(item)) item.Y=Math.Max(0,_project.Room.Height-item.Properties!.CeilingOffset!.Value-item.Height);
    }

    private void ShowHangingSize(Container row,ItemData item)
    {
        // Edits keep the ceiling mount where it is; the lamp grows or shrinks downward.
        void Resize(ItemData lamp,float diameter,float cord)
        {
            float mount=lamp.Y+lamp.Height;
            lamp.Width=lamp.Depth=diameter;
            lamp.Height=Math.Max(MinimumCord,cord)+HangingShadeHeight(lamp);
            lamp.Y=mount-lamp.Height;
        }
        Number(row,"燈罩直徑",item.Width,.1,2,.05,v=>UpdateItem(item,i=>Resize(i,(float)v,HangingCord(i))));
        Number(row,"吊線長度",HangingCord(item),MinimumCord,6,.05,v=>UpdateItem(item,i=>Resize(i,i.Width,(float)v))).TooltipText="天花板到燈具頂端的距離。";
        Number(row,"燈座高度",item.Y+item.Height,.5,8,.05,v=>UpdateItem(item,i=>i.Y=(float)v-i.Height)).TooltipText="燈座安裝的高度，預設為天花板高度。";
    }

    private static Transform3D RelativeTo(Node3D ancestor,Node3D node)
    {
        var transform=Transform3D.Identity;
        for(Node? current=node;current!=null && current!=ancestor;current=current.GetParent())
            if(current is Node3D spatial) transform=spatial.Transform*transform;
        return transform;
    }

    // PendantCanopy* stays at the top of the item, PendantCord stretches, and everything
    // else is the shade at the bottom, scaled with the item's diameter.
    private static void LayoutHangingModel(Node3D model,ItemData item)
    {
        var hanging=item.Properties!.Hanging!;
        var parts=model.FindChildren("*","MeshInstance3D",true,false).OfType<MeshInstance3D>().Where(mesh=>mesh.Mesh!=null)
            .Select(mesh=>(Mesh:mesh,Relative:RelativeTo(model,mesh))).ToArray();
        if(parts.Length==0) return;
        Aabb? Extent(Func<string,bool> match)
        {
            Aabb? bounds=null;
            foreach(var part in parts.Where(part=>match(part.Mesh.Name)))
            {
                var box=part.Relative*part.Mesh.Mesh.GetAabb();
                bounds=bounds?.Merge(box) ?? box;
            }
            return bounds;
        }
        static bool IsCanopy(string name) => name.StartsWith("PendantCanopy",StringComparison.Ordinal);
        static bool IsCord(string name) => name.StartsWith("PendantCord",StringComparison.Ordinal);
        var all=Extent(_=>true)!.Value;
        var pivot=new Vector3(all.GetCenter().X,all.Position.Y,all.GetCenter().Z);
        float scale=item.Width/hanging.ShadeDiameter,shadeHeight=hanging.ShadeHeight*scale;
        static Transform3D Place(Vector3 offset,Vector3 scale,Vector3 pivot)
            => new Transform3D(Basis.FromScale(scale),offset)*new Transform3D(Basis.Identity,-pivot);
        var shade=Place(Vector3.Zero,new Vector3(scale,scale,item.Depth/hanging.ShadeDiameter),pivot);
        var canopy=Place(new Vector3(0,item.Height-all.Size.Y,0),Vector3.One,pivot);
        var cord=shade; bool cordVisible=false;
        if(Extent(IsCord) is { } authored && authored.Size.Y>.0001f)
        {
            float bottom=shadeHeight+(authored.Position.Y-all.Position.Y-hanging.ShadeHeight)*scale;
            float top=item.Height-(all.End.Y-authored.End.Y);
            cordVisible=top>bottom;
            cord=Place(new Vector3(0,bottom,0),new Vector3(1,Math.Max(.0001f,top-bottom)/authored.Size.Y,1),new Vector3(pivot.X,authored.Position.Y,pivot.Z));
        }
        model.Transform=Transform3D.Identity;
        // Parents precede children, so each parent already has its final transform.
        foreach(var part in parts)
        {
            string name=part.Mesh.Name;
            var target=(IsCanopy(name) ? canopy : IsCord(name) ? cord : shade)*part.Relative;
            var parent=part.Mesh.GetParent() is Node3D node && node!=model ? RelativeTo(model,node) : Transform3D.Identity;
            part.Mesh.Transform=parent.AffineInverse()*target;
            if(IsCord(name)) part.Mesh.Visible=cordVisible;
        }
    }
}
