using Godot;
using Homeform;
using System;
using System.IO;
using System.Linq;

public partial class Main
{
    private AcceptDialog? _graphicsWindow;
    private ConfirmationDialog? _graphicsTrialDialog;
    private Label? _graphicsNotice;
    private CheckBox? _graphicsStandard, _graphicsHigh;
    private string _graphicsDirectory = ProjectSettings.GlobalizePath("user://");
    private Action<string[]> _restartProcess = _ => { };

    private static bool HighQualityActive => RenderingServer.GetCurrentRenderingMethod() == GraphicsQuality.HighMethod;

    private void InitializeGraphics()
    {
        _restartProcess = arguments => { OS.SetRestartOnExit(true, arguments); GetTree().Quit(); };
        // Tests and export smoke launches have no picture for anyone to judge.
        if (DisplayServer.GetName() == "headless") return;
        bool trial = OS.GetCmdlineUserArgs().Contains(GraphicsQuality.TrialArgument);
        switch (GraphicsQuality.Startup(_graphicsDirectory, RenderingServer.GetCurrentRenderingMethod(), trial))
        {
            case GraphicsStartup.ConfirmTrial: CallDeferred(nameof(ShowGraphicsTrial)); break;
            case GraphicsStartup.TrialIncomplete: _status.Text = "上次高畫質啟動未完成確認，已維持標準畫質。"; break;
            case GraphicsStartup.TrialUnsupported: _status.Text = "此電腦無法啟動高畫質，已維持標準畫質。"; break;
            case GraphicsStartup.HighUnavailable: _status.Text = "已選擇高畫質，但這次以標準畫質啟動。可在「畫質」重新套用。"; break;
        }
    }

    private void ShowGraphicsSettings()
    {
        if (_graphicsWindow == null)
        {
            _graphicsWindow = new AcceptDialog { Title = "畫質", DialogHideOnOk = false };
            _graphicsWindow.GetOkButton().Text = "套用並重新啟動";
            _graphicsWindow.AddButton("儲存專案", false, "save");
            _graphicsWindow.AddCancelButton("關閉");
            _graphicsWindow.CustomAction += action => { if (action == "save") SaveProjectWithDialog(); };
            _graphicsWindow.Confirmed += ApplyGraphicsQuality;
            var column = new VBoxContainer(); column.AddThemeConstantOverride("separation", 10);
            Label Wrapped(Label label)
            {
                label.AutowrapMode = TextServer.AutowrapMode.WordSmart; label.CustomMinimumSize = new Vector2(470, 0);
                return label;
            }
            column.AddChild(Wrapped(Note("顯示卡：" + RenderingServer.GetVideoAdapterName()
                + "\n目前使用：" + (HighQualityActive ? "高畫質" : "標準"))));
            var group = new ButtonGroup();
            CheckBox Option(string title, string description)
            {
                var card = Card(column, true);
                var option = new CheckBox { Text = title, ButtonGroup = group };
                card.AddChild(option);
                card.AddChild(Wrapped(Note(description)));
                return option;
            }
            _graphicsStandard = Option("標準", "所有電腦都能使用。燈光照到牆面、天花板或地板後，以補光模擬反彈回房間的間接照明。");
            _graphicsHigh = Option("高畫質", "使用進階渲染器，即時計算光線在牆面、天花板與家具之間的反彈。需要效能較高的顯示卡；"
                + "內建顯示卡可能出現畫面錯誤。向上打光的燈具需開啟「顯示天花板」才有反彈面。同一個專案在兩種畫質下的明暗會不同。");
            _graphicsNotice = Wrapped(Note("變更畫質需要重新啟動。切換到高畫質後會先請你確認畫面是否正常，確認後才會保留設定。"));
            column.AddChild(_graphicsNotice);
            _graphicsWindow.AddChild(column); AddChild(_graphicsWindow);
        }
        (HighQualityActive ? _graphicsHigh! : _graphicsStandard!).ButtonPressed = true;
        _graphicsWindow.PopupCentered(new Vector2I(520, 0));
    }

    private void ApplyGraphicsQuality()
    {
        bool high = _graphicsHigh!.ButtonPressed;
        if (high == HighQualityActive) { _graphicsNotice!.Text = "目前已經是這個畫質。"; return; }
        if (_historyState != _savedHistoryState)
        {
            _graphicsNotice!.Text = "目前專案尚未儲存。請按「儲存專案」，完成後再按「套用並重新啟動」。";
            return;
        }
        if (high) GraphicsQuality.BeginTrial(_graphicsDirectory); else GraphicsQuality.UseStandard(_graphicsDirectory);
        RestartWithRenderer(high ? GraphicsQuality.HighMethod : GraphicsQuality.StandardMethod, high);
    }

    private void RestartWithRenderer(string method, bool trial)
        => _restartProcess(GraphicsQuality.RestartArguments(OS.HasFeature("editor") ? ProjectSettings.GlobalizePath("res://") : null,
            method, _projectPath, trial));

    private void ShowGraphicsTrial()
    {
        int failures = 0;
        try { failures = GraphicsQuality.ShaderFailures(File.ReadAllText(ProjectSettings.GlobalizePath("user://logs/godot.log"))); }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException) { }
        _graphicsTrialDialog = new ConfirmationDialog { Title = "高畫質畫面正常嗎？", DialogAutowrap = true, Exclusive = false };
        _graphicsTrialDialog.GetOkButton().Text = "保留高畫質";
        _graphicsTrialDialog.GetCancelButton().Text = "改回標準";
        _graphicsTrialDialog.DialogText = "目前以高畫質啟動（" + RenderingServer.GetVideoAdapterName() + "）。\n"
            + "請切到 3D 檢視，確認畫面沒有破圖、閃爍或異常變暗，再決定是否保留。\n"
            + (failures > 0 ? $"偵測到 {failures} 個著色器無法在這張顯示卡上編譯，畫面可能不正確，建議改回標準。\n" : "")
            + "若未回答就關閉程式，下次會以標準畫質啟動。";
        _graphicsTrialDialog.Confirmed += () => { GraphicsQuality.KeepHigh(_graphicsDirectory); _status.Text = "已保留高畫質。"; };
        _graphicsTrialDialog.Canceled += () =>
        {
            GraphicsQuality.UseStandard(_graphicsDirectory);
            RestartWithRenderer(GraphicsQuality.StandardMethod, false);
        };
        AddChild(_graphicsTrialDialog);
        _graphicsTrialDialog.PopupCentered(new Vector2I(500, 0));
    }
}
