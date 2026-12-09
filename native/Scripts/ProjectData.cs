using System.Collections.Generic;

namespace Homeform;

public sealed class HomeProject
{
	public List<string> Notes { get; set; } = new();
	public int Version { get; set; } = 1;
	public string Name { get; set; } = "My home";
	public RoomData Room { get; set; } = new();
	public List<ItemData> Items { get; set; } = new()
	{
		new ItemData { Kind = "sofa", Name = "Sofa", X = -1.1f, Z = .8f, Width = 2.0f, Depth = .9f, Height = .78f, Color = "#8b9a90" },
		new ItemData { Kind = "table", Name = "Coffee table", X = -.8f, Z = -.4f, Width = 1.2f, Depth = .7f, Height = .42f, Color = "#9e7657" },
		new ItemData { Kind = "cabinet", Name = "Kitchen cabinet", X = 1.35f, Z = -1.45f, Width = 2.0f, Depth = .6f, Height = .9f, Color = "#b9b7a4" },
		new ItemData { Kind = "light", Name = "Ceiling light", X = 0, Z = 0, Width = .24f, Depth = .24f, Height = 2.6f, Color = "#fff0d5", Brightness = 2.0f, LightRange = 5.0f }
	};
}

public sealed class RoomData
{
	public bool UseDefaultShell { get; set; } = true;
	public float Width { get; set; } = 5.8f;
	public float Depth { get; set; } = 4.4f;
	public float Height { get; set; } = 2.8f;
	public string FloorColor { get; set; } = "#ae8965";
	public string WallColor { get; set; } = "#b9b5a2";
	public string CeilingColor { get; set; } = "#dfd5c3";
	public bool ShowCeiling { get; set; }
	public List<RoomOpeningData> Openings { get; set; } = new();
}

public sealed class RoomOpeningData
{
	public string Id { get; set; } = System.Guid.NewGuid().ToString("N");
	public string Wall { get; set; } = "Back";
	public bool IsWindow { get; set; }
	public float Center { get; set; }
	public float Width { get; set; } = .9f;
	public float Height { get; set; } = 2.1f;
	public float SillHeight { get; set; } = .85f;
}

public sealed class ItemData
{
	public float SlideAmount { get; set; }
	public bool IsOutdoor { get; set; }
	public string PlanLabel { get; set; } = "";
	public float FixedGlassHeight { get; set; }
	public string Id { get; set; } = System.Guid.NewGuid().ToString("N");
	public string Kind { get; set; } = "box";
	public string Name { get; set; } = "Object";
	public float X { get; set; }
	public float Y { get; set; }
	public float Z { get; set; }
	public float Rotation { get; set; }
	public float Width { get; set; } = 1;
	public float Depth { get; set; } = 1;
	public float Height { get; set; } = 1;
	public string Color { get; set; } = "#9fac9f";
	public string AssetPath { get; set; } = "";
	public float Brightness { get; set; } = 2.0f;
	public float LightRange { get; set; } = 5.0f;
	public bool CastShadows { get; set; }
	public float OpeningWidth { get; set; } = .9f;
	public float OpeningHeight { get; set; } = 2.1f;
	public float SillHeight { get; set; } = .85f;
}
