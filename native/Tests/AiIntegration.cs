using Godot;
using Homeform;
using System;
using System.IO;
using System.Linq;
using System.Reflection;

public partial class AiIntegration : Node
{
    private Main _editor = null!;
    private HomeProject _project = null!;
    private string _photoId = "";
    private DateTime _started;

    public override void _Ready() => CallDeferred(nameof(Run));

    public void Run()
    {
        try
        {
            _editor = GD.Load<PackedScene>("res://Main.tscn").Instantiate<Main>();
            _project = new HomeProject();
            typeof(Main).GetField("_project", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(_editor, _project);
            AddChild(_editor);
            var path = ProjectSettings.GlobalizePath("user://ai-probe.png");
            using var image = Image.CreateEmpty(16, 16, false, Image.Format.Rgba8);
            image.Fill(new Color("#567d62"));
            if (image.SavePng(path) != Error.Ok) throw new IOException("Could not create AI test photo.");
            typeof(Main).GetMethod("ImportAsset", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(_editor, new object[] { path, "photo" });
            var item = _project.Items.Last();
            item.Width = 2.4f; item.Height = .8f; item.Depth = .95f; item.X = 1.1f; item.Z = -.8f;
            typeof(Main).GetMethod("MarkDirty", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(_editor, null);
            _photoId = item.Id;
            var cli = ProjectSettings.GlobalizePath("res://../tests/FakeAiGenerator/bin/Debug/net8.0/FakeAiGenerator.dll");
            var fixture = System.Environment.GetEnvironmentVariable("HOMEFORM_TEST_GLB");
            if (string.IsNullOrWhiteSpace(fixture))
                System.Environment.SetEnvironmentVariable("HOMEFORM_TEST_GLB", ProjectSettings.GlobalizePath("res://../model-packs/starter/models/micke-white-80354276-approx.glb"));
            typeof(Main).GetField("_aiCliPath", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(_editor, cli);
            typeof(Main).GetField("_pendingAiItemId", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(_editor, _photoId);
            typeof(Main).GetMethod("StartAiGeneration", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(_editor, null);
            _started = DateTime.UtcNow;
            SetProcess(true);
        }
        catch (Exception ex) { Fail(ex.ToString()); }
    }

    public override void _Process(double delta)
    {
        if (string.IsNullOrEmpty(_photoId)) return;
        var item = _project.Items.Single(x => x.Id == _photoId);
        if (item.Kind == "model")
        {
            if (Math.Abs(item.Width - 2.4f) > .001f || Math.Abs(item.Height - .8f) > .001f ||
                Math.Abs(item.Depth - .95f) > .001f || Math.Abs(item.X - 1.1f) > .001f ||
                Math.Abs(item.Z + .8f) > .001f || !File.Exists(item.AssetPath))
            { Fail("AI generation replaced the object but lost its size or position."); return; }
            typeof(Main).GetMethod("Undo", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(_editor, null);
            var restored = (HomeProject)typeof(Main).GetField("_project", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(_editor)!;
            var photo = restored.Items.Single(x => x.Id == _photoId);
            if (photo.Kind != "photo" || Math.Abs(photo.Width - 2.4f) > .001f || Math.Abs(photo.Depth - .95f) > .001f)
            { Fail("Undo did not restore the photo and its original dimensions."); return; }
            GD.Print("AI integration passed: external CLI generated GLB, retained placement and dimensions, and undo restored the photo.");
            GetTree().Quit(0);
        }
        else if ((DateTime.UtcNow - _started).TotalSeconds > 30)
        {
            var status = (Label)typeof(Main).GetField("_status", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(_editor)!;
            Fail("AI generation did not replace the photo. Status: " + status.Text);
        }
    }

    private void Fail(string message) { GD.PushError(message); GetTree().Quit(1); }
}
