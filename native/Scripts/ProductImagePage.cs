using System;
using System.Collections.Generic;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace Homeform;

internal static class ProductImagePage
{
    private static readonly Regex MetaTags = new(@"<meta\b[^>]*>", RegexOptions.IgnoreCase | RegexOptions.Singleline | RegexOptions.Compiled);
    private static readonly Regex Attributes = new(@"(?<key>[\w:-]+)\s*=\s*(?:""(?<value>[^""]*)""|'(?<value>[^']*)'|(?<value>[^\s>]+))", RegexOptions.IgnoreCase | RegexOptions.Compiled);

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
}
