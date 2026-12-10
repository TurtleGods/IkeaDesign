using Godot;
using Homeform;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.Json;

public partial class History : Node
{
    public override async void _Ready()
    {
        try
        {
            var editor=GD.Load<PackedScene>("res://Main.tscn").Instantiate<Main>();
            typeof(Main).GetField("_project",BindingFlags.Instance|BindingFlags.NonPublic)!.SetValue(editor,new HomeProject { Items=new List<ItemData>() });
            typeof(Main).GetField("_topView",BindingFlags.Instance|BindingFlags.NonPublic)!.SetValue(editor,false);
            AddChild(editor);
            HomeProject Project() => Field<HomeProject>(editor,"_project");
            int Steps() => ((ICollection)Field<object>(editor,"_undoSteps")).Count;
            void Undo(bool echo=false)
                => GetViewport().PushInput(new InputEventKey { Keycode=Key.Z,PhysicalKeycode=Key.Z,CtrlPressed=true,Pressed=true,Echo=echo },true);
            void ChangeWidth(float width)
                => Invoke(editor,"UpdateItem",Project().Items.Single(),(Action<ItemData>)(item=>item.Width=width));
            var baseline=JsonSerializer.Serialize(Project());
            Invoke(editor,"AddItem","chair","A");
            Invoke(editor,"AddItem","chair","B");
            Undo();
            if(Project().Items.Count!=1 || Project().Items[0].Name!="A") throw new Exception("First undo did not remove the latest addition.");
            Undo(true);
            if(JsonSerializer.Serialize(Project())!=baseline || Steps()!=0) throw new Exception("Repeated Ctrl+Z did not restore the baseline.");
            Undo();
            if(Steps()!=0) throw new Exception("Undo on empty history added an action.");

            var title=Field<LineEdit>(editor,"_projectName");
            title.Text="My";
            title.EmitSignal(LineEdit.SignalName.TextChanged,title.Text);
            title.Text="My new home";
            title.EmitSignal(LineEdit.SignalName.TextChanged,title.Text);
            if(Steps()!=1 || Project().Name!="My new home") throw new Exception("Project-name typing was not recorded as one action.");
            Undo();
            if(Project().Name!="My home" || title.Text!="My home") throw new Exception("Project-name undo failed.");

            Invoke(editor,"AddItem","catalogsofa","Sofa");
            var sofa=Project().Items.Single();
            float originalWidth=sofa.Width;
            var right=Field<VBoxContainer>(editor,"_right");
            var widthField=right.FindChildren("*","SpinBox",true,false).OfType<SpinBox>().First();
            int before=Steps();
            widthField.Value=1.20;
            widthField.Value=1.40;
            widthField.Value=1.60;
            if(Steps()!=before+1) throw new Exception("Continuous number changes were not merged.");
            Undo();
            if(Math.Abs(Project().Items.Single().Width-originalWidth)>.001f) throw new Exception("Undo did not restore the original dimensions.");
            var remove=editor.FindChildren("*","Button",true,false).OfType<Button>().Single(x=>x.Text=="Remove object");
            remove.EmitSignal(Godot.Button.SignalName.Pressed);
            if(Project().Items.Count!=0) throw new Exception("Delete action failed.");
            Undo();
            if(Project().Items.Single().Id!=sofa.Id || Field<string>(editor,"_selectedId")!=sofa.Id)
                throw new Exception("Deleted object and selection were not restored.");

            for(int frame=0;frame<3;frame++) await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
            var host=Field<SubViewportContainer>(editor,"_viewportHost");
            var camera=Field<Camera3D>(editor,"_camera");
            Vector2 Screen(Vector3 point) => host.GetGlobalTransformWithCanvas()*camera.UnprojectPosition(point);
            void Button(Vector2 point,bool pressed)
                => GetViewport().PushInput(new InputEventMouseButton { Position=point,GlobalPosition=point,ButtonIndex=MouseButton.Left,Pressed=pressed },true);
            sofa=Project().Items.Single();
            var start=Screen(new Vector3(sofa.X,.45f,sofa.Z));
            var initialPosition=new Vector2(sofa.X,sofa.Z);
            before=Steps();
            Button(start,true);
            for(int motion=1;motion<=4;motion++)
            {
                var point=start+new Vector2(motion*10,0);
                GetViewport().PushInput(new InputEventMouseMotion { Position=point,GlobalPosition=point,Relative=new Vector2(10,0),ButtonMask=MouseButtonMask.Left },true);
            }
            Button(start+new Vector2(40,0),false);
            if(Steps()!=before+1) throw new Exception("A drag gesture must record exactly one action.");
            Undo();
            sofa=Project().Items.Single();
            if(new Vector2(sofa.X,sofa.Z).DistanceTo(initialPosition)>.001f) throw new Exception("Drag undo did not restore the starting position.");

            var image=Image.CreateEmpty(16,16,false,Image.Format.Rgba8);
            image.Fill(Colors.White);
            var imagePath=ProjectSettings.GlobalizePath("res://../.tools/history-photo.png");
            image.SavePng(imagePath);
            Invoke(editor,"ImportAsset",imagePath,"photo");
            Undo();
            if(Project().Items.Count!=1 || Project().Items.Single().Kind!="catalogsofa") throw new Exception("Photo-import undo failed.");

            Invoke(editor,"BeginPlacePerson",false);
            var placement=Screen(new Vector3(-1,0,1));
            Button(placement,true);
            Button(placement,false);
            var person=Project().Items.Single(x=>x.Kind=="person");
            var personPosition=new Vector2(person.X,person.Z);
            Invoke(editor,"EnterWalk",person);
            before=Steps();
            GetViewport().PushInput(new InputEventKey { Keycode=Key.W,PhysicalKeycode=Key.W,Pressed=true },true);
            for(int frame=0;frame<12;frame++) editor._PhysicsProcess(1.0/60);
            GetViewport().PushInput(new InputEventKey { Keycode=Key.W,PhysicalKeycode=Key.W,Pressed=false },true);
            if(Steps()!=before+1) throw new Exception("Continuous walking was not merged into one action.");
            Undo();
            person=Project().Items.Single(x=>x.Kind=="person");
            if(new Vector2(person.X,person.Z).DistanceTo(personPosition)>.001f) throw new Exception("Walking undo failed.");
            Undo();
            if(Project().Items.Any(x=>x.Kind=="person") || Field<bool>(editor,"_walkMode")) throw new Exception("Person placement undo did not exit walking mode.");

            for(int action=1;action<=120;action++) ChangeWidth(1+action*.01f);
            if(Steps()!=100) throw new Exception("History did not enforce its 100-action limit.");
            for(int action=0;action<120;action++) Undo(true);
            if(Steps()!=0 || Math.Abs(Project().Items.Single().Width-1.20f)>.001f)
                throw new Exception("Undo history did not retain the most recent 100 actions.");

            ChangeWidth(1.30f);
            var path=ProjectSettings.GlobalizePath("res://../.tools/history.homeform.json");
            Invoke(editor,"SaveProject",path);
            ChangeWidth(1.60f);
            Undo();
            if(Field<Label>(editor,"_status").Text!="Saved" || Math.Abs(Project().Items.Single().Width-1.30f)>.001f)
                throw new Exception("Undo did not restore the saved state.");
            Invoke(editor,"LoadProject",path);
            if(Steps()!=0) throw new Exception("Opening a project did not reset its history.");
            Invoke(editor,"NewBlankProject");
            if(Steps()!=0 || Project().Items.Count!=0 || !Project().Room.UseDefaultShell || Project().Name!="My home")
                throw new Exception("Blank project must start with an empty editable room and clear history.");
            Invoke(editor,"NewProject");
            if(Steps()!=0 || Project().Name!="B9 floor plan") throw new Exception("New project did not start a new history.");
            var sliding=Project().Items.Single(x=>x.Kind=="slidingdoor");
            Invoke(editor,"SelectItem",sliding.Id);
            var slider=editor.FindChildren("*","HSlider",true,false).OfType<HSlider>().Single();
            slider.Value=25;
            slider.Value=50;
            slider.Value=100;
            if(Steps()!=1) throw new Exception("Sliding-door changes were not merged.");
            Undo();
            if(Project().Items.Single(x=>x.Kind=="slidingdoor").SlideAmount!=0) throw new Exception("Sliding-door undo failed.");
            slider=editor.FindChildren("*","HSlider",true,false).OfType<HSlider>().Single();
            slider.Value=25;
            slider.Value=0;
            if(Steps()!=0) throw new Exception("Returning a gesture to its original value must not leave an empty undo step.");
            GD.Print("History passed: repeated Ctrl+Z, typing, dimensions, delete/selection restore, drag grouping, import, walking, 100-step limit, save state, blank/B9 project reset, sliding door.");
            GetTree().Quit();
        }
        catch(Exception error){GD.PushError(error.ToString());GetTree().Quit(1);}
    }

    private static T Field<T>(Main editor,string name)
        => (T)typeof(Main).GetField(name,BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(editor)!;
    private static void Invoke(Main editor,string name,params object[] args)
        => typeof(Main).GetMethod(name,BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(editor,args);
}
