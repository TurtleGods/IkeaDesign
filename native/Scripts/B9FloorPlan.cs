using Godot;
using System.Collections.Generic;

namespace Homeform;

// B09F14 DWG architecture block 1025_38P, transformed into drawing coordinates.
// CAD origin (13592.19726, 16841.55506); x right, z down, centimeters to meters.
public static class B9FloorPlan
{
    public static HomeProject Create()
    {
        const float height=3.30f;
        var items=new List<ItemData>();
        var project=new HomeProject {
            Name="B9 平面圖",
            Room=new RoomData { Width=10.5f,Depth=10.6f,Height=height,UseDefaultShell=false },
            Items=items,
            Notes=new() {
                "B09 已依 B09F14建築客變圖.dwg 取代原本圖片描繪版本，牆線、柱與開口採 CAD 座標，單位公分轉公尺。",
                "原點為 CAD (13592.19726, 16841.55506)，向右為 X、向下為 Z；編輯器平移 (-3.8, -3.75) 公尺。",
                "圖面只有平面資料；沿用已確認高度：天花板 330 cm、門 230 cm、窗台 56 cm、窗 166 cm、下方固定玻璃 50 cm、客廳拉門 220 cm。陽台女兒牆 110 cm 為假設。",
                "CAD 建築線與部分尺寸文字不一致，以實際幾何為準：客廳拉門開口 215 cm（文字標示 283）、左上窗 180 cm；柱為四支，移除舊版推測的東南柱。",
                "牆厚採 CAD 雙線距離 12、15、18 cm；門窗位置採框線。圖面註明裝修完成尺寸可能有 5–8 cm 差異。",
                "室內與陽台均為可編輯地板；衛浴器具、雨遮及室外機未建模。原始 DWG 保留於本機，未隨專案發布。"
            }
        };
        ItemData Add(string kind,string name,float x,float z,float w,float d,float h,string color="#d7d1c8") {
            var item=new ItemData {Kind=kind,Name="B9 "+name,X=x/100-3.8f,Z=z/100-3.75f,Width=w/100,Depth=d/100,Height=h,Color=color};items.Add(item);return item;
        }
        void Floor(string name,float x1,float z1,float x2,float z2,string label="",bool outdoor=false) {
            var item=Add("floorzone",name,(x1+x2)/2,(z1+z2)/2,x2-x1,z2-z1,.04f,outdoor?"#929d96":"#aa9f92");item.PlanLabel=label;item.IsOutdoor=outdoor;
        }
        ItemData Segment(string kind,string name,float x1,float z1,float x2,float z2,float thickness=12) {
            var delta=new Vector2(x2-x1,z2-z1);var item=Add(kind,name,(x1+x2)/2,(z1+z2)/2,delta.Length(),thickness,height);item.Rotation=-delta.Angle();if(kind is "doorway" or "windowwall" or "slidingdoor") item.Width+=.02f;return item;
        }
        void Wall(string name,float x1,float z1,float x2,float z2,float t=12) => Segment("wall",name,x1,z1,x2,z2,t);
        void Door(string name,float x1,float z1,float x2,float z2,float t=12) {
            var item=Segment("doorway",name,x1,z1,x2,z2,t);item.OpeningWidth=new Vector2(x2-x1,z2-z1).Length()/100;item.OpeningHeight=2.30f;
        }
        void Window(string name,float x1,float z1,float x2,float z2) {
            var item=Segment("windowwall",name,x1,z1,x2,z2,15);item.OpeningWidth=new Vector2(x2-x1,z2-z1).Length()/100;item.OpeningHeight=1.66f;item.SillHeight=.56f;item.FixedGlassHeight=.50f;
        }
        Floor("左上臥室地板",15,1,286,301,"臥室 1");
        Floor("左上臥室凹入區",286,125.5f,443,213.5f);
        Floor("左上臥室下方凹入區",286,213.5f,321,301);
        Floor("上方浴室地板",298,-126.5f,443,125.5f,"浴室 1");
        Floor("臥室前廳",321,213.5f,443,315.5f);
        Floor("右上臥室地板",433,1,660,315.5f,"臥室 3");
        Floor("左中臥室地板",15,313,321,513,"臥室 2");
        Floor("走道地板",321,313,445,554.5f);
        Floor("下方浴室地板",445,327.5f,645,542.5f,"浴室 2");
        Floor("客餐廳地板",15,525,433,819.5f,"客廳／餐廳");
        Floor("客廳東側過渡帶",433,554.5f,645,796);
        Floor("玄關地板",645,661,885,851,"玄關");
        Floor("廚房地板",645,394,885,649,"廚房");
        Floor("左陽台地板",-110,561,0,776,"陽台",true);
        Floor("右陽台地板",675,96,825.5f,379,"工作陽台",true);
        Floor("客廳拉門門檻",0,561,15,776);
        Floor("工作陽台門檻",725.5f,379,815.5f,394);
        Wall("左上北牆",7.5f,-6.5f,290.5f,-6.5f,15);
        Wall("左上西側牆垛",7.5f,1,7.5f,71,15);
        Window("左上西窗 180 cm",7.5f,71,7.5f,251);
        Wall("左上西側下牆垛",7.5f,251,7.5f,336,15);
        Wall("左上南隔間牆",15,307,327,307);
        Wall("上方浴室西牆",290.5f,-134,290.5f,119.5f,15);
        Wall("上方浴室凹入牆",290.5f,119.5f,358,119.5f);
        Door("上方浴室門 85 cm",358,119.5f,443,119.5f);
        Wall("上方浴室北牆垛",290.5f,-134,363,-134,15);
        Window("上方浴室北窗 80 cm",363,-134,443,-134);
        Wall("上方浴室東牆",450.5f,-134,450.5f,1,15);
        Wall("浴室與右上臥室隔間",449,1,449,219.5f);
        Wall("左上入口轉角牆",327,307,327,219.5f);
        Wall("左上入口牆垛",327,219.5f,343,219.5f);
        Door("左上臥室門 90 cm",343,219.5f,433,219.5f);
        Door("右上西門 90 cm",439,225.5f,439,315.5f);
        Wall("右上北牆垛西",450.5f,-6.5f,481.5f,-6.5f,15);
        Window("右上北窗 140 cm",481.5f,-6.5f,621.5f,-6.5f);
        Wall("右上北牆垛東",621.5f,-6.5f,667.5f,-6.5f,15);
        Wall("右上東牆 328 cm",667.5f,1,667.5f,329,15);
        Wall("右上臥室南牆",445,321.5f,660,321.5f);
        Window("左中西窗 140 cm",7.5f,336,7.5f,476);
        Wall("左中西側下牆垛",7.5f,476,7.5f,561,15);
        Wall("左中南牆",15,519,327,519);
        Wall("左中東牆上段",327,313,327,373);
        Door("左中東門 90 cm",327,373,327,463);
        Wall("左中東牆下段",327,463,327,519);
        Wall("下方浴室西牆上段",439,327.5f,439,387.5f);
        Door("下方浴室西門 85 cm",439,387.5f,439,472.5f);
        Wall("下方浴室西牆下段",439,472.5f,439,548.5f);
        Wall("下方浴室南牆",439,548.5f,651,548.5f);
        Wall("下方浴室東牆",651,394,651,548.5f);
        Window("下方浴室東窗 50 cm",667.5f,329,667.5f,379);
        var sliding=Segment("slidingdoor","客廳西側玻璃拉門 215 cm",7.5f,561,7.5f,776,15);
        sliding.OpeningWidth=2.15f;sliding.OpeningHeight=2.20f;sliding.SillHeight=0;
        Wall("客廳西側下牆",7.5f,776,7.5f,828.5f,15);
        Wall("客廳南牆",7.5f,828.5f,670,828.5f,18);
        Wall("玄關南牆西",670,858.5f,725,858.5f,15);
        Door("大門 120 cm",725,858.5f,845,858.5f,15);
        Wall("玄關南牆東",845,858.5f,892.5f,858.5f,15);
        Wall("廚房北牆西",651,386.5f,725.5f,386.5f,15);
        Door("陽台廚房門 90 cm",725.5f,386.5f,815.5f,386.5f,15);
        Wall("廚房北牆東",815.5f,386.5f,892.5f,386.5f,15);
        Wall("廚房東牆",892.5f,394,892.5f,686,15);
        Wall("廚房南牆",651,655,885,655);
        Door("廚房入口 90 cm",651,559,651,649);
        Window("玄關東窗 120 cm",892.5f,686,892.5f,806);
        Wall("玄關東側下牆",892.5f,806,892.5f,858.5f,15);
        Add("column","西北柱 120 x 80 cm",-45,-39,120,80,height,"#8d9186");
        Add("column","東北柱 80 x 120 cm",680,-59,80,120,height,"#8d9186");
        Add("column","西南柱 120 x 80 cm",-45,816,120,80,height,"#8d9186");
        Add("column","玄關柱 120 x 80 cm",665,836,120,80,height,"#8d9186");
        Add("wall","左陽台女兒牆",-117.5f,668.5f,15,245,1.10f,"#929d96");
        Add("wall","左陽台南側牆",-55,783.5f,110,15,1.10f,"#929d96");
        Add("wall","右陽台女兒牆",833,237.5f,15,283,1.10f,"#929d96");
        Add("wall","右陽台北側牆",750,88.5f,150,15,1.10f,"#929d96");
        Add("cabinet","廚房檯面",855,521.5f,60,255,.90f,"#d5d0c4");
        return project;
    }
}
