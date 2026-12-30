using Diagramma.Imaging;
using Diagramma.Layout.Pixels;
using Diagramma.Mermaid.Diagrams.Class;
using Diagramma.Mermaid.Diagrams.Requirement;

namespace Diagramma.Tests.Layout.Pixels.Routing;

// Mermaid 13's curveResolver: a type reads its own curve key, else the top-level one, and routes stepped for the step
// and rounded curves only (curveRouting).
public sealed class TypeCurveTests {
    private const string Class = "classDiagram\nA --> B\nA --> C\nB --> D\nC --> D";
    private const string Requirement = "requirementDiagram\nrequirement r { id: 1 }\nelement e { type: t }\ne - satisfies -> r";

    [Theory]
    [InlineData(null, true)]
    [InlineData("'class':{'curve':'linear'}", false)]
    [InlineData("'class':{'curve':'basis'}", false)]
    [InlineData("'class':{'curve':'step'}", true)]
    [InlineData("'curve':'linear'", false)]
    [InlineData("'curve':'linear','class':{'curve':'rounded'}", true)]
    // Another type's key is not class's.
    [InlineData("'flowchart':{'curve':'linear'}", true)]
    [InlineData("'state':{'curve':'linear'}", true)]
    public void Class_ReadsItsOwnCurveKey(string? config, bool stepped) {
        using var context = new MermaidParserContext();
        var document = context.Parse(config is null ? Class : "%%{init: {" + config + "}}%%\n" + Class);
        var graph = Assert.IsType<PixelGraph>(ClassLayout.Arrange(document, new PixelLayoutOptions()));
        Assert.Equal(stepped, graph.Graph.Stepped);
    }

    [Theory]
    [InlineData(null, true)]
    [InlineData("'requirement':{'curve':'linear'}", false)]
    [InlineData("'class':{'curve':'linear'}", true)]
    [InlineData("'curve':'basis'", false)]
    public void Requirement_ReadsItsOwnCurveKey(string? config, bool stepped) {
        using var context = new MermaidParserContext();
        var document = context.Parse(config is null ? Requirement : "%%{init: {" + config + "}}%%\n" + Requirement);
        string? caption = null;
        var graph = Assert.IsType<PixelGraph>(RequirementLayout.Arrange(document, new PixelLayoutOptions(), ref caption));
        Assert.Equal(stepped, graph.Graph.Stepped);
    }

    public static TheoryData<string, string> Loops() {
        var data = new TheoryData<string, string>();
        foreach (string source in (string[])["flowchart TD\nA -->|again| A", "flowchart TD\nsubgraph S\nA\nend\nS --> S", "agentflow-beta\nA --> A", "classDiagram\nA --> A : self", "stateDiagram-v2\nA --> A : self",
            "erDiagram\nA ||--o{ A : self", "requirementDiagram\nrequirement r {\nid: 1\n}\nr - copies -> r", "usecase-beta\nLogin --> Login", "usecase-beta\ndirection LR\nactor User\nUser --> User"]) {
            foreach (string layout in (string[])["layered", "compass", "tidy-tree"])
                data.Add(source, layout);
        }
        return data;
    }

    /// <summary>
    /// The legs of a line from a box to itself are short, so Mermaid 13 rounds its corners whatever the curve
    /// (shared/src/svg/route.ts <c>drawEdgeRoute</c> and each type's render).
    /// </summary>
    [Theory]
    [MemberData(nameof(Loops))]
    public void ASelfLoop_IsRoundedWhateverTheCurve(string source, string layout) {
        string rounded = Draw("rounded");
        Assert.All(["basis", "linear", "step"], curve => Assert.Equal(rounded, Draw(curve)));

        string Draw(string curve) {
            using MermaidDocument document = SceneParser.Parse("---\nconfig:\n  layout: " + layout + "\n  curve: " + curve + "\n---\n" + source);
            Assert.True(document.Diagnostics.IsEmpty);
            PixelScene? scene = SceneParser.Arrange(document, new PixelLayoutOptions());
            Assert.NotNull(scene);
            return new ImageRenderer().RenderSvg(scene);
        }
    }
}
