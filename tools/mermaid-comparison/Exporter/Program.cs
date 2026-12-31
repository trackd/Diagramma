using System.Globalization;
using System.Text.Json;
using System.Xml.Linq;
using Diagramma;
using Diagramma.Charts;
using Diagramma.Imaging;
using Diagramma.Mermaid;
using Diagramma.Mermaid.Diagrams.Railroad;
using Diagramma.Mermaid.Syntax;
using Diagramma.Rendering;

// Every mode draws in the invariant culture, so month and day names (gantt's %b, %a) and separators match Mermaid's
// English whatever the machine's culture.
CultureInfo.DefaultThreadCurrentCulture = CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
CultureInfo.DefaultThreadCurrentUICulture = CultureInfo.CurrentUICulture = CultureInfo.InvariantCulture;

if (args is ["--acceptance", var input, var output])
    return Acceptance.Run(input, output);
if (args is ["--project", var projectInput, var projectOutput])
    return Projection.Run(projectInput, projectOutput);
if (args is ["--text-cases", var textInput, var textResult])
    return TextCases.Run(textInput, textResult);
if (args is ["--refusals", var refusalInput, var refusalOutput])
    return Refusals.Run(refusalInput, refusalOutput);
if (args is ["--images", var imageInput, var imageOutput])
    return Images.Run(imageInput, imageOutput);
// --width-cases <cases.json> <drawings.jsonl> <widths> <threads>: each case light and dark at each width, for render-faults.mjs.
if (args is ["--width-cases", var widthInput, var widthOutput, var widthList, var threadText] && int.TryParse(threadText, out int threads) && threads > 0)
    return WidthCases.Run(widthInput, widthOutput, widthList, threads);

bool classic = args.Length > 0 && args[^1] == "--classic";
if (classic)
    args = args[..^1];
// --theme <name> draws with a built-in host theme: default, forest, neutral, dark and base (the classic family), mermaid13
// or mermaid13-dark. Unset, Mermaid 13's (with --classic, the classic default).
DiagramTheme hostTheme = classic ? DiagramTheme.Classic : DiagramTheme.Default;
if (args.Length > 2 && args[^2] == "--theme") {
    DiagramTheme? named = args[^1] switch {
        "default" => DiagramTheme.Classic,
        "forest" => DiagramTheme.Forest,
        "neutral" => DiagramTheme.Neutral,
        "dark" => DiagramTheme.ClassicDark,
        "base" => DiagramTheme.Base,
        "mermaid13" => DiagramTheme.Default,
        "mermaid13-dark" => DiagramTheme.Dark,
        _ => null,
    };
    if (named is null) {
        Console.Error.WriteLine($"Unknown theme {args[^1]}.");
        return 2;
    }
    (hostTheme, args) = (named, args[..^2]);
}
// --png-cases <cases.json> <output-directory> [--scale <1-8>]: the SVG and the PNG of each case, for png-check.mjs.
if (args is ["--png-cases", var pngInput, var pngOutput, .. var pngRest]) {
    int scale = 1;
    if (pngRest is ["--scale", var scaleText] && int.TryParse(scaleText, NumberStyles.None, CultureInfo.InvariantCulture, out int parsed) && parsed is >= 1 and <= 8) {
        scale = parsed;
    }
    else if (pngRest.Length != 0) {
        Console.Error.WriteLine("Usage: Exporter --png-cases <cases.json> <output-directory> [--scale <1-8>] [--classic | --theme <name>]");
        return 2;
    }
    return PngCases.Run(pngInput, pngOutput, scale, hostTheme);
}
bool textOutput = args.Length == 3 && args[2] == "--text";
bool partsOutput = args.Length == 5 && args[4] == "--parts";
float? availableWidth = null;
if ((args.Length == 4 || partsOutput) && args[2] == "--available-width" &&
    float.TryParse(args[3], NumberStyles.Float, CultureInfo.InvariantCulture, out float width) && float.IsFinite(width) && width > 0) {
    availableWidth = width;
}
else if (args.Length != 2 && !textOutput) {
    Console.Error.WriteLine("Usage: Exporter <fixture-directory> <output-directory> [--text | --available-width <pixels> [--parts]] [--classic | --theme <name>]");
    return 2;
}

