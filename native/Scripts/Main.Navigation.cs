using Godot;
using Homeform;
using System;
using System.Collections.Generic;
using System.Linq;

public partial class Main
{
    private bool _panning;
    private Vector3 _cameraOffset;
    private float _planSize;
    private bool _placingPerson;
    private bool _walkAfterPlacement;
    private bool _walkMode;
    private string? _activePersonId;
    private float _walkYaw;
    private float _walkPitch=-.05f;
    private readonly HashSet<Key> _movementKeys=new();
    private readonly Queue<Vector2> _walkPath=new();
    private WalkNavigation? _walkNavigation;
    private Button _walkButton=null!;
    private Label _navigationHint=null!;

    private ItemData? ActivePerson => _project.Items.FirstOrDefault(i=>i.Id==_activePersonId && i.Kind=="person");

    public override void _ExitTree()
    {
        _aiCancellation?.Cancel();
        InvalidateWalkNavigation();
    }

    private void InvalidateWalkNavigation()
    {
        _walkNavigation?.Dispose();
        _walkNavigation=null;
    }

    private WalkNavigation Navigation(float height=1.70f,float radius=.224f)
        => _walkNavigation ??= new WalkNavigation(_project,radius,height);

    private void UpdateNavigationHint()
    {
        _walkButton.Text=_walkMode ? "結束漫遊" : "漫遊";
        UpdateViewButtons();
        _navigationHint.Text=_placementItem!=null ? "移動滑鼠預覽位置 · 左鍵放置 · 右鍵／Esc 取消"
            : _placingPerson ? "點一下空的地板放置 170 cm 人物 · Esc 取消"
            : _walkMode ? "WASD／方向鍵行走 · X 坐下／起身 · 點地板移動 · 右鍵拖曳轉動視角 · Esc 結束"
            : "左鍵拖曳物件 · 中鍵拖曳平移 · 右鍵拖曳環繞 · 滾輪縮放";
    }

    private void ResetNavigation()
    {
        CancelItemPlacement();
        _walkMode=false;
        _placingPerson=false;
        _walkAfterPlacement=false;
        _activePersonId=null;
        _panning=false;
        _dragging=false;
        _resizeDrag=null;
        _orbiting=false;
        _cameraOffset=Vector3.Zero;
        _planSize=0;
        _movementKeys.Clear();
        _walkPath.Clear();
        InvalidateWalkNavigation();
        UpdateNavigationHint();
    }

    private void BeginPlacePerson(bool enterAfterPlacement=false)
    {
        if(_walkMode) ExitWalk();
        SetView(true);
        BeginItemPlacement(new ItemData { Kind="person",Name="人物 170 cm",Width=.56f,Depth=.32f,Height=1.70f,Color="#161c24" },enterAfterPlacement);
        UpdateNavigationHint();
    }

    private void ToggleWalk()
    {
        if(_walkMode){ExitWalk();return;}
        var person=_project.Items.FirstOrDefault(i=>i.Id==_selectedId && i.Kind=="person")
            ?? _project.Items.FirstOrDefault(i=>i.Kind=="person");
        if(person==null){BeginPlacePerson(true);return;}
        EnterWalk(person);
    }

    private void EnterWalk(ItemData person)
    {
        CancelItemPlacement();
        if(!string.IsNullOrEmpty(person.SeatId)) { StandUp(person,false); RebuildItems(); }
        InvalidateWalkNavigation();
        if(!Navigation(person.Height,Math.Max(.12f,person.Width*.4f)).CanStand(new Vector2(person.X,person.Z)))
        {
            _status.Text="請先把人物移到空的地板上。";
            return;
        }
        SetView(false);
        person.Y = Navigation(person.Height, Math.Max(.12f, person.Width * .4f)).SurfaceHeight(new Vector2(person.X, person.Z));
        _activePersonId=person.Id;
        _selectedId=person.Id;
        _walkYaw=person.Rotation+Mathf.Pi;
        _walkPitch=-.05f;
        _walkMode=true;
        _placingPerson=false;
        _walkPath.Clear();
        _movementKeys.Clear();
        _dragging=false;
        RebuildRoom();
        RebuildItems();
        UpdateCamera();
        _viewportHost.GrabFocus();
        ShowInspector();
        UpdateNavigationHint();
    }

