using System.Xml.Linq;
using Diagramma.Imaging;
using Diagramma.Mermaid;
using Diagramma.Tests.Imaging;

namespace Diagramma.Tests.Mermaid.Diagrams.State;

/// <summary>
/// State statements the meaning corpus does not settle, drawn as Mermaid 13.0.0 draws them in Edge (probed with diagram-state
/// 13.0.0 in classic): directions, `scale` and `hide empty description`, classes and styles, `classDef default`, clicks and
/// embedded diagrams.
/// </summary>
[Collection(SerialImaging.Name)]
public sealed class StateSyntaxRowTests {
    private static readonly XNamespace Svg = "http://www.w3.org/2000/svg";

    /// <summary>`direction BT` puts B above A (13.0.0: A at y 106, B at 24) and `RL` B left of A (A at x 262, B at 76).</summary>
    [Theory]
    [InlineData("BT", 0, -1)]
    [InlineData("RL", -1, 0)]
    public void Directions_RunAsMermaid13Runs(string direction, int x, int y) {
        XElement svg = Draw("stateDiagram-v2\n  direction " + direction + "\n  [*] --> A\n  A --> B");
        (float ax, float ay) = At(svg, "A");
        (float bx, float by) = At(svg, "B");
        Assert.Equal(x, MathF.Sign(MathF.Round(bx - ax)));
        Assert.Equal(y, MathF.Sign(MathF.Round(by - ay)));
    }

    /// <summary>
    /// A composite without a direction runs from top to bottom whichever way the diagram runs, and one a transition crosses runs as
    /// its parent does, its own direction or not (diagram-state layout/prepare.ts `groupDir`, `crossed`).
    /// </summary>
    [Theory]
    [InlineData("LR", "A --> D\nstate D {\nx --> y\n}", 0, 1)]
    [InlineData("BT", "A --> D\nstate D {\nx --> y\n}", 0, 1)]
    [InlineData("LR", "A --> D\nstate D {\ndirection RL\nx --> y\n}", -1, 0)]
    [InlineData("LR", "A --> D\nstate D {\ndirection LR\nstate E {\nx --> y\n}\n}", 0, 1)]
    [InlineData("LR", "A --> x\nstate D {\nx --> y\n}", 1, 0)]
    [InlineData("LR", "A --> x\nstate D {\ndirection BT\nx --> y\n}", 1, 0)]
    [InlineData("LR", "A --> D\nstate D {\nx --> z\n--\ny --> w\n}", 1, 0)]
    [InlineData("LR", "A --> x\nstate D {\nx --> z\n--\ny --> w\n}", -1, 1)]
    public void ACompositesInside_RunsDownUnlessItSaysOtherwise(string direction, string body, int x, int y) {
        XElement svg = Draw("stateDiagram-v2\ndirection " + direction + "\n" + body);
        (float ax, float ay) = At(svg, "x");
        (float bx, float by) = At(svg, "y");
        Assert.Equal((x, y), (MathF.Sign(MathF.Round(bx - ax)), MathF.Sign(MathF.Round(by - ay))));
    }

    /// <summary>`scale 200 width` and `hide empty description` are read and change nothing, in Mermaid 13 as here.</summary>
    [Theory]
    [InlineData("  scale 200 width\n")]
    [InlineData("  hide empty description\n")]
    public void IgnoredStatements_ChangeNothing(string statement) {
        const string body = "  [*] --> A\n  A --> B";
        Assert.Equal(Draw("stateDiagram-v2\n" + body).ToString(SaveOptions.DisableFormatting), Draw("stateDiagram-v2\n" + statement + body).ToString(SaveOptions.DisableFormatting));
    }

    /// <summary>`classDef`, `:::`, `class` and `style` paint the fills, strokes and text Mermaid 13 paints.</summary>
    [Fact]
    public void ClassesAndStyles_PaintTheirStates() {
        XElement svg = Draw("stateDiagram-v2\n  classDef hot fill:#ff9966,color:#cc0000,stroke:#00aa00\n  [*] --> A\n  A --> B:::hot\n  B --> C\n  C --> D\n"
            + "  class C hot\n  style D fill:#99ccff,stroke:#0000ff");
        Assert.Equal(2, svg.Descendants(Svg + "rect").Count(static rect => (string?)rect.Attribute("fill") == "#ff9966"));
        Assert.Equal(2, svg.Descendants(Svg + "rect").Count(static rect => (string?)rect.Attribute("stroke") == "#00aa00"));
        Assert.Contains(svg.Descendants(Svg + "rect"), static rect => (string?)rect.Attribute("fill") == "#99ccff");
        Assert.Contains(svg.Descendants(Svg + "rect"), static rect => (string?)rect.Attribute("stroke") == "#0000ff");
        Assert.All(svg.Descendants(Svg + "text").Where(static text => text.Value is "B" or "C"), static text => Assert.Equal("#cc0000", (string?)text.Attribute("fill")));
    }

