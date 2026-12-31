using System.Reflection;
using System.Text.Json;
using Diagramma.Shared.Output;
// By name, so that this one wins over what a program calls the same.
using Drawer = Diagramma.Shared.Output.Drawer;

namespace Diagramma.Shared.Mcp;

/// <summary>What a tool answers.</summary>
internal sealed record ToolResult(string? Text, bool IsError = false) {
    /// <summary>A PNG.</summary>
    internal byte[]? Image { get; init; }

    /// <summary>The same as <see cref="Text"/> for programs.</summary>
    internal Action<Utf8JsonWriter>? Structure { get; init; }

    internal static ToolResult Mistake(string text) => new(text, IsError: true);

    internal void Write(Utf8JsonWriter json) {
        json.WriteStartArray("content"u8);
        if (Image is { } image) {
            json.WriteStartObject();
            json.WriteString("type"u8, "image"u8);
            json.WriteBase64String("data"u8, image);
            json.WriteString("mimeType"u8, "image/png"u8);
            json.WriteEndObject();
        }
        if (Text is { } text) {
            json.WriteStartObject();
            json.WriteString("type"u8, "text"u8);
            json.WriteString("text"u8, text);
            json.WriteEndObject();
        }
        json.WriteEndArray();
        if (Structure is { } structure) {
            json.WritePropertyName("structuredContent"u8);
            structure(json);
        }
        json.WriteBoolean("isError"u8, IsError);
    }
}

/// <summary>The tools of the MCP server. They get text and give text or a picture: no files, no network.</summary>
internal static class McpTools {
    internal const string Instructions = "Checks and draws Mermaid 13 diagrams without a browser. Check a diagram before you show it to the user, correct what is reported, and check again.";

    private const string Check = "check_diagram", Draw = "draw_diagram", Types = "diagram_types", ExamplePrefix = "example/";

    internal static readonly string[] Names = [Check, Draw, Types];

    /// <summary>The longest that one call works. The profile's own deadline is for each diagram's layout.</summary>
    internal static readonly TimeSpan MaxTime = TimeSpan.FromSeconds(10);

    // The text comes from a model, which may have read it anywhere.
    private static readonly PixelLayoutOptions s_layout = new() { Security = SecurityProfile.Strict };

    private static readonly Lazy<SortedDictionary<string, string>> s_examples = new(Examples);

    private const string Definitions = """
        [{
          "name": "check_diagram", "title": "Check a Mermaid diagram",
          "description": "Reads a Mermaid diagram and reports every mistake with its line, column and code. Use it after writing or changing a diagram.",
          "inputSchema": { "type": "object", "properties": { "source": { "type": "string", "description": "The Mermaid text, without a Markdown fence" } }, "required": ["source"], "additionalProperties": false },
          "outputSchema": { "type": "object", "properties": {
            "valid": { "type": "boolean", "description": "Whether the diagram can be drawn" },
            "findings": { "type": "array", "items": { "type": "object", "properties": {
              "severity": { "type": "string", "enum": ["error", "warning"] }, "line": { "type": "integer" }, "column": { "type": "integer" },
              "code": { "type": "string" }, "message": { "type": "string" } }, "required": ["severity", "line", "column", "message"] } } }, "required": ["valid", "findings"] },
          "annotations": { "readOnlyHint": true, "openWorldHint": false }
        }, {
          "name": "draw_diagram", "title": "Draw a Mermaid diagram",
          "description": "Draws a Mermaid diagram as a PNG picture to look at, or as SVG text to put into a page or a file.",
          "inputSchema": { "type": "object", "properties": {
            "source": { "type": "string", "description": "The Mermaid text, without a Markdown fence" },
            "format": { "type": "string", "enum": ["png", "svg"], "default": "png" },
            "theme": { "type": "string", "description": "A theme of Mermaid, such as default, dark, forest, neutral or neo. One in the diagram wins." } }, "required": ["source"], "additionalProperties": false },
          "annotations": { "readOnlyHint": true, "openWorldHint": false }
        }, {
          "name": "diagram_types", "title": "List Mermaid's diagram types",
          "description": "Lists the types of Mermaid 13 diagrams. With a type it gives a correct example to start from. Use it before writing a type you do not know well.",
          "inputSchema": { "type": "object", "properties": { "type": { "type": "string", "description": "One of the listed names; leave it out for the list" } }, "additionalProperties": false },
          "annotations": { "readOnlyHint": true, "openWorldHint": false }
        }]
        """;

    internal static bool Has(string name) => Names.Contains(name);

