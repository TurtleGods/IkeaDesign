using Godot;
using Homeform;
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;

public partial class SeatSelection : Node
{
    public override async void _Ready()
    {
        var temp = ProjectSettings.GlobalizePath("res://../.tools/seat-selection-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(temp);
        try
        {
            // Original published sofa has no extras.homeform_properties at all.
            var original = ProjectSettings.GlobalizePath("res://../model-packs/lounge/Homeform-Lounge-1.0.0.zip");
            var legacyPath = Path.Combine(temp, "legacy-sofa.glb");
            using (var archive = ZipFile.OpenRead(original))
            using (var input = archive.Entries.Single(e => e.FullName.EndsWith(".glb", StringComparison.Ordinal)).Open())
            using (var output = File.Create(legacyPath)) input.CopyTo(output);
            var sofa = new ItemData { Kind = "model", Name = "Renamed old sofa", AssetPath = legacyPath, Width = 2.3f, Height = .77f, Depth = .99f };
            var rug = new ItemData { Kind = "model", Name = "地毯", Width = 3.4f, Depth = 3, Height = .006f, Y = .05f, Properties = new FurnitureProperties { Type = "rug" } };
            var other = new ItemData { Kind = "chair", Name = "另一邊的椅子", X = 2.35f, Z = .7f, Width = .63f, Depth = .75f, Height = .68f };
            var person = new ItemData { Kind = "person", Name = "人物", X = 1.4f, Z = .7f, Y = .056f, Width = .56f, Depth = .32f, Height = 1.7f };
            var project = new HomeProject { Room = new RoomData { Width = 8, Depth = 10 }, Items = new() { sofa, rug, other, person } };
            var editor = GD.Load<PackedScene>("res://Main.tscn").Instantiate<Main>();
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            typeof(Main).GetField("_project", flags)!.SetValue(editor, project); AddChild(editor);
            object? Invoke(string name, params object[] args) => typeof(Main).GetMethod(name, flags)!.Invoke(editor, args);
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            Invoke("SitOnNearestSeat", person);
            if (sofa.Properties is not { Type: "sofa", CanSit: true } || person.SeatId != sofa.Id)
                throw new Exception("Legacy sofa was skipped or center distance selected the other chair.");
            if (person.Y != sofa.Y) throw new Exception("Rug elevation displaced the seated person from the sofa surface.");
            Invoke("StandUp", person, true);
            if (Math.Abs(person.Y - .056f) > .000001f) throw new Exception("Standing from the sofa did not return to the rug surface.");

            // Boundary distance must also work after rotating the long sofa 90 degrees.
            sofa.Rotation = Mathf.Pi / 2; other.X = .7f; other.Z = 2.35f; person.X = .7f; person.Z = 1.4f;
            Invoke("SitOnNearestSeat", person);
            if (person.SeatId != sofa.Id) throw new Exception("Rotated sofa edge selection failed.");
            Invoke("StandUp", person, true);

            var front = new ItemData { Kind = "chair", Name = "面前椅子", Z = .95f, Width = .55f, Depth = .55f, Height = .85f };
            var behind = new ItemData { Kind = "chair", Name = "身後椅子", Z = -.60f, Width = .55f, Depth = .55f, Height = .85f };
            project.Items = new() { front, behind, rug, person }; person.X = 0; person.Z = 0; person.Rotation = 0; person.SeatId = "";
            Invoke("RebuildItems"); Invoke("EnterWalk", person);
            GetViewport().PushInput(new InputEventKey { Keycode = Key.X, PhysicalKeycode = Key.X, Pressed = true }, true);
            if (person.SeatId != front.Id) throw new Exception("X selected a chair behind the person over the nearby chair in view.");
            Invoke("StandUp", person, true); Invoke("ExitWalk");

            front.Z = 4; project.Items = new() { front, rug, person }; person.X = 0; person.Z = 0; person.SeatId = "";
            Invoke("RebuildItems"); Invoke("SitOnNearestSeat", person);
            if (person.SeatId != "" || person.X != 0 || person.Z != 0) throw new Exception("A remote chair still caused a teleport.");

            sofa.Rotation = 0; sofa.Properties!.CanSit = false; project.Items = new() { sofa, rug, person };
            person.X = 1.4f; person.Z = .7f; Invoke("RebuildItems"); Invoke("SitOnNearestSeat", person);
            if (person.SeatId != "" || sofa.Properties.CanSit) throw new Exception("Explicitly disabled seating was overridden by legacy migration.");
            GD.Print("Seat selection verified: original metadata-free sofa on an elevated rug, edge distance, rotated sofa, front-facing X interaction, rug stand-up height, no distant teleport and explicit seating opt-out.");
            GetTree().Quit();
        }
        catch (Exception error) { GD.PushError(error.ToString()); GetTree().Quit(1); }
        finally { Directory.Delete(temp, true); }
    }
}
