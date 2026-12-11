using Godot;
using Homeform;
using System;
using System.IO;
using System.Reflection;

public partial class PortablePacks : Node
{
    public override void _Ready()
    {
        try
        {
            string temp = Path.GetFullPath(ProjectSettings.GlobalizePath("res://../.tools/portable-path-tests"));
            string windows = Path.Combine(temp, "Windows 中文");
            if (PackLocations.Root(Path.Combine(windows, "Homeform-Windows.exe"), false) != windows)
                throw new Exception("Windows packs must be beside the executable.");
            string mac = Path.Combine(temp, "macOS 中文");
            if (PackLocations.Root(Path.Combine(mac, "Homeform.app", "Contents", "MacOS", "Homeform"), true) != mac)
                throw new Exception("macOS packs must be outside the replaceable app bundle.");
            string editorRoot = ProjectSettings.GlobalizePath("res://..");
            string expected = Path.Combine(Path.GetFullPath(editorRoot), ".local-data");
            if (PackLocations.Root("unused", false, editorRoot) != expected)
                throw new Exception("Editor packs overlap source models.");
            var app = GD.Load<PackedScene>("res://Main.tscn").Instantiate<Main>();
            const BindingFlags flags = BindingFlags.NonPublic | BindingFlags.Instance;
            try
            {
                string modelRoot = (string)typeof(Main).GetField("_modelPackRoot", flags)!.GetValue(app)!;
                string materialRoot = (string)typeof(Main).GetProperty("MaterialPackDirectory", flags)!.GetValue(app)!;
                if (modelRoot != Path.Combine(expected, "model-packs") || materialRoot != Path.Combine(expected, "material-packs"))
                    throw new Exception("Furniture and material installers do not share the portable root.");
            }
            finally { app.Free(); }
            GD.Print("Portable pack paths verified: executable-relative Windows storage, macOS bundle sibling, shared material/model roots, isolated editor storage.");
            GetTree().Quit();
        }
        catch (Exception error) { GD.PushError(error.ToString()); GetTree().Quit(1); }
    }
}
