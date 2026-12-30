using System.Text.Json;
using Diagramma.Mermaid.Diagrams.Json;

namespace Diagramma.Mermaid;

/// <summary>Draws JSON as a tree. Start with <see cref="MermaidDiagram.Json"/>.</summary>
/// <example><code>
/// var settings = MermaidDiagram.Json("""{ "service": "checkout", "retries": 3 }""");
/// Console.WriteLine(settings.ToMermaid());
/// </code></example>
public sealed class JsonBuilder : MermaidBuilder {
    private static readonly SourceSyntax s_syntax = new(namesAreIds: false);
    private readonly DiagramDirection _direction;
    private readonly string _json;

    internal JsonBuilder(string json, DiagramDirection direction) : base("json\n", s_syntax) {
        ArgumentNullException.ThrowIfNull(json);
        Check(json);
        (_json, _direction) = (json, direction);
        Start();
    }

    /// <summary>Closes parts of the tree, which show how much is in them instead.</summary>
    /// <param name="paths">Where they stand, such as <c>database</c>, <c>regions[0]</c>, <c>jobs.build</c> or <c>["a key"]</c>.</param>
    public JsonBuilder Collapse(params ReadOnlySpan<string> paths) {
        foreach (string path in paths) {
            Path(path);
            Source.Tail.Write("@{ view: collapsed }\n");
        }
        return this;
    }

    /// <summary>The same from an array, for languages without spans, such as PowerShell.</summary>
    /// <inheritdoc cref="Collapse(ReadOnlySpan{string})"/>
    public JsonBuilder Collapse(params string[] paths) {
        ArgumentNullException.ThrowIfNull(paths);
        return Collapse(new ReadOnlySpan<string>(paths));
    }

    /// <summary>Gives parts of the tree colours.</summary>
    /// <param name="style">The colours and lines.</param>
    /// <param name="paths">Where they stand, such as <c>database</c>, <c>regions[0]</c>, <c>jobs.build</c> or <c>["a key"]</c>.</param>
    public JsonBuilder Style(MermaidStyle style, params ReadOnlySpan<string> paths) {
        if (style.IsDefault)
            return this;
        foreach (string path in paths) {
            Path(path, "style ");
            style.WriteTo(Source.Tail);
        }
        return this;
    }

    /// <summary>The same from an array, for languages without spans, such as PowerShell.</summary>
    /// <inheritdoc cref="Style(MermaidStyle, ReadOnlySpan{string})"/>
    public JsonBuilder Style(MermaidStyle style, params string[] paths) {
        ArgumentNullException.ThrowIfNull(paths);
        return Style(style, new ReadOnlySpan<string>(paths));
    }

    private void Path(string path, string before = "") {
        ArgumentNullException.ThrowIfNull(path);
        if (!JsonPath.Valid(path))
            throw new ArgumentException($"'{ControlText.Visible(path)}' is no path. Write it as database, regions[0], jobs.build or [\"a key\"].", nameof(path));
        Source.Tail.Write(before);
        SourceWriter.Json(Source.Tail, path);
    }

    private static void Check(string json) {
        byte[] bytes = Encoding.UTF8.GetBytes(json);
        var reader = new Utf8JsonReader(bytes, new JsonReaderOptions { MaxDepth = JsonSyntaxParser.MaxDepth });
        try {
            while (reader.Read()) { }
        }
        catch (JsonException fault) {
            throw new ArgumentException($"The text is not JSON. {fault.Message}", nameof(json), fault);
        }
    }

    private protected override void Start() {
        SourceText output = Source.Elements;
        if (_direction != DiagramDirection.LeftToRight) {
            output.Write("direction ");
            output.Write(SourceWriter.DirectionName(_direction));
            output.Write('\n');
        }
        SourceWriter.Json(output, _json);
        output.Write('\n');
    }
}