Directory.CreateDirectory(args[1]);
string[] files = Directory.GetFiles(args[0], "*.mmd");
Array.Sort(files, StringComparer.Ordinal);
if (files.Length == 0) {
    Console.Error.WriteLine("No Mermaid fixtures found.");
    return 1;
}

bool failed = false;
string? imageFixtures = Environment.GetEnvironmentVariable("DIAGRAMMA_IMAGE_FIXTURES");
ImageFixtureResolver? imageResolver = string.IsNullOrEmpty(imageFixtures) ? null : new ImageFixtureResolver(imageFixtures);
bool imageLabels = Environment.GetEnvironmentVariable("DIAGRAMMA_IMAGE_LABELS") == "1";
using var context = new MermaidParserContext();
foreach (string file in files) {
    string name = Path.GetFileNameWithoutExtension(file);
    MermaidDocument document = context.ParseReused(File.ReadAllText(file));
    PixelScene? scene;
    try {
        _ = MermaidDiagram.TryArrange(document, out scene, Clock.Layout with {
            DefaultTheme = hostTheme,
            Width = availableWidth,
            ImageResolver = imageResolver,
            // DIAGRAMMA_IMAGE_LABELS=1 turns on the integrator-only image labels (Mermaid's imageLabels).
            ImageLabels = imageLabels,
        });
    }
    catch (Exception exception) when (exception is not OutOfMemoryException) {
        // One source that throws must not take the drawings of the rest with it.
        File.WriteAllText(Path.Combine(args[1], name + ".diagnostics.txt"), "Error: Crash (0, 0)");
        Console.Error.WriteLine($"{name}: {exception}");
        failed = true;
        continue;
    }
    if (textOutput) {
        if (!MermaidDiagram.TryArrangeText(File.ReadAllText(file), out TextScene? text, new TextLayoutOptions { Now = Clock.Now }))
            File.WriteAllText(Path.Combine(args[1], name + ".diagramma-text-error.txt"), "Diagramma could not render this fixture as a cell scene at width 80.");
        else
            File.WriteAllText(Path.Combine(args[1], name + ".diagramma.txt"), text.ToText());
    }
    string diagnostics = string.Join(Environment.NewLine, document.Diagnostics.ToArray().Select(diagnostic =>
        $"{diagnostic.Severity}: {diagnostic.Code} ({diagnostic.Span.Start}, {diagnostic.Span.Length})"));
    File.WriteAllText(Path.Combine(args[1], name + ".diagnostics.txt"), diagnostics);
    if (scene is null || document.HasErrors) {
        Console.Error.WriteLine($"{name}: failed to arrange{Environment.NewLine}{diagnostics}");
        failed = true;
        continue;
    }
    string svg = SvgEncoder.EncodeToString(scene, new RasterOptions());
    _ = XDocument.Parse(svg);
    File.WriteAllText(Path.Combine(args[1], name + ".svg"), svg);
    if (partsOutput) {
        Dictionary<int, List<float[]>> lines = EdgeLines.Of(scene);
        var parts = scene.Parts.Select((part, index) => {
            (System.Numerics.Vector2 min, System.Numerics.Vector2 max) = scene.PartBounds(index);
            return new {
                Kind = part.Kind.ToString(),
                part.Id,
                part.Text,
                part.From,
                part.To,
                part.Directed,
                SourceSpan = part.SourceSpan is { } span ? new[] { span.Start, span.Length } : null,
                Bounds = new[] { min.X, min.Y, max.X - min.X, max.Y - min.Y },
                Lines = part.Kind == ScenePartKind.Edge && lines.TryGetValue(index, out List<float[]>? drawn) ? drawn : null
            };
        });
        File.WriteAllText(Path.Combine(args[1], name + ".parts.json"), JsonSerializer.Serialize(parts));
    }
    Console.WriteLine($"{name}: exported{(diagnostics.Length > 0 ? " (see diagnostics)" : string.Empty)}");
}

return failed ? 1 : 0;

// The time every mode reads as now, pixels and text alike: text-meaning.mjs and the other comparisons pin Mermaid's Date to it,
// so a gantt's today marker and the date parts its dateFormat leaves out do not change from one day to the next.
internal static class Clock {
    internal static readonly DateTime Now = new(2026, 1, 7);
    /// <summary>What every drawing here starts from: drawings are compared, so they don't hold their sources.</summary>
    internal static readonly PixelLayoutOptions Layout = new() { Now = Now, IncludeSource = false };
}

