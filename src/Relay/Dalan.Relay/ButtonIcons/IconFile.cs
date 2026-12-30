using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;
using Dalan.Relay.Contracts;

namespace Dalan.Relay.ButtonIcons;

/// <summary>SEC-17. Only newly constructed SVG reaches the socket. User-supplied image elements are never allowed.</summary>
internal static partial class IconFile
{
    private static readonly XNamespace Svg = "http://www.w3.org/2000/svg";
    private static readonly XNamespace Link = "http://www.w3.org/1999/xlink";
    private static readonly HashSet<string> Elements = new(StringComparer.Ordinal)
    {
        "svg", "g", "path", "rect", "circle", "ellipse", "line", "polyline", "polygon", "defs", "symbol", "use",
        "clipPath", "mask", "linearGradient", "radialGradient", "stop", "style",
    };
    private static readonly HashSet<string> Attributes = new(StringComparer.Ordinal)
    {
        "id", "class", "style", "viewBox", "preserveAspectRatio", "transform", "opacity", "display", "visibility",
        "width", "height", "x", "y", "x1", "x2", "y1", "y2", "cx", "cy", "r", "rx", "ry", "d", "points", "pathLength",
        "fill", "fill-rule", "fill-opacity", "color", "stroke", "stroke-width", "stroke-opacity", "stroke-linecap",
        "stroke-linejoin", "stroke-miterlimit", "stroke-dasharray", "stroke-dashoffset", "vector-effect", "paint-order",
        "clip-path", "clip-rule", "clipPathUnits", "mask", "mask-type", "maskUnits", "maskContentUnits",
        "gradientUnits", "gradientTransform", "spreadMethod", "offset", "stop-color", "stop-opacity", "fx", "fy", "fr",
        "shape-rendering", "color-interpolation", "overflow",
    };

    internal static IconException Invalid() => new("bad_icon", "Send a valid SVG with a viewBox or dimensions, or a PNG within the size limit.");
    private static IconException Unsafe(string part) => new("unsafe_icon", part == "text"
        ? "SVG text is unsupported. Convert text to shapes." : $"Unsupported SVG feature: {part[..Math.Min(64, part.Length)]}.");

    public static byte[] Rewrite(byte[] input, RelayOptions limits, CancellationToken cancel)
    {
        XElement root;
        if (Pictures.TypeOf(input) == "image/png")
        {
            var (width, height, png) = IconPng.Check(input, limits.ButtonIconMaxSide, false, cancel);
            root = new XElement(Svg + "svg", new XAttribute("viewBox", FormattableString.Invariant($"0 0 {width} {height}")),
                new XElement(Svg + "image", new XAttribute("width", width), new XAttribute("height", height),
                    new XAttribute(Link + "href", "data:image/png;base64," + Convert.ToBase64String(png))));
        }
        else
        {
            try { root = ReadSvg(input, cancel); }
            catch (Exception e) when (e is XmlException or ArgumentException or InvalidOperationException) { throw Invalid(); }
        }
        root.SetAttributeValue("width", limits.ButtonIconPixels);
        root.SetAttributeValue("height", limits.ButtonIconPixels);
        root.SetAttributeValue("preserveAspectRatio", "xMidYMid meet");
        // CSS wins over the two attributes, and many tools write the size as CSS; the last important declaration of the root wins over all.
        root.SetAttributeValue("style", FormattableString.Invariant(
            $"{root.Attribute("style")?.Value};width:{limits.ButtonIconPixels}px!important;height:{limits.ButtonIconPixels}px!important"));
        return Encoding.UTF8.GetBytes(root.ToString(SaveOptions.DisableFormatting));
    }

