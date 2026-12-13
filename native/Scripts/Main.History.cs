using Godot;
using Homeform;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

public partial class Main
{
    private const int UndoLimit=100;
    private sealed record ProjectSnapshot(string Json,string? SelectedId,string? RoomSurface);
    private readonly List<ProjectSnapshot> _undoSteps=new();
    private string? _historyState;
    private string? _historySelection;
    private string? _historyRoomSurface;
    private string? _savedHistoryState;
    // The project as it was started, created or opened. Restarting loses nothing while it still looks like this.
    private string? _pristineState;

    private bool HasUnsavedChanges()
    {
        string state=JsonSerializer.Serialize(_project);
        return state!=_savedHistoryState && state!=_pristineState;
    }
    private string? _lastMergeGroup;
    private string? _changeGroup;
    private bool _restoringHistory;
    private Button _undoButton=null!;
    private string _leftSection="room";

    private void ResetHistory(bool saved=false)
    {
        _undoSteps.Clear();
        _historyState=JsonSerializer.Serialize(_project);
        _historySelection=_selectedId;
        _historyRoomSurface=_selectedRoomSurface;
        _savedHistoryState=saved ? _historyState : null;
        _pristineState=_historyState;
        BreakUndoMerge();
        UpdateUndoButton();
    }

    private void BreakUndoMerge() => _lastMergeGroup=null;

    private void UpdateUndoButton()
    {
        if(_undoButton==null) return;
        _undoButton.Disabled=_undoSteps.Count==0;
        _undoButton.TooltipText=$"復原上一個變更（Ctrl+Z）· {_undoSteps.Count} / {UndoLimit} 步";
    }

    private void RecordHistory()
    {
        if(_restoringHistory) return;
        var state=JsonSerializer.Serialize(_project);
        if(_historyState==null)
        {
            _historyState=state;
            _historySelection=_selectedId;
            _historyRoomSurface=_selectedRoomSurface;
            return;
        }
        if(state==_historyState) return;
        var group=_changeGroup;
        if(group==null && _dragging) group="drag:"+_selectedId;
        if(group==null && _draggingRoomSurface!=null) group="room-drag:"+_draggingRoomSurface;
        if(group==null && _walkMode) group="walk:"+_activePersonId;
        bool merge=group!=null && group==_lastMergeGroup && _undoSteps.Count>0;
        if(!merge)
        {
            _undoSteps.Add(new ProjectSnapshot(_historyState,_historySelection,_historyRoomSurface));
            if(_undoSteps.Count>UndoLimit) _undoSteps.RemoveAt(0);
        }
        else if(_undoSteps[^1].Json==state)
        {
            _undoSteps.RemoveAt(_undoSteps.Count-1);
            group=null;
        }
        _historyState=state;
        _historySelection=_selectedId;
        _historyRoomSurface=_selectedRoomSurface;
        _lastMergeGroup=group;
        UpdateUndoButton();
    }

    private void RunHistoryEdit(string group,Action change)
    {
        var previous=_changeGroup;
        _changeGroup=group;
        try { change(); }
        finally { _changeGroup=previous; }
    }

    private void TrackHistoryControl(Control control)
    {
        control.FocusEntered+=BreakUndoMerge;
        control.FocusExited+=BreakUndoMerge;
        control.GuiInput+=input=>
        {
            if(input is InputEventMouseButton button && button.ButtonIndex==MouseButton.Left)
                BreakUndoMerge();
            if(input is InputEventKey key && !key.Pressed) BreakUndoMerge();
        };
    }

    private bool HandleUndoKey(InputEvent input)
    {
        if(input is not InputEventKey key || !key.Pressed || !key.CtrlPressed || key.ShiftPressed || _fileDialog.Visible)
            return false;
        if(key.Keycode!=Key.Z && key.PhysicalKeycode!=Key.Z) return false;
        Undo();
        return true;
    }

    private void Undo()
    {
        if(_placementItem!=null) { CancelItemPlacement(); return; }
        if(_undoSteps.Count==0)
        {
            _status.Text="沒有可復原的動作";
            return;
        }
        var snapshot=_undoSteps[^1];
        var restored=JsonSerializer.Deserialize<HomeProject>(snapshot.Json)
            ?? throw new InvalidOperationException("無法還原專案歷程。");
        _undoSteps.RemoveAt(_undoSteps.Count-1);
        _restoringHistory=true;
        try
        {
            _dragging=false;
            _resizeDrag=null;
            _draggingRoomSurface=null;
            _orbiting=false;
            _panning=false;
            _placingPerson=false;
            _walkPath.Clear();
            _movementKeys.Clear();
            _cameraOffset+=new Vector3(_project.Room.CenterX-restored.Room.CenterX,0,_project.Room.CenterZ-restored.Room.CenterZ);
            _project=restored;
            RestoreLightingState();
            _selectedId=restored.Items.Any(i=>i.Id==snapshot.SelectedId) ? snapshot.SelectedId : null;
            _selectedRoomSurface=restored.Room.UseDefaultShell ? snapshot.RoomSurface : null;
            if(ActivePerson==null) _walkMode=false;
            _projectName.Text=_project.Name;
            RebuildRoom();
            RebuildItems();
            switch(_leftSection)
            {
                case "objects": ShowObjects(); break;
                case "import": ShowImport(); ShowInspector(); break;
                case "lights": ShowLightSwitches(); ShowInspector(); break;
                default: ShowRoomControls(); break;
            }
            UpdateCamera();
            UpdateNavigationHint();
            _historyState=snapshot.Json;
            _historySelection=_selectedId;
            _historyRoomSurface=_selectedRoomSurface;
            _status.Text=_historyState==_savedHistoryState ? "已儲存" : "尚未儲存";
        }
        finally
        {
            _restoringHistory=false;
            BreakUndoMerge();
            UpdateUndoButton();
        }
    }
}
