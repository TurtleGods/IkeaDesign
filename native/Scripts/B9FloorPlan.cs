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
            Name = "B9 平面圖",
            Room = new RoomData { Width = 10.4f, Depth = 10.5f, Height = height, UseDefaultShell = false },
            Items = items,
            Notes = new()
            {
                "B9 平面圖依提供的圖面描繪，圖上尺寸以公分解讀。",
                "已確認的高度：天花板 330 cm、門 230 cm、窗台 56 cm、窗 166 cm、下方固定玻璃 50 cm。",
                "客廳西側開口為寬 283 cm、高 220 cm 的落地玻璃拉門，沒有窗台與下方固定窗，假設為兩片拉門。",
                "主要尺寸基準：左上北牆 271 cm、左上南牆 306 cm、左中房間 319 cm、右上房間 209 x 314 cm、下方浴室 212 x 230 cm、廚房南牆 240 cm、客廳南牆 590 cm。",
                "圖面尺寸無法構成完全閉合的測量。牆面對齊、未標示的窗寬、陽台位移與上方浴室範圍皆為近似值，仍可編輯。門的開啟弧線僅為示意。",
                "未標示的隔間牆厚度為 12 cm，外牆為 15 cm。未標示的窗淨寬依圖面估計，不代表現場實測。",
                "柱子採用圖上可辨識的 81、120、80、55 與 83 cm 標註，其餘柱邊為推測。590 cm 的客廳牆止於玄關柱。"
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
        Floor("B9 左上臥室地板",0,0,2.71f,3.10f,label:"臥室 1");
        Floor("B9 左上臥室凹入區",2.71f,1.24f,1.54f,1.01f);
        Floor("B9 左上臥室下方凹入區",2.71f,2.25f,.35f,.85f);
        Floor("B9 上方浴室地板",2.71f,-1.32f,1.54f,2.56f,"#adaea6","浴室 1");
        Floor("B9 臥室前廳",3.06f,2.25f,1.19f,.89f);
        Floor("B9 右上臥室地板",4.25f,0,2.09f,3.14f,label:"臥室 3");
        Floor("B9 左中臥室地板",0,3.22f,3.19f,2.15f,label:"臥室 2");
        Floor("B9 走道地板",3.19f,3.14f,1.03f,2.35f);
        Floor("B9 下方浴室地板",4.22f,3.19f,2.12f,2.30f,"#adaea6","浴室 2");
        Floor("B9 客餐廳地板",0,5.49f,6.34f,2.79f,label:"客廳／餐廳");
        Floor("B9 客廳過渡帶",0,5.37f,4.22f,.12f);
        Floor("B9 廚房地板",6.34f,3.79f,2.40f,2.55f,"#b7ad99","廚房");
        Floor("B9 玄關地板",6.34f,6.34f,2.40f,1.94f);
        Floor("B9 左陽台地板",-1.20f,5.45f,1.20f,2.83f,"#929d96",outdoor:true);
        Floor("B9 右陽台地板",6.34f,.96f,1.56f,2.83f,"#929d96","陽台",outdoor:true);

        Wall("B9 左上北牆 271 cm",0,0,2.71f,0,.15f);
        // Match the 70/190/50 cm west elevation with separate solid segments.
        Wall("B9 左上西側牆垛 70 cm",0,0,0,.70f,.15f);
        Window("B9 左上西窗 190 cm",0,.68f,0,2.62f,1.90f);
        Wall("B9 左上西側牆垛 50 cm",0,2.60f,0,3.10f,.15f);
        Wall("B9 左上南隔間牆 306 cm",0,3.16f,3.06f,3.16f);
        Wall("B9 上方浴室西牆 124 cm",2.71f,0,2.71f,1.24f);
        Wall("B9 上方浴室凹入牆 72 cm",2.71f,1.24f,3.43f,1.24f);
        Door("B9 上方浴室門",4.25f,1.24f,3.43f,1.24f,.80f);
        Wall("B9 左上入口轉角牆",3.06f,1.86f,3.06f,2.25f);
        Door("B9 左上臥室門 80 cm",4.25f,2.25f,3.06f,2.25f);
        Wall("B9 左上東隔間牆",3.06f,2.25f,3.06f,3.16f);

        Wall("B9 上方浴室外西牆",2.71f,-1.32f,2.71f,0,.15f);
        Window("B9 上方浴室北窗（估計）",2.71f,-1.32f,4.25f,-1.32f,.72f);
        Wall("B9 上方浴室東牆",4.25f,-1.32f,4.25f,2.25f,.15f);
        Door("B9 上方淋浴隔間",2.71f,-.48f,4.25f,-.48f,.70f);
        Window("B9 右上北牆 209 cm",4.25f,0,6.34f,0,1.35f);
        Wall("B9 右上東牆 314 cm",6.34f,0,6.34f,3.14f,.15f);
        Door("B9 右上西門",4.25f,3.14f,4.25f,2.25f);
        Wall("B9 右上南牆",4.25f,3.14f,6.34f,3.14f);

        Window("B9 左中西窗（估計）",0,3.22f,0,5.37f,1.44f);
        Wall("B9 左中南牆 319 cm",0,5.43f,3.19f,5.43f);
        Door("B9 左中東門 80 cm",3.19f,3.22f,3.19f,5.37f);
        Wall("B9 下方浴室北牆 212 cm",4.22f,3.19f,6.34f,3.19f);
        Door("B9 下方浴室西門 85 cm",4.22f,5.49f,4.22f,3.19f,.85f);
        Wall("B9 下方浴室東牆",6.34f,3.19f,6.34f,5.49f);
        Wall("B9 下方浴室南牆",4.22f,5.49f,6.34f,5.49f);
        Door("B9 淋浴隔間開口",5.40f,3.19f,5.40f,4.84f,.70f);

        var livingDoor=Segment("slidingdoor","B9 客廳西側玻璃拉門 283 cm",0,5.43f,0,8.30f,.15f);
        livingDoor.OpeningWidth=2.83f;
        livingDoor.OpeningHeight=2.20f;
        livingDoor.SillHeight=0;
        Wall("B9 客廳南牆 590 cm",0,8.28f,5.90f,8.28f,.15f);
        Wall("B9 廚房北側牆垛 69 cm",6.34f,3.79f,7.03f,3.79f);
        Door("B9 陽台廚房門 80 cm",7.01f,3.79f,7.85f,3.79f);
        Wall("B9 廚房東北轉角牆",7.83f,3.79f,8.74f,3.79f);
        Wall("B9 廚房東牆 255 cm",8.74f,3.79f,8.74f,6.34f,.15f);
        Wall("B9 廚房南牆 240 cm",6.34f,6.34f,8.74f,6.34f);
        // The west kitchen access remains open to the entrance hall below the bathroom.
        Window("B9 玄關東窗 120 cm",8.74f,6.34f,8.74f,8.28f,1.20f);
        Door("B9 大門（估計）110 cm",7.10f,8.28f,8.34f,8.28f,1.10f);

        Add("column","B9 西北柱（估計）120 x 80 cm",-.60f,-.40f,1.20f,.80f,height,"#8d9186");
        Add("column","B9 東北柱 寬 81 cm",6.745f,-.575f,.81f,1.15f,height,"#8d9186");
        Add("column","B9 西南柱 120 x 80 cm",-.60f,8.40f,1.20f,.80f,height,"#8d9186");
        Add("column","B9 玄關柱 120 x 80 cm",6.50f,8.40f,1.20f,.80f,height,"#8d9186");
        Add("column","B9 東南柱 55 x 83 cm",8.615f,8.415f,.55f,.83f,height,"#8d9186");
        Add("wall","B9 左陽台女兒牆",-1.20f,6.865f,.10f,2.83f,1.10f,"#929d96");
        Add("wall","B9 右陽台女兒牆",7.90f,2.375f,.10f,2.83f,1.10f,"#929d96");
        Wall("B9 右陽台北側轉角牆",6.34f,.96f,7.90f,.96f,.10f);
        return project;
    }
}
