using Godot;
using Homeform;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;

public partial class LightingControls : Node
{
    public override async void _Ready()
    {
        string temp=ProjectSettings.GlobalizePath("res://../.tools/lighting-test-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(temp);
        try
        {
            const BindingFlags flags=BindingFlags.Instance|BindingFlags.NonPublic;
            var editor=GD.Load<PackedScene>("res://Main.tscn").Instantiate<Main>();
            typeof(Main).GetField("_project",flags)!.SetValue(editor,new HomeProject { Room=new RoomData { Width=6,Depth=5,Height=2.8f },Items=new() });
            AddChild(editor);
            object? Invoke(string name,params object[] args)=>typeof(Main).GetMethod(name,flags)!.Invoke(editor,args);
            T Field<T>(string name)=>(T)typeof(Main).GetField(name,flags)!.GetValue(editor)!;
            HomeProject Project()=>Field<HomeProject>("_project");
            Invoke("ShowObjects");
            for(int frame=0;frame<4;frame++) await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
            Field<Control>("_left").FindChildren("*","Button",true,false).OfType<Button>().Single(b=>b.Text=="燈條").EmitSignal(BaseButton.SignalName.Pressed);
            var preview=Field<ItemData>("_placementItem");
            if(preview.Kind!="lightstrip" || Math.Abs(preview.Y-2.75f)>.001f || Project().Items.Count!=0)
                throw new Exception("Strip preview did not start at ceiling height.");
            PlacementTestInput.Confirm(editor,Vector3.Zero);
            var strip=Project().Items.Single();
            var length=Field<Control>("_right").FindChildren("*","SpinBox",true,false).OfType<SpinBox>()
                .Single(input=>input.GetParent().GetChildren().OfType<Label>().Any(label=>label.Text=="長度"));
            length.Value=3.6;
            if(Math.Abs(strip.Width-3.6f)>.001f || Math.Abs(strip.Y-2.75f)>.001f) throw new Exception("Strip length edit changed its elevation.");
            SpinBox Setting(string setting)=>Field<Control>("_right").FindChildren("*","SpinBox",true,false).OfType<SpinBox>()
                .Single(input=>input.HasMeta("strip_setting") && input.GetMeta("strip_setting").AsString()==setting);
            Setting("density").Value=120;
            Setting("flux").Value=1000;
            Setting("dimmer").Value=50;
            if(strip.StripLedCount!=432 || Math.Abs(strip.StripTotalLumens-1800)>.01f) throw new Exception("Strip density/flux/dimming calculations failed.");
            Invoke("AddItem","light","客廳吸頂燈");
            var ceiling=Project().Items.Last();
            var catalog=JsonSerializer.Deserialize<ModelPackManifest>(File.ReadAllText(ProjectSettings.GlobalizePath("res://../model-packs/lounge/catalog.json")),new JsonSerializerOptions { PropertyNameCaseInsensitive=true })!;
            var lampModel=catalog.Models.Single(model=>model.Properties?.Type=="lamp" && model.Properties.Hanging==null && model.Properties.Light?.Line!=true);
            Invoke("ImportAsset",ProjectSettings.GlobalizePath("res://../model-packs/lounge/"+lampModel.File),"model");
            var lamp=Project().Items.Last(); lamp.X=1.5f; lamp.Z=.5f;
            Invoke("AddItem","sofa","沙發");
            Field<CheckBox>("_roomLightsToggle").ButtonPressed=true;
            Invoke("ShowLightSwitches");
            CheckButton Toggle(string id)=>Field<Control>("_left").FindChildren("*","CheckButton",true,false).OfType<CheckButton>()
                .Single(toggle=>toggle.HasMeta("light_switch_for") && toggle.GetMeta("light_switch_for").AsString()==id);
            if(Field<Control>("_left").FindChildren("*","CheckButton",true,false).Count!=5)
                throw new Exception("Lighting tab did not list three fixtures plus mode and master switches.");
            var name=Field<Control>("_left").FindChildren("*","LineEdit",true,false).OfType<LineEdit>()
                .Single(input=>input.HasMeta("switch_name_for") && input.GetMeta("switch_name_for").AsString()==strip.Id);
            name.Text="客廳間接燈"; name.EmitSignal(LineEdit.SignalName.TextChanged,name.Text);
            if(strip.LightSwitchName!="客廳間接燈" || strip.Name!="天花板燈條") throw new Exception("Switch naming changed the fixture name.");
            Light3D[] Lights(string id)=>Field<Dictionary<string,Node3D>>("_itemNodes")[id].FindChildren("*","Light3D",true,false).OfType<Light3D>().ToArray();
            if(Lights(strip.Id).Length!=15 || Lights(strip.Id).Any(light=>light is not SpotLight3D)
                || Math.Abs(Lights(strip.Id).Sum(light=>light.LightEnergy)-strip.StripTotalLumens/800)>.001f)
                throw new Exception("Strip sampling changed its total brightness.");
            Toggle(strip.Id).ButtonPressed=false;
            if(Lights(strip.Id).Any(light=>light.Visible) || Lights(ceiling.Id).Any(light=>!light.Visible) || Lights(lamp.Id).Any(light=>!light.Visible))
                throw new Exception("Individual switch affected another fixture.");
            Field<CheckButton>("_masterLightSwitch").ButtonPressed=false;
            if(new[]{strip.Id,ceiling.Id,lamp.Id}.Any(id=>Lights(id).Any(light=>light.Visible))) throw new Exception("Master switch left lights on.");
            Field<CheckButton>("_lightsOnlySwitch").ButtonPressed=true;
            if(!Project().RoomLightsEnabled || Field<WorldEnvironment>("_lightingEnvironment").Environment.AmbientLightEnergy!=0 || Field<DirectionalLight3D>("_editorSun").Visible)
                throw new Exception("Lights-only mode retained ambient/daylight or disabled the master.");
            Toggle(ceiling.Id).ButtonPressed=false; Toggle(lamp.Id).ButtonPressed=false;
            if(new[]{strip.Id,ceiling.Id,lamp.Id}.Any(id=>Lights(id).Any(light=>light.Visible))) throw new Exception("Dark mode ignored a fixture switch.");
            Invoke("SetView",false); Invoke("ResetRoomView");
            Invoke("SelectItem",strip.Id);
            async System.Threading.Tasks.Task<Image> Shot(string file)
            {
                for(int frame=0;frame<5;frame++) await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                var image=GetViewport().GetTexture().GetImage();
                image.SavePng(ProjectSettings.GlobalizePath("res://../.tools/"+file));
                return Field<SubViewport>("_viewport").GetTexture().GetImage();
            }
            if(DisplayServer.GetName()!="headless")
            {
                var dark=await Shot("lighting-dark.png");
                Toggle(strip.Id).ButtonPressed=true; Toggle(lamp.Id).ButtonPressed=true;
                var lit=await Shot("lighting-on.png");
                double Mean(Image image)
                {
                    double sum=0; int count=0;
                    for(int y=0;y<image.GetHeight();y+=8) for(int x=0;x<image.GetWidth();x+=8)
                    { var pixel=image.GetPixel(x,y); sum+=pixel.R+pixel.G+pixel.B; count++; }
                    return sum/count;
                }
                if(Mean(lit)<Mean(dark)+.02) throw new Exception("Actual room rendering did not brighten when lights were switched on.");
            }
            Toggle(strip.Id).ButtonPressed=false;
            var path=Path.Combine(temp,"lighting.homeform.json"); Invoke("SaveProject",path); Invoke("LoadProject",path);
            var restored=Project().Items.Single(item=>item.Id==strip.Id);
            if(!Project().LightsOnly || !Project().RoomLightsEnabled || restored.LightEnabled || restored.LightSwitchName!="客廳間接燈" || Math.Abs(restored.Width-3.6f)>.001f
                || restored.StripLedsPerMeter!=120 || restored.StripLumensPerMeter!=1000 || Math.Abs(restored.StripDimmer-.5f)>.001f)
                throw new Exception("Saved lighting mode, switches, names or strip dimensions were lost.");
            Invoke("ShowLightSwitches"); Invoke("SetLightsOnly",false);
            if(Field<WorldEnvironment>("_lightingEnvironment").Environment.AmbientLightEnergy<.7f || !Field<DirectionalLight3D>("_editorSun").Visible)
                throw new Exception("Bright editing mode was not restored.");
            Invoke("Undo");
            if(!Project().LightsOnly || Field<WorldEnvironment>("_lightingEnvironment").Environment.AmbientLightEnergy!=0 || Field<DirectionalLight3D>("_editorSun").Visible)
                throw new Exception("Lighting-mode undo failed.");
            GD.Print("Lighting controls passed: adjustable ceiling strip, distributed brightness, native/imported fixture switches, names, master, lights-only environment, rendering, save/load and undo.");
            GetTree().Quit();
        }
        catch(Exception error) { GD.PushError(error.ToString()); GetTree().Quit(1); }
        finally { Directory.Delete(temp,true); }
    }
}