    internal static void List(Utf8JsonWriter json) {
        json.WritePropertyName("tools"u8);
        using var tools = JsonDocument.Parse(Definitions);
        tools.WriteTo(json);
    }

    internal static ToolResult Call(string name, JsonElement arguments, CancellationToken stop) {
        if (name == Types)
            return TypesOf(Text(arguments, "type"));
        if (Text(arguments, "source") is not { } source)
            return ToolResult.Mistake("The argument 'source' is missing: the Mermaid text.");
        var found = new List<Finding>();
        if (name == Check) {
            bool isValid = Drawn(new() { Layout = s_layout }, Format.Svg) is not null;
            string text = found.Count == 0 ? "The diagram is correct." : $"{(isValid ? "The diagram can be drawn." : "The diagram cannot be drawn.")}\n{Said(found)}";
            return new(text) {
                Structure = json => {
                    json.WriteStartObject();
                    json.WriteBoolean("valid"u8, isValid);
                    json.WriteStartArray("findings"u8);
                    foreach (Finding finding in found) {
                        json.WriteStartObject();
                        json.WriteString("severity"u8, finding.IsError ? "error"u8 : "warning"u8);
                        json.WriteNumber("line"u8, finding.Line);
                        json.WriteNumber("column"u8, finding.Column);
                        if (finding.Code is { } code)
                            json.WriteString("code"u8, code);
                        json.WriteString("message"u8, finding.Message);
                        json.WriteEndObject();
                    }
                    json.WriteEndArray();
                    json.WriteEndObject();
                },
            };
        }
        string format = Text(arguments, "format") ?? "png";
        if (format is not ("png" or "svg"))
            return ToolResult.Mistake("The argument 'format' is png or svg.");
        PixelLayoutOptions layout = s_layout;
        if (Text(arguments, "theme") is { } named) {
            if (Themes.Named(named, out string? error) is not { } theme)
                return ToolResult.Mistake(error!);
            layout = layout with { DefaultTheme = theme };
        }
        if (Drawn(new() { Layout = layout }, format == "png" ? Format.Png : Format.Svg) is not { } drawing)
            return ToolResult.Mistake($"The diagram cannot be drawn.\n{Said(found)}");
        // An SVG stands alone, so that it can be used as it is.
        return format == "svg" ? new(System.Text.Encoding.UTF8.GetString(drawing.Bytes)) : new(found.Count == 0 ? null : Said(found)) { Image = drawing.Bytes };

        Drawing? Drawn(DrawSettings settings, Format format) {
            using var drawer = new Drawer(settings, found.Add);
            return drawer.Draw(new("diagram", source), format, stop);
        }
    }

    private static string Said(List<Finding> found) =>
        string.Join('\n', found.Select(static finding => $"line {finding.Line}, column {finding.Column}: {(finding.IsError ? "error" : "warning")}{(finding.Code is null ? "" : " " + finding.Code)}: {finding.Message}"));

    private static ToolResult TypesOf(string? type) {
        SortedDictionary<string, string> examples = s_examples.Value;
        if (type is null)
            return new($"The types: {string.Join(", ", examples.Keys)}. Ask for one of them to get an example.");
        return examples.Keys.FirstOrDefault(known => known.Equals(type, StringComparison.OrdinalIgnoreCase)) is { } name ? new(examples[name])
            : ToolResult.Mistake($"There is no type '{Shared.Names.Clean(type)}'.{(Shared.Names.Nearest(type, examples.Keys) is { } near ? $" Did you mean {near}?" : "")} The types: {string.Join(", ", examples.Keys)}.");
    }

    /// <summary>The shortest example of each type.</summary>
    private static SortedDictionary<string, string> Examples() {
        var examples = new SortedDictionary<string, string>(StringComparer.Ordinal);
        Assembly own = typeof(McpTools).Assembly;
        foreach (string name in own.GetManifestResourceNames().Where(static name => name.StartsWith(ExamplePrefix, StringComparison.Ordinal)).Order(StringComparer.Ordinal)) {
            using var reader = new StreamReader(own.GetManifestResourceStream(name)!);
            string type = name.Split('/')[1], text = reader.ReadToEnd().ReplaceLineEndings("\n");
            if (!examples.TryGetValue(type, out string? known) || text.Length < known.Length)
                examples[type] = text;
        }
        return examples;
    }

    private static string? Text(JsonElement arguments, string name) => arguments.ValueKind == JsonValueKind.Object && arguments.TryGetProperty(name, out JsonElement value)
        ? value.ValueKind == JsonValueKind.String ? value.GetString() : throw new InvalidOperationException($"The argument '{name}' is a string.") : null;
}