    private static XElement ReadSvg(byte[] data, CancellationToken cancel)
    {
        using var stream = new MemoryStream(data);
        using var reader = XmlReader.Create(stream, new XmlReaderSettings
        {
            XmlResolver = null, DtdProcessing = DtdProcessing.Ignore, MaxCharactersInDocument = Math.Max(1, data.Length),
            IgnoreComments = true, IgnoreProcessingInstructions = true,
        });
        XElement? root = null;
        XElement? parent = null;
        var skip = -1;
        var css = new StringBuilder();
        while (reader.Read())
        {
            cancel.ThrowIfCancellationRequested();
            if (reader.NodeType == XmlNodeType.Element && reader.Depth >= 32) throw Invalid();
            if (skip >= 0)
            {
                if (reader.Depth == skip && reader.NodeType == XmlNodeType.EndElement) skip = -1;
                continue;
            }

            if (reader.NodeType == XmlNodeType.EndElement)
            {
                if (parent?.Name == Svg + "style")
                {
                    var value = css.ToString();
                    CheckCss(value);
                    parent.Value = value;
                    css.Clear();
                }
                parent = parent?.Parent;
                continue;
            }
            if (reader.NodeType != XmlNodeType.Element)
            {
                if (parent?.Name == Svg + "style") css.Append(reader.Value);
                continue;
            }

            var name = reader.LocalName;
            if (reader.Depth == 0 && (name != "svg" || reader.NamespaceURI != Svg.NamespaceName)) throw Invalid();
            if (reader.NamespaceURI != Svg.NamespaceName || name is "title" or "desc" or "metadata")
            {
                if (!reader.IsEmptyElement) skip = reader.Depth;
                continue;
            }
            if (!Elements.Contains(name) || parent?.Name == Svg + "style") throw Unsafe(name);
            var element = new XElement(Svg + name);
            if (reader.MoveToFirstAttribute())
            {
                do
                {
                    var field = reader.LocalName;
                    if (reader.NamespaceURI == XNamespace.Xmlns.NamespaceName) continue;
                    if (field.StartsWith("on", StringComparison.OrdinalIgnoreCase)) throw Unsafe(field);
                    if (reader.NamespaceURI.Length != 0 && reader.NamespaceURI != Link.NamespaceName) continue;
                    var value = reader.Value;
                    if (field == "href")
                    {
                        if (!Fragment().IsMatch(value)) throw Unsafe(field);
                        element.SetAttributeValue(Link + "href", value);
                        continue;
                    }
                    if (field is "filter" or "marker" or "marker-start" or "marker-mid" or "marker-end")
                    {
                        if (value.Trim() != "none") throw Unsafe(field);
                        continue;
                    }
                    var keep = reader.NamespaceURI.Length == 0 && Attributes.Contains(field);
                    // An id, a class or a dropped attribute is a name ("icon@2x"), not CSS. An address is refused anywhere.
                    if (keep && field is not ("id" or "class")) CheckCss(value);
                    else CheckAddresses(value);
                    if (keep) element.SetAttributeValue(field, value);
                }
                while (reader.MoveToNextAttribute());
                reader.MoveToElement();
            }
            root ??= element;
            parent?.Add(element);
            if (!reader.IsEmptyElement) parent = element;
        }
        if (root is null) throw Invalid();
        if (root.Attribute("viewBox") is { } view)
        {
            var parts = view.Value.Replace(',', ' ').Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length != 4 || Number(parts[2]) <= 0 || Number(parts[3]) <= 0) throw Invalid();
            root.SetAttributeValue("viewBox", FormattableString.Invariant($"{Number(parts[0])} {Number(parts[1])} {Number(parts[2])} {Number(parts[3])}"));
        }
        else
        {
            var w = Dimension(root, "width");
            var h = Dimension(root, "height");
            root.SetAttributeValue("viewBox", FormattableString.Invariant($"0 0 {w} {h}"));
        }
        return root;
    }

    private static double Number(string s) =>
        double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var n) && double.IsFinite(n) ? n : throw Invalid();

    private static double Dimension(XElement root, string name)
    {
        var value = root.Attribute(name)?.Value.Trim() ?? throw Invalid();
        var n = Number(value.EndsWith("px", StringComparison.Ordinal) ? value[..^2] : value);
        return n > 0 ? n : throw Invalid();
    }

    private static void CheckCss(string value)
    {
        if (value.Contains('@')) throw Unsafe("@");
        if (value.Contains('\\')) throw Unsafe("\\");
        if (value.Contains("/*", StringComparison.Ordinal)) throw Unsafe("CSS comment");
        foreach (Match match in Filter().Matches(value))
        {
            // Inkscape writes "marker:none" on every shape. Only the exact word is no filter.
            var rest = value.AsSpan(match.Index + match.Length);
            var end = rest.IndexOfAny(';', '}', '!');
            if (!(end < 0 ? rest : rest[..end]).Trim().Equals("none", StringComparison.OrdinalIgnoreCase)) throw Unsafe("filter or marker");
        }
        CheckAddresses(value);
    }

    private static void CheckAddresses(string value)
    {
        foreach (Match match in Url().Matches(value))
        {
            var start = match.Index + match.Length;
            var end = value.IndexOf(')', start);
            if (end < 0 || !Fragment().IsMatch(value.AsSpan(start, end - start).Trim())) throw Unsafe("url");
        }
    }

    [GeneratedRegex(@"\A#[a-zA-Z0-9_.:-]+\z", RegexOptions.NonBacktracking)]
    private static partial Regex Fragment();

    [GeneratedRegex(@"url\s*\(", RegexOptions.NonBacktracking | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Url();

    [GeneratedRegex(@"\b(filter|marker(-start|-mid|-end)?)\s*:", RegexOptions.NonBacktracking | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Filter();
}
