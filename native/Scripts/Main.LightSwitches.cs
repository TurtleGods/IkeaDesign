using Godot;
using Homeform;
using System;
using System.Collections.Generic;
using System.Linq;

public partial class Main
{
    private CheckBox _roomLightsToggle=null!;
    private CheckButton? _masterLightSwitch;
    private CheckButton? _lightsOnlySwitch;
    private CheckButton? _inspectorLightSwitch;
    private Label? _stripSummary;
    private WorldEnvironment _lightingEnvironment=null!;
    private DirectionalLight3D _editorSun=null!;
    private readonly Dictionary<string,CheckButton> _fixtureSwitchButtons=new();
    private static bool IsLightFixture(ItemData item) => item.Kind is "light" or "lightstrip" || item.Kind=="model" && item.EmitsLight;
    private static string SwitchName(ItemData item) => string.IsNullOrWhiteSpace(item.LightSwitchName) ? item.Name : item.LightSwitchName;
    private bool FixtureShadows(ItemData item) => _project.LightsOnly || item.CastShadows;

    private void ConfigureFixtureShadows(Light3D light,ItemData item)
    {
        light.ShadowEnabled=FixtureShadows(item);
        light.ShadowBias=.05f;
        light.ShadowNormalBias=.5f;
    }

    private void FixtureShadowControl(ItemData item)
    {
        var shadows=new CheckBox { Text="牆面遮光／投射陰影",ButtonPressed=FixtureShadows(item),Disabled=_project.LightsOnly,
            TooltipText=_project.LightsOnly ? "僅燈光照明模式固定啟用遮光，避免光穿過實牆。" : "使用陰影判斷牆壁與家具是否擋住光線。" };
        shadows.Toggled+=value=>UpdateItem(item,i=>i.CastShadows=value);
        _right.AddChild(shadows);
    }

    private void StripLightingControls(ItemData item)
    {
        var specifications=Row(_right);
        var density=Number(specifications,"燈珠密度",item.StripLedsPerMeter,1,1000,1,
            value=>UpdateItem(item,i=>i.StripLedsPerMeter=(int)Math.Round(value)),"顆/m");
        density.Step=1; density.SetMeta("strip_setting","density");
        var flux=Number(specifications,"每公尺流明",item.StripLumensPerMeter,0,10000,50,
            value=>UpdateItem(item,i=>i.StripLumensPerMeter=(float)value),"lm/m");
        flux.SetMeta("strip_setting","flux");
        var dimmer=Number(_right,"調光",item.StripDimmer*100,0,100,1,
            value=>UpdateItem(item,i=>i.StripDimmer=(float)value/100),"%");
        dimmer.SetMeta("strip_setting","dimmer");
        _stripSummary=Note(""); _right.AddChild(_stripSummary);
        _right.AddChild(Note("總燈珠數依長度與密度計算；總流明＝長度 × 每公尺流明 × 調光。出光方向朝下，旋轉可調整平面方向。"));
        RefreshLightSwitches();
    }

    private void SetLightEnabled(ItemData item,bool enabled)
    {
        BreakUndoMerge();
        RunHistoryEdit("light-switch:"+item.Id,()=>UpdateItem(item,i=>i.LightEnabled=enabled));
        RefreshLightSwitches();
    }

    private void SetRoomLightsEnabled(bool enabled)
    {
        BreakUndoMerge();
        RunHistoryEdit("room-lights",()=>
        {
            _roomLightsEnabled=enabled; _project.RoomLightsEnabled=enabled;
            _roomLightsToggle.SetPressedNoSignal(enabled);
            RebuildItems(); MarkDirty();
        });
        RefreshLightSwitches();
    }

    private void SetLightsOnly(bool enabled)
    {
        BreakUndoMerge();
        RunHistoryEdit("lighting-mode",()=>
        {
            _project.LightsOnly=enabled;
            if(enabled) { _roomLightsEnabled=true; _project.RoomLightsEnabled=true; _roomLightsToggle.SetPressedNoSignal(true); }
            ApplyLightingEnvironment(); RebuildRoom(); RebuildItems(); ShowInspector(); MarkDirty();
        });
        RefreshLightSwitches();
    }

    private void RestoreLightingState()
    {
        _roomLightsEnabled=_project.RoomLightsEnabled;
        _roomLightsToggle.SetPressedNoSignal(_roomLightsEnabled);
        ApplyLightingEnvironment();
    }

    private void ApplyLightingEnvironment()
    {
        if(_lightingEnvironment==null || _editorSun==null) return;
        var environment=_lightingEnvironment.Environment;
        environment.AmbientLightEnergy=_project.LightsOnly ? 0 : .78f;
        environment.BackgroundColor=new Color(_project.LightsOnly ? "#080a0d" : "#e9e6df");
        _editorSun.Visible=!_project.LightsOnly;
        environment.SdfgiEnabled=RealBounceActive;
        if(!RealBounceActive) return;
        // Real-time global illumination: light bounces off walls, ceilings and furniture.
        // The flat fill is lowered so the bounced light is what shapes the room.
        environment.AmbientLightEnergy=_project.LightsOnly ? 0 : .45f;
        environment.SdfgiUseOcclusion=true;
        environment.SdfgiReadSkyLight=false;
        environment.SdfgiMinCellSize=.1f;
        environment.SdfgiBounceFeedback=.5f;
    }