// The drawn lines of each part (x, y pairs), for the visual review's crossing count. The scene keeps them as its hit
// areas, which are internal, so a tool reads them by reflection.
internal static class EdgeLines {
    internal static Dictionary<int, List<float[]>> Of(PixelScene scene) {
        var result = new Dictionary<int, List<float[]>>();
        if (typeof(PixelScene).GetField("_areas", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)?.GetValue(scene) is not Array areas)
            return result;
        foreach (object? area in areas) {
            if (area is null)
                continue;
            Type type = area.GetType();
            const System.Reflection.BindingFlags any = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;
            if (type.GetProperty("Line", any)?.GetValue(area) is not true || type.GetProperty("Points", any)?.GetValue(area) is not System.Numerics.Vector2[] points
                || type.GetProperty("Part", any)?.GetValue(area) is not int part) {
                continue;
            }

            float[] flat = new float[points.Length * 2];
            for (int i = 0; i < points.Length; i++)
                (flat[2 * i], flat[(2 * i) + 1]) = (MathF.Round(points[i].X, 2), MathF.Round(points[i].Y, 2));
            if (!result.TryGetValue(part, out List<float[]>? list))
                result[part] = list = [];
            list.Add(flat);
        }
        return result;
    }
}

internal static class TextCases {
    // Reads [{ "id", "source", "width"?, "marks"? }] and writes [{ "id", "text" }]: the Unicode text drawing at that many columns
    // (160 when not given), or "drawn": false.
    // With "marks", also the ASCII drawing ("ascii") and the cells of the shapes and the links, for text-marks.mjs to read the ends
    // of each edge from the text.
    public static int Run(string input, string output) {
        using FileStream stream = File.OpenRead(input);
        using var cases = JsonDocument.Parse(stream);
        using var context = new MermaidParserContext();
        using FileStream file = File.Create(output);
        using var writer = new Utf8JsonWriter(file);
        writer.WriteStartArray();
        foreach (JsonElement entry in cases.RootElement.EnumerateArray()) {
            writer.WriteStartObject();
            writer.WriteString("id"u8, entry.GetProperty("id").GetString());
            int width = entry.TryGetProperty("width"u8, out JsonElement columns) ? columns.GetInt32() : 160;
            try {
                MermaidDocument document = context.ParseReused(entry.GetProperty("source").GetString() ?? string.Empty);
                if (MermaidDiagram.TryArrangeText(document, out TextScene? scene, new TextLayoutOptions { Width = width, Now = Clock.Now })) {
                    writer.WriteString("text"u8, scene.ToText(CellCharset.Unicode));
                    if (entry.TryGetProperty("marks"u8, out JsonElement marks) && marks.ValueKind == JsonValueKind.True) {
                        writer.WriteString("ascii"u8, scene.ToText(CellCharset.Ascii));
                        WriteMarks(writer, scene);
                    }
                }
                else {
                    writer.WriteBoolean("drawn"u8, false);
                    writer.WriteStartArray("errors"u8);
                    foreach (ref readonly Diagnostic diagnostic in document.Diagnostics) {
                        if (diagnostic.Severity == DiagnosticSeverity.Error)
                            writer.WriteStringValue(diagnostic.Code.ToString());
                    }

                    writer.WriteEndArray();
                }
            }
            catch (Exception exception) {
                writer.WriteString("crash"u8, exception.GetType().Name + ": " + exception.Message);
            }
            writer.WriteEndObject();
        }
        writer.WriteEndArray();
        return 0;
    }

