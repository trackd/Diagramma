using System.Buffers;
using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using Diagramma.Imaging;
using Diagramma.Layout;
using Diagramma.Mermaid;
using Diagramma.Mermaid.Syntax;
using Diagramma.Rendering;

namespace Diagramma.Editor.Web;

/// <summary>
/// What the page calls: strings in, strings or bytes out, and never an exception. docs/internal/live-editor.md has the contract.
/// One engine serves one thread: it keeps the memory of the reader and of the renderer for the next call.
/// </summary>
public sealed partial class EditorEngine : IDisposable {
    // A page can show no more than this, and a long broken source has a message on every line.
    private const int MaxDiagnostics = 200;
    private readonly MermaidParserContext _reader = new();
    private readonly DiagramEditor _editor = new();
    private readonly ImageRenderer _images = new();

    public void Dispose() {
        _reader.Dispose();
        _editor.Dispose();
    }

    /// <summary>Draws the source. <paramref name="options"/> is <c>{theme?, width?, security?}</c>, or empty.</summary>
    public string Render(string source, string options) {
        long started = Stopwatch.GetTimestamp();
        using var json = new JsonOutput();
        json.Writer.WriteStartObject();
        string type = "", svg = "";
        PixelScene? scene = null;
        MermaidDocument? document = null;
        Diagnostic? refused = null;
        string? failure = null;
        try {
            (DiagramTheme theme, float? width, SecurityProfile security) = ReadOptions(options);
            if (security.MaxSourceLength > 0 && source.Length > security.MaxSourceLength)
                refused = new Diagnostic(DiagnosticSeverity.Error, SourceSpan.Empty, DiagnosticCode.SourceTooLarge);
            else {
                document = _reader.Parse(source);
                type = Name(document.Type);
                scene = MermaidDiagram.Arrange(document, new PixelLayoutOptions { Theme = theme, AvailableWidth = width, Security = security });
                if (scene is not null) {
                    var output = new ImageOptions { Security = security };
                    if (_images.TryRenderSvg(scene, out string? written, output))
                        svg = written;
                    else
                        (scene, failure) = (null, "The drawing is larger than the limits allow.");
                }
            }
        }
        catch (Exception exception) when (exception is not OutOfMemoryException) {
            (scene, svg, failure) = (null, "", exception.Message);
        }
        (int Width, int Height) size = scene?.GetSize() ?? default;
        json.Text("type", type);
        json.Text("svg", svg);
        json.Writer.WriteNumber("width", size.Width);
        json.Writer.WriteNumber("height", size.Height);
        json.Writer.WriteStartArray("diagnostics");
        if (refused is { } limit)
            WriteDiagnostic(json, limit.Severity, limit.Code, default, 1, 1, limit.Message);
        if (document is not null) {
            int written = 0;
            foreach (Diagnostic diagnostic in document.Diagnostics) {
                if (written++ == MaxDiagnostics)
                    break;
                (int line, int column) = document.GetLineColumn(diagnostic.Span.Start);
                WriteDiagnostic(json, diagnostic.Severity, diagnostic.Code, diagnostic.Span, line, column, diagnostic.Message);
            }
        }
        if (failure is not null)
            WriteDiagnostic(json, DiagnosticSeverity.Error, null, default, 1, 1, failure);
        json.Writer.WriteEndArray();
        json.Writer.WriteStartArray("parts");
        if (scene is not null)
            WriteParts(json, scene, type == "state" ? DiagramModel.From(document!) : null);
        json.Writer.WriteEndArray();
        json.Writer.WriteNumber("ms", Math.Round((decimal)Stopwatch.GetElapsedTime(started).TotalMilliseconds, 2));
        json.Writer.WriteEndObject();
        return json.Finish();
    }

