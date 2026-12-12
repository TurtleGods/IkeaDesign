using Godot;
using Homeform;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;

// Covers the pendants of the lounge pack: installation, ceiling mounting, adjustable cord and light sources.
public partial class PendantLamps : Node
{
    public override async void _Ready()
    {
        string temp=ProjectSettings.GlobalizePath("res://../.tools/pendant-test-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(temp);
        try
        {
            var zip=ModelPackFixtures.Lounge("1.7.0",temp);
            var preview=ModelPackStore.Inspect(zip);
            var installed=ModelPackStore.Install(zip,Path.Combine(temp,"installed"),preview.Sha256);
            var pendants=installed.Manifest.Models.Where(model=>model.Properties?.Hanging!=null).ToArray();
            if(installed.Manifest.Models.Count!=28 || pendants.Length!=6) throw new Exception("Lounge 1.7.0 must contain twenty-eight models, six of them pendants.");
            const BindingFlags flags=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Static;
            var editor=GD.Load<PackedScene>("res://Main.tscn").Instantiate<Main>();
            typeof(Main).GetField("_modelPackRoot",flags)!.SetValue(editor,Path.Combine(temp,"installed"));
            typeof(Main).GetField("_project",flags)!.SetValue(editor,new HomeProject { RoomLightsEnabled=true,Items=new List<ItemData>() });
            AddChild(editor);
            await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
            T Field<T>(string name) => (T)typeof(Main).GetField(name,flags)!.GetValue(editor)!;
            object? Invoke(string name,params object?[] args) => typeof(Main).GetMethod(name,flags)!.Invoke(editor,args);
            HomeProject Project() => Field<HomeProject>("_project");
            float ceiling=Project().Room.Height;

            Invoke("ShowObjects");
            if(editor.FindChildren("*","Button",true,false).OfType<Button>().Count(b=>b.HasMeta("catalog_model_id")
                && b.GetMeta("catalog_model_id").AsString().Contains("pendant"))!=6)
                throw new Exception("All six pendants must appear in the catalog.");

            var expected=new Dictionary<string,(float Diameter,float Shade,float Cord,bool Spot)>
            {
                ["paper-globe-pendant-45"]=(.45f,.45f,.4f,false),
                ["metal-pendant-white-38"]=(.38f,.19f,.6f,true),
                ["chrome-neck-pendant-white-38"]=(.38f,.19f,.6f,true),
                ["bell-pendant-sage-28"]=(.28f,.29f,.6f,true),
                ["pendant-dark-grey-22"]=(.22f,.26f,.6f,true),
                ["pleated-drum-pendant-38"]=(.38f,.22f,.5f,false)
            };
            float x=-2.5f;
            foreach(var model in pendants)
            {
                var spec=expected[model.Id];
                if(FurnitureProperties.ReadGlb(Path.Combine(installed.Directory,model.File))?.Hanging is not { } standalone
                    || Math.Abs(standalone.ShadeHeight-spec.Shade)>.0001f) throw new Exception("Standalone GLB lacks hanging metadata: "+model.Id);
                var lamp=(ItemData)Invoke("PreparePackModel",installed,model)!;
                lamp.X=x; x+=1f;
                if(Math.Abs(lamp.Width-spec.Diameter)>.001f || Math.Abs(lamp.Height-spec.Shade-spec.Cord)>.001f || Math.Abs(lamp.Y+lamp.Height-ceiling)>.001f)
                    throw new Exception($"{model.Id} is not {spec.Diameter} m wide and hung from the ceiling: {lamp.Width} x {lamp.Height} at {lamp.Y}.");
                Invoke("CommitPlacedItem",lamp);

                // Heights are relative to the item: 0 is the bottom of the shade, Height the ceiling.
                void Verify(string stage)
                {
                    var item=Project().Items.Single(i=>i.Id==lamp.Id);
                    var root=Field<Dictionary<string,Node3D>>("_itemNodes")[item.Id];
                    var meshes=root.FindChildren("*","MeshInstance3D",true,false).OfType<MeshInstance3D>().Where(m=>m.Name!="SelectionOutline").ToArray();
                    Aabb Box(MeshInstance3D mesh) => root.GlobalTransform.AffineInverse()*mesh.GlobalTransform*mesh.Mesh.GetAabb();
                    Aabb Merge(IEnumerable<MeshInstance3D> group) => group.Select(Box).Aggregate((a,b)=>a.Merge(b));
                    bool Canopy(MeshInstance3D m) => m.Name.ToString().StartsWith("PendantCanopy");
                    bool Cord(MeshInstance3D m) => m.Name.ToString().StartsWith("PendantCord");
                    var canopy=Merge(meshes.Where(Canopy)); var cord=Box(meshes.Single(Cord)); var shade=Merge(meshes.Where(m=>!Canopy(m) && !Cord(m)));
                    float scale=item.Width/spec.Diameter,shadeTop=spec.Shade*scale;
                    if(Math.Abs(canopy.End.Y-item.Height)>.001f || Math.Abs(canopy.Size.Y-.05f)>.01f || canopy.Size.X>.1f)
                        throw new Exception($"{model.Id} {stage}: canopy {canopy} is not an unscaled mount at the top of {item.Height}.");
                    if(Math.Abs(shade.Position.Y)>.002f || Math.Abs(shade.End.Y-shadeTop)>.002f || Math.Abs(shade.Size.X-item.Width)>.006f*scale+.001f)
                        throw new Exception($"{model.Id} {stage}: shade {shade} does not span 0 to {shadeTop} at {item.Width} wide.");
                    if(cord.Position.Y>shadeTop+.001f || cord.Position.Y<shadeTop-.02f || cord.End.Y<canopy.Position.Y-.001f || cord.End.Y>item.Height || cord.Size.X>.01f)
                        throw new Exception($"{model.Id} {stage}: cord {cord} does not join shade top {shadeTop} to canopy {canopy.Position.Y}.");
                    var light=root.FindChildren("*","Light3D",true,false).OfType<Light3D>().Single();
                    if(light is SpotLight3D!=spec.Spot || light.Position.Y<0 || light.Position.Y>shadeTop || !light.Visible)
                        throw new Exception($"{model.Id} {stage}: light {light.GetType().Name} at {light.Position.Y} is not inside the shade.");
                    if(meshes.Where(m=>m.Name.ToString().StartsWith("Glow")).Any(m=>m.CastShadow!=GeometryInstance3D.ShadowCastingSetting.Off
                        || !((BaseMaterial3D)m.GetActiveMaterial(0)).EmissionEnabled))
                        throw new Exception($"{model.Id} {stage}: a translucent shade blocks its lamp or does not glow.");
                    if(Math.Abs(item.Y+item.Height-ceiling)>.001f) throw new Exception($"{model.Id} {stage}: the mount left the ceiling.");
                }
                Verify("as placed");
                Invoke("SelectItem",lamp.Id);
                SpinBox Input(string hint) => Field<Control>("_right").FindChildren("*","SpinBox",true,false).OfType<SpinBox>().Single(box=>box.TooltipText.Contains(hint));
                if(Math.Abs(Input("燈具頂端").Value-spec.Cord)>.001) throw new Exception($"{model.Id}: cord field shows {Input("燈具頂端").Value}, expected {spec.Cord}.");
                Input("燈具頂端").Value=1.2;
                var edited=Project().Items.Single(i=>i.Id==lamp.Id);
                if(Math.Abs(edited.Height-1.2f-spec.Shade)>.001f) throw new Exception($"{model.Id}: a 1.2 m cord gave height {edited.Height}.");
                Verify("with a 1.2 m cord");
                edited.Width=edited.Depth=spec.Diameter*1.5f; edited.Height=1.2f+spec.Shade*1.5f; edited.Y=ceiling-edited.Height;
                Invoke("RebuildItems");
                Verify("with a larger shade");
            }
            // The mount height moves the whole lamp without changing its cord.
            var last=Project().Items.Last(); float height=last.Height;
            Field<Control>("_right").FindChildren("*","SpinBox",true,false).OfType<SpinBox>().Single(box=>box.TooltipText.Contains("燈座安裝")).Value=2.4;
            last=Project().Items.Last();
            if(Math.Abs(last.Y+last.Height-2.4f)>.001f || Math.Abs(last.Height-height)>.001f) throw new Exception("Mount height did not move the lamp.");
            if(Project().Items.Count!=6 || Project().Items.Any(item=>!(bool)Invoke("IsLightFixture",item)!)) throw new Exception("A pendant is missing from the light switches.");
            GD.Print("Lounge pendants verified: install, catalog, ceiling mount, cord length, shade scale and light sources.");
            GetTree().Quit();
        }
        catch(Exception error) { GD.PushError(error.ToString()); GetTree().Quit(1); }
        finally { Directory.Delete(temp,true); }
    }
}
