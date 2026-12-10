using System;
using System.Collections.Generic;
using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Homeform;

internal readonly record struct ProductDimensions(float Width, float Height, float Depth);

internal static class ProductImagePage
{
    private static readonly Regex MetaTags = new(@"<meta\b[^>]*>", RegexOptions.IgnoreCase | RegexOptions.Singleline | RegexOptions.Compiled);
    private static readonly Regex Attributes = new(@"(?<key>[\w:-]+)\s*=\s*(?:""(?<value>[^""]*)""|'(?<value>[^']*)'|(?<value>[^\s>]+))", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex JsonLdScripts = new(@"<script\b(?<attributes>[^>]*)>(?<json>.*?)</script\s*>", RegexOptions.IgnoreCase | RegexOptions.Singleline | RegexOptions.Compiled);
    private static readonly Regex Measurement = new(@"^\s*(?<whole>\d+(?:[.,]\d+)?)\s*(?:(?<numerator>\d+)\s*/\s*(?<denominator>\d+))?\s*(?<unit>""|″|inch(?:es)?|in|cm|centimeters?|mm|millimeters?|m|meters?|ft|feet|INH|CMT|MMT|MTR|FOT)\s*$", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    public static bool TryFindImageUrl(Uri pageUrl, byte[] body, out Uri imageUrl)
    {
        imageUrl = null!;
        var html = Encoding.UTF8.GetString(body, 0, Math.Min(body.Length, 2 * 1024 * 1024));
        foreach (var property in new[] { "og:image:secure_url", "og:image", "twitter:image" })
        foreach (Match tag in MetaTags.Matches(html))
        {
            var attributes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (Match attribute in Attributes.Matches(tag.Value))
                attributes[attribute.Groups["key"].Value] = WebUtility.HtmlDecode(attribute.Groups["value"].Value);
            if ((!attributes.TryGetValue("property", out var name) && !attributes.TryGetValue("name", out name)) ||
                !name.Equals(property, StringComparison.OrdinalIgnoreCase) ||
                !attributes.TryGetValue("content", out var content) ||
                !Uri.TryCreate(pageUrl, content, out var candidate) ||
                candidate.Scheme is not ("http" or "https") || candidate == pageUrl)
                continue;
            imageUrl = candidate;
            return true;
        }
        return false;
    }

    public static bool TryFindDimensions(byte[] body, out ProductDimensions dimensions)
    {
        dimensions = default;
        var html = Encoding.UTF8.GetString(body, 0, Math.Min(body.Length, 4 * 1024 * 1024));
        foreach (Match script in JsonLdScripts.Matches(html))
        {
            if (!script.Groups["attributes"].Value.Contains("application/ld+json", StringComparison.OrdinalIgnoreCase))
                continue;
            try
            {
                using var document = JsonDocument.Parse(script.Groups["json"].Value);
                if (TryProductDimensions(document.RootElement, out dimensions)) return true;
            }
            catch (JsonException) { }
        }
        return false;
    }

    private static bool TryProductDimensions(JsonElement element, out ProductDimensions dimensions)
    {
        dimensions = default;
        if (element.ValueKind == JsonValueKind.Array)
        {
            foreach (var value in element.EnumerateArray())
                if (TryProductDimensions(value, out dimensions)) return true;
        }
        else if (element.ValueKind == JsonValueKind.Object)
        {
            if (element.TryGetProperty("@type", out var type) && IsProduct(type) &&
                element.TryGetProperty("width", out var width) && TryMeasure(width, out var w) &&
                element.TryGetProperty("height", out var height) && TryMeasure(height, out var h) &&
                element.TryGetProperty("depth", out var depth) && TryMeasure(depth, out var d))
            {
                dimensions = new ProductDimensions(w, h, d);
                return true;
            }
            foreach (var property in element.EnumerateObject())
                if (property.Value.ValueKind is JsonValueKind.Array or JsonValueKind.Object &&
                    TryProductDimensions(property.Value, out dimensions)) return true;
        }
        return false;
    }

    private static bool IsProduct(JsonElement type)
    {
        if (type.ValueKind == JsonValueKind.Array)
        {
            foreach (var value in type.EnumerateArray())
                if (IsProduct(value)) return true;
        }
        else if (type.ValueKind == JsonValueKind.String)
        {
            var value = type.GetString();
            return value != null && (value.Equals("Product", StringComparison.OrdinalIgnoreCase) ||
                value.EndsWith("/Product", StringComparison.OrdinalIgnoreCase));
        }
        return false;
    }

    private static bool TryMeasure(JsonElement element, out float meters)
    {
        meters = 0;
        if (element.ValueKind == JsonValueKind.String)
            return TryMeasure(element.GetString()!, out meters);
        if (element.ValueKind != JsonValueKind.Object || !element.TryGetProperty("value", out var value) ||
            (!element.TryGetProperty("unitCode", out var unit) && !element.TryGetProperty("unitText", out unit)) ||
            unit.ValueKind != JsonValueKind.String)
            return false;
        return TryMeasure($"{value.ToString()} {unit.GetString()}", out meters);
    }

    private static bool TryMeasure(string text, out float meters)
    {
        meters = 0;
        var match = Measurement.Match(text);
        if (!match.Success || !float.TryParse(match.Groups["whole"].Value.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var value))
            return false;
        if (match.Groups["denominator"].Success)
        {
            if (!float.TryParse(match.Groups["numerator"].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var numerator) ||
                !float.TryParse(match.Groups["denominator"].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var denominator) || denominator == 0)
                return false;
            value += numerator / denominator;
        }
        var unit = match.Groups["unit"].Value.ToLowerInvariant();
        var factor = unit switch
        {
            "\"" or "″" or "in" or "inch" or "inches" or "inh" => .0254f,
            "cm" or "centimeter" or "centimeters" or "cmt" => .01f,
            "mm" or "millimeter" or "millimeters" or "mmt" => .001f,
            "m" or "meter" or "meters" or "mtr" => 1f,
            "ft" or "feet" or "fot" => .3048f,
            _ => 0f
        };
        meters = value * factor;
        return meters >= .02f && meters <= 30f;
    }
}
