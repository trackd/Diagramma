using Diagramma.Layout;
using Diagramma.Rendering;

namespace Diagramma.Tests.Mermaid.Diagrams.Json;

/// <summary>
/// JSON and YAML text output: Mermaid 13 draws the data in cells (diagram-json's ascii.ts) as the SVG's boxes, each object or array a
/// table of key and value rows, a nested one summarised in its parent's row (<c>[2 items]</c>) and drawn as its own box with an arrow to it.
/// </summary>
public sealed class JsonTextOutputTests {
    private static string Draw(string source, CellCharset charset) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.Parse(source);
        Assert.False(document.HasErrors);
        return Assert.IsType<TextScene>(MermaidDiagram.ArrangeText(document, new TextLayoutOptions { Width = 160 })).ToText(charset);
    }

    private const string Json = """
        json
        {"name": "Ada", "tags": ["x", "y"], "age": 36}
        """;

    [Fact]
    public void Json_IsATableBoxAPath_NestedValuesInTheirOwnBox() {
        Assert.Equal("""
            ┌──────────────────┐
            │                  │      ┌───────┐
            ├──────┬───────────┤      │ tags  │
            │ name │ Ada       │─────▶├───┬───┤
            │ tags │ [2 items] │      │ 0 │ x │
            │ age  │ 36        │      │ 1 │ y │
            └──────┴───────────┘      └───┴───┘
            """, Draw(Json, CellCharset.Unicode));
    }

    [Fact]
    public void Json_InAscii_IsTheSameBoxes() {
        Assert.Equal("""
            +------------------+
            |                  |      +-------+
            +------+-----------+      | tags  |
            | name | Ada       |----->+---+---+
            | tags | [2 items] |      | 0 | x |
            | age  | 36        |      | 1 | y |
            +------+-----------+      +---+---+
            """, Draw(Json, CellCharset.Ascii));
    }

    [Fact]
    public void Yaml_IsDrawnAsTheSameBoxes() {
        string source = "yaml\nname: Ada\ntags:\n  - x";
        Assert.Equal("""
            ┌─────────────────┐      ┌───────┐
            │                 │      │ tags  │
            ├──────┬──────────┤      ├───┬───┤
            │ name │ Ada      │─────▶│ 0 │ x │
            │ tags │ [1 item] │      └───┴───┘
            └──────┴──────────┘
            """, Draw(source, CellCharset.Unicode));
        Assert.Equal("""
            +-----------------+      +-------+
            |                 |      | tags  |
            +------+----------+      +---+---+
            | name | Ada      |----->| 0 | x |
            | tags | [1 item] |      +---+---+
            +------+----------+
            """, Draw(source, CellCharset.Ascii));
    }
}
