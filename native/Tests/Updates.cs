using Godot;
using Homeform;
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Threading.Tasks;

public partial class Updates : Node
{
    public override async void _Ready()
    {
        try
        {
            var app = GD.Load<PackedScene>("res://Main.tscn").Instantiate<Main>();
            AddChild(app);
            if (ProjectSettings.GetSetting("application/config/version").AsString() != ReleaseUpdates.CurrentVersion)
                throw new Exception("Application and updater versions differ");
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            var type = typeof(Main);
            object? Invoke(string name) => type.GetMethod(name, BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(app,null);
            var installed = (Dictionary<string,string>)Invoke("InstalledUpdateVersions")!;
            if (!installed.ContainsKey("materials:homeform-surfaces")) throw new Exception("Bundled material version missing");
            Invoke("EnsureUpdatesWindow");
            var window = (Window)type.GetField("_updatesWindow",BindingFlags.NonPublic|BindingFlags.Instance)!.GetValue(app)!;
            if (window.Title != "Homeform 更新") throw new Exception("Update window missing");
            type.GetField("_stagedUpdate",BindingFlags.NonPublic|BindingFlags.Instance)!.SetValue(app,
                new StagedApplication("unused","unused",Array.Empty<string>(),"unused",false));
            // A project nobody has touched needs no save before the restart.
            if ((bool)Invoke("HasUnsavedChanges")!) throw new Exception("An untouched project must not ask to be saved");
            Invoke("ShowUpdateRestart");
            var dialog=(ConfirmationDialog)type.GetField("_restartUpdateDialog",BindingFlags.NonPublic|BindingFlags.Instance)!.GetValue(app)!;
            if (dialog.DialogText.Contains("請先儲存")) throw new Exception("An untouched project was told to save first");
            type.GetMethod("AddItem",BindingFlags.NonPublic|BindingFlags.Instance)!.Invoke(app,new object[]{"table","桌子"});
            if (!(bool)Invoke("HasUnsavedChanges")!) throw new Exception("An edit must count as unsaved work");
            Invoke("ShowUpdateRestart");
            if (!dialog.DialogText.Contains("請先儲存")) throw new Exception("An edited project must be told to save first");
            await (Task)Invoke("RestartForUpdate")!;
            if (!dialog.DialogText.Contains("尚未儲存") || GetTree().Paused) throw new Exception("Unsaved project did not block restart");
            GD.Print("Updates verified: version inventory, update window, restart confirmation and unsaved-project guard.");
            app.QueueFree();
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            GetTree().Quit();
        }
        catch (Exception error) { GD.PushError(error.ToString()); GetTree().Quit(1); }
    }
}