    // "marks": { "shapes": [[x, y, width, height, kind]], "labels": [[x, y, text]],
    // "links": [{ "from", "to", "label"?, "points": [x1, y1, x2, y2, ...] }] }, in cells.
    private static void WriteMarks(Utf8JsonWriter writer, TextScene scene) {
        writer.WriteStartObject("marks"u8);
        writer.WriteStartArray("shapes"u8);
        foreach (SceneShape shape in scene.Shapes.Span) {
            writer.WriteStartArray();
            writer.WriteNumberValue(shape.X);
            writer.WriteNumberValue(shape.Y);
            writer.WriteNumberValue(shape.Width);
            writer.WriteNumberValue(shape.Height);
            writer.WriteStringValue(shape.Kind.ToString());
            writer.WriteEndArray();
        }
        writer.WriteEndArray();
        writer.WriteStartArray("labels"u8);
        foreach (SceneLabel label in scene.Labels.Span) {
            writer.WriteStartArray();
            writer.WriteNumberValue(label.X);
            writer.WriteNumberValue(label.Y);
            writer.WriteStringValue(label.Text);
            writer.WriteEndArray();
        }
        writer.WriteEndArray();
        writer.WriteStartArray("links"u8);
        foreach (Link link in scene.Links.Span) {
            writer.WriteStartObject();
            writer.WriteNumber("from"u8, link.From);
            writer.WriteNumber("to"u8, link.To);
            if (link.Label.Length > 0)
                writer.WriteString("label"u8, link.Label);
            writer.WriteStartArray("points"u8);
            foreach (SceneStroke stroke in scene.Strokes.Span.Slice(link.FirstStroke, link.StrokeCount)) {
                writer.WriteNumberValue(stroke.X1);
                writer.WriteNumberValue(stroke.Y1);
                writer.WriteNumberValue(stroke.X2);
                writer.WriteNumberValue(stroke.Y2);
            }
            writer.WriteEndArray();
            writer.WriteEndObject();
        }
        writer.WriteEndArray();
        writer.WriteEndObject();
    }
}

internal static class Acceptance {
    // Reads [{ "id", "source" }] and writes [{ "id", "errors": [codes], "warnings": [codes], "arranged"? }] in input order;
    // "firstError" is the source offset of the first error; "arranged" is present when there are no errors and says
    // whether a pixel scene was produced.
    public static int Run(string input, string output) {
        using FileStream stream = File.OpenRead(input);
        using var cases = JsonDocument.Parse(stream);
        using var context = new MermaidParserContext();
        using FileStream file = File.Create(output);
        using var writer = new Utf8JsonWriter(file);
        writer.WriteStartArray();
        foreach (JsonElement entry in cases.RootElement.EnumerateArray()) {
            writer.WriteStartObject();
            writer.WriteString("id"u8, entry.GetProperty("id").GetString());
            try {
                MermaidDocument document = context.ParseReused(entry.GetProperty("source").GetString() ?? string.Empty);
                ReadOnlySpan<Diagnostic> diagnostics = document.Diagnostics;
                WriteCodes(writer, "errors"u8, diagnostics, refused: true);
                bool refused = false;
                foreach (ref readonly Diagnostic diagnostic in diagnostics) {
                    if (!IsRefused(diagnostic))
                        continue;
                    writer.WriteNumber("firstError"u8, diagnostic.Span.Start);
                    refused = true;
                    break;
                }
                WriteCodes(writer, "warnings"u8, diagnostics, refused: false);
                if (!refused)
                    writer.WriteBoolean("arranged"u8, MermaidDiagram.TryArrange(document, out _));
            }
            catch (Exception exception) {
                writer.WriteString("crash"u8, exception.GetType().Name + ": " + exception.Message);
            }
            writer.WriteEndObject();
        }
        writer.WriteEndArray();
        return 0;
    }

    /// <summary>An error, or the warning that a type is drawn here in other large and small letters than Mermaid 13 takes: it says that Mermaid refuses the source.</summary>
    private static bool IsRefused(in Diagnostic diagnostic) => diagnostic.Severity == DiagnosticSeverity.Error
        || (diagnostic.Code == DiagnosticCode.NotInMermaid && diagnostic.Message.StartsWith("This is drawn as '", StringComparison.Ordinal));

    private static void WriteCodes(Utf8JsonWriter writer, ReadOnlySpan<byte> name, ReadOnlySpan<Diagnostic> diagnostics, bool refused) {
        writer.WriteStartArray(name);
        foreach (ref readonly Diagnostic diagnostic in diagnostics) {
            if (refused ? IsRefused(diagnostic) : diagnostic.Severity == DiagnosticSeverity.Warning && !IsRefused(diagnostic))
                writer.WriteStringValue(diagnostic.Code.ToString());
        }

        writer.WriteEndArray();
    }
}

