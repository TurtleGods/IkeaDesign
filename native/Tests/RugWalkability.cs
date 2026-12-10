using Godot;
using Homeform;
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Reflection;

public partial class RugWalkability : Node
{
    public override async void _Ready()
    {
        try
        {
            foreach (float elevation in new[] { 0f, .05f })
            {
                var rug = new ItemData { Kind = "model", Name = "黑白錯位條紋地毯", Width = 1.7f, Depth = 2.4f, Height = .006f, Y = elevation };
                void Cross()
                {
                    using var navigation = new WalkNavigation(new HomeProject { Items = new List<ItemData> { rug } }, .224f, 1.7f);
                    if (!navigation.CanStand(Vector2.Zero) || !navigation.CanTravel(new Vector2(0, -1.5f), new Vector2(0, 1.5f))
                        || navigation.FindPath(new Vector2(0, -1.5f), new Vector2(0, 1.5f)).Length == 0)
                        throw new Exception($"A legacy rug at {elevation} m blocked standing, walking or click routing.");
                    if (Math.Abs(navigation.SurfaceHeight(Vector2.Zero) - elevation - .006f) > .000001f)
                        throw new Exception("Rug standing surface height is incorrect.");
                }
                Cross();
                rug.AssetPath = ProjectSettings.GlobalizePath("res://../model-packs/lounge/models/striped-rug-black-white-240x170.glb");
                rug.Name = "Renamed imported model";
                FurnitureProperties.RestoreMissing(rug);
                if (rug.Properties?.Type != "rug" || rug.Y != elevation || rug.Height != .006f) throw new Exception("Metadata restore changed geometry or missed a renamed rug.");
                Cross();
            }
            var solid = new ItemData { Kind = "model", Name = "Platform", Width = 1, Depth = 1, Height = .006f, Y = .05f };
            using (var navigation = new WalkNavigation(new HomeProject { Items = new() { solid } }, .224f, 1.7f))
                if (navigation.CanStand(Vector2.Zero)) throw new Exception("Unrelated elevated objects lost their collision.");
            var explicitItem = new ItemData { Kind = "model", Name = "地毯", Height = .006f, Properties = new FurnitureProperties { Type = "table" } };
            FurnitureProperties.RestoreMissing(explicitItem);
            if (FurnitureProperties.IsRug(explicitItem)) throw new Exception("Explicit furniture properties were overridden.");
            var editor = GD.Load<PackedScene>("res://Main.tscn").Instantiate<Main>();
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            var walkRug = new ItemData { Kind = "model", Name = "舊版地毯", Width = 1.7f, Depth = 2.4f, Height = .006f, Y = .05f };
            var person = new ItemData { Kind = "person", Z = -1.5f, Height = 1.7f, Width = .56f, Depth = .32f };
            typeof(Main).GetField("_project", flags)!.SetValue(editor, new HomeProject { Items = new() { walkRug, person } });
            AddChild(editor); await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            typeof(Main).GetMethod("EnterWalk", flags)!.Invoke(editor, new object[] { person });
            typeof(Main).GetMethod("MovePerson", flags)!.Invoke(editor, new object[] { new Vector2(0, 1.5f) });
            var camera = (Camera3D)typeof(Main).GetField("_camera", flags)!.GetValue(editor)!;
            if (Math.Abs(person.Y - .056f) > .000001f || Math.Abs(camera.Position.Y - 1.637f) > .001f)
                throw new Exception("Walking onto the rug did not raise feet and eye height to its surface.");
            typeof(Main).GetMethod("MovePerson", flags)!.Invoke(editor, new object[] { new Vector2(0, 1.5f) });
            if (Math.Abs(person.Y) > .000001f) throw new Exception("Walking off the rug did not return to floor height.");
            GD.Print("Rug walkability verified: old missing properties, 0/0.05 m elevations, standing, keyboard travel, click paths, renamed GLB metadata recovery, preserved geometry and unrelated collisions.");
            GetTree().Quit();
        }
        catch (Exception error) { GD.PushError(error.ToString()); GetTree().Quit(1); }
    }
}
