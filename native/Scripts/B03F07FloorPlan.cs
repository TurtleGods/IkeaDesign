using Godot;
using System.Collections.Generic;

namespace Homeform;

// Traced from the architecture block of "B03F07_1(客變後).dwg". Drawing units are
// centimeters, converted here to meters. Coordinates run right and down from the
// north-west column's outer corner, so every number below can be checked against the DWG.
public static class B03F07FloorPlan
{
	public static HomeProject Create()
	{
		const float height = 3.30f;
		var items = new List<ItemData>();
		var project = new HomeProject
		{
			Name = "B03F07 平面圖",
			Room = new RoomData { Width = 10.0f, Depth = 10.6f, Height = height, UseDefaultShell = false },
			Items = items,
			Notes = new()
			{
				"B03F07 平面圖依「B03F07_1(客變後).dwg」的建築圖塊描繪，牆、柱、門窗位置取自 CAD 座標（公分）。",
				"圖面沒有高度資料。天花板 330 cm、門 230 cm、窗台 56 cm、窗 166 cm、下方固定玻璃 50 cm、陽台拉門 220 cm、女兒牆 110 cm 皆沿用 B9 的數值，屬於假設，請依現場修改。",
				"依客變註記：臥室一的門、門框與下方牆已取消，因此臥室一與客餐廳相通；臥室一與臥室二之間的隔間牆為移動 30 cm 後的位置。",
				"外牆與分戶牆厚 15–18 cm，室內隔間牆厚 12 cm，皆依圖面。圖面註明裝修後尺寸約有 5–8 cm 差異。",
				"燈具位置取自圖面的燈具出線口。廚具以單一檯面表示，衛浴設備、冷氣室外機平台與雨遮未建立。"
			}
		};

		ItemData Add(string kind, string name, float x, float z, float width, float depth, float itemHeight, string color)
		{
			var item = new ItemData { Kind=kind, Name=name, X=x-4.10f, Z=z-4.60f, Width=width, Depth=depth, Height=itemHeight, Color=color };
			items.Add(item);
			return item;
		}
		void Floor(string name,float x1,float z1,float x2,float z2,string color="#aa9f92",string label="",bool outdoor=false)
		{
			var item=Add("floorzone",name,(x1+x2)/2,(z1+z2)/2,x2-x1,z2-z1,.04f,color);
			item.PlanLabel=label;
			item.IsOutdoor=outdoor;
		}
		ItemData Segment(string kind,string name,float x1,float z1,float x2,float z2,float thickness=.12f)
		{
			var delta = new Vector2(x2-x1,z2-z1);
			var item = Add(kind,name,(x1+x2)/2,(z1+z2)/2,delta.Length(),thickness,height,"#d7d1c8");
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
		void Door(string name,float x1,float z1,float x2,float z2,float opening,float thickness=.12f)
		{
			var item = Segment("doorway",name,x1,z1,x2,z2,thickness);
			item.OpeningWidth=opening;
			item.OpeningHeight=2.30f;
		}
		void Light(string name,float x,float z)
		{
			var item=Add("light",name,x,z,.24f,.24f,height,"#e2e3df");
			item.ColorTemperatureKelvin=LightTemperature.DefaultKelvin;
		}

		// Floors run to wall centerlines so door thresholds are covered.
		Floor("B03F07 陽台地板",.15f,1.45f,2.39f,3.115f,"#929d96","陽台",outdoor:true);
		Floor("B03F07 臥室二地板",2.39f,.725f,4.975f,3.115f,label:"臥室二");
		Floor("B03F07 臥室一地板",4.975f,.725f,7.525f,3.115f,label:"臥室一");
		Floor("B03F07 客餐廳地板",.15f,3.115f,7.525f,5.99f,label:"客餐廳／廚房");
		Floor("B03F07 玄關地板",.06f,5.99f,1.85f,8.735f,label:"玄關");
		Floor("B03F07 浴室地板",1.85f,5.99f,3.42f,8.735f,"#adaea6","浴室");
		Floor("B03F07 主臥室地板",3.42f,5.99f,8.125f,8.735f,label:"主臥室");

		// Perimeter, clockwise from the north wall.
		Wall("B03F07 北牆西段 100 cm",2.315f,.725f,3.315f,.725f,.15f);
		Window("B03F07 臥室二北窗 110 cm",3.315f,.725f,4.515f,.725f,1.10f);
		Wall("B03F07 北牆東段",4.515f,.725f,7.60f,.725f,.15f);
		Wall("B03F07 臥室一東牆北段",7.525f,.65f,7.525f,1.40f,.15f);
		Window("B03F07 臥室一東窗 130 cm",7.525f,1.40f,7.525f,2.80f,1.30f);
		Wall("B03F07 東牆窗間牆 70 cm",7.525f,2.80f,7.525f,3.50f,.15f);
		Window("B03F07 客餐廳東窗 190 cm",7.525f,3.50f,7.525f,5.50f,1.90f);
		Wall("B03F07 東牆南段",7.525f,5.50f,7.525f,6.05f,.15f);
		Wall("B03F07 主臥室北側外牆",7.60f,5.975f,8.20f,5.975f,.15f);
		Wall("B03F07 主臥室東牆北段",8.125f,5.90f,8.125f,6.25f,.15f);
		Window("B03F07 主臥室東窗 170 cm",8.125f,6.25f,8.125f,8.05f,1.70f);
		Wall("B03F07 主臥室東牆南段",8.125f,8.05f,8.125f,8.735f,.15f);
		Wall("B03F07 南側分戶牆",-.03f,8.825f,8.20f,8.825f,.18f);
		Wall("B03F07 西牆南段",.06f,8.05f,.06f,8.735f,.18f);
		Door("B03F07 大門 110 cm",.06f,8.05f,.06f,6.85f,1.10f,.18f);
		Wall("B03F07 西側分戶牆",.06f,1.30f,.06f,6.85f,.18f);

		// Balcony.
		var parapet=Segment("wall","B03F07 陽台女兒牆（高度假設）",.70f,1.375f,1.915f,1.375f,.15f);
		parapet.Height=1.10f;
		parapet.Color="#929d96";
		Wall("B03F07 陽台南側牆垛",.15f,3.10f,.815f,3.10f,.15f);
		var balconyDoor=Segment("slidingdoor","B03F07 陽台玻璃拉門 140 cm",.815f,3.10f,2.315f,3.10f,.15f);
		balconyDoor.OpeningWidth=1.40f;
		balconyDoor.OpeningHeight=2.20f;
		balconyDoor.SillHeight=0;

		// Bedrooms two and one. Bedroom one's south wall and door were removed in the buyer's change.
		Wall("B03F07 臥室二西牆",2.39f,.65f,2.39f,3.175f,.15f);
		Wall("B03F07 臥室二南牆",2.465f,3.115f,3.715f,3.115f);
		Door("B03F07 臥室二門 80 cm",3.715f,3.115f,4.615f,3.115f,.80f);
		Wall("B03F07 臥室二南牆東段 30 cm",4.615f,3.115f,4.915f,3.115f);
		Wall("B03F07 臥室一二隔間牆（已移 30 cm）",4.975f,.80f,4.975f,3.175f);

		// Hall wall with the bathroom and master bedroom doors.
		Door("B03F07 浴室門 75 cm",1.91f,5.99f,2.76f,5.99f,.75f);
		Wall("B03F07 走道牆中段",2.76f,5.99f,4.08f,5.99f);
		Door("B03F07 主臥室門 80 cm",4.08f,5.99f,4.98f,5.99f,.80f);
		Wall("B03F07 主臥室北牆",4.98f,5.99f,7.45f,5.99f);

		// Bathroom.
		Wall("B03F07 浴室西牆",1.85f,5.93f,1.85f,8.735f);
		Wall("B03F07 浴室東牆",3.42f,6.05f,3.42f,8.735f);
		Door("B03F07 淋浴隔間",1.91f,7.83f,2.94f,7.83f,.70f);

		Add("column","B03F07 西北柱 70 x 140 cm",.35f,.75f,.70f,1.40f,height,"#8d9186");
		Add("column","B03F07 東北柱 120 x 80 cm",7.70f,.40f,1.20f,.80f,height,"#8d9186");
		Add("column","B03F07 西南柱 120 x 80 cm",.65f,8.75f,1.20f,.80f,height,"#8d9186");
		Add("column","B03F07 東南柱 120 x 80 cm",8.00f,8.90f,1.20f,.80f,height,"#8d9186");
		Add("column","B03F07 陽台管道間",2.115f,1.05f,.40f,.80f,height,"#d7d1c8");
		Add("column","B03F07 浴室管道間",3.15f,8.28f,.42f,.905f,height,"#d7d1c8");

		Add("cabinet","B03F07 廚具檯面 215 cm",.45f,4.25f,.60f,2.15f,.90f,"#c9c4bb");

		Light("B03F07 陽台燈",1.25f,1.92f);
		Light("B03F07 臥室二燈",3.54f,1.84f);
		Light("B03F07 臥室一燈",6.39f,1.84f);
		Light("B03F07 廚房燈",1.22f,4.16f);
		Light("B03F07 客餐廳燈",5.72f,4.46f);
		Light("B03F07 玄關燈",1.22f,7.55f);
		Light("B03F07 主臥室燈",6.60f,7.30f);
		return project;
	}
}