internal static class Projection {
    private static readonly JsonSerializerOptions ContentOptions = new() {
        ReferenceHandler = System.Text.Json.Serialization.ReferenceHandler.IgnoreCycles,
        IncludeFields = true, // value tuples, e.g. QuadrantContent.XAxis
        NumberHandling = System.Text.Json.Serialization.JsonNumberHandling.AllowNamedFloatingPointLiterals,
        MaxDepth = 16,
    };

    // Reads [{ "id", "source" }] and writes what Diagramma draws for each source that arranges without errors:
    // scene parts with bounds, and for charts the chart model (title, axes, series values and content).
    public static int Run(string input, string output) {
        using FileStream stream = File.OpenRead(input);
        using var cases = JsonDocument.Parse(stream);
        using var context = new MermaidParserContext();
        using FileStream file = File.Create(output);
        using var writer = new Utf8JsonWriter(file);
        writer.WriteStartArray();
        foreach (JsonElement entry in cases.RootElement.EnumerateArray()) {
            writer.WriteStartObject();
            writer.WriteString("id"u8, entry.GetProperty("id").GetString());
            try {
                MermaidDocument document = context.ParseReused(entry.GetProperty("source").GetString() ?? string.Empty);
                if (!MermaidDiagram.TryArrange(document, out PixelScene? scene, Clock.Layout with { DefaultTheme = DiagramTheme.Default })) {
                    writer.WriteBoolean("arranged"u8, false);
                }
                else {
                    Write(writer, scene, document);
                    WriteRailroad(writer, document);
                    WriteEmbedded(writer, document);
                }
            }
            catch (Exception exception) {
                writer.WriteString("crash"u8, exception.GetType().Name + ": " + exception.Message);
            }
            writer.WriteEndObject();
        }
        writer.WriteEndArray();
        return 0;
    }

    // The blocks of embedded diagrams: their ids, titles and whether they are folded.
    private static void WriteEmbedded(Utf8JsonWriter writer, MermaidDocument document) {
        bool any = false;
        foreach (EmbeddedDiagram block in document.Descendants<EmbeddedDiagram>()) {
            if (!any)
                writer.WriteStartArray("embeds"u8);
            any = true;
            writer.WriteStartObject();
            writer.WriteString("id"u8, block.Id);
            if (block.HasTitle)
                writer.WriteString("title"u8, block.Title);
            if (block.IsFolded)
                writer.WriteBoolean("folded"u8, true);
            writer.WriteEndObject();
        }
        if (any)
            writer.WriteEndArray();
    }

