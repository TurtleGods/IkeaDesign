using Godot;
using Homeform;
using System;

public partial class Main
{
    private static void ApplyFurnitureDefaults(ItemData item)
    {
        if (item.Properties?.Light is not { } light) return;
        item.EmitsLight = light.Enabled;
        item.Brightness = light.Lumens / LumensPerEnergy;
        item.LightRange = light.Range;
        item.ColorTemperatureKelvin = light.ColorTemperatureKelvin;
    }

    private void PlaceFloorCovering(ItemData item)
    {
        if (item.Properties?.Type != "rug") return;
        item.Y = .05f;
    }

    private void UpdateFurniture(ItemData item, Action<FurnitureProperties> change, bool refresh = false)
    {
        UpdateItem(item, i => { i.Properties ??= new FurnitureProperties(); change(i.Properties); });
        if (refresh) ShowInspector();
    }

    private void ShowFurnitureProperties(ItemData item)
    {
        Section(_right, "家具屬性");
        var properties = item.Properties ?? new FurnitureProperties();
        var types = new[] { "object", "sofa", "chair", "bed", "table", "cabinet", "rug", "lamp", "tvstand", "storage", "shelf" };
        var labels = new[] { "一般物件", "沙發", "椅子", "床", "桌子", "櫃子", "地毯", "燈具", "電視櫃", "收納櫃", "層架" };
        var type = new OptionButton { CustomMinimumSize = new Vector2(0, 32), SizeFlagsHorizontal = SizeFlags.ExpandFill };
        foreach (var label in labels) type.AddItem(label);
        type.Select(Math.Max(0, Array.IndexOf(types, properties.Type)));
        type.ItemSelected += index =>
        {
            BreakUndoMerge();
            UpdateFurniture(item, p =>
            {
                p.Type = types[(int)index]; p.CanSit = p.Type is "sofa" or "chair" or "bed";
                if (p.Type == "lamp") { p.Light ??= new FurnitureLightProperties(); ApplyFurnitureDefaults(item); }
            }, true);
        };
        Field(_right, "家具類型", type);
        if (properties.Type == "rug")
        {
            _right.AddChild(Note($"地毯面積 {item.Width * item.Depth:0.00} m² · 厚度 {item.Height * 1000:0.#} mm。可直接行走通過。"));
            return;
        }
        var rests = new CheckBox { Text = "可放在桌面／櫃面", ButtonPressed = properties.RestsOnSurfaces, TooltipText = "放置時會落在滑鼠所指的桌子、櫃子或層架頂面；放好後不會跟著家具移動。" };
        rests.Toggled += value => { BreakUndoMerge(); UpdateFurniture(item, p => p.RestsOnSurfaces = value); };
        _right.AddChild(rests);
        var canSit = new CheckBox { Text = "可坐下", ButtonPressed = properties.CanSit };
        canSit.Toggled += value => { BreakUndoMerge(); UpdateFurniture(item, p => p.CanSit = value, true); };
        _right.AddChild(canSit);
        if (!properties.CanSit) return;
        var height = Row(_right);
        Number(height, "座面高度", item.Height * properties.SeatHeightRatio, .001, item.Height, .01,
            v => UpdateFurniture(item, p => p.SeatHeightRatio = (float)v / item.Height));
        var width = Row(_right);
        Number(width, "可坐寬度", item.Width * properties.SeatWidthRatio, .001, item.Width, .01,
            v => UpdateFurniture(item, p => p.SeatWidthRatio = (float)v / item.Width));
        var back = Row(_right);
        Number(back, "臀部後緣位置", item.Depth * properties.SeatBackRatio, -item.Depth / 2, item.Depth / 2, .01,
            v => UpdateFurniture(item, p => p.SeatBackRatio = (float)v / item.Depth));
        var depth = Row(_right);
        Number(depth, "座面深度", item.Depth * properties.SeatDepthRatio, .001, item.Depth, .01,
            v => UpdateFurniture(item, p => p.SeatDepthRatio = (float)v / item.Depth));
        var tilt = Row(_right);
        Number(tilt, "座面後傾角度", Mathf.RadToDeg(SeatTilt(item)), -25, 25, 1,
            v => UpdateFurniture(item, p => { p.SeatTiltDegrees = (float)v; p.SeatReferenceHeightDepthRatio = item.Height / item.Depth; }), "°");
        _right.AddChild(Note("漫遊時靠近家具按 X 坐下，再按 X 站起。座位會隨家具一起移動、旋轉與縮放。"));
    }
}
