using Godot;
using Homeform;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.Json.Nodes;

public partial class Smoke : Node
{
    public override void _Ready() => CallDeferred(nameof(Run));

    public void Run()
    {
        try
        {
            var scene = GD.Load<PackedScene>("res://Main.tscn");
            var editor = scene.Instantiate<Main>();
            typeof(Main).GetField("_project",BindingFlags.Instance|BindingFlags.NonPublic)!.SetValue(editor,new HomeProject());
            typeof(Main).GetField("_topView",BindingFlags.Instance|BindingFlags.NonPublic)!.SetValue(editor,false);
            AddChild(editor);
            var folder = Path.GetFullPath(ProjectSettings.GlobalizePath("res://../.tools/smoke"));
            Directory.CreateDirectory(folder);
            var imagePath = Path.Combine(folder,"product.png");
            var image = Image.CreateEmpty(64,64,false,Image.Format.Rgba8);
            image.Fill(Colors.White);
            for(int y=10;y<54;y++)for(int x=14;x<50;x++)image.SetPixel(x,y,new Color("#567d62"));
            if(image.SavePng(imagePath)!=Error.Ok)throw new Exception("Unable to create test image.");

            Invoke(editor,"ImportAsset",imagePath,"photo");
            var data=GetProject(editor);
            if(data.Items.Count!=5||data.Items.Last().Kind!="photo")throw new Exception("Photo import failed.");
            var photoId=data.Items.Last().Id;
            var itemNodes=(Dictionary<string,Node3D>)typeof(Main).GetField("_itemNodes",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(editor)!;
            var photoRoot=itemNodes[photoId];
            var photoSurfaces=photoRoot.GetChildren().OfType<MeshInstance3D>().Where(mesh=>mesh.Mesh is ArrayMesh).ToArray();
            if(photoSurfaces.Length!=3||!photoSurfaces.Any(mesh=>mesh.Mesh.GetAabb().Position.Z<-.04f&&mesh.Mesh.GetAabb().Size.Z<.001f))
                throw new Exception("Photo extrusion is missing its closed rear surface.");
            var visibleBounds=photoSurfaces[0].Mesh.GetAabb();
            if(Math.Abs(visibleBounds.Size.X-data.Items.Last().Width)>.02f||
                Math.Abs(visibleBounds.Size.Y-data.Items.Last().Height)>.02f||
                Math.Abs(visibleBounds.Position.Y)>.02f)
                throw new Exception("Photo object size includes image margins instead of visible geometry.");
            var cutout=Image.CreateEmpty(64,64,false,Image.Format.Rgba8);
            cutout.Fill(Colors.Transparent);
            for(int y=8;y<54;y++)for(int x=8;x<56;x++)
                if(x<19||x>44||y>42)cutout.SetPixel(x,y,new Color("#567d62"));
            var outlineArgs=new object?[]{cutout,null,null};
            var outlined=(bool)typeof(Main).GetMethod("TryPhotoOutline",BindingFlags.Static|BindingFlags.NonPublic)!.Invoke(null,outlineArgs)!;
            var outline=(Vector2[])outlineArgs[1]!;
            if(!outlined||outline.Length<6||Geometry2D.IsPointInPolygon(new Vector2(32,20),outline)||
                !Geometry2D.IsPointInPolygon(new Vector2(13,20),outline))
                throw new Exception("Photo outline lost the concave cutout.");
            using var productWithShadow=Image.CreateEmpty(64,64,false,Image.Format.Rgba8);
            productWithShadow.Fill(new Color(.97f,.97f,.97f));
            for(int y=15;y<51;y++)for(int x=8;x<51;x++)
                productWithShadow.SetPixel(x,y,new Color(.85f,.81f,.76f));
            for(int y=40;y<51;y++)for(int x=51;x<64;x++)
                productWithShadow.SetPixel(x,y,new Color(.65f,.65f,.65f));
            var shadowArgs=new object?[]{productWithShadow,null,null};
            if(!(bool)typeof(Main).GetMethod("TryPhotoOutline",BindingFlags.Static|BindingFlags.NonPublic)!.Invoke(null,shadowArgs)! ||
                ((Vector2[])shadowArgs[1]!).Max(point=>point.X)>54)
                throw new Exception("Product photo outline includes the neutral floor shadow.");
            var productPage = new Uri("https://www.ikea.com/us/en/p/example/");
            var productHtml = Encoding.UTF8.GetBytes("<html><head><meta content='/images/product.jpg?size=large&amp;bg=white' property='og:image'></head></html>");
            if(!ProductImagePage.TryFindImageUrl(productPage,productHtml,out var productImage) ||
                productImage.ToString()!="https://www.ikea.com/images/product.jpg?size=large&bg=white")
                throw new Exception("Product page image URL extraction failed.");
            Invoke(editor,"AddItem","doorway","Door opening");
            Invoke(editor,"AddItem","windowwall","Window wall");
            if(data.Items.Count!=7||itemNodes[data.Items.Last().Id].GetChildren().OfType<MeshInstance3D>().Count()<4)
                throw new Exception("Door/window wall generation failed.");
            Invoke(editor,"AddRoomOpening","Back",false);
            Invoke(editor,"AddRoomOpening","Left",true);
            if(data.Room.Openings.Count!=2)throw new Exception("Exterior wall opening controls failed.");
            var roomRoot=(Node3D)typeof(Main).GetField("_roomRoot",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(editor)!;
            bool backDoorIsSolid=roomRoot.GetChildren().OfType<MeshInstance3D>().Any(mesh =>
                mesh.Mesh is BoxMesh box && Math.Abs(mesh.Position.Z+data.Room.Depth/2)<.001f &&
                Math.Abs(mesh.Position.X)<box.Size.X/2 && mesh.Position.Y-box.Size.Y/2<1 && mesh.Position.Y+box.Size.Y/2>1);
            if(backDoorIsSolid)throw new Exception("Exterior doorway was not cut out of the wall.");
            if(!roomRoot.GetChildren().OfType<MeshInstance3D>().Any(mesh =>
                mesh.MaterialOverride is StandardMaterial3D material && material.Transparency==BaseMaterial3D.TransparencyEnum.Alpha))
                throw new Exception("Exterior window glass was not generated.");
            foreach(var kind in new[]{"sink","cooktop","fridge"})
            {
                Invoke(editor,"AddItem",kind,kind);
                if(itemNodes[data.Items.Last().Id].GetChildren().OfType<MeshInstance3D>().Count()<4)
                    throw new Exception($"Kitchen module {kind} was not generated.");
            }
            Invoke(editor,"AddItem","floorzone","Floor area");
            var floor=data.Items.Last();
            if(floor.Height!=.04f||itemNodes[floor.Id].GetChildren().OfType<MeshInstance3D>().Count()==0)
                throw new Exception("Floor area was not generated.");
            Invoke(editor,"AddItem","ceilingpanel","Ceiling panel");
            var ceiling=data.Items.Last();
            if(Math.Abs(itemNodes[ceiling.Id].Position.Y-data.Room.Height)>.001f)
                throw new Exception("Ceiling panel elevation is incorrect.");
            var savePath=Path.Combine(folder,"Test.homeform.json");
            Invoke(editor,"SaveProject",savePath);
            if(!System.IO.File.Exists(savePath)||!Directory.Exists(Path.Combine(folder,"Test.homeform_assets")))throw new Exception("Project save failed.");
            Invoke(editor,"LoadProject",savePath);
            var reopened=GetProject(editor);
            if(reopened.Items.Count!=12||reopened.Room.Openings.Count!=2||
                Math.Abs(reopened.Items.First(x=>x.Id==ceiling.Id).Y-reopened.Room.Height)>.001f||
                !System.IO.File.Exists(reopened.Items.First(x=>x.Id==photoId).AssetPath))throw new Exception("Project reload failed.");
            Invoke(editor,"AddItem","sofa","Sofa");
            var sofa = reopened.Items.Last();
            if(sofa.Kind!="sofa" || Math.Abs(sofa.Width-2f)>.001f ||
                Math.Abs(sofa.Depth-.9f)>.001f || Math.Abs(sofa.Height-.78f)>.001f ||
                itemNodes[sofa.Id].GetChildren().OfType<MeshInstance3D>().Count()<6)
                throw new Exception("Sofa creation failed.");
            Invoke(editor,"SaveProject",savePath);
            // Existing rooms using the retired sample keep their dimensions and placement.
            var legacy = JsonNode.Parse(System.IO.File.ReadAllText(savePath))!;
            legacy["Items"]!.AsArray().Last()!["Kind"] = "catalogsofa";
            System.IO.File.WriteAllText(savePath,legacy.ToJsonString());
            Invoke(editor,"LoadProject",savePath);
            var migrated = GetProject(editor).Items.Last();
            if(migrated.Kind!="sofa" || migrated.Width!=sofa.Width || migrated.Depth!=sofa.Depth ||
                migrated.Height!=sofa.Height || migrated.X!=sofa.X || migrated.Z!=sofa.Z)
                throw new Exception("Retired sofa migration changed its dimensions or placement.");
            Invoke(editor,"ShowObjects");
            var left=(Control)typeof(Main).GetField("_left",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(editor)!;
            if(left.FindChildren("*","Button",true,false).OfType<Button>().Any(button=>button.Text.Contains("204 cm")))
                throw new Exception("The retired sofa is still available in the object catalog.");
            Invoke(editor,"SelectItem",photoId);
            var glbPath=Path.Combine(folder,"photo-object.glb");
            Invoke(editor,"ExportItem",photoId,glbPath);
            var state=new GltfState();
            var document=new GltfDocument();
            if(!System.IO.File.Exists(glbPath)||document.AppendFromFile(glbPath,state)!=Error.Ok)
                throw new Exception("Photo object GLB export failed.");
            var exported=document.GenerateScene(state) as Node3D;
            if(exported==null||exported.FindChildren("*","MeshInstance3D",true,false).Count!=3)
                throw new Exception("Exported GLB includes selection geometry or is missing the photo surfaces.");
            var textured=exported.FindChildren("*","MeshInstance3D",true,false).OfType<MeshInstance3D>().Any(mesh=>
                mesh.Mesh!=null&&Enumerable.Range(0,mesh.Mesh.GetSurfaceCount()).Any(surface=>
                    mesh.Mesh.SurfaceGetMaterial(surface) is StandardMaterial3D material && material.AlbedoTexture!=null));
            if(!textured)throw new Exception("Exported photo GLB lost its image texture.");
            exported.Free();
            Invoke(editor,"ImportAsset",glbPath,"model");
            var importedModel=GetProject(editor).Items.Last();
            var originalPhoto=GetProject(editor).Items.First(x=>x.Id==photoId);
            if(importedModel.Kind!="model"||Math.Abs(importedModel.Width-originalPhoto.Width)>.02f||
                Math.Abs(importedModel.Height-originalPhoto.Height)>.02f||Math.Abs(importedModel.Depth-originalPhoto.Depth)>.02f)
                throw new Exception("Exported GLB lost its original dimensions when imported.");
            var libraryDir=Path.Combine(folder,"model-library-"+Guid.NewGuid().ToString("N"));
            Invoke(editor,"SaveItemToLibrary",photoId,libraryDir);
            var savedModel=Directory.GetFiles(libraryDir,"*.glb").Single();
            int beforeLibraryImport=GetProject(editor).Items.Count;
            Invoke(editor,"ImportLibraryModel",savedModel);
            if(GetProject(editor).Items.Count!=beforeLibraryImport+1||GetProject(editor).Items.Last().Name!=GetProject(editor).Items.First(x=>x.Id==photoId).Name||
                Math.Abs(GetProject(editor).Items.Last().Width-importedModel.Width)>.01f)
                throw new Exception("Saved library model was not available for reuse.");
            var fixtureGlb=ProjectSettings.GlobalizePath("res://../model-packs/starter/models/micke-white-80354276-approx.glb");
            Invoke(editor,"ImportAsset",fixtureGlb,"model");
            var fixtureModel=GetProject(editor).Items.Last();
            if(Math.Abs(fixtureModel.Width-1.05f)>.02f||Math.Abs(fixtureModel.Height-.75f)>.02f||Math.Abs(fixtureModel.Depth-.5f)>.02f)
                throw new Exception("Imported GLB did not preserve its catalog dimensions.");
            GD.Print("Homeform smoke passed: concave photo extrusion, reusable GLB export and model library, wall openings, floor/ceiling areas, kitchen modules, save, reopen, asset copy, default light, retired sofa migration.");
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();
            GetTree().Quit(0);
        }
        catch(Exception ex){GD.PushError(ex.ToString());GetTree().Quit(1);}
    }

    private static HomeProject GetProject(Main editor)
        => (HomeProject)typeof(Main).GetField("_project",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(editor)!;

    private static void Invoke(Main editor,string name,params object[] args)
        => typeof(Main).GetMethod(name,BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(editor,args);
}
