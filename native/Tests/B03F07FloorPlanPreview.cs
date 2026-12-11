using Godot;
using Homeform;
using System;
using System.Linq;
using System.Reflection;

public partial class B03F07FloorPlanPreview : Node
{
    public override async void _Ready()
    {
        try
        {
            var editor = GD.Load<PackedScene>("res://Main.tscn").Instantiate<Main>();
            AddChild(editor);
            Invoke(editor,"StartProject",B03F07FloorPlan.Create());
            var data=Field<HomeProject>(editor,"_project");
            if(data.Name!="B03F07 平面圖" || data.Room.UseDefaultShell)
                throw new Exception("B03F07 plan was not loaded.");
            if(data.Items.Count(x=>x.Kind=="windowwall")!=4 || data.Items.Count(x=>x.Kind=="doorway")!=5 || data.Items.Count(x=>x.Kind=="light")!=7)
                throw new Exception("Plan windows, doors or lights are missing.");
            // Plan coordinates are offset by (4.10, 4.60) to center the unit.
            static Vector2 At(float x,float z) => new(x-4.10f,z-4.60f);
            var living=At(4.0f,4.5f);
            using(var walk=new WalkNavigation(data,.224f,1.70f))
            {
                foreach(var (room,point) in new[]{("玄關",At(1.0f,7.4f)),("臥室一",At(6.2f,2.0f)),("臥室二",At(3.6f,2.0f)),("主臥室",At(6.0f,7.4f)),("浴室",At(2.6f,7.0f))})
                    if(walk.FindPath(living,point).Length==0) throw new Exception($"{room} cannot be reached from the living room.");
                if(walk.FindPath(living,At(1.2f,2.2f)).Length!=0) throw new Exception("A closed balcony door must block walking.");
            }
            data.Items.Single(x=>x.Kind=="slidingdoor").SlideAmount=1;
            using(var open=new WalkNavigation(data,.224f,1.70f))
                if(open.FindPath(living,At(1.2f,2.2f)).Length==0) throw new Exception("An open balcony door must allow access to the balcony.");
            data.Items.Single(x=>x.Kind=="slidingdoor").SlideAmount=0;
            if(DisplayServer.GetName()!="headless")
            {
                var viewport=Field<SubViewport>(editor,"_viewport");
                Invoke(editor,"SetView",true);
                for(int frame=0;frame<4;frame++) await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                viewport.GetTexture().GetImage().SavePng(ProjectSettings.GlobalizePath("res://../.tools/B03F07-plan-preview.png"));
                Invoke(editor,"SetView",false);
                for(int frame=0;frame<4;frame++) await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                viewport.GetTexture().GetImage().SavePng(ProjectSettings.GlobalizePath("res://../.tools/B03F07-3d-preview.png"));
            }
            GD.Print($"B03F07 plan passed: {data.Items.Count} objects, every room reachable on foot.");
            GetTree().Quit();
        }
        catch(Exception error){GD.PushError(error.ToString());GetTree().Quit(1);}
    }

    private static T Field<T>(Main editor,string name)
        => (T)typeof(Main).GetField(name,BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(editor)!;
    private static void Invoke(Main editor,string name,params object[] args)
        => typeof(Main).GetMethod(name,BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(editor,args);
}
