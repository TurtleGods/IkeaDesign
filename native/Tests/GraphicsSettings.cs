using Godot;
using Homeform;
using System;
using System.IO;
using System.Reflection;

// High quality is a confirmed trial: nothing persists until the user keeps it, and an unanswered trial reverts.
public partial class GraphicsSettings : Node
{
    public override async void _Ready()
    {
        string temp = Path.Combine(Path.GetTempPath(), "homeform-graphics-" + Guid.NewGuid().ToString("N"));
        try
        {
            string Override() => Path.Combine(temp, GraphicsQuality.OverrideFile);
            void Expect(bool condition, string message) { if (!condition) throw new Exception(message); }
            const string standard = GraphicsQuality.StandardMethod, high = GraphicsQuality.HighMethod;
            GraphicsQuality.UseStandard(temp);
            Expect(GraphicsQuality.Startup(temp, standard, false) == GraphicsStartup.Normal, "A fresh install should start normally.");
            GraphicsQuality.BeginTrial(temp);
            Expect(!File.Exists(Override()), "A trial must not persist the renderer.");
            Expect(GraphicsQuality.Startup(temp, high, true) == GraphicsStartup.ConfirmTrial, "A trial launch should ask for confirmation.");
            // The program closed without an answer.
            Expect(GraphicsQuality.Startup(temp, standard, false) == GraphicsStartup.TrialIncomplete, "An unanswered trial should be reported.");
            Expect(GraphicsQuality.Startup(temp, standard, false) == GraphicsStartup.Normal, "The report should appear once.");
            GraphicsQuality.BeginTrial(temp);
            Expect(GraphicsQuality.Startup(temp, standard, true) == GraphicsStartup.TrialUnsupported, "A trial that fell back should be reported.");
            Expect(!GraphicsQuality.Load(temp).Trial, "The fallen-back trial should be cleared.");
            GraphicsQuality.BeginTrial(temp); GraphicsQuality.KeepHigh(temp);
            Expect(File.ReadAllText(Override()).Contains("renderer/rendering_method=\"forward_plus\""), "Keeping high quality should write the override.");
            Expect(GraphicsQuality.Startup(temp, high, false) == GraphicsStartup.Normal, "Confirmed high quality should start normally.");
            Expect(GraphicsQuality.Startup(temp, standard, false) == GraphicsStartup.HighUnavailable, "A forced standard launch should be mentioned.");
            GraphicsQuality.UseStandard(temp);
            Expect(GraphicsQuality.Startup(temp, standard, true) == GraphicsStartup.Normal, "A stale trial argument must be ignored.");
            Expect(!File.Exists(Override()) && GraphicsQuality.Load(temp).Quality == GraphicsQuality.Standard, "Standard should remove the override.");
            File.WriteAllText(Path.Combine(temp, GraphicsQuality.StateFile), "{broken");
            Expect(GraphicsQuality.Load(temp).Quality == GraphicsQuality.Standard, "A damaged state file should mean standard.");
            string joined = string.Join(" ", GraphicsQuality.RestartArguments("/p", high, "/home.json", true));
            Expect(joined == "--path /p --rendering-method forward_plus -- --homeform-project /home.json --homeform-graphics-trial", "Unexpected restart arguments: " + joined);
            Expect(GraphicsQuality.RestartArguments(null, standard, null, false).Length == 2, "A packaged restart needs only the renderer.");
            Expect(ProjectSettings.GetSetting("application/config/project_settings_override").AsString() == "user://" + GraphicsQuality.OverrideFile,
                "The project must load the override file.");

            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            var app = GD.Load<PackedScene>("res://Main.tscn").Instantiate<Main>();
            AddChild(app);
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            string[]? restart = null;
            typeof(Main).GetField("_graphicsDirectory", flags)!.SetValue(app, temp);
            typeof(Main).GetField("_restartProcess", flags)!.SetValue(app, (Action<string[]>)(arguments => restart = arguments));
            T Field<T>(string name) => (T)typeof(Main).GetField(name, flags)!.GetValue(app)!;
            void Invoke(string name) => typeof(Main).GetMethod(name, flags)!.Invoke(app, null);
            Invoke("ShowGraphicsSettings");
            bool active = RenderingServer.GetCurrentRenderingMethod() == high;
            Expect(Field<CheckBox>(active ? "_graphicsHigh" : "_graphicsStandard").ButtonPressed, "The current quality should be selected.");
            Invoke("ApplyGraphicsQuality");
            Expect(restart == null, "Applying the current quality must not restart.");
            Field<CheckBox>(active ? "_graphicsStandard" : "_graphicsHigh").ButtonPressed = true;
            Invoke("ApplyGraphicsQuality");
            Expect(restart != null, "An untouched project should restart without asking to be saved.");
            restart = null; GraphicsQuality.UseStandard(temp);
            typeof(Main).GetMethod("AddItem", flags)!.Invoke(app, new object[] { "table", "桌子" });
            Invoke("ApplyGraphicsQuality");
            Expect(restart == null && Field<Label>("_graphicsNotice").Text.Contains("尚未儲存"), "Unsaved work must block the restart.");
            typeof(Main).GetField("_savedHistoryState", flags)!.SetValue(app, typeof(Main).GetField("_historyState", flags)!.GetValue(app));
            Invoke("ApplyGraphicsQuality");
            Expect(restart != null && Array.IndexOf(restart, active ? standard : high) >= 0, "Applying should restart with the chosen renderer.");
            Expect(active || GraphicsQuality.Load(temp).Trial && Array.IndexOf(restart!, GraphicsQuality.TrialArgument) >= 0 && !File.Exists(Override()),
                "Choosing high quality should start an unpersisted trial.");
            GD.Print("Graphics settings verified.");
            GetTree().Quit();
        }
        catch (Exception error) { GD.PushError(error.ToString()); GetTree().Quit(1); }
        finally { try { Directory.Delete(temp, true); } catch (IOException) { } }
    }
}
