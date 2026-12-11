using Godot;
using Homeform;

public partial class Main
{
    private static string PackStorageDirectory => PackLocations.Root(OS.GetExecutablePath(), OS.GetName() == "macOS",
        OS.HasFeature("editor") ? ProjectSettings.GlobalizePath("res://..") : null);
}
