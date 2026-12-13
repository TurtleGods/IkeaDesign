using System;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace Homeform;

// Semantic furniture data is independent of the item's rendering Kind ("model").
// Ratios keep the interaction aligned when a model is resized.
public sealed class FurnitureProperties
{
	[JsonPropertyName("type")] public string Type { get; set; } = "object";
	[JsonPropertyName("can_sit")] public bool CanSit { get; set; }
	[JsonPropertyName("seat_height_ratio")] public float SeatHeightRatio { get; set; } = .57f;
	[JsonPropertyName("seat_back_ratio")] public float SeatBackRatio { get; set; } = -.2f;
	[JsonPropertyName("seat_width_ratio")] public float SeatWidthRatio { get; set; } = .76f;
	[JsonPropertyName("seat_depth_ratio")] public float SeatDepthRatio { get; set; } = 1;
	[JsonPropertyName("seat_tilt_degrees")] public float SeatTiltDegrees { get; set; }
	[JsonPropertyName("seat_reference_height_depth_ratio")] public float SeatReferenceHeightDepthRatio { get; set; }
	[JsonPropertyName("light")] public FurnitureLightProperties? Light { get; set; }
	// Optional catalog section; "kitchen" lists the model with the kitchen pieces. Unknown values keep the default section.
	[JsonPropertyName("category")] [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? Category { get; set; }
	// Small objects such as appliances: placement sets them on the table or cabinet under the pointer.
	[JsonPropertyName("rests_on_surfaces")] [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public bool RestsOnSurfaces { get; set; }
	// Light channels and cornices: a new item is placed with its top this far below the ceiling.
	[JsonPropertyName("ceiling_offset_m")] [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public float? CeilingOffset { get; set; }
	// Ceiling pendants: the model hangs from its top and its cord length can change.
	[JsonPropertyName("hanging")] [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public FurnitureHangingProperties? Hanging { get; set; }

	public static bool IsRug(ItemData item) => item.Properties?.Type == "rug" || IsLegacyRug(item);

	private static bool IsLegacyRug(ItemData item) => item.Kind == "model" && item.Properties == null && item.Height <= .03f
		&& (item.Name.Contains("地毯", StringComparison.OrdinalIgnoreCase) || item.Name.Contains("rug", StringComparison.OrdinalIgnoreCase)
			|| item.Name.Contains("carpet", StringComparison.OrdinalIgnoreCase));

	// Old application versions saved imported models without their semantic properties.
	// Restore metadata without applying placement/light defaults or overriding explicit edits.
	public static void RestoreMissing(ItemData item)
	{
		if (item.Kind != "model" || item.Properties != null) return;
		if (File.Exists(item.AssetPath))
		{
			try { item.Properties = ReadGlb(item.AssetPath); }
			catch (Exception error) when (error is IOException or JsonException) { }
		}
		if (item.Properties == null && IsLegacyRug(item)) item.Properties = new FurnitureProperties { Type = "rug" };
	}

	public FurnitureProperties Copy()
	{
		var copy = (FurnitureProperties)MemberwiseClone();
		copy.Light = Light?.Copy();
		copy.Hanging = Hanging == null ? null : new FurnitureHangingProperties { ShadeHeight = Hanging.ShadeHeight, ShadeDiameter = Hanging.ShadeDiameter };
		return copy;
	}

	public void Validate()
	{
		Light?.Validate();
		if (Hanging != null && (!float.IsFinite(Hanging.ShadeHeight) || Hanging.ShadeHeight <= 0 || Hanging.ShadeHeight > 8
			|| !float.IsFinite(Hanging.ShadeDiameter) || Hanging.ShadeDiameter <= 0 || Hanging.ShadeDiameter > 20))
			throw new InvalidDataException("吊燈的燈罩高度或直徑無效。");
		if (Category is { Length: > 40 }) throw new InvalidDataException("家具分類名稱過長。");
		if (CeilingOffset is { } offset && (!float.IsFinite(offset) || offset < 0 || offset > 3))
			throw new InvalidDataException("與天花板的距離無效。");
		if (Type is not ("object" or "sofa" or "chair" or "bed" or "table" or "cabinet" or "rug" or "lamp" or "tvstand" or "storage" or "shelf")
			|| !float.IsFinite(SeatHeightRatio) || SeatHeightRatio <= 0 || SeatHeightRatio > 1
			|| !float.IsFinite(SeatBackRatio) || SeatBackRatio < -.5f || SeatBackRatio > .5f
			|| !float.IsFinite(SeatWidthRatio) || SeatWidthRatio <= 0 || SeatWidthRatio > 1
			|| !float.IsFinite(SeatDepthRatio) || SeatDepthRatio <= 0 || SeatDepthRatio > 1
			|| !float.IsFinite(SeatTiltDegrees) || Math.Abs(SeatTiltDegrees) > 25
			|| !float.IsFinite(SeatReferenceHeightDepthRatio) || SeatReferenceHeightDepthRatio < 0 || SeatReferenceHeightDepthRatio > 100
			|| (Type == "rug" && CanSit))
			throw new InvalidDataException("家具屬性中的類型、座面高度或可坐範圍無效。");
	}

	// GLB extras travel with standalone exports and the personal model library.
	public static FurnitureProperties? ReadGlb(string path)
	{
		using var stream = File.OpenRead(path);
		using var reader = new BinaryReader(stream);
		if (stream.Length < 20 || reader.ReadUInt32() != 0x46546c67 || reader.ReadUInt32() != 2
			|| reader.ReadUInt32() != stream.Length) return null;
		uint length = reader.ReadUInt32();
		if (reader.ReadUInt32() != 0x4e4f534a || length > 32 * 1024 * 1024 || length > stream.Length - 20) return null;
		using var json = JsonDocument.Parse(reader.ReadBytes((int)length));
		if (!json.RootElement.TryGetProperty("extras", out var extras) || extras.ValueKind != JsonValueKind.Object
			|| !extras.TryGetProperty("homeform_properties", out var data))
		{
			// The first published 230 cm sofa predates semantic metadata. Identify
			// that exact authored asset rather than guessing arbitrary model names.
			if (json.RootElement.TryGetProperty("asset", out var asset) && asset.TryGetProperty("generator", out var generator)
				&& generator.GetString() == "Homeform upholstered furniture builder"
				&& json.RootElement.TryGetProperty("nodes", out var nodes) && nodes.GetArrayLength() > 0
				&& nodes[0].TryGetProperty("name", out var name) && name.GetString() == "深灰布面雙人沙發 230 cm")
				return new FurnitureProperties { Type = "sofa", CanSit = true, SeatHeightRatio = .435f / .77f,
					SeatBackRatio = -.22f / .99f, SeatWidthRatio = 1.76f / 2.3f };
			return null;
		}
		var properties = data.Deserialize<FurnitureProperties>() ?? throw new InvalidDataException("家具屬性不可為空。");
		properties.Validate();
		return properties;
	}

	public static void WriteGlb(string path, FurnitureProperties properties)
	{
		properties.Validate();
		var bytes = File.ReadAllBytes(path);
		int oldLength = checked((int)BitConverter.ToUInt32(bytes, 12));
		var json = JsonNode.Parse(Encoding.UTF8.GetString(bytes, 20, oldLength))!.AsObject();
		if (json["extras"] is not JsonObject) json["extras"] = new JsonObject();
		json["extras"]!["homeform_properties"] = JsonSerializer.SerializeToNode(properties);
		var encoded = Encoding.UTF8.GetBytes(json.ToJsonString());
		int length = (encoded.Length + 3) & ~3;
		using var output = new MemoryStream();
		using var writer = new BinaryWriter(output);
		writer.Write(0x46546c67u); writer.Write(2u);
		writer.Write(checked((uint)(bytes.Length - oldLength + length)));
		writer.Write((uint)length); writer.Write(0x4e4f534au);
		writer.Write(encoded);
		for (int i = encoded.Length; i < length; i++) writer.Write((byte)' ');
		writer.Write(bytes, 20 + oldLength, bytes.Length - 20 - oldLength);
		File.WriteAllBytes(path, output.ToArray());
	}
}

// Authored size of the part that hangs below the cord, in metres.
public sealed class FurnitureHangingProperties
{
	[JsonPropertyName("shade_height_m")] public float ShadeHeight { get; set; }
	[JsonPropertyName("shade_diameter_m")] public float ShadeDiameter { get; set; }
}

public sealed class FurnitureLightProperties
{
	[JsonPropertyName("enabled")] public bool Enabled { get; set; } = true;
	[JsonPropertyName("kind")] public string Kind { get; set; } = "spot";
	[JsonPropertyName("lumens")] public float Lumens { get; set; } = 500;
	[JsonPropertyName("range_m")] public float Range { get; set; } = 3;
	[JsonPropertyName("color_temperature_kelvin")] public int ColorTemperatureKelvin { get; set; } = 3000;
	[JsonPropertyName("position_ratio")] public float[] PositionRatio { get; set; } = new[] { 0f, .5f, 0f };
	[JsonPropertyName("spot_angle_degrees")] public float SpotAngleDegrees { get; set; } = 55;
	// A line source runs along the item's width; its lumens are per metre of that width.
	[JsonPropertyName("line")] [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public bool Line { get; set; }
	// Metres the renderer's light is moved from the emitter, in the item's own axes. A source a few
	// centimetres from a wall lights it in separate patches; standing back blends them into a band.
	[JsonPropertyName("offset_m")] [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public float[]? Offset { get; set; }
	// Direction a spot points in the item's own axes; null means straight down.
	[JsonPropertyName("aim")] [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public float[]? Aim { get; set; }

	public FurnitureLightProperties Copy()
	{
		var copy = (FurnitureLightProperties)MemberwiseClone();
		copy.PositionRatio = (float[])PositionRatio.Clone();
		copy.Aim = (float[]?)Aim?.Clone();
		copy.Offset = (float[]?)Offset?.Clone();
		return copy;
	}

	public void Validate()
	{
		if (Kind is not ("spot" or "omni") || !float.IsFinite(Lumens) || Lumens < 0 || Lumens > 8000
			|| !float.IsFinite(Range) || Range < .5f || Range > 20 || ColorTemperatureKelvin < 1000 || ColorTemperatureKelvin > 10000
			|| !float.IsFinite(SpotAngleDegrees) || SpotAngleDegrees < 1 || SpotAngleDegrees > 89
			|| PositionRatio is not { Length: 3 }
			|| Array.Exists(PositionRatio, p => !float.IsFinite(p) || p < -.5f || p > 1)
			|| (Offset != null && (Offset.Length != 3 || Array.Exists(Offset, o => !float.IsFinite(o) || Math.Abs(o) > 2)))
			|| (Aim != null && (Aim.Length != 3 || Array.Exists(Aim, a => !float.IsFinite(a)) || Aim[0] * Aim[0] + Aim[1] * Aim[1] + Aim[2] * Aim[2] < .0001f)))
			throw new InvalidDataException("燈具的亮度、光源位置或照射範圍無效。");
	}
}
