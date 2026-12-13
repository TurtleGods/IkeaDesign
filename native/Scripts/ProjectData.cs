using System.Collections.Generic;

namespace Homeform;

public sealed class HomeProject
{
	public bool StructuresLocked { get; set; }
	public List<string> Notes { get; set; } = new();
	public int Version { get; set; } = 1;
	public bool LightsOnly { get; set; }
	public bool RoomLightsEnabled { get; set; }
	public string Name { get; set; } = "我的家";
	public RoomData Room { get; set; } = new();
	public List<ItemData> Items { get; set; } = new()
	{
		new ItemData { Kind = "sofa", Name = "沙發", X = -1.1f, Z = .8f, Width = 2.0f, Depth = .9f, Height = .78f, Color = "#8b9a90" },
		new ItemData { Kind = "table", Name = "茶几", X = -.8f, Z = -.4f, Width = 1.2f, Depth = .7f, Height = .42f, Color = "#9e7657" },
		new ItemData { Kind = "cabinet", Name = "廚櫃", X = 1.35f, Z = -1.45f, Width = 2.0f, Depth = .6f, Height = .9f, Color = "#b9b7a4" },
		new ItemData { Kind = "light", Name = "吸頂燈", X = 0, Z = 0, Width = .24f, Depth = .24f, Height = 2.6f, ColorTemperatureKelvin = LightTemperature.DefaultKelvin, Brightness = 2.0f, LightRange = 5.0f }
	};
}

public sealed class RoomData
{
	public SurfaceStyle FloorSurface { get; set; } = new();
	public SurfaceStyle WallSurface { get; set; } = new();
	public float CenterX { get; set; }
	public float CenterZ { get; set; }
	public bool UseDefaultShell { get; set; } = true;
	public float Width { get; set; } = 5.8f;
	public float Depth { get; set; } = 4.4f;
	public float Height { get; set; } = 2.8f;
	public string FloorColor { get; set; } = "#aa9f92";
	public string WallColor { get; set; } = "#d7d1c8";
	public string CeilingColor { get; set; } = "#eeeae4";
	// No longer used: ceilings appear in walk mode only. Kept so older project files still load.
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
	public bool Locked { get; set; }
	public SurfaceStyle Surface { get; set; } = new();
	public float SlideAmount { get; set; }
	public bool IsOutdoor { get; set; }
	public string PlanLabel { get; set; } = "";
	// Empty means automatic assignment by the containing floor area.
	public string RoomId { get; set; } = "";
	public float FixedGlassHeight { get; set; }
	public string Id { get; set; } = System.Guid.NewGuid().ToString("N");
	public string Kind { get; set; } = "box";
	public string Name { get; set; } = "物件";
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
	public bool CastShadows { get; set; } = true;
	public int StripLedsPerMeter { get; set; } = 60;
	public float StripLumensPerMeter { get; set; } = 800;
	public float StripDimmer { get; set; } = 1;
	[System.Text.Json.Serialization.JsonIgnore]
	public int StripLedCount => System.Math.Max(1,(int)System.Math.Round(Width*StripLedsPerMeter));
	[System.Text.Json.Serialization.JsonIgnore]
	public float StripTotalLumens => Width*StripLumensPerMeter*StripDimmer;
	public int? ColorTemperatureKelvin { get; set; }
	// Imported models can act as light fixtures. Legacy RGB fields support old project files.
	public bool EmitsLight { get; set; }
	public bool LightEnabled { get; set; } = true;
	public string LightSwitchName { get; set; } = "";
	public FurnitureProperties? Properties { get; set; }
	// A seated person names the chair, sofa or bed they sit on and where along its width.
	public string SeatId { get; set; } = "";
	public float SeatOffset { get; set; }
	public string LightColor { get; set; } = "#fff0d5";
	public float OpeningWidth { get; set; } = .9f;
	public float OpeningHeight { get; set; } = 2.1f;
	public float SillHeight { get; set; } = .85f;
}

public sealed class SurfaceStyle
{
	// Versioned catalog key. Empty keeps the original solid color.
	public string Material { get; set; } = "";
	public float Width { get; set; } = 1;
	public float Height { get; set; } = 1;
	public float RotationDegrees { get; set; }
}
