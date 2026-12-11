using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Homeform;

public static class LightTemperature
{
    public const int DefaultKelvin=3000;
    private static readonly int[] Values={2700,3000,4000,5000,6500};
    public static IReadOnlyList<int> Presets { get; }=Array.AsReadOnly(Values);
    // Approximate white-light chromaticities. Explicit colors also work when the
    // renderer's physical light units (and native temperature tint) are disabled.
    private static readonly Color[] Palette=
    {
        new("#ffa757"),new("#ffb16e"),new("#ffcea6"),new("#ffe4ce"),new("#fffefa")
    };

    public static Color ColorFor(int kelvin)
    {
        int nearest=Presets.OrderBy(value=>Math.Abs((long)value-kelvin)).First();
        return Palette[Array.IndexOf(Values,nearest)];
    }

    public static int Resolve(ItemData item)
    {
        if(item.ColorTemperatureKelvin is { } kelvin)
            return Presets.OrderBy(value=>Math.Abs((long)value-kelvin)).First();
        var legacy=Color.FromString(item.Kind=="light" ? item.Color : item.LightColor,Godot.Colors.White);
        float peak=Math.Max(legacy.R,Math.Max(legacy.G,legacy.B));
        if(peak<.001f) return DefaultKelvin;
        legacy=new Color(legacy.R/peak,legacy.G/peak,legacy.B/peak);
        return Presets.OrderBy(value=>
        {
            var candidate=ColorFor(value);
            return Mathf.Pow(candidate.R-legacy.R,2)+Mathf.Pow(candidate.G-legacy.G,2)+Mathf.Pow(candidate.B-legacy.B,2);
        }).First();
    }

    public static void Normalize(HomeProject project)
    {
        foreach(var item in project.Items.Where(item=>item.Kind is "light" or "lightstrip" or "model"))
            item.ColorTemperatureKelvin=Resolve(item);
    }
}
