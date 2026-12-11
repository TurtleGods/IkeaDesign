using Godot;
using Homeform;
using System;
using System.Collections.Generic;
using System.Linq;

public partial class Main
{
    private sealed record ResizeTarget(string? ItemId,string? Surface,Vector3 Center,Vector3 Size,float Rotation,bool Wall);
    private sealed record ResizeDrag(ResizeTarget Target,int Axis,int Sign,Vector3 Direction,float Start,Vector3 ItemPosition);
    private ResizeDrag? _resizeDrag;
    private SceneInputSurface _sceneInput=null!;

    private ResizeTarget? SelectedResizeTarget()
    {
        if(_walkMode || _placingPerson || _placementItem!=null || _camera==null) return null;
        var item=_project.Items.FirstOrDefault(i=>i.Id==_selectedId);
        if(item!=null)
        {
            if(IsItemLocked(item)) return null;
            if(item.Kind is not ("floorzone" or "wall" or "windowwall" or "doorway" or "slidingdoor")) return null;
            bool wall=item.Kind!="floorzone";
            var center=new Vector3(item.X,item.Y+(wall ? item.Height/2 : .02f),item.Z);
            return new ResizeTarget(item.Id,null,center,new Vector3(item.Width,item.Height,item.Depth),item.Rotation,wall);
        }
        if(_project.StructuresLocked || _selectedRoomSurface==null || !_project.Room.UseDefaultShell) return null;
        var room=_project.Room;
        if(_selectedRoomSurface=="Floor" || _topView)
            return new ResizeTarget(null,"Floor",new Vector3(room.CenterX,.02f,room.CenterZ),new Vector3(room.Width,.08f,room.Depth),0,false);
        if(_selectedRoomSurface=="Back")
            return new ResizeTarget(null,"Back",new Vector3(room.CenterX,room.Height/2,room.CenterZ-room.Depth/2),new Vector3(room.Width,room.Height,.08f),0,true);
        return new ResizeTarget(null,"Left",new Vector3(room.CenterX-room.Width/2,room.Height/2,room.CenterZ),new Vector3(room.Depth,room.Height,.08f),-Mathf.Pi/2,true);
    }

    private static Vector3 ResizeDirection(ResizeTarget target,int axis)
    {
        var local=Vector3.Zero;
        local[axis]=1;
        return local.Rotated(Vector3.Up,target.Rotation);
    }

    private IReadOnlyList<ResizeHandleOverlay.Handle> ResizeHandles()
    {
        var handles=new List<ResizeHandleOverlay.Handle>();
        var target=SelectedResizeTarget();
        if(target==null || _camera.IsPositionBehind(target.Center)) return handles;
        foreach(int axis in new[]{0,target.Wall&&!_topView ? 1 : 2})
        foreach(int sign in new[]{-1,1})
        {
            // Generated shell walls meet the fixed ground plane; their top controls ceiling height.
            if(target.ItemId==null && target.Wall && axis==1 && sign<0) continue;
            var direction=ResizeDirection(target,axis)*sign;
            var edge=target.Center+direction*target.Size[axis]/2;
            if(_camera.IsPositionBehind(edge)) continue;
            var projected=_camera.UnprojectPosition(target.Center+direction*.5f)-_camera.UnprojectPosition(target.Center);
            if(projected.LengthSquared()<1) continue;
            projected=projected.Normalized();
            var screenEdge=_camera.UnprojectPosition(edge);
            handles.Add(new ResizeHandleOverlay.Handle(screenEdge+projected*30,projected,screenEdge,axis,sign));
        }
        return handles;
    }

    private bool ResizeParameter(Vector2 screen,Vector3 center,Vector3 axis,out float value)
    {
        var origin=_camera.ProjectRayOrigin(screen);
        var direction=_camera.ProjectRayNormal(screen);
        var delta=origin-center;
        float parallel=axis.Dot(direction);
        float divisor=1-parallel*parallel;
        value=0;
        if(divisor<.001f) return false;
        value=(axis.Dot(delta)-parallel*direction.Dot(delta))/divisor;
        return true;
    }

