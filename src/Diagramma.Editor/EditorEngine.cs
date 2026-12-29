using System.Buffers;
using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using Diagramma.Imaging;
using Diagramma.Layout;
using Diagramma.Mermaid;
using Diagramma.Mermaid.Syntax;
using Diagramma.Rendering;

namespace Diagramma.Editor;

/// <summary>
/// What the page calls: strings in, strings or bytes out, and never an exception. docs/internal/live-editor.md has the contract.
/// One engine serves one thread: it keeps the memory of the reader and of the renderer for the next call.
/// </summary>
public sealed partial class EditorEngine : IDisposable {
    // A page can show no more than this, and a long broken source has a message on every line.
    private const int MaxDiagnostics = 200;
    private readonly MermaidParserContext _reader = new();
    private readonly ImageRenderer _images = new();

    public void Dispose() => _reader.Dispose();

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
                type = DiagramTypes.Name(DiagramTypes.Diagram(document));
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
            WriteDiagnostic(json, limit.Severity, limit.Code.ToString(), default, 1, 1, limit.Message);
        if (document is not null) {
            int written = 0;
            foreach (Diagnostic diagnostic in document.Diagnostics) {
                if (written++ == MaxDiagnostics)
                    break;
                (int line, int column) = document.GetLineColumn(diagnostic.Span.Start);
                WriteDiagnostic(json, diagnostic.Severity, diagnostic.Code.ToString(), diagnostic.Span, line, column, diagnostic.Message);
            }
        }
        if (failure is not null)
            WriteDiagnostic(json, DiagnosticSeverity.Error, "Failed", default, 1, 1, failure);
        json.Writer.WriteEndArray();
        json.Writer.WriteStartArray("parts");
        if (scene is not null)
            WriteParts(json, scene, type == "state" ? new DiagramModel(document!) : null);
        json.Writer.WriteEndArray();
        json.Writer.WriteNumber("ms", Math.Round((decimal)Stopwatch.GetElapsedTime(started).TotalMilliseconds, 2));
        json.Writer.WriteEndObject();
        return json.Finish();
    }

    /// <summary>What the designer shows and changes: groups, elements and links with their places in the source, and the kinds there are.</summary>
    public string Model(string source) {
        try {
            Limit(source);
            return new DiagramModel(_reader.Parse(source)).Write();
        }
        catch (Exception exception) when (exception is not OutOfMemoryException) {
            return """{"type":"","editable":false,"direction":"","groups":[],"elements":[],"links":[],"kinds":[],"linkKinds":[]}""";
        }
    }

    /// <summary>Makes one change and gives the new source with what to select, or <c>{error}</c>.</summary>
    public string Edit(string source, string edit) {
        using var json = new JsonOutput();
        try {
            Limit(source);
            EditRequest request = ReadEdit(edit);
            MermaidDocument document = _reader.Parse(source);
            int errors = Errors(document);
            (string changed, SourceSpan select) = Change(document, request);
            MermaidDocument after = _reader.Parse(changed);
            if (Errors(after) > errors)
                throw new EditException(request is { Op: "add", Kind: "group" } && DiagramTypes.Name(DiagramTypes.Diagram(after)) == "class"
                    ? "A namespace needs a class: move one into a new group." : "Mermaid cannot read the diagram with this change.");
            json.Writer.WriteStartObject();
            json.Text("source", changed);
            json.Span("select", select);
            json.Writer.WriteEndObject();
            return json.Finish();
        }
        catch (Exception exception) when (exception is not OutOfMemoryException) {
            using var failed = new JsonOutput();
            failed.Writer.WriteStartObject();
            failed.Text("error", exception is EditException ? exception.Message : "This change cannot be made here.");
            failed.Writer.WriteEndObject();
            return failed.Finish();
        }
    }

    private (string Source, SourceSpan Select) Change(MermaidDocument document, EditRequest request) {
        if (request.Op == "config") {
            var config = new ConfigEdit(document);
            config.Set(request.Key ?? "", request.Value);
            return config.Finish();
        }
        var model = new DiagramModel(document);
        if (request is { Op: "group", Label: { } title } && (string.IsNullOrEmpty(request.Group) || !model.TryFindGroup(request.Group, out _))) {
            // A new group: it is made first, and found by its place.
            (string made, SourceSpan name) = Run(model, new("add") { Kind = "group", Label = title, Id = request.Group });
            model = new DiagramModel(_reader.Parse(made));
            Element? group = null;
            foreach (Element known in model.Groups) {
                if (known.Span.Start <= name.Start && name.Start < known.Span.End)
                    group = known;
            }
            request = request with { Group = group?.Id };
        }
        return Run(model, request);

        static (string Source, SourceSpan Select) Run(DiagramModel model, EditRequest request) {
            var work = SourceEdit.For(model);
            work.Run(request);
            return work.Finish();
        }
    }

    /// <summary>What is too long to draw is too long to change.</summary>
    private static void Limit(string source) {
        if (source.Length > SecurityProfile.Strict.MaxSourceLength)
            throw new EditException(string.Create(CultureInfo.InvariantCulture, $"The source is longer than the {SecurityProfile.Strict.MaxSourceLength} characters that Mermaid draws."));
    }

    private static int Errors(MermaidDocument document) {
        int count = 0;
        foreach (Diagnostic diagnostic in document.Diagnostics)
            count += diagnostic.Severity == DiagnosticSeverity.Error ? 1 : 0;
        return count;
    }

    private static EditRequest ReadEdit(string edit) {
        using var json = JsonDocument.Parse(edit);
        JsonElement root = json.RootElement;
        return new EditRequest(Text("op") ?? "") {
            Id = Text("id"), From = Text("from"), To = Text("to"), Label = Text("label"), Kind = Text("kind"), Group = Text("group"),
            Fill = Text("fill"), Stroke = Text("stroke"), Color = Text("color"), Direction = Text("direction"), Key = Text("key"), Value = Scalar("value"),
            Index = Number("index") ?? -1, After = Number("after"),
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
        var code = new CSharpCode();
        string program = "";
        try {
            Limit(source);
            MermaidDocument document = _reader.Parse(source);
            if (DiagramTypes.Name(DiagramTypes.Diagram(document)).Length > 0 && Errors(document) == 0)
                program = CSharpDiagram.Write(document, code);
            else
                code.Note("Mermaid cannot read the diagram as it is; its messages say why.");
        }
        catch (Exception exception) when (exception is not OutOfMemoryException) {
            code.Note(exception is EditException ? exception.Message : "The C# for this diagram could not be written.");
        }
        using var json = new JsonOutput();
        json.Writer.WriteStartObject();
        json.Text("code", program);
        json.Writer.WriteStartArray("notes");
        foreach (string note in code.Notes)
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

    private static void WriteDiagnostic(JsonOutput json, DiagnosticSeverity severity, string code, SourceSpan span, int line, int column, string message) {
        json.Writer.WriteStartObject();
        json.Text("severity", severity switch { DiagnosticSeverity.Error => "error", DiagnosticSeverity.Warning => "warning", _ => "info" });
        json.Text("code", code);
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
            json.Text("id", part is { Id.Length: 0, Kind: ScenePartKind.Node, SourceSpan: { } marker } && states?.Elements.Find(state => state.Span == marker) is { Id: { } id } ? id : part.Id);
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