    private void ExitWalk()
    {
        BreakUndoMerge();
        _walkMode=false;
        _walkPath.Clear();
        _movementKeys.Clear();
        _orbiting=false;
        _panning=false;
        RebuildRoom();
        RebuildItems();
        UpdateCamera();
        ShowInspector();
        UpdateNavigationHint();
    }

    private bool HandleNavigationKey(InputEvent input)
    {
        if(input is not InputEventKey key || _fileDialog.Visible) return false;
        var code=key.PhysicalKeycode!=Key.None ? key.PhysicalKeycode : key.Keycode;
        if(code==Key.Escape && key.Pressed && (_walkMode || _placingPerson))
        {
            _placingPerson=false;
            if(_walkMode) ExitWalk();
            UpdateNavigationHint();
            return true;
        }
        if(code==Key.X && key.Pressed && !key.Echo && !key.CtrlPressed && !key.AltPressed
            && _walkMode && _viewportHost.HasFocus() && ActivePerson is { } sitter)
        {
            _walkPath.Clear();
            _movementKeys.Clear();
            if(SeatOf(sitter) == null) SitOnNearestSeat(sitter);
            else StandUp(sitter);
            UpdateNavigationHint();
            return true;
        }
        if(code is not (Key.W or Key.A or Key.S or Key.D or Key.Up or Key.Down or Key.Left or Key.Right)) return false;
        if(!key.Pressed)
        {
            _movementKeys.Remove(code);
            if(_movementKeys.Count==0) BreakUndoMerge();
        }
        if(!_walkMode || !_viewportHost.HasFocus()) return false;
        if(ActivePerson is { } seatedPerson && SeatOf(seatedPerson) != null) return true;
        if(key.Pressed)
        {
            if(_movementKeys.Count==0) BreakUndoMerge();
            _movementKeys.Add(code);
        }
        return true;
    }

    private bool HandleNavigationPointer(InputEvent input)
    {
        if(input is InputEventMouseButton button)
        {
            if(button.Pressed) _viewportHost.GrabFocus();
            if(button.ButtonIndex==MouseButton.Middle)
            {
                BreakUndoMerge();
                _panning=button.Pressed;
                _lastMouse=button.Position;
                return true;
            }
            if(button.ButtonIndex==MouseButton.Left && button.Pressed && _placingPerson)
            {
                PlacePersonAt(button.Position,_walkAfterPlacement);
                return true;
            }
            if(_walkMode)
            {
                if(button.ButtonIndex==MouseButton.Right){_orbiting=button.Pressed;_lastMouse=button.Position;return true;}
                if(button.ButtonIndex==MouseButton.Left && button.Pressed && ActivePerson is { } person)
                {
                    BreakUndoMerge();
                    _walkPath.Clear();
                    if(FloorPoint(button.Position,out var position))
                    {
                        foreach(var point in Navigation(person.Height,Math.Max(.12f,person.Width*.4f)).FindPath(new Vector2(person.X,person.Z),new Vector2(position.X,position.Z)))
                            _walkPath.Enqueue(point);
                    }
                    if(_walkPath.Count==0) _status.Text="沒有可以走到那裡的路線。";
                }
                return true;
            }
        }
        if(input is InputEventMouseMotion motion)
        {
            var delta=motion.Position-_lastMouse;
            if(_panning)
            {
                if(_walkMode)
                {
                    var translation=new Vector2(-Mathf.Cos(_walkYaw)*delta.X-Mathf.Sin(_walkYaw)*delta.Y,
                        Mathf.Sin(_walkYaw)*delta.X-Mathf.Cos(_walkYaw)*delta.Y)*.006f;
                    _walkPath.Clear();
                    MovePerson(translation);
                }
                else if(FloorPoint(_lastMouse,out var before) && FloorPoint(motion.Position,out var after))
                {
                    _cameraOffset+=before-after;
                    UpdateCamera();
                }
                _lastMouse=motion.Position;
                return true;
            }
            if(_walkMode && _orbiting)
            {
                _walkYaw-=delta.X*.006f;
                _walkPitch=Mathf.Clamp(_walkPitch-delta.Y*.006f,-1.2f,1.2f);
                _lastMouse=motion.Position;
                UpdateCamera();
                return true;
            }
        }
        return false;
    }