    private bool HandleResizeInput(InputEvent input)
    {
        if(input is InputEventMouseButton button && button.ButtonIndex==MouseButton.Left)
        {
            if(!button.Pressed && _resizeDrag!=null)
            {
                EndResize();
                return true;
            }
            if(button.Pressed && !_walkMode && !_placingPerson)
            {
                foreach(var handle in ResizeHandles().OrderBy(h=>h.Position.DistanceSquaredTo(button.Position)))
                {
                    if(handle.Position.DistanceTo(button.Position)>17) continue;
                    var target=SelectedResizeTarget()!;
                    var axis=ResizeDirection(target,handle.Axis);
                    if(!ResizeParameter(button.Position,target.Center,axis,out float start)) return false;
                    var item=_project.Items.FirstOrDefault(i=>i.Id==target.ItemId);
                    var position=item==null ? Vector3.Zero : new Vector3(item.X,item.Y,item.Z);
                    _resizeDrag=new ResizeDrag(target,handle.Axis,handle.Sign,axis,start,position);
                    _dragging=false;
                    _draggingRoomSurface=null;
                    BreakUndoMerge();
                    _viewportHost.GrabFocus();
                    return true;
                }
            }
        }
        if(input is InputEventMouseMotion motion)
        {
            if(_resizeDrag is { } drag)
            {
                if(ResizeParameter(motion.Position,drag.Target.Center,drag.Direction,out float current))
                    ApplyResize(drag,current-drag.Start);
                return true;
            }
            bool hover=ResizeHandles().Any(handle=>handle.Position.DistanceTo(motion.Position)<=17);
            _sceneInput.MouseDefaultCursorShape=hover ? CursorShape.Drag : CursorShape.Arrow;
            _sceneInput.TooltipText=hover ? "拖曳箭頭拉長或縮短，另一側保持固定" : "";
        }
        return false;
    }

    private void ApplyResize(ResizeDrag drag,float distance)
    {
        var target=drag.Target;
        var item=_project.Items.FirstOrDefault(i=>i.Id==target.ItemId);
        if(item!=null ? IsItemLocked(item) : _project.StructuresLocked) return;
        float minimum=drag.Axis==2 && target.Wall ? .04f : .10f;
        float maximum=drag.Axis==1 ? 8 : 20;
        if(item?.Kind is "windowwall" or "doorway" or "slidingdoor")
        {
            if(drag.Axis==0) minimum=Math.Max(.32f,item.OpeningWidth+.02f);
            if(drag.Axis==1) minimum=item.OpeningHeight+(item.Kind=="windowwall" ? item.SillHeight : 0)+.15f;
        }
        if(item==null)
        {
            minimum=drag.Axis==1 ? 1.8f : 1;
            maximum=drag.Axis==1 ? 8 : 30;
        }
        float length=Mathf.Clamp(target.Size[drag.Axis]+distance*drag.Sign,minimum,maximum);
        float change=length-target.Size[drag.Axis];
        var shift=drag.Direction*(change*drag.Sign/2);
        RunHistoryEdit("resize:"+(target.ItemId??target.Surface),()=>
        {
            if(item!=null)
            {
                var position=drag.ItemPosition+shift;
                if(drag.Axis==1) position.Y-=change/2;
                if(drag.Axis==0) item.Width=length;
                else if(drag.Axis==1) item.Height=length;
                else item.Depth=length;
                item.X=position.X;
                item.Y=position.Y;
                item.Z=position.Z;
                RebuildItems();
            }
            else
            {
                var room=_project.Room;
                var oldCenter=new Vector3(room.CenterX,0,room.CenterZ);
                if(drag.Axis==1) room.Height=length;
                else if(target.Surface=="Left") room.Depth=length;
                else if(drag.Axis==0) room.Width=length;
                else room.Depth=length;
                if(drag.Axis!=1)
                {
                    room.CenterX=target.Center.X+shift.X;
                    room.CenterZ=target.Center.Z+shift.Z;
                    if(target.Wall)
                    {
                        if(target.Surface=="Back") room.CenterZ+=room.Depth/2;
                        else room.CenterX+=room.Width/2;
                    }
                }
                _cameraOffset+=oldCenter-new Vector3(room.CenterX,0,room.CenterZ);
                RebuildRoom();
            }
            MarkDirty();
        });
        _status.Text=$"調整尺寸：{length:0.00} m";
    }

    private void EndResize()
    {
        _resizeDrag=null;
        BreakUndoMerge();
        _sceneInput.MouseDefaultCursorShape=CursorShape.Arrow;
        if(_selectedRoomSurface!=null) ShowRoomControls();
        ShowInspector();
        MarkDirty();
    }
}