    private static void Write(Utf8JsonWriter writer, PixelScene scene, MermaidDocument? document = null) {
        // The parts of embedded diagrams come after the host's and belong to the inner diagrams' meaning, not the host's.
        var bodies = new List<SourceSpan>();
        if (document is not null) {
            foreach (EmbeddedDiagram block in document.Descendants<EmbeddedDiagram>())
                bodies.Add(block.BodySpan);
        }

        writer.WriteStartArray("parts"u8);
        for (int index = 0; index < scene.Parts.Count; index++) {
            ScenePart part = scene.Parts[index];
            if (part.SourceSpan is { } span && bodies.Exists(body => span.Start >= body.Start && span.Start < body.Start + body.Length))
                break;
            (System.Numerics.Vector2 min, System.Numerics.Vector2 max) = scene.PartBounds(index);
            writer.WriteStartObject();
            writer.WriteString("kind"u8, part.Kind.ToString());
            writer.WriteString("id"u8, part.Id);
            writer.WriteString("text"u8, part.Text);
            if (part.From >= 0)
                writer.WriteNumber("from"u8, part.From);
            if (part.To >= 0)
                writer.WriteNumber("to"u8, part.To);
            if (part.Directed)
                writer.WriteBoolean("directed"u8, true);
            if (part.Link is { } link)
                writer.WriteString("link"u8, link.Url);
            if (part.Tooltip is { } tooltip)
                writer.WriteString("tooltip"u8, tooltip);
            writer.WriteStartArray("box"u8);
            foreach (float value in (ReadOnlySpan<float>)[min.X, min.Y, max.X, max.Y])
                writer.WriteNumberValue(float.IsFinite(value) ? MathF.Round(value, 1) : 0);
            writer.WriteEndArray();
            writer.WriteEndObject();
        }
        writer.WriteEndArray();
        if (scene.Heading is { } heading)
            writer.WriteString("heading"u8, heading);
        if (scene.Chart?.Model is not { } model)
            return;
        writer.WriteStartObject("chart"u8);
        writer.WriteString("title"u8, model.Title);
        writer.WriteBoolean("horizontal"u8, model.Horizontal);
        WriteAxis(writer, "x"u8, model.XAxis);
        WriteAxis(writer, "y"u8, model.YAxis);
        writer.WriteStartArray("series"u8);
        double[] x = [], y = [];
        foreach (ChartSeries series in model.Series) {
            int count = series.Data.CopyTo(ref x, ref y);
            writer.WriteStartObject();
            writer.WriteString("name"u8, series.Name);
            writer.WriteString("kind"u8, series.Kind.ToString());
            writer.WriteBoolean("visible"u8, series.Visible);
            writer.WriteStartArray("x"u8);
            foreach (double value in x.AsSpan(0, count))
                writer.WriteNumberValue(double.IsFinite(value) ? value : 0);
            writer.WriteEndArray();
            writer.WriteStartArray("y"u8);
            foreach (double value in y.AsSpan(0, count))
                writer.WriteNumberValue(double.IsFinite(value) ? value : 0);
            writer.WriteEndArray();
            writer.WriteEndObject();
        }
        writer.WriteEndArray();
        if (model.Content is { } content) {
            writer.WriteString("contentType"u8, content.GetType().Name);
            writer.WritePropertyName("content"u8);
            try {
                JsonSerializer.Serialize(writer, content, content.GetType(), ContentOptions);
            }
            catch (Exception exception) when (exception is JsonException or NotSupportedException or InvalidOperationException) {
                writer.WriteStringValue("unserializable: " + exception.Message);
            }
        }
        writer.WriteEndObject();
    }

    // What is in a railroad's rules: a scene holds only their stations, not the tracks between them. The stations' texts are in the parts.
    private static void WriteRailroad(Utf8JsonWriter writer, MermaidDocument document) {
        bool any = false;
        foreach (RailroadRule rule in document.Descendants<RailroadRule>()) {
            if (!any)
                writer.WriteStartArray("rules"u8);
            any = true;
            WriteAlternatives(writer, rule.Alternatives);
        }
        if (any)
            writer.WriteEndArray();
    }

    private static void WriteAlternatives(Utf8JsonWriter writer, SyntaxChildren<RailroadAlternative> alternatives) {
        writer.WriteStartArray();
        foreach (RailroadAlternative alternative in alternatives) {
            writer.WriteStartArray();
            foreach (RailroadElement element in alternative.Elements) {
                writer.WriteStartObject();
                writer.WriteString("kind"u8, element.Kind.ToString());
                writer.WriteNumber("min"u8, element.Minimum);
                if (element.Maximum is { } maximum)
                    writer.WriteNumber("max"u8, maximum);
                if (element.Lookahead != RailroadLookahead.None)
                    writer.WriteString("lookahead"u8, element.Lookahead.ToString());
                if (element.IsException)
                    writer.WriteBoolean("exception"u8, true);
                if (element.Kind == RailroadElementKind.Group) {
                    writer.WritePropertyName("alternatives"u8);
                    WriteAlternatives(writer, element.Alternatives);
                }
                writer.WriteEndObject();
            }
            writer.WriteEndArray();
        }
        writer.WriteEndArray();
    }

    private static void WriteAxis(Utf8JsonWriter writer, ReadOnlySpan<byte> name, ChartAxis axis) {
        writer.WriteStartObject(name);
        writer.WriteString("title"u8, axis.Title);
        if (axis.Minimum is { } minimum)
            writer.WriteNumber("min"u8, minimum);
        if (axis.Maximum is { } maximum)
            writer.WriteNumber("max"u8, maximum);
        if (axis.Categories is { } categories) {
            writer.WriteStartArray("categories"u8);
            foreach (string category in categories)
                writer.WriteStringValue(category);
            writer.WriteEndArray();
        }
        writer.WriteEndObject();
    }
}
