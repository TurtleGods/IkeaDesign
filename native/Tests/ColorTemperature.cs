using Godot;
using Homeform;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;

public partial class ColorTemperature : Node
{
    public override async void _Ready()
    {
        try
        {
            var project=new HomeProject { Items=new List<ItemData>
            {
                new() { Kind="light",Name="測試吸頂燈",Height=2.6f,ColorTemperatureKelvin=3000,Brightness=2.5f,LightRange=6,CastShadows=true },
                new() { Kind="model",Name="測試匯入燈具",EmitsLight=true,Color="#876543",ColorTemperatureKelvin=4000 }
            }};
            var editor=GD.Load<PackedScene>("res://Main.tscn").Instantiate<Main>();
            typeof(Main).GetField("_project",BindingFlags.Instance|BindingFlags.NonPublic)!.SetValue(editor,project);
            AddChild(editor);
            var nodes=Field<Dictionary<string,Node3D>>(editor,"_itemNodes");
            ItemData Item(string kind) => Field<HomeProject>(editor,"_project").Items.Single(item=>item.Kind==kind);
            OmniLight3D Lamp(string kind) => nodes[Item(kind).Id].GetChildren().OfType<OmniLight3D>().Single();
            void VerifyColor(string kind,int kelvin)
            {
                if(!Lamp(kind).LightColor.IsEqualApprox(LightTemperature.ColorFor(kelvin)))
                    throw new Exception($"{kind} light does not match {kelvin} K.");
            }
            VerifyColor("light",3000);
            VerifyColor("model",4000);
            if(LightTemperature.ColorFor(2700).B>=LightTemperature.ColorFor(6500).B)
                throw new Exception("Warm and cool temperature colors were not distinguished.");
            Invoke(editor,"SelectItem",Item("light").Id);
            var right=Field<VBoxContainer>(editor,"_right");
            var selector=right.FindChildren("*","OptionButton",true,false).OfType<OptionButton>().Single(b => b.ItemCount == 5 && b.GetItemId(0) == 2700);
            if(selector.ItemCount!=5 || selector.GetSelectedId()!=3000 || right.FindChildren("*","ColorPickerButton",true,false).Count!=0)
                throw new Exception("Built-in lights must expose five Kelvin presets and no RGB picker.");
            selector.Select(4);
            selector.EmitSignal(OptionButton.SignalName.ItemSelected,4L);
            if(Item("light").ColorTemperatureKelvin!=6500) throw new Exception("Temperature selection was not applied.");
            VerifyColor("light",6500);
            var bulb=nodes[Item("light").Id].GetChildren().OfType<MeshInstance3D>().Single(mesh=>mesh.Mesh is SphereMesh);
            if(!((StandardMaterial3D)bulb.MaterialOverride).Emission.IsEqualApprox(LightTemperature.ColorFor(6500)))
                throw new Exception("Bulb emission did not match the selected temperature.");
            Invoke(editor,"Undo");
            if(Item("light").ColorTemperatureKelvin!=3000) throw new Exception("Temperature undo failed.");
            VerifyColor("light",3000);
            if(Item("light").Brightness!=2.5f || Item("light").LightRange!=6 || !Item("light").CastShadows)
                throw new Exception("Temperature edits changed other light settings.");

            Invoke(editor,"SelectItem",Item("model").Id);
            selector=right.FindChildren("*","OptionButton",true,false).OfType<OptionButton>().Single(b => b.ItemCount == 5 && b.GetItemId(0) == 2700);
            if(selector.GetSelectedId()!=4000 || right.FindChildren("*","ColorPickerButton",true,false).Count!=0)
                throw new Exception("Imported fixtures must use the same Kelvin control.");
            selector.Select(0);
            selector.EmitSignal(OptionButton.SignalName.ItemSelected,0L);
            VerifyColor("model",2700);
            if(Item("model").Color!="#876543") throw new Exception("Fixture surface color was changed.");

            var folder=ProjectSettings.GlobalizePath("res://../.tools/temperature");
            Directory.CreateDirectory(folder);
            var saved=Path.Combine(folder,"saved.homeform.json");
            Invoke(editor,"SaveProject",saved);
            Invoke(editor,"LoadProject",saved);
            if(Item("light").ColorTemperatureKelvin!=3000 || Item("model").ColorTemperatureKelvin!=2700)
                throw new Exception("Temperature presets did not survive save/reopen.");

            var legacy=new HomeProject { Items=new List<ItemData>
            {
                new() { Kind="light",Name="舊燈具",Color="#"+LightTemperature.ColorFor(2700).ToHtml(false),Brightness=2.5f },
                new() { Kind="model",Name="舊匯入燈具",EmitsLight=true,LightColor="#"+LightTemperature.ColorFor(6500).ToHtml(false),Color="#123456" }
            }};
            var oldPath=Path.Combine(folder,"legacy.homeform.json");
            File.WriteAllText(oldPath,JsonSerializer.Serialize(legacy,new JsonSerializerOptions { DefaultIgnoreCondition=JsonIgnoreCondition.WhenWritingNull }));
            Invoke(editor,"LoadProject",oldPath);
            if(Item("light").ColorTemperatureKelvin!=2700 || Item("model").ColorTemperatureKelvin!=6500 || Item("model").Color!="#123456")
                throw new Exception("Legacy RGB lights were not migrated to the nearest preset.");
            VerifyColor("light",2700);
            VerifyColor("model",6500);
            Invoke(editor,"SelectItem",Item("light").Id);
            if(DisplayServer.GetName()!="headless")
            {
                for(int frame=0;frame<4;frame++) await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                GetViewport().GetTexture().GetImage().SavePng(Path.Combine(folder,"selector-preview.png"));
            }
            GD.Print("Color temperature passed: five presets, built-in and imported fixture rendering, no light RGB picker, undo, save/reopen, legacy migration.");
            GetTree().Quit();
        }
        catch(Exception error){GD.PushError(error.ToString());GetTree().Quit(1);}
    }

    private static T Field<T>(Main editor,string name)
        => (T)typeof(Main).GetField(name,BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(editor)!;
    private static void Invoke(Main editor,string name,params object[] args)
        => typeof(Main).GetMethod(name,BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(editor,args);
}