    /// <summary>What the designer shows and changes: groups, elements and links with their places in the source, and the kinds there are.</summary>
    public string Model(string source) {
        DiagramModel model = _editor.Read(source);
        using var json = new JsonOutput();
        json.Writer.WriteStartObject();
        json.Text("type", Name(model.Type));
        json.Writer.WriteBoolean("editable", model.IsEditable);
        json.Text("direction", model.Direction switch {
            DiagramDirection.TopToBottom => "TB",
            DiagramDirection.BottomToTop => "BT",
            DiagramDirection.LeftToRight => "LR",
            DiagramDirection.RightToLeft => "RL",
            _ => "",
        });
        json.Text("theme", model.Theme);
        json.Text("look", model.Look);
        json.Text("layout", model.LayoutEngine);
        Write(json, "groups", model.Groups);
        Write(json, "elements", model.Elements);
        json.Writer.WriteStartArray("links");
        foreach (DiagramLink link in model.Links) {
            json.Writer.WriteStartObject();
            json.Writer.WriteNumber("index", link.Index);
            json.Text("from", link.From);
            json.Text("to", link.To);
            json.Text("label", link.Label);
            json.Text("kind", link.Kind);
            json.Span("span", link.Span);
            json.Span("labelSpan", link.LabelSpan);
            json.Writer.WriteEndObject();
        }
        json.Writer.WriteEndArray();
        Write(json, "kinds", model.ElementKinds);
        Write(json, "linkKinds", model.LinkKinds);
        json.Writer.WriteEndObject();
        return json.Finish();
    }

    private static void Write(JsonOutput json, string name, IReadOnlyList<DiagramElement> elements) {
        json.Writer.WriteStartArray(name);
        foreach (DiagramElement element in elements) {
            json.Writer.WriteStartObject();
            json.Text("id", element.Id);
            json.Text("label", element.Label);
            json.Text("kind", element.Kind);
            if (element.Group is null)
                json.Writer.WriteNull("group");
            else
                json.Text("group", element.Group);
            json.Span("span", element.Span);
            json.Span("labelSpan", element.LabelSpan);
            json.Writer.WriteEndObject();
        }
        json.Writer.WriteEndArray();
    }

    private static void Write(JsonOutput json, string name, IReadOnlyList<DiagramKind> kinds) {
        json.Writer.WriteStartArray(name);
        foreach (DiagramKind kind in kinds) {
            json.Writer.WriteStartObject();
            json.Text("id", kind.Id);
            json.Text("name", kind.Name);
            json.Writer.WriteEndObject();
        }
        json.Writer.WriteEndArray();
    }

    /// <summary>The name the page knows a type by.</summary>
    private static string Name(DiagramType? type) => type switch {
        null => "",
        DiagramType.Entity => "er",
        _ => type.Value.ToString().ToLowerInvariant(),
    };

    /// <summary>Makes one change and gives the new source with what to select, or <c>{error}</c>.</summary>
    public string Edit(string source, string edit) {
        string? error;
        using var json = new JsonOutput();
        json.Writer.WriteStartObject();
        try {
            if (ReadEdit(edit, out error) is { } change) {
                EditResult result = _editor.Apply(source, change);
                error = result.Error;
                if (result.IsApplied) {
                    json.Text("source", result.Source);
                    json.Span("select", result.Selection);
                }
            }
        }
        catch (Exception exception) when (exception is not OutOfMemoryException) {
            error = "This change cannot be made here."; // no JSON, or not an object
        }
        if (error is not null)
            json.Text("error", error);
        json.Writer.WriteEndObject();
        return json.Finish();
    }