    private void ShowLightSwitches()
    {
        SetLeftSection("lights");
        Section(_left,"燈源開關","分別控制每盞燈；開關名稱與狀態會隨房間儲存。");
        var mode=Card(_left,true);
        _masterLightSwitch=new CheckButton { Text="室內燈光總開關",ButtonPressed=_roomLightsEnabled };
        _masterLightSwitch.Toggled+=SetRoomLightsEnabled; mode.AddChild(_masterLightSwitch);
        _lightsOnlySwitch=new CheckButton { Text="僅燈光照明",ButtonPressed=_project.LightsOnly };
        _lightsOnlySwitch.Toggled+=SetLightsOnly; mode.AddChild(_lightsOnlySwitch);
        mode.AddChild(Note("啟用後關閉環境補光與編輯日光，並固定開啟牆面遮光。光可通過真正的門窗開口；不模擬完整的牆面反射光。"));
        var fixtures=_project.Items.Where(IsLightFixture).ToArray();
        if(fixtures.Length==0) Card(_left).AddChild(Note("尚無燈具。請先在「物件 → 燈光」放置吸頂燈、燈條或匯入燈飾。"));
        foreach(var item in fixtures)
        {
            var card=Card(_left,true);
            card.AddChild(Caption(item.Name));
            var name=new LineEdit { Text=SwitchName(item),PlaceholderText="開關名稱",MaxLength=80,SelectAllOnFocus=true };
            name.SetMeta("switch_name_for",item.Id); TrackHistoryControl(name);
            name.TextChanged+=value=>RunHistoryEdit("switch-name:"+item.Id,()=>{item.LightSwitchName=value;MarkDirty();});
            Field(card,"開關名稱",name);
            var toggle=new CheckButton { Text=item.LightEnabled ? "開啟" : "關閉",ButtonPressed=item.LightEnabled };
            toggle.SetMeta("light_switch_for",item.Id);
            toggle.Toggled+=enabled=>SetLightEnabled(item,enabled); card.AddChild(toggle);
            _fixtureSwitchButtons[item.Id]=toggle;
            card.AddChild(Wide(Action("選取燈具",()=>SelectItem(item.Id),"GhostButton","light")));
        }
    }

    private void RefreshLightSwitches()
    {
        if(_roomLightsToggle!=null) _roomLightsToggle.TooltipText=_project.LightsOnly ? "僅燈光照明模式：關閉總開關後，室內沒有環境補光。" : "開關室內燈具；目前仍有柔和的編輯光源。";
        _masterLightSwitch?.SetPressedNoSignal(_roomLightsEnabled);
        _lightsOnlySwitch?.SetPressedNoSignal(_project.LightsOnly);
        if(_inspectorLightSwitch!=null && _project.Items.FirstOrDefault(item=>item.Id==_selectedId) is { } selected)
            _inspectorLightSwitch.SetPressedNoSignal(selected.LightEnabled);
        if(_stripSummary!=null && _project.Items.FirstOrDefault(item=>item.Id==_selectedId && item.Kind=="lightstrip") is { } strip)
            _stripSummary.Text=$"長度 {strip.Width:0.##} m · 總燈珠 {strip.StripLedCount} 顆\n總亮度 {strip.StripTotalLumens:0.#} lm";
        foreach(var item in _project.Items.Where(IsLightFixture))
            if(_fixtureSwitchButtons.TryGetValue(item.Id,out var toggle))
            { toggle.SetPressedNoSignal(item.LightEnabled); toggle.Text=item.LightEnabled ? "開啟" : "關閉"; }
    }

    private void BuildLightStrip(Node3D root,ItemData item)
    {
        float w=item.Width,h=item.Height,d=item.Depth;
        bool on=_roomLightsEnabled && item.LightEnabled;
        var tint=LightTemperature.ColorFor(LightTemperature.Resolve(item));
        Box(root,new Vector3(w,h,d),new Vector3(0,h/2,0),"#d5d9d8");
        var diffuser=Box(root,new Vector3(Math.Max(.01f,w-.012f),Math.Max(.002f,h*.18f),d*.8f),new Vector3(0,h*.09f,0),"#f2f2e9");
        diffuser.Name="LEDStripDiffuser";
        diffuser.MaterialOverride=new StandardMaterial3D { AlbedoColor=Colors.White,EmissionEnabled=on,Emission=tint,
            EmissionEnergyMultiplier=Math.Min(item.StripLumensPerMeter*item.StripDimmer/LumensPerEnergy,2.5f),Roughness=.65f };
        // Fixture specification and renderer samples are deliberately independent.
        // Downward 120-degree samples replace the previous omnidirectional sources.
        int count=Math.Min(item.StripLedCount,Math.Clamp((int)Math.Ceiling(w/.25f),1,16));
        for(int index=0;index<count;index++)
        {
            var sample=new SpotLight3D { Name="StripLight"+index,
                Position=new Vector3(w*((index+.5f)/count-.5f),-.012f,0),RotationDegrees=new Vector3(-90,0,0),
                LightColor=tint,LightEnergy=item.StripTotalLumens/LumensPerEnergy/count,
                SpotRange=item.LightRange,SpotAngle=60,SpotAngleAttenuation=.2f,Visible=on };
            ConfigureFixtureShadows(sample,item); root.AddChild(sample);
        }
    }
}