    private bool CanPlacePersonAt(Vector2 screen)
        => !_walkMode && FloorPoint(screen,out var point) && Navigation().CanStand(new Vector2(point.X,point.Z));

    private void PlacePersonAt(Vector2 screen,bool enterAfterPlacement)
    {
        if(_placementItem?.Kind=="person") { ConfirmItemPlacement(screen); return; }
        if(!CanPlacePersonAt(screen) || !FloorPoint(screen,out var position))
        { _status.Text="請為人物選擇空的地板位置。";return; }
        var person=new ItemData { Kind="person",Name="人物 170 cm",X=position.X,Z=position.Z,Width=.56f,Depth=.32f,Height=1.70f,Color="#161c24" };
        person.Y = Navigation().SurfaceHeight(new Vector2(person.X, person.Z));
        _project.Items.Add(person);
        _selectedId=person.Id;
        _placingPerson=false;
        RebuildItems(); ShowObjects(); MarkDirty(); UpdateNavigationHint();
        if(enterAfterPlacement) EnterWalk(person);
    }

    public override void _PhysicsProcess(double delta)
    {
        if(!_walkMode || ActivePerson is not { } person || !_viewportHost.HasFocus() || SeatOf(person) != null) return;
        float Side(Key first,Key second) => _movementKeys.Contains(first) || _movementKeys.Contains(second) ? 1 : 0;
        var input=new Vector2(Side(Key.D,Key.Right)-Side(Key.A,Key.Left),Side(Key.W,Key.Up)-Side(Key.S,Key.Down));
        float step=1.4f*(float)Math.Min(delta,.1);
        if(input.LengthSquared()>0)
        {
            _walkPath.Clear();
            input=input.Normalized();
            MovePerson(new Vector2(Mathf.Cos(_walkYaw)*input.X-Mathf.Sin(_walkYaw)*input.Y,
                -Mathf.Sin(_walkYaw)*input.X-Mathf.Cos(_walkYaw)*input.Y)*step);
        }
        else if(_walkPath.Count>0)
        {
            var position=new Vector2(person.X,person.Z);
            while(_walkPath.Count>0 && position.DistanceTo(_walkPath.Peek())<.005f)
                _walkPath.Dequeue();
            if(_walkPath.Count==0){BreakUndoMerge();return;}
            var target=_walkPath.Peek();
            var movement=(target-position).LimitLength(step);
            if(!MovePerson(movement))
            {
                _walkPath.Clear();
                return;
            }
            if(new Vector2(person.X,person.Z).DistanceTo(target)<.005f)
            {
                _walkPath.Dequeue();
                if(_walkPath.Count==0) BreakUndoMerge();
            }
        }
    }

    private bool MovePerson(Vector2 delta)
    {
        if(ActivePerson is not { } person) return false;
        var navigation=Navigation(person.Height,Math.Max(.12f,person.Width*.4f));
        var origin=new Vector2(person.X,person.Z);
        var target=origin+delta;
        if(!navigation.CanTravel(origin,target))
        {
            target=origin+new Vector2(delta.X,0);
            if(!navigation.CanTravel(origin,target)) target=origin+new Vector2(0,delta.Y);
            if(!navigation.CanTravel(origin,target)) return false;
        }
        if(origin.DistanceSquaredTo(target)<.0000001f) return false;
        person.X=target.X;
        person.Z=target.Y;
        person.Y=navigation.SurfaceHeight(target);
        person.Rotation=_walkYaw+Mathf.Pi;
        var node=_itemNodes[person.Id];
        node.Position=new Vector3(person.X,person.Y,person.Z);
        node.Rotation=new Vector3(0,person.Rotation,0);
        UpdateCamera();
        MarkDirty();
        return true;
    }
}
