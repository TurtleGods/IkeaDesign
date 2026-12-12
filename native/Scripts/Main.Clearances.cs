using Godot;
using Homeform;
using System;
using System.Collections.Generic;
using System.Linq;

public partial class Main
{
    private sealed record ClearanceField(int Side,SpinBox Input,Label Empty);
    private readonly List<ClearanceField> _clearanceFields=new();
    private SpinBox? _clearancePositionX;
    private SpinBox? _clearancePositionZ;
    private static bool HasWallClearances(ItemData item) => item.Kind is not ("floorzone" or "person" or "light" or "lightstrip") && !IsHanging(item);

    private IReadOnlyList<WallClearanceOverlay.Guide> ClearanceGuides()
    {
        var guides=new List<WallClearanceOverlay.Guide>();
        if(_walkMode || _camera==null) return guides;
        var item=_placementItem ?? _project.Items.FirstOrDefault(i=>i.Id==_selectedId);
        if(item==null || !HasWallClearances(item) || (_placementPreview!=null && !_placementPreview.Visible)) return guides;
        float height=item.Y+(item.Kind=="ceilingpanel" ? 0 : item.Height/2);
        foreach(var gap in WallClearances.Measure(_project,item))
        {
            var from=new Vector3(gap.From.X,height,gap.From.Y); var to=new Vector3(gap.To.X,height,gap.To.Y);
            if(_camera.IsPositionBehind(from) || _camera.IsPositionBehind(to)) continue;
            string label=gap.Distance<0 ? $"重疊 {Math.Abs(gap.Distance)*100:0.#} cm" : $"{gap.Distance*100:0.#} cm";
            guides.Add(new(_camera.UnprojectPosition(from),_camera.UnprojectPosition(to),label,gap.Distance<0));
        }
        return guides;
    }

    private void ShowWallClearanceControls(ItemData item)
    {
        if(!HasWallClearances(item)) return;
        Section(_right,"距牆淨距","從物件外緣量到牆面，已計入牆厚。輸入 0 可貼齊；負值代表重疊。方向以平面圖為準，門窗按整段牆體計算。");
        var grid=new GridContainer { Columns=2,SizeFlagsHorizontal=SizeFlags.ExpandFill };
        grid.AddThemeConstantOverride("h_separation",8); grid.AddThemeConstantOverride("v_separation",8);
        _right.AddChild(grid);
        for(int side=0;side<4;side++)
        {
            int current=side;
            var field=new VBoxContainer { SizeFlagsHorizontal=SizeFlags.ExpandFill };
            field.AddChild(Text(WallClearances.SideNames[side],12,false,Ink2));
            var input=new SpinBox { MinValue=-3000,MaxValue=3000,Step=.1,CustomArrowStep=1,Suffix="cm",SelectAllOnFocus=true,
                CustomMinimumSize=new Vector2(0,32),SizeFlagsHorizontal=SizeFlags.ExpandFill };
            input.SetMeta("clearance_side",side);
            TrackHistoryControl(input); TrackHistoryControl(input.GetLineEdit());
            input.ValueChanged+=value=>SetWallClearance(item.Id,current,(float)value/100);
            field.AddChild(input);
            var empty=Text("無對應牆面",12,false,Muted); empty.CustomMinimumSize=new Vector2(0,32); field.AddChild(empty);
            grid.AddChild(field); _clearanceFields.Add(new(side,input,empty));
        }
        RefreshWallClearances();
    }

    private void RefreshWallClearances()
    {
        if(_clearanceFields.Count==0) return;
        var item=_project.Items.FirstOrDefault(i=>i.Id==_selectedId);
        if(item==null) return;
        var gaps=WallClearances.Measure(_project,item);
        foreach(var field in _clearanceFields)
        {
            var gap=gaps.FirstOrDefault(g=>g.Side==field.Side);
            field.Input.Visible=gap!=null; field.Empty.Visible=gap==null;
            field.Input.Editable=_placementItem==null;
            if(gap==null) continue;
            field.Input.TooltipText=$"量至「{gap.WallName}」的牆面（平面投影）";
            if(!field.Input.GetLineEdit().HasFocus()) field.Input.SetValueNoSignal(Math.Round(gap.Distance*100,1));
        }
        if(_clearancePositionX!=null && !_clearancePositionX.GetLineEdit().HasFocus()) _clearancePositionX.SetValueNoSignal(item.X);
        if(_clearancePositionZ!=null && !_clearancePositionZ.GetLineEdit().HasFocus()) _clearancePositionZ.SetValueNoSignal(item.Z);
    }

    private void SetWallClearance(string itemId,int side,float distance)
    {
        var item=_project.Items.FirstOrDefault(i=>i.Id==itemId);
        if(item==null || !float.IsFinite(distance) || _placementItem!=null) return;
        var gap=WallClearances.Measure(_project,item).FirstOrDefault(g=>g.Side==side);
        if(gap==null) return;
        var position=new Vector2(item.X,item.Z)+gap.Direction*(gap.Distance-distance);
        if(Math.Abs(position.X)>30 || Math.Abs(position.Y)>30) { _status.Text="距離超出可編輯範圍。"; return; }
        RunHistoryEdit($"wall-clearance:{itemId}:{side}",()=>UpdateItem(item,i=>{i.X=position.X;i.Z=position.Y;}));
        RefreshWallClearances();
    }
}
