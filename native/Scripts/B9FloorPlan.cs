using Godot;
using System.Collections.Generic;

namespace Homeform;

// Plan dimensions are centimeters converted to meters. Coordinates run right and down
// from the upper-left bedroom's north-west interior corner. The raster is schematic,
// so readable dimension strings take priority over pixel distances.
public static class B9FloorPlan
{
    public static HomeProject Create()
    {
        const float height = 3.30f;
        var items = new List<ItemData>();
        var project = new HomeProject
        {
            Name = "B9 floor plan",
            Room = new RoomData { Width = 10.4f, Depth = 10.5f, Height = height, UseDefaultShell = false },
            Items = items,
            Notes = new()
            {
                "B9 plan traced from the supplied image. Drawing dimensions are interpreted as centimeters.",
                "Confirmed heights: ceiling 330 cm, doors 230 cm, sill 56 cm, windows 166 cm, lower fixed glass 50 cm.",
                "Living west opening is a 283 cm wide, 220 cm high floor-level sliding glass door with no sill or fixed lower window section. Two sliding panels are assumed.",
                "Main dimension anchors: upper-left north wall 271 cm, upper-left south wall 306 cm, middle-left room 319 cm, upper-right room 209 x 314 cm, lower bathroom 212 x 230 cm, kitchen south wall 240 cm, living south wall 590 cm.",
                "Raster dimensions do not form a fully closed survey. Wall alignment, unlabelled window widths, balcony offsets and upper bathroom footprint are approximate and remain editable. Door swing arcs are schematic.",
                "Unlabelled partition thickness is 12 cm, exterior thickness 15 cm. Unlabelled window clear widths are estimated from the drawing. No site measurement is implied.",
                "Columns use readable 81, 120, 80, 55 and 83 cm annotations where applicable. Other column edges are inferred. The 590 cm living wall terminates at the entrance column."
            }
        };

        ItemData Add(string kind, string name, float x, float z, float width, float depth, float itemHeight, string color)
        {
            var item = new ItemData { Kind=kind, Name=name, X=x-3.8f, Z=z-3.75f, Width=width, Depth=depth, Height=itemHeight, Color=color };
            items.Add(item);
            return item;
        }
        void Floor(string name,float x,float z,float width,float depth,string color="#ae8965",string label="",bool outdoor=false)
        {
            var item=Add("floorzone",name,x+width/2,z+depth/2,width,depth,.04f,color);
            item.PlanLabel=label;
            item.IsOutdoor=outdoor;
        }
        ItemData Segment(string kind,string name,float x1,float z1,float x2,float z2,float thickness=.12f)
        {
            var delta = new Vector2(x2-x1,z2-z1);
            var item = Add(kind,name,(x1+x2)/2,(z1+z2)/2,delta.Length(),thickness,height,"#b9b5a2");
            item.Rotation = -delta.Angle();
            return item;
        }
        void Wall(string name,float x1,float z1,float x2,float z2,float thickness=.12f)
            => Segment("wall",name,x1,z1,x2,z2,thickness);
        void Window(string name,float x1,float z1,float x2,float z2,float opening)
        {
            var item = Segment("windowwall",name,x1,z1,x2,z2,.15f);
            item.OpeningWidth=opening;
            item.OpeningHeight=1.66f;
            item.SillHeight=.56f;
            item.FixedGlassHeight=.50f;
        }
        void Door(string name,float x1,float z1,float x2,float z2,float opening=.80f)
        {
            var item = Segment("doorway",name,x1,z1,x2,z2);
            item.OpeningWidth=opening;
            item.OpeningHeight=2.30f;
        }

        // Separate floor rectangles preserve balcony and entrance setbacks.
        Floor("B9 upper-left bedroom floor",0,0,2.71f,3.10f,label:"Bedroom 1");
        Floor("B9 upper-left bedroom recess",2.71f,1.24f,1.54f,1.01f);
        Floor("B9 upper-left bedroom lower recess",2.71f,2.25f,.35f,.85f);
        Floor("B9 upper bathroom floor",2.71f,-1.32f,1.54f,2.56f,"#adaea6","Bath 1");
        Floor("B9 bedroom lobby",3.06f,2.25f,1.19f,.89f);
        Floor("B9 upper-right bedroom floor",4.25f,0,2.09f,3.14f,label:"Bedroom 3");
        Floor("B9 middle-left bedroom floor",0,3.22f,3.19f,2.15f,label:"Bedroom 2");
        Floor("B9 hall floor",3.19f,3.14f,1.03f,2.35f);
        Floor("B9 lower bathroom floor",4.22f,3.19f,2.12f,2.30f,"#adaea6","Bath 2");
        Floor("B9 living and dining floor",0,5.49f,6.34f,2.79f,label:"Living / dining");
        Floor("B9 living transition",0,5.37f,4.22f,.12f);
        Floor("B9 kitchen floor",6.34f,3.79f,2.40f,2.55f,"#b7ad99","Kitchen");
        Floor("B9 entrance hall floor",6.34f,6.34f,2.40f,1.94f);
        Floor("B9 left balcony floor",-1.20f,5.45f,1.20f,2.83f,"#929d96",outdoor:true);
        Floor("B9 right balcony floor",6.34f,.96f,1.56f,2.83f,"#929d96","Balcony",outdoor:true);

        Wall("B9 upper-left north wall 271 cm",0,0,2.71f,0,.15f);
        // Match the 70/190/50 cm west elevation with separate solid segments.
        Wall("B9 upper-left west pier 70 cm",0,0,0,.70f,.15f);
        Window("B9 upper-left west window 190 cm",0,.68f,0,2.62f,1.90f);
        Wall("B9 upper-left west pier 50 cm",0,2.60f,0,3.10f,.15f);
        Wall("B9 upper-left south partition 306 cm",0,3.16f,3.06f,3.16f);
        Wall("B9 upper bathroom west wall 124 cm",2.71f,0,2.71f,1.24f);
        Wall("B9 upper bathroom recess 72 cm",2.71f,1.24f,3.43f,1.24f);
        Door("B9 upper bathroom door",4.25f,1.24f,3.43f,1.24f,.80f);
        Wall("B9 upper-left entrance return",3.06f,1.86f,3.06f,2.25f);
        Door("B9 upper-left bedroom door 80 cm",4.25f,2.25f,3.06f,2.25f);
        Wall("B9 upper-left east partition",3.06f,2.25f,3.06f,3.16f);

        Wall("B9 upper bathroom outer west",2.71f,-1.32f,2.71f,0,.15f);
        Window("B9 upper bathroom north window estimated",2.71f,-1.32f,4.25f,-1.32f,.72f);
        Wall("B9 upper bathroom east wall",4.25f,-1.32f,4.25f,2.25f,.15f);
        Door("B9 upper shower partition",2.71f,-.48f,4.25f,-.48f,.70f);
        Window("B9 upper-right north wall 209 cm",4.25f,0,6.34f,0,1.35f);
        Wall("B9 upper-right east wall 314 cm",6.34f,0,6.34f,3.14f,.15f);
        Door("B9 upper-right west door",4.25f,3.14f,4.25f,2.25f);
        Wall("B9 upper-right south wall",4.25f,3.14f,6.34f,3.14f);

        Window("B9 middle-left west window estimated",0,3.22f,0,5.37f,1.44f);
        Wall("B9 middle-left south wall 319 cm",0,5.43f,3.19f,5.43f);
        Door("B9 middle-left east door 80 cm",3.19f,3.22f,3.19f,5.37f);
        Wall("B9 lower bathroom north wall 212 cm",4.22f,3.19f,6.34f,3.19f);
        Door("B9 lower bathroom west door 85 cm",4.22f,5.49f,4.22f,3.19f,.85f);
        Wall("B9 lower bathroom east wall",6.34f,3.19f,6.34f,5.49f);
        Wall("B9 lower bathroom south wall",4.22f,5.49f,6.34f,5.49f);
        Door("B9 shower partition opening",5.40f,3.19f,5.40f,4.84f,.70f);

        var livingDoor=Segment("slidingdoor","B9 living west sliding glass door 283 cm",0,5.43f,0,8.30f,.15f);
        livingDoor.OpeningWidth=2.83f;
        livingDoor.OpeningHeight=2.20f;
        livingDoor.SillHeight=0;
        Wall("B9 living south wall 590 cm",0,8.28f,5.90f,8.28f,.15f);
        Wall("B9 kitchen north pier 69 cm",6.34f,3.79f,7.03f,3.79f);
        Door("B9 balcony kitchen door 80 cm",7.01f,3.79f,7.85f,3.79f);
        Wall("B9 kitchen north-east return",7.83f,3.79f,8.74f,3.79f);
        Wall("B9 kitchen east wall 255 cm",8.74f,3.79f,8.74f,6.34f,.15f);
        Wall("B9 kitchen south wall 240 cm",6.34f,6.34f,8.74f,6.34f);
        // The west kitchen access remains open to the entrance hall below the bathroom.
        Window("B9 entrance east window 120 cm",8.74f,6.34f,8.74f,8.28f,1.20f);
        Door("B9 main entrance estimated 110 cm",7.10f,8.28f,8.34f,8.28f,1.10f);

        Add("column","B9 north-west column estimated 120 x 80 cm",-.60f,-.40f,1.20f,.80f,height,"#8d9186");
        Add("column","B9 north-east column 81 cm wide",6.745f,-.575f,.81f,1.15f,height,"#8d9186");
        Add("column","B9 south-west column 120 x 80 cm",-.60f,8.40f,1.20f,.80f,height,"#8d9186");
        Add("column","B9 entrance column 120 x 80 cm",6.50f,8.40f,1.20f,.80f,height,"#8d9186");
        Add("column","B9 south-east column 55 x 83 cm",8.615f,8.415f,.55f,.83f,height,"#8d9186");
        Add("wall","B9 left balcony parapet",-1.20f,6.865f,.10f,2.83f,1.10f,"#929d96");
        Add("wall","B9 right balcony parapet",7.90f,2.375f,.10f,2.83f,1.10f,"#929d96");
        Wall("B9 right balcony north return",6.34f,.96f,7.90f,.96f,.10f);
        return project;
    }
}
