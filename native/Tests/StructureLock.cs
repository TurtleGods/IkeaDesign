using Godot;
using Homeform;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;

public partial class StructureLock : Node
{
    public override async void _Ready()
    {
        string temp = ProjectSettings.GlobalizePath("res://../.tools/structure-lock-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(temp);
        try
        {
            var wall = new ItemData { Kind="wall", Name="牆", X=-1.5f, Width=1, Depth=.2f, Height=2.6f };
            var chair = new ItemData { Kind="chair", Name="椅子", X=1.5f, Width=.55f, Depth=.55f, Height=.85f };
            var editor = GD.Load<PackedScene>("res://Main.tscn").Instantiate<Main>();
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            void Set(string name, object? value) => typeof(Main).GetField(name, flags)!.SetValue(editor, value);
            T Field<T>(string name) => (T)typeof(Main).GetField(name, flags)!.GetValue(editor)!;
            object? Invoke(string name, params object[] args) => typeof(Main).GetMethod(name, flags)!.Invoke(editor, args);
            Set("_project", new HomeProject { Items = new List<ItemData> {wall,chair} });
            AddChild(editor);
            async System.Threading.Tasks.Task Settle() { for(int i=0;i<4;i++) await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame); }
            await Settle();
            Invoke("SetView", true); await Settle();
            Vector2 Screen(ItemData item) => Field<Camera3D>("_camera").UnprojectPosition(new Vector3(item.X,item.Height/2,item.Z));
            void Click(Vector2 at, bool down) => Invoke("OnViewportInput", new InputEventMouseButton { ButtonIndex=MouseButton.Left, Pressed=down, Position=at });
            void Move(Vector2 at) => Invoke("OnViewportInput", new InputEventMouseMotion { Position=at, ButtonMask=MouseButtonMask.Left });
            Click(Screen(wall),true);
            if(Field<string?>("_selectedId")!=wall.Id || !Field<bool>("_dragging")) throw new Exception("Unlocked wall cannot be selected/dragged.");
            Click(Screen(wall),false);
            Invoke("SetStructuresLocked",true); await Settle();
            if(!Field<Button>("_structureLockButton").ButtonPressed) throw new Exception("Global toggle not synchronized.");
            var before=JsonSerializer.Serialize(wall);
            Click(Screen(wall),true); Move(Screen(wall)+new Vector2(30,30)); Click(Screen(wall),false);
            if(Field<string?>("_selectedId")==wall.Id || before!=JsonSerializer.Serialize(wall)) throw new Exception("Locked wall was picked or moved.");
            Invoke("SelectItem",wall.Id);
            if(((IEnumerable<ResizeHandleOverlay.Handle>)Invoke("ResizeHandles")!).Any()) throw new Exception("Locked wall has resize handles.");
            Invoke("UpdateItem",wall,(Action<ItemData>)(i=>{i.X=9;i.Width=8;i.Rotation=1;}));
            Invoke("RemoveItem",wall);
            if(before!=JsonSerializer.Serialize(wall) || !Field<HomeProject>("_project").Items.Contains(wall)) throw new Exception("Lock allowed editing/deleting.");
            await Settle();
            Click(Screen(chair),true); Move(Screen(chair)+new Vector2(20,0)); Click(Screen(chair),false);
            if(Math.Abs(chair.X-1.5f)<.001f) throw new Exception("Furniture cannot move while structure is locked.");
            foreach(string kind in new[]{"floorzone","ceilingpanel","wall","column","doorway","slidingdoor","windowwall"})
                if(!(bool)Invoke("IsItemLocked",new ItemData{Kind=kind})!) throw new Exception("Missing structure type: "+kind);
            // Persist both lock levels, and make sure undo restores the global UI state.
            wall.Locked=true;
            string save=Path.Combine(temp,"locked.homeform.json"); Invoke("SaveProject",save);
            Invoke("SetStructuresLocked",false); Invoke("Undo");
            if(!Field<HomeProject>("_project").StructuresLocked || !Field<Button>("_structureLockButton").ButtonPressed) throw new Exception("Undo did not restore lock/UI.");
            Invoke("LoadProject",save);
            if(!Field<HomeProject>("_project").StructuresLocked || !Field<HomeProject>("_project").Items.Single(i=>i.Id==wall.Id).Locked)
                throw new Exception("Save/open lost lock properties.");
            Invoke("SetStructuresLocked",false);
            var restored=Field<HomeProject>("_project").Items.Single(i=>i.Id==wall.Id);
            if(!(bool)Invoke("IsItemLocked",restored)!) throw new Exception("Global unlock cleared individual lock.");
            restored.Locked=false; Invoke("RebuildItems"); await Settle();
            Click(Screen(restored),true);
            if(!Field<bool>("_dragging")) throw new Exception("Unlock did not restore dragging.");
            Click(Screen(restored),false);
            if(JsonSerializer.Deserialize<HomeProject>("{}")!.StructuresLocked) throw new Exception("Old projects should open unlocked.");
            GD.Print("Structure lock verified: pointer picks/drag, resize, editing/deletion guards, furniture movement, seven structure types, individual/global locks, save/open, undo and legacy defaults.");
            GetTree().Quit();
        }
        catch(Exception error) { GD.PushError(error.ToString()); GetTree().Quit(1); }
        finally { Directory.Delete(temp,true); }
    }
}
