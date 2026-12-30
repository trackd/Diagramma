using System.Collections;
using Diagramma.Imaging;
using Diagramma.Layout;
using Diagramma.Rendering;

namespace Diagramma.Tests.Imaging.Security;

/// <summary><see cref="SecurityProfile.AllowedTypes"/>: which sources it draws, in each call, and that a refused one is not read.</summary>
public sealed class AllowedTypesTests {
    private static SecurityProfile Only(params DiagramType[] types) => new() { AllowedTypes = types };

    /// <summary>Whether each call that draws agrees, and refuses with the one code.</summary>
    private static bool Draws(string source, SecurityProfile profile) {
        var pixels = new PixelLayoutOptions { Security = profile };
        var cells = new TextLayoutOptions { Security = profile };
        bool drawn = MermaidDiagram.TryArrange(source, out _, pixels);
        Assert.Equal(drawn, MermaidDiagram.TryArrangeText(source, out _, cells));
        Assert.Equal(drawn, MermaidDiagram.TryArrange(source, out _, new PixelLayoutOptions { Security = profile, Mode = LayoutMode.Cells }));
        using var context = new MermaidParserContext();
        MermaidDocument document = context.Parse(source);
        Assert.Equal(drawn, OrNull.Arrange(document, pixels) is not null);
        Assert.Equal(drawn, OrNull.ArrangeText(document, cells) is not null);
        foreach (Action call in (Action[])[() => MermaidDiagram.Arrange(source, pixels), () => MermaidDiagram.ArrangeText(source, cells),
            () => MermaidDiagram.ToSvg(source, layout: pixels), () => MermaidDiagram.ToPng(source, layout: pixels), () => MermaidDiagram.ToTerminal(source, layout: pixels)]) {
            if (drawn)
                call();
            else
                Assert.Equal("LIMIT", Assert.Throws<MermaidException>(call).Code);
        }
        if (!drawn)
            Assert.Single(document.Diagnostics.ToArray(), static d => d.Code == DiagnosticCode.DiagramTypeNotAllowed && d.Severity == DiagnosticSeverity.Error);
        return drawn;
    }

    [Theory]
    [InlineData("flowchart LR\nA --> B", DiagramType.Flowchart)]
    [InlineData("graph LR\nA --> B", DiagramType.Flowchart)]
    [InlineData("---\ntitle: t\n---\n%% c\n%%{init: {}}%%\ngraph LR\nA --> B", DiagramType.Flowchart)]
    [InlineData("swimlane-beta LR\nsubgraph a\nA --> B\nend", DiagramType.Swimlane)]
    [InlineData("stateDiagram\n[*] --> A", DiagramType.StateDiagram)]
    [InlineData("stateDiagram-v2\n[*] --> A", DiagramType.StateDiagram)]
    [InlineData("sequenceDiagram\nA->>B: x", DiagramType.Sequence)]
    [InlineData("pie\n\"a\" : 1", DiagramType.PieChart)]
    public void AType_IsDrawnUnderEachOfItsNames_WhenItIsListed(string source, DiagramType type) {
        Assert.True(Draws(source, Only(type, DiagramType.Info)));
        Assert.True(Draws(source, new SecurityProfile()));
        Assert.False(Draws(source, Only()));
        Assert.False(Draws(source, Only([.. Enum.GetValues<DiagramType>().Where(other => other != type)])));
    }

    [Fact]
    public void ARefusedType_IsNotParsed() {
        // A mistake that its parser would find is not found.
        const string wrong = "pie\n)))";
        Assert.Equal("SYNTAX", Assert.Throws<MermaidException>(static () => MermaidDiagram.Arrange(wrong)).Code);
        MermaidException error = Assert.Throws<MermaidException>(static () => MermaidDiagram.Arrange("\n  " + wrong, new PixelLayoutOptions { Security = Only(DiagramType.Flowchart) }));
        Assert.Equal(DiagnosticCode.DiagramTypeNotAllowed, Assert.Single(error.Diagnostics.ToArray()).Code);
        Assert.Equal(2, error.Line);
        Assert.Contains("Pie", error.ShortMessage, StringComparison.Ordinal);
    }

    [Fact]
    public void AnEmbeddedDiagram_NeedsItsTypeToo() {
        const string source = "flowchart LR\nmermaid a {\nflowchart TD\nmermaid b {\npie\n\"a\" : 1\n}\n}\nX --> Y";
        Assert.True(Draws(source, new SecurityProfile()));
        Assert.True(Draws(source, Only(DiagramType.Flowchart, DiagramType.PieChart)));
        Assert.False(Draws(source, Only(DiagramType.Flowchart)));
        Assert.False(Draws(source, Only(DiagramType.PieChart)));
    }

    [Fact]
    public void ASourceOfNoType_StaysThatMistake() =>
        Assert.Equal("UNSUPPORTED_DIAGRAM", Assert.Throws<MermaidException>(static () => MermaidDiagram.Arrange("nothing", new PixelLayoutOptions { Security = Only() })).Code);

    [Fact]
    public void Lists_AreCopiedAndComparedByValue() {
        DiagramType[] given = [DiagramType.PieChart, DiagramType.Flowchart, DiagramType.PieChart];
        SecurityProfile profile = Only(given), same = Only(DiagramType.Flowchart, DiagramType.PieChart);
        given[0] = DiagramType.Gantt;
        Assert.Equal([DiagramType.Flowchart, DiagramType.PieChart], profile.AllowedTypes!);
        Assert.Equal(same, profile);
        Assert.Equal(same.GetHashCode(), profile.GetHashCode());
        Assert.NotEqual(Only(), new SecurityProfile());
        Assert.Contains("AllowedTypes = [Flowchart, PieChart]", profile.ToString(), StringComparison.Ordinal);
        Assert.Throws<ArgumentException>(static () => Only((DiagramType)200));
        Assert.Equal(same, SecurityProfile.Standard.With(new Hashtable { ["AllowedTypes"] = new object[] { "piechart", DiagramType.Flowchart } }));
        Assert.Equal(Only(DiagramType.PieChart), SecurityProfile.Standard.With(new Hashtable { ["AllowedTypes"] = DiagramType.PieChart }));
        Assert.Throws<ArgumentException>(static () => SecurityProfile.Standard.With(new Hashtable { ["AllowedTypes"] = "graph" }));
        Assert.Throws<ArgumentException>(static () => SecurityProfile.Standard.With(new Hashtable { ["AllowedTypes"] = new object[] { 1 } }));
    }
}