    /// <summary>
    /// Mermaid 13 refuses `classDef default` in a state diagram at its id ("`classDef default` is not supported in state
    /// diagrams", line 2, column 12), whatever its case, and `default` as a state id at the id.
    /// </summary>
    [Theory]
    [InlineData("stateDiagram-v2\n  classDef ^default fill:#eeffee\n  [*] --> A")]
    [InlineData("stateDiagram-v2\n  classDef ^Default fill:#eeffee\n  [*] --> A")]
    [InlineData("stateDiagram-v2\n  [*] --> ^default\n  default --> B")]
    public void DefaultClassesAndStates_AreRejectedAtTheirId(string marked) {
        string source = marked.Replace("^", "", StringComparison.Ordinal);
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Diagnostic error = document.Diagnostics.ToArray().First(static d => d.Severity == DiagnosticSeverity.Error);
        Assert.Equal(marked.IndexOf('^', StringComparison.Ordinal), error.Span.Start);
        Assert.False(MermaidDiagram.TryArrange(source, out _));
        Assert.NotNull(MermaidDiagram.Arrange("stateDiagram-v2\n  classDef defaultish fill:#eeffee\n  [*] --> A:::defaultish"));
    }

    /// <summary>After `class a,` at a line end Mermaid 13 reads the class ids on over the line break, so a `classDef default` there is accepted.</summary>
    [Fact]
    public void DefaultClass_AfterAnOpenClassList_IsAccepted() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("stateDiagram-v2\n  class a,b , c,  d x\n  class a,\n  classDef default fill:red\n");
        Assert.DoesNotContain(document.Diagnostics.ToArray(), static d => d.Severity == DiagnosticSeverity.Error);
    }

    /// <summary>`click A "url" "tooltip"` and `click B href "url"` link their states, the first with its tooltip.</summary>
    [Fact]
    public void Clicks_LinkTheirStates() {
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(
            "stateDiagram-v2\n  [*] --> A\n  A --> B\n  click A \"https://example.com/a\" \"Tip A\"\n  click B href \"https://example.com/b\""));
        ScenePart a = scene.Parts.Single(static part => part.Id == "A"), b = scene.Parts.Single(static part => part.Id == "B");
        Assert.Equal("https://example.com/a", a.Link?.Url);
        Assert.Equal("Tip A", a.Tooltip);
        Assert.Equal("https://example.com/b", b.Link?.Url);
    }

    /// <summary>`mermaid E["Pie"] { … }` draws the embedded chart in the state, with its title and slices' labels.</summary>
    [Fact]
    public void EmbeddedDiagrams_AreDrawnInTheirState() {
        string[] texts = [.. Draw("stateDiagram-v2\n  [*] --> E\n  mermaid E[\"Pie\"] {\n    pie\n      \"a\": 1\n      \"b\": 2\n  }").Descendants(Svg + "text").Select(static text => text.Value)];
        Assert.Contains("Pie", texts);
        Assert.Contains("a", texts);
        Assert.Contains("b", texts);
    }

    /// <summary>`id@{ view: collapsed }` folds the block to its title and type; the key and the value may be quoted.</summary>
    [Theory]
    [InlineData("stateDiagram-v2", "@{ view: collapsed }")]
    [InlineData("stateDiagram-v2", "@{ \"view\":\"collapsed\" }")]
    [InlineData("stateDiagram-v2", "@{'view': 'collapsed'}")]
    [InlineData("flowchart TD", "@{ view: collapsed }")]
    public void FoldedEmbeddedDiagram_ShowsItsTitleOnly(string header, string fold) {
        string[] texts = [.. Draw($"{header}\n  mermaid E[\"Shares\"] {{\n    pie\n      \"apples\": 1\n      \"pears\": 2\n  }}\n  E{fold}").Descendants(Svg + "text").Select(static text => text.Value)];
        Assert.Contains("Shares", texts);
        Assert.Contains(texts, static text => text.Contains("pie", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain("apples", texts);
    }

    /// <summary>A state's block takes no other data: a plain key needs a blank after its colon, and nothing may follow the value.</summary>
    [Theory]
    [InlineData("@{ view:collapsed }")]
    [InlineData("@{ view: expanded }")]
    [InlineData("@{ view: collapsed, w: 1 }")]
    [InlineData("@{ 'view\": collapsed }")]
    public void OtherDataOnAnEmbeddedDiagram_IsAnError(string data) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("stateDiagram-v2\n  mermaid E {\n    pie\n      \"a\": 1\n  }\n  E" + data);
        Assert.Contains(document.Diagnostics.ToArray(), static diagnostic => diagnostic.Code == DiagnosticCode.InvalidStateData);
    }

    private static XElement Draw(string source) => XDocument.Parse(SvgEncoder.EncodeToString(Assert.IsType<PixelScene>(
        MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Classic })), new RasterOptions())).Root!;

    private static (float X, float Y) At(XElement svg, string label) {
        XElement text = svg.Descendants(Svg + "text").First(text => text.Value == label);
        return (float.Parse((string)text.Attribute("x")!, System.Globalization.CultureInfo.InvariantCulture), float.Parse((string)text.Attribute("y")!, System.Globalization.CultureInfo.InvariantCulture));
    }
}
