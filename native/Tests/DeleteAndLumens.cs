using Godot;
using Homeform;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

// Covers the Delete shortcut and the lumens field of light items.
public partial class DeleteAndLumens : Node
{
    public override async void _Ready()
    {
        try
        {
            var editor=GD.Load<PackedScene>("res://Main.tscn").Instantiate<Main>();
            var light=new ItemData { Kind="light",Name="吸頂燈",Width=.24f,Depth=.24f,Height=2.6f,Color="#fff0d5",Brightness=2f };
            var chair=new ItemData { Kind="chair",Name="椅子",X=1 };
            typeof(Main).GetField("_project",BindingFlags.Instance|BindingFlags.NonPublic)!.SetValue(editor,new HomeProject { Items=new List<ItemData> { light,chair } });
            AddChild(editor);
            await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
            T Field<T>(string name) => (T)typeof(Main).GetField(name,BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(editor)!;
            void Select(string? id) => typeof(Main).GetMethod("SelectItem",BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(editor,new object?[]{id});
            void Key(Key key,bool ctrl=false)
                => GetViewport().PushInput(new InputEventKey { Keycode=key,PhysicalKeycode=key,CtrlPressed=ctrl,Pressed=true },true);
            HomeProject Project() => Field<HomeProject>("_project");

            Select(light.Id);
            var lumens=Field<Control>("_right").FindChildren("*","SpinBox",true,false).OfType<SpinBox>().Single(box=>box.Suffix=="lm");
            if(Math.Abs(lumens.Value-1600)>.5) throw new Exception($"Expected 1600 lm for energy 2, got {lumens.Value}.");
            lumens.Value=800;
            var edited=Project().Items.Single(item=>item.Kind=="light");
            if(Math.Abs(edited.Brightness-1f)>.001f) throw new Exception($"800 lm should store energy 1, got {edited.Brightness}.");
            var lamp=Field<Dictionary<string,Node3D>>("_itemNodes")[edited.Id].FindChildren("*","OmniLight3D",true,false).OfType<OmniLight3D>().Single();
            if(Math.Abs(lamp.LightEnergy-1f)>.001f) throw new Exception("The light in the scene did not follow the lumens field.");

            Select(null);
            Key(Godot.Key.Delete);
            if(Project().Items.Count!=2) throw new Exception("Delete removed something with nothing selected.");
            Select(chair.Id);
            Field<Control>("_right").FindChildren("*","LineEdit",true,false).OfType<LineEdit>().First().GrabFocus();
            Key(Godot.Key.Delete);
            if(Project().Items.Count!=2) throw new Exception("Delete removed the object while a text field had focus.");
            Field<Control>("_viewportHost").GrabFocus();
            Key(Godot.Key.Delete);
            if(Project().Items.Count!=1 || Project().Items.Any(item=>item.Kind=="chair") || Field<string?>("_selectedId")!=null)
                throw new Exception("Delete did not remove the selected object.");
            Key(Godot.Key.Z,true);
            if(Project().Items.Count!=2) throw new Exception("Undo did not restore the deleted object.");
            // An imported model becomes a light fixture when asked to, with the same lumens scale.
            var fixture=new ItemData { Kind="model",Name="立燈",AssetPath="missing.glb",Height=1.5f,X=-1 };
            Project().Items.Add(fixture);
            Select(fixture.Id);
            if(Field<Dictionary<string,Node3D>>("_itemNodes")[fixture.Id].FindChildren("*","OmniLight3D",true,false).Count!=0)
                throw new Exception("An imported model shone before it was made a fixture.");
            Field<Control>("_right").FindChildren("*","CheckBox",true,false).OfType<CheckBox>().Single(box=>box.Text=="作為燈具發光").ButtonPressed=true;
            Field<Control>("_right").FindChildren("*","SpinBox",true,false).OfType<SpinBox>().Single(box=>box.Suffix=="lm").Value=2400;
            var shining=Project().Items.Single(item=>item.Kind=="model");
            var glow=Field<Dictionary<string,Node3D>>("_itemNodes")[shining.Id].FindChildren("*","OmniLight3D",true,false).OfType<OmniLight3D>().Single();
            if(!shining.EmitsLight || Math.Abs(glow.LightEnergy-3f)>.001f) throw new Exception($"Fixture light energy {glow.LightEnergy} did not match 2400 lm.");
            Project().Items.Remove(shining);

            // Sitting: the person takes the chair's place and heading, with thighs resting at the seat height.
            var stool=new ItemData { Kind="chair",Name="高腳椅",X=2,Z=1,Rotation=Mathf.Pi/2,Width=.45f,Depth=.45f,Height=1.1f };
            var sitter=new ItemData { Kind="person",Name="人物",X=2.6f,Z=1,Width=.56f,Depth=.32f,Height=1.70f };
            Project().Items.Add(stool);Project().Items.Add(sitter);
            Select(sitter.Id);
            Field<Control>("_right").FindChildren("*","Button",true,false).OfType<Button>().Single(button=>button.Text=="坐到最近的座位").EmitSignal(BaseButton.SignalName.Pressed);
            var seated=Project().Items.Single(item=>item.Kind=="person");
            var figure=Field<Dictionary<string,Node3D>>("_itemNodes")[seated.Id].GetChild<Node3D>(0);
            float seatTop=1.1f*.55f+.035f;
            if(seated.SeatId!=stool.Id || Math.Abs(seated.Rotation-Mathf.Pi/2)>.001f || figure.Name!="RealisticSuit170Seated"
                || Math.Abs(figure.Position.Y+PersonModel.SeatUnderside-seatTop)>.002f || new Vector2(seated.X-2,seated.Z-1).Length()>.2f)
                throw new Exception($"Person did not sit at the seat height: seat {seated.SeatId}, figure {figure.Name} at {figure.Position.Y}.");
            Field<Control>("_right").FindChildren("*","Button",true,false).OfType<Button>().Single(button=>button.Text=="站起來").EmitSignal(BaseButton.SignalName.Pressed);
            var standing=Project().Items.Single(item=>item.Kind=="person");
            if(standing.SeatId!="" || Field<Dictionary<string,Node3D>>("_itemNodes")[standing.Id].GetChild<Node3D>(0).Name!="RealisticSuit170")
                throw new Exception("Person did not stand up again.");
            GD.Print("Delete shortcut and lumens field verified.");
            GetTree().Quit();
        }
        catch(Exception error){GD.PushError(error.ToString());GetTree().Quit(1);}
    }
}
