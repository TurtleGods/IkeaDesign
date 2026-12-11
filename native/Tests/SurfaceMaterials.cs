using Godot;
using Homeform;
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Text.Json;

public partial class SurfaceMaterials : Node
{
    public override async void _Ready()
    {
        string temporary=ProjectSettings.GlobalizePath("res://../.tools/material-tests-"+Guid.NewGuid().ToString("N"));
        try
        {
            System.IO.Directory.CreateDirectory(temporary);
            const BindingFlags flags=BindingFlags.Instance|BindingFlags.NonPublic;
            var editor=GD.Load<PackedScene>("res://Main.tscn").Instantiate<Main>();
            var floor=new ItemData { Kind="floorzone",Name="無縫瓷面地板",Width=5,Depth=4,Height=.04f };
            var window=new ItemData { Kind="windowwall",Name="白牆",Width=5,Depth=.12f,Height=2.8f,Z=-2 };
            var project=new HomeProject { Room=new RoomData { UseDefaultShell=false },Items=new(){floor,window} };
            typeof(Main).GetField("_project",flags)!.SetValue(editor,project);
            AddChild(editor);
            object? Invoke(string name,params object[] args)=>typeof(Main).GetMethod(name,flags)!.Invoke(editor,args);
            T Field<T>(string name)=>(T)typeof(Main).GetField(name,flags)!.GetValue(editor)!;
            Node3D Root(ItemData item)=>Field<Dictionary<string,Node3D>>("_itemNodes")[item.Id];
            Invoke("SetView",false); Invoke("SelectItem",floor.Id);
            var right=Field<VBoxContainer>("_right");
            var selector=right.FindChildren("*","OptionButton",true,false).OfType<OptionButton>().Single(c=>c.HasMeta("surface_selector"));
            int porcelain=Enumerable.Range(0,selector.ItemCount).Single(i=>selector.GetItemText(i).Contains("瓷"));
            selector.EmitSignal(OptionButton.SignalName.ItemSelected,porcelain);
            if(!floor.Surface.Material.EndsWith("/white-porcelain")) throw new Exception("Material selector did not update the floor.");
            SpinBox Control(string meta)=>right.FindChildren("*","SpinBox",true,false).OfType<SpinBox>().Single(c=>c.HasMeta(meta));
            Control("surface_width").Value=1.2; Control("surface_height").Value=.8; Control("surface_rotation").Value=90;
            if(Math.Abs(floor.Surface.Width-1.2f)>.001 || floor.Surface.RotationDegrees!=90) throw new Exception("Texture size/rotation controls failed.");
            Invoke("Undo");
            project=Field<HomeProject>("_project"); floor=project.Items[0]; window=project.Items[1];
            if(floor.Surface.RotationDegrees!=0 || Math.Abs(floor.Surface.Width-1.2f)>.001)
                throw new Exception("Undo did not restore the texture direction independently.");
            Invoke("SelectItem",floor.Id); Control("surface_rotation").Value=90;
            var material=(ShaderMaterial)Root(floor).FindChildren("*","MeshInstance3D",true,false).OfType<MeshInstance3D>().First().MaterialOverride;
            if(!material.GetShaderParameter("mirror_repeat").AsBool()) throw new Exception("Porcelain still samples the grouted tile sheet.");
            var uv=Main.SurfaceUv(new Vector3(1.2f,0,0),Vector3.Up,new SurfaceStyle { Width=.6f,Height=.3f });
            if(uv.DistanceTo(new Vector2(2,0))>.001) throw new Exception("Texture scale is not in physical metres.");
            var rotated=Main.SurfaceUv(new Vector3(1,0,0),Vector3.Up,new SurfaceStyle { RotationDegrees=90 });
            if(rotated.DistanceTo(new Vector2(0,-1))>.001) throw new Exception("Texture rotation is wrong.");
            window.Surface=new SurfaceStyle { Material="homeform-surfaces@1.0.0/white-plaster" };
            Invoke("RebuildItems");
            var meshes=Root(window).FindChildren("*","MeshInstance3D",true,false).OfType<MeshInstance3D>().ToArray();
            if(!meshes.Any(m=>m.MaterialOverride is ShaderMaterial) || !meshes.Any(m=>m.MaterialOverride is BaseMaterial3D b && b.Transparency==BaseMaterial3D.TransparencyEnum.Alpha))
                throw new Exception("Wall material was not applied, or replaced the window glass.");
            var restored=JsonSerializer.Deserialize<HomeProject>(JsonSerializer.Serialize(project))!;
            if(restored.Items[0].Surface.Width!=floor.Surface.Width || restored.Items[0].Surface.RotationDegrees!=90 || restored.Items[1].Surface.Material!=window.Surface.Material)
                throw new Exception("Room serialization lost the surface settings.");
            Invoke("SaveProject",Path.Combine(temporary+"-room.homeform.json"));
            Invoke("LoadProject",Path.Combine(temporary+"-room.homeform.json"));
            project=Field<HomeProject>("_project"); floor=project.Items[0]; window=project.Items[1];
            if(floor.Surface.RotationDegrees!=90 || window.Surface.Material!="homeform-surfaces@1.0.0/white-plaster")
                throw new Exception("Saving and reopening a room lost material selections.");
            var old=JsonSerializer.Deserialize<HomeProject>("{\"Items\":[{\"Kind\":\"wall\"}]}")!;
            if(old.Items[0].Surface.Material!="") throw new Exception("Old room defaults are not solid colors.");
            // The default room shell uses the same materials, including segmented walls.
            project.Room.UseDefaultShell=true; project.Room.FloorSurface=floor.Surface; project.Room.WallSurface=window.Surface;
            Invoke("RebuildRoom");
            if(Field<Node3D>("_roomRoot").FindChildren("*","MeshInstance3D",true,false).OfType<MeshInstance3D>().Count(m=>m.MaterialOverride is ShaderMaterial)<3)
                throw new Exception("Default floor/walls did not receive the selected materials.");
            project.Room.UseDefaultShell=false; Invoke("RebuildRoom");
            Invoke("SelectItem",floor.Id);
            if(DisplayServer.GetName()!="headless")
            {
                var camera=Field<Camera3D>("_camera"); camera.Position=new Vector3(5,4.5f,6); camera.LookAt(new Vector3(0,.7f,0));
                for(int i=0;i<12;i++) await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                GetViewport().GetTexture().GetImage().SavePng(ProjectSettings.GlobalizePath("res://../.tools/surface-materials-preview.png"));
            }
            System.IO.Directory.CreateDirectory(temporary);
            var zip=Path.Combine(temporary,"starter.zip");
            using(var archive=ZipFile.Open(zip,ZipArchiveMode.Create))
                foreach(var file in System.IO.Directory.EnumerateFiles(ProjectSettings.GlobalizePath("res://Materials/Starter")))
                    if(Path.GetExtension(file) is ".jpg" or ".json" or ".txt") archive.CreateEntryFromFile(file,Path.GetFileName(file));
            var installed=MaterialPackStore.Install(zip,temporary);
            MaterialPackStore.Install(zip,temporary);
            if(MaterialPackStore.Catalog(temporary).Count()!=2) throw new Exception("Material ZIP install/catalog failed.");
            var external=MaterialPackStore.Catalog(temporary).First();
            var loaded=(ShaderMaterial)Invoke("SurfaceMaterial",external with { Key="test-external-textures" })!;
            if(loaded.GetShaderParameter("color_map").AsGodotObject() is not ImageTexture externalTexture || externalTexture.GetWidth()!=2048)
                throw new Exception("Installed texture maps could not be loaded from disk.");
            string bad=Path.Combine(temporary,"bad.zip");
            using(var archive=ZipFile.Open(bad,ZipArchiveMode.Create))
                using(var writer=new StreamWriter(archive.CreateEntry("../escape.txt").Open())) writer.Write("escape");
            bool rejected=false;
            try { MaterialPackStore.Install(bad,temporary); } catch(InvalidDataException) { rejected=true; }
            if(!rejected) throw new Exception("Traversal material archive was accepted.");
            string corrupted=Path.Combine(temporary,"corrupted.zip"); System.IO.File.Copy(zip,corrupted);
            using(var archive=ZipFile.Open(corrupted,ZipArchiveMode.Update))
            {
                var entry=archive.GetEntry(installed.Materials[0].Color)!; string name=entry.FullName; entry.Delete();
                using var writer=new StreamWriter(archive.CreateEntry(name).Open()); writer.Write("corrupt texture");
            }
            rejected=false;
            try { MaterialPackStore.Install(corrupted,temporary); } catch(InvalidDataException) { rejected=true; }
            if(!rejected) throw new Exception("A corrupted texture was installed.");
            GD.Print("Surface materials passed: UI selection/scale/rotation, metre UVs, glass preservation, room shell, serialization, legacy defaults, ZIP install, traversal and corruption rejection.");
            GetTree().Quit();
        }
        catch(Exception error) { GD.PushError(error.ToString()); GetTree().Quit(1); }
        finally
        {
            if(System.IO.Directory.Exists(temporary)) System.IO.Directory.Delete(temporary,true);
            if(System.IO.File.Exists(temporary+"-room.homeform.json")) System.IO.File.Delete(temporary+"-room.homeform.json");
        }
    }
}
