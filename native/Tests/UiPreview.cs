using Godot;
using Homeform;
using System;
using System.Linq;
using System.Reflection;

// Renders the editor in its main states and saves window screenshots to .tools/ui for visual review.
public partial class UiPreview : Node
{
    public override async void _Ready()
    {
        try
        {
            var editor = GD.Load<PackedScene>("res://Main.tscn").Instantiate<Main>();
            AddChild(editor);
            var folder=ProjectSettings.GlobalizePath("res://../.tools/ui");
            System.IO.Directory.CreateDirectory(folder);
            async System.Threading.Tasks.Task Shot(string name)
            {
                for(int frame=0;frame<6;frame++) await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                GetViewport().GetTexture().GetImage().SavePng(System.IO.Path.Combine(folder,name+".png"));
            }
            var data=Field<HomeProject>(editor,"_project");
            await Shot("1-plan-room");
            Invoke(editor,"ShowObjects");
            Invoke(editor,"SelectItem",data.Items.First(x=>x.Kind=="slidingdoor").Id);
            await Shot("2-plan-objects-selected");
            Invoke(editor,"SetView",false);
            await Shot("3a-3d-objects-revealed");
            Invoke(editor,"ShowImport");
            await Shot("3-3d-import");
            Invoke(editor,"NewBlankProject");
            Invoke(editor,"AddItem","catalogsofa","型錄沙發 204 cm");
            Invoke(editor,"AddItem","light","吸頂燈");
            Invoke(editor,"SetView",false);
            Invoke(editor,"ShowRoomControls");
            await Shot("4-blank-3d-room");
            Invoke(editor,"SelectRoomSurface","Floor");
            await Shot("4a-floor-selected");
            Invoke(editor,"SelectRoomSurface","Back");
            await Shot("4b-wall-selected");
            Invoke(editor,"AddRoomOpening","Back",true);
            Invoke(editor,"SelectItem",new object?[]{null}!);
            await Shot("5-blank-room-opening");
            Field<ConfirmationDialog>(editor,"_aiConfirmation").PopupCentered(new Vector2I(460,150));
            await Shot("6-dialog");
            GetTree().Quit();
        }
        catch(Exception error){GD.PushError(error.ToString());GetTree().Quit(1);}
    }

    private static T Field<T>(Main editor,string name)
        => (T)typeof(Main).GetField(name,BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(editor)!;
    private static void Invoke(Main editor,string name,params object[] args)
        => typeof(Main).GetMethod(name,BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(editor,args);
}