    private static DiagramEdit? ReadEdit(string edit, out string? error) {
        using var json = JsonDocument.Parse(edit);
        JsonElement root = json.RootElement;
        // What is missing is an id, kind or index that no diagram has, and so gets the library's own message.
        string id = Text("id") ?? "", label = Text("label") ?? "", kind = Text("kind") ?? "";
        int index = Number("index") ?? -1;
        string? op = Text("op");
        error = null;
        DiagramEdit? found = op switch {
            "add" => DiagramEdit.Add(Text("label"), kind, id, Text("group"), Text("from"), Number("after")),
            "connect" => DiagramEdit.Connect(Text("from") ?? "", Text("to") ?? "", kind, Text("label"), Number("after")),
            "rename" => DiagramEdit.Rename(id, label),
            "kind" => DiagramEdit.ChangeKind(id, kind),
            "linkLabel" => DiagramEdit.RenameLink(index, label),
            "linkKind" => DiagramEdit.ChangeLinkKind(index, kind),
            "reverse" => DiagramEdit.ReverseLink(index),
            "group" => DiagramEdit.MoveToGroup(id, Text("group"), Text("label")),
            "color" => DiagramEdit.SetColors(id, Text("fill"), Text("stroke"), Text("color")),
            "delete" => DiagramEdit.Delete(id),
            "deleteLink" => DiagramEdit.DeleteLink(index),
            "direction" => Direction(Text("direction")) is { } direction ? DiagramEdit.SetDirection(direction) : null,
            "config" => DiagramEdit.SetConfig(Text("key") ?? "", Scalar("value")),
            _ => null,
        };
        if (found is null)
            error = op == "direction" ? "There is no such direction." : "There is no such edit.";
        return found;

        static DiagramDirection? Direction(string? name) => name switch {
            "TB" or "TD" => DiagramDirection.TopToBottom,
            "BT" => DiagramDirection.BottomToTop,
            "LR" => DiagramDirection.LeftToRight,
            "RL" => DiagramDirection.RightToLeft,
            _ => null,
        };
        int? Number(string name) => root.TryGetProperty(name, out JsonElement value) && value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out int number) ? number : null;
        string? Scalar(string name) => root.TryGetProperty(name, out JsonElement value) && value.ValueKind is JsonValueKind.Number or JsonValueKind.True or JsonValueKind.False
            ? value.GetRawText() : Text(name);
        string? Text(string name) => root.TryGetProperty(name, out JsonElement value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;
    }

    /// <summary>The drawing as terminal text, or an empty string when there is none.</summary>
    public static string Text(string source, int width, bool ascii) {
        try {
            return MermaidDiagram.TryArrangeText(source, out TextScene? scene, new TextLayoutOptions { Width = Math.Clamp(width, 8, 1000), Security = SecurityProfile.Strict })
                ? scene.ToText(ascii ? CellCharset.Ascii : CellCharset.Unicode)
                : "";
        }
        catch (Exception exception) when (exception is not OutOfMemoryException) {
            return "";
        }
    }

    /// <summary>The escape sequence that shows the drawing in a terminal; <paramref name="protocol"/> is sixel, kitty or iterm2.</summary>
    public string Terminal(string source, string protocol) {
        ImageProtocol? wanted = protocol switch {
            "sixel" => ImageProtocol.Sixel,
            "kitty" => ImageProtocol.Kitty,
            "iterm2" => ImageProtocol.ITerm2,
            _ => null,
        };
        try {
            if (wanted is null || Arrange(source) is not { } scene)
                return "";
            // The drawing's own background: a light drawing's dark text would be lost on a dark terminal.
            var options = new ImageOptions {
                Protocol = wanted.Value,
                Security = SecurityProfile.Strict,
                Raster = new RasterOptions { Background = Background(scene, "theme") },
            };
            var output = new ArrayBufferWriter<char>();
            _images.WriteTerminal(scene, output, options);
            return output.WrittenSpan.ToString();
        }
        catch (Exception exception) when (exception is not OutOfMemoryException) {
            return "";
        }
    }

    /// <summary>
    /// The drawing as PNG, or no bytes when there is none. <paramref name="background"/> is <c>#rrggbb</c>, <c>theme</c>, or
    /// <c>transparent</c>, as is anything else.
    /// </summary>
    public byte[] Png(string source, int scale, string background) {
        try {
            if (Arrange(source) is not { } scene)
                return [];
            var options = new ImageOptions {
                Security = SecurityProfile.Strict,
                Raster = new RasterOptions { Scale = Math.Clamp(scale, 1, 8), Background = Background(scene, background) },
            };
            return _images.TryRenderPng(scene, out byte[]? png, options) ? png : [];
        }
        catch (Exception exception) when (exception is not OutOfMemoryException) {
            return [];
        }
    }

