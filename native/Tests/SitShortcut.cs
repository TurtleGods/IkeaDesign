using Godot;
using Homeform;
using System;
using System.Collections.Generic;
using System.Reflection;

public partial class SitShortcut : Node
{
    public override async void _Ready()
    {
        try
        {
            var editor = GD.Load<PackedScene>("res://Main.tscn").Instantiate<Main>();
            var seat = new ItemData { Kind = "chair", Name = "椅子", X = 0, Z = 0, Width = .55f, Depth = .55f, Height = .85f };
            var person = new ItemData { Kind = "person", Name = "人物", X = 0, Z = .9f, Width = .56f, Depth = .32f, Height = 1.70f };
            typeof(Main).GetField("_project", BindingFlags.Instance | BindingFlags.NonPublic)!
                .SetValue(editor, new HomeProject { Items = new List<ItemData> { seat, person } });
            AddChild(editor);
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            typeof(Main).GetMethod("EnterWalk", BindingFlags.Instance | BindingFlags.NonPublic)!
                .Invoke(editor, new object[] { person });
            var host = (Control)typeof(Main).GetField("_viewportHost", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(editor)!;
            var camera = (Camera3D)typeof(Main).GetField("_camera", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(editor)!;
            if (!host.HasFocus()) throw new Exception("Walk view did not take keyboard focus.");
            var standingEye = camera.Position.Y;
            void Press(Key key) => GetViewport().PushInput(new InputEventKey { Keycode = key, PhysicalKeycode = key, Pressed = true }, true);
            Press(Key.X);
            if (person.SeatId != seat.Id || camera.Position.Y >= standingEye - .25f)
                throw new Exception("X did not sit the person and lower the camera.");
            var seated = new Vector2(person.X, person.Z);
            Press(Key.W);
            editor._PhysicsProcess(1.0 / 60);
            if (new Vector2(person.X, person.Z).DistanceTo(seated) > .001f)
                throw new Exception("The person walked while seated.");
            Press(Key.X);
            if (person.SeatId != "" || Math.Abs(camera.Position.Y - standingEye) > .001f)
                throw new Exception("The second X did not stand the person up.");
            GD.Print("X sit and stand shortcut verified.");
            GetTree().Quit();
        }
        catch (Exception error) { GD.PushError(error.ToString()); GetTree().Quit(1); }
    }
}
