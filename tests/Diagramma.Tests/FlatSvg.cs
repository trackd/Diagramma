using System.Diagnostics.CodeAnalysis;
using System.Text;
using System.Text.RegularExpressions;
using Diagramma.Imaging;


namespace Diagramma.Tests;

/// <summary>
/// An SVG with every inherited attribute written on its element, in one order, and the groups gone that only said such
/// attributes for a run of elements (<c>SvgRuns</c>): what a test asks about one element's paint, whatever its neighbours are.
/// </summary>
internal static partial class FlatSvg {
    private static readonly string[] s_text = ["text-anchor", "font-family", "font-size", "letter-spacing", "xml:space", "fill", "fill-opacity", "font-weight", "font-style", "text-decoration"];
    private static readonly string[] s_shape = ["fill", "fill-opacity", "stroke", "stroke-width", "stroke-opacity", "stroke-linejoin", "stroke-dasharray", "stroke-dashoffset", "stroke-linecap", "style", "pointer-events", "filter"];
    private static readonly HashSet<string> s_inherited = ["text-anchor", "font-family", "font-size", "letter-spacing", "fill", "fill-opacity", "font-weight", "font-style",
        "stroke", "stroke-width", "stroke-opacity", "stroke-linejoin", "stroke-dasharray", "stroke-dashoffset", "stroke-linecap", "pointer-events"];
    private static readonly Dictionary<string, string> s_initial = new() {
        ["text-anchor"] = "start",
        ["letter-spacing"] = "0",
        ["fill-opacity"] = "1",
        ["font-weight"] = "normal",
        ["font-style"] = "normal",
        ["stroke"] = "none",
        ["stroke-opacity"] = "1",
        ["stroke-linejoin"] = "miter",
        ["stroke-dasharray"] = "none",
        ["stroke-dashoffset"] = "0",
        ["stroke-linecap"] = "round",
    };

    [GeneratedRegex("""<(?<end>/?)(?<tag>[A-Za-z]+)(?<attributes>(?: [\w:-]+="[^"]*")*)(?<empty>/?)>\n?""")]
    private static partial Regex Tags { get; }
    [GeneratedRegex(@" (?<name>[\w:-]+)=""(?<value>[^""]*)""")]
    private static partial Regex Attributes { get; }

    internal static string EncodeToString(PixelScene scene, in RasterSettings raster, in SvgOptions svg = default) => Of(SvgEncoder.EncodeToString(scene, raster, svg));

    internal static string EncodeToString(TextScene scene, in RasterSettings raster, in SvgOptions svg = default) => Of(SvgEncoder.EncodeToString(scene, raster, svg));

    /// <summary>The SVG with each element's own and inherited attributes on it.</summary>
    [return: NotNullIfNotNull(nameof(svg))]
    internal static string? Of(string? svg) {
        if (svg is null)
            return null;
        StringBuilder flat = new(svg.Length * 2);
        Stack<(Dictionary<string, string> Inherited, string End)> open = [];
        open.Push(([], ""));
        int at = 0;
        bool again = false;
        foreach (Match match in Tags.Matches(svg)) {
            flat.Append(svg, at, match.Index - at);
            at = match.Index + match.Length;
            if (match.Groups["end"].Length > 0) {
                string end = open.Pop().End;
                if (end != Run && !(end == LabelEnd && again))
                    flat.Append(match.Value);
                again = end == Within || (end == Run && again);
                continue;
            }
            // The label group begins again after the geometry inside it, unless it ends there.
            string tag = match.Groups["tag"].Value;
            if (again)
                flat.Append(Labels);
            again = false;
            Dictionary<string, string> inherited = new(open.Peek().Inherited), own = [];
            foreach (Match attribute in Attributes.Matches(match.Groups["attributes"].Value))
                (s_inherited.Contains(attribute.Groups["name"].Value) ? inherited : own)[attribute.Groups["name"].Value] = attribute.Groups["value"].Value;
            bool isEmpty = match.Groups["empty"].Length > 0;
            string close = "";
            if (tag == "g" && own.Count == 0) {
                close = Run;
            }
            else if (tag == "g" && own.ContainsKey("fill-rule")) {
                bool within = open.Any(static group => group.End == LabelEnd);
                close = within ? Within : "";
                flat.Append(within ? "</g>\n" : "").Append("<g").Append(own.TryGetValue("mask", out string? mask) ? $" mask=\"{mask}\"" : "").Append(" fill-rule=\"evenodd\" stroke-linecap=\"round\">\n");
            }
            else if (tag == "g" && own.ContainsKey("dominant-baseline")) {
                close = LabelEnd;
                flat.Append(Labels);
            }
            else {
                flat.Append('<').Append(tag);
                bool text = tag == "text", shape = tag is "rect" or "circle" or "ellipse" or "line" or "polygon" or "polyline" or "path", region = own.ContainsKey("data-interactions");
                string[] last = text ? s_text : shape ? s_shape : [];
                foreach ((string name, string value) in own) {
                    if (!last.Contains(name))
                        Append(flat, name, value);
                }
                bool stroked = inherited.GetValueOrDefault("stroke", "none") != "none", pointed = inherited.ContainsKey("pointer-events");
                foreach (string name in last) {
                    if (!(own.TryGetValue(name, out string? value) || inherited.TryGetValue(name, out value)))
                        continue;
                    if (pointed || !(s_initial.GetValueOrDefault(name) == value || (name.StartsWith("stroke", StringComparison.Ordinal) && !stroked) ||
                        (tag == "line" && (name is "fill" or "fill-opacity")) || (name == "fill-opacity" && inherited.GetValueOrDefault("fill") == "none") ||
                        (name == "stroke-dashoffset" && inherited.GetValueOrDefault("stroke-dasharray", "none") == "none"))) {
                        Append(flat, name, value);
                    }
                }
                if (last.Length == 0 && !region) {
                    foreach (Match attribute in Attributes.Matches(match.Groups["attributes"].Value)) {
                        if (!own.ContainsKey(attribute.Groups["name"].Value))
                            flat.Append(attribute.Value);
                    }
                }
                flat.Append(isEmpty ? "/>" : ">").Append(match.Value.EndsWith('\n') ? "\n" : "");
            }
            if (!isEmpty)
                open.Push((inherited, close));
        }
        return flat.Append(svg, at, svg.Length - at).ToString();
    }

    private const string Labels = "<g dominant-baseline=\"central\">\n", Run = "run", Within = "within", LabelEnd = "labels";

    private static void Append(StringBuilder flat, string name, string value) => flat.Append(' ').Append(name).Append("=\"").Append(value).Append('"');
}