    /// <summary>The C# program that builds the diagram, with notes on what the builders have no call for: <c>{code, notes}</c>.</summary>
    public string CSharp(string source) {
        CSharpProgram program = _editor.WriteCSharp(source);
        using var json = new JsonOutput();
        json.Writer.WriteStartObject();
        json.Text("code", program.Code);
        json.Writer.WriteStartArray("notes");
        foreach (string note in program.Notes)
            json.Text(note);
        json.Writer.WriteEndArray();
        json.Writer.WriteEndObject();
        return json.Finish();
    }

    private static PixelScene? Arrange(string source) =>
        MermaidDiagram.Arrange(source, new PixelLayoutOptions { Theme = DiagramTheme.Mermaid13, Security = SecurityProfile.Strict });

    private static int? Background(PixelScene scene, string name) => name switch {
        "theme" => scene.Theme?.Background ?? 0xffffff,
        ['#', .. { Length: 6 } digits] when int.TryParse(digits, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out int color) => color,
        _ => null,
    };

    private static (DiagramTheme Theme, float? Width, SecurityProfile Security) ReadOptions(string options) {
        DiagramTheme theme = DiagramTheme.Mermaid13;
        float? width = null;
        SecurityProfile security = SecurityProfile.Strict;
        if (string.IsNullOrWhiteSpace(options))
            return (theme, width, security);
        using var json = JsonDocument.Parse(options);
        if (json.RootElement.ValueKind != JsonValueKind.Object)
            return (theme, width, security);
        if (json.RootElement.TryGetProperty("theme", out JsonElement name) && name.ValueKind == JsonValueKind.String) {
            theme = name.GetString() switch {
                null or "" or "mermaid13" => theme,
                "mermaid13-dark" => DiagramTheme.Mermaid13Dark,
                { } other => DiagramTheme.FromMermaid(other) ?? theme,
            };
        }
        if (json.RootElement.TryGetProperty("width", out JsonElement number) && number.ValueKind == JsonValueKind.Number
            && number.TryGetSingle(out float pixels) && pixels >= 1 && float.IsFinite(pixels))
            width = pixels;
        // Anything but the exact word stays strict.
        if (json.RootElement.TryGetProperty("security", out JsonElement level) && level.ValueKind == JsonValueKind.String && level.ValueEquals("standard"))
            security = SecurityProfile.Standard;
        return (theme, width, security);
    }

    private static void WriteDiagnostic(JsonOutput json, DiagnosticSeverity severity, DiagnosticCode? code, SourceSpan span, int line, int column, string message) {
        json.Writer.WriteStartObject();
        json.Text("severity", severity switch { DiagnosticSeverity.Error => "error", DiagnosticSeverity.Warning => "warning", _ => "info" });
        json.Text("code", code is { } known ? known.ToString() : "Failed");
        json.Text("id", code is { } numbered ? string.Create(CultureInfo.InvariantCulture, $"MD{(int)numbered}") : "");
        json.Range(span);
        json.Writer.WriteNumber("line", line);
        json.Writer.WriteNumber("column", column);
        json.Text("message", message);
        json.Writer.WriteEndObject();
    }

    private static void WriteParts(JsonOutput json, PixelScene scene, DiagramModel? states) {
        for (int i = 0; i < scene.Parts.Count; i++) {
            ScenePart part = scene.Parts[i];
            (System.Numerics.Vector2 min, System.Numerics.Vector2 max) = scene.PartBounds(i);
            json.Writer.WriteStartObject();
            // A start or an end has no id in the drawing; the model gives it one.
            json.Text("id", part is { Id.Length: 0, Kind: ScenePartKind.Node } && states?.FindElement(scene, i) is { } marker ? marker.Id : part.Id);
            json.Text("kind", part.Kind switch { ScenePartKind.Edge => "edge", ScenePartKind.Group => "group", ScenePartKind.Note => "note", _ => "node" });
            json.Range(part.SourceSpan ?? default);
            json.Coordinate("x", min.X);
            json.Coordinate("y", min.Y);
            json.Coordinate("w", max.X - min.X);
            json.Coordinate("h", max.Y - min.Y);
            json.Writer.WriteEndObject();
        }
    }
}
