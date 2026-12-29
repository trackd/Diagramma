using Diagramma.Imaging;

namespace Diagramma.Tests.Mermaid.Diagrams.Usecase;

public sealed class UsecaseSyntaxTests {
    private static MermaidDocument Parse(string source) => SceneParser.Parse(source);

    private static DiagnosticCode[] Errors(MermaidDocument document) =>
        [.. document.Diagnostics.ToArray().Where(static diagnostic => diagnostic.Severity == DiagnosticSeverity.Error).Select(static diagnostic => diagnostic.Code)];

    [Theory]
    // A declaration repeated as it was merges with it.
    [InlineData("usecase-beta\nactor User(\"Person\")@{ type: hollow } <<Human>>\nactor User(\"Person\")@{ type: hollow } <<Human>>")]
    // A quoted end of a relation names what a quoted declaration declared.
    [InlineData("usecase-beta\nactor \"Customer Service\"\n\"Customer Service\" --> \"Handle Tickets\"")]
    [InlineData("usecase-beta\nactor A\nstyle A fill:#f00;")]
    [InlineData("usecase-beta\nactor A\nclassDef c fill:#f00;")]
    [InlineData("usecase-beta\nactor A\nclass A c,d")]
    [InlineData("usecase-beta\nactor A,B\nA --> B")]
    [InlineData("usecase-beta\nactor A\nnote for A as N")]
    [InlineData("usecase-beta\nA e1@--> B\ne1@{ animation: fast }")]
    [InlineData("usecase-beta\nsystemBoundary Shop@{ type: package }\nBrowse\nend\nnote for Browse \"x\"")]
    [InlineData("usecase-beta\njson P@{}\nP --> Login")]
    [InlineData("usecase-beta\nactor A@{ type: awesome }\nA@{ type: hollow, business: true }")]
    public void InMermaidsModel_IsRead(string source) {
        using MermaidDocument document = Parse(source);
        Assert.Empty(Errors(document));
    }

    /// <summary><c>classDef default</c> styles the lines too, a line's own style beats it, and a list of names may have blanks behind its commas.</summary>
    [Fact]
    public void DefaultClass_StylesTheLines() {
        using MermaidDocument document = Parse("usecase\nactor A\nA --> B\nA e1@--> C\nclassDef hot, default stroke:#123456,stroke-width:4px\nstyle e1 stroke:#654321\n");
        string svg = SvgEncoder.EncodeToString(Assert.IsType<PixelScene>(MermaidDiagram.Arrange(document)), new RasterOptions());
        Assert.Contains("fill=\"none\" stroke=\"#123456\" stroke-width=\"4\"", svg);
        Assert.Contains("fill=\"none\" stroke=\"#654321\" stroke-width=\"4\"", svg);
    }

    [Fact]
    public void DirectiveInsideALabel_IsCutFromIt() {
        // Mermaid's preprocessing cuts the directive before lexing: the label is `#amp;`.
        using MermaidDocument document = Parse("usecase-beta\nA[#am%%{init: {}}%%p;]");
        Assert.Empty(Errors(document));
        int directives = 0;
        foreach (Directive directive in document.Descendants<Directive>())
            directives++;
        Assert.Equal(1, directives);
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(document));
        string svg = SvgEncoder.EncodeToString(scene, new RasterOptions());
        Assert.Contains("&amp;", svg);
        Assert.DoesNotContain("init", svg);
        Assert.DoesNotContain("#am", svg);
    }

    [Fact]
    public void DirectiveCutFromALabel_LeavesALabelThatMustStillBeValid() {
        using MermaidDocument document = Parse("usecase-beta\nA[a-%%{init: {}}%%-b]");
        Assert.Equal([DiagnosticCode.InvalidShapeLabel], Errors(document));
    }

    [Fact]
    public void HostileLabels_ParseInLinearTime() {
        string unclosed = "usecase-beta\nA[" + string.Concat(Enumerable.Repeat("%%{a ", 40000)) + "]";
        string closed = "usecase-beta\nA[" + string.Concat(Enumerable.Repeat("x%%{a}%%", 40000)) + "]";
        var watch = System.Diagnostics.Stopwatch.StartNew();
        using (MermaidDocument document = Parse(unclosed))
            Assert.NotEmpty(Errors(document));
        using (MermaidDocument document = Parse(closed))
            Assert.Empty(Errors(document));
        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(2), watch.Elapsed.ToString());
    }

    [Theory]
    [InlineData("usecase-beta\nactor Shared\nShared", DiagnosticCode.DuplicateIdentifier)]
    [InlineData("usecase-beta\nLogin <<Primary>>\nLogin <<Secondary>>", DiagnosticCode.DuplicateIdentifier)]
    [InlineData("usecase-beta\nsystemBoundary First\nLogin\nend\nsystemBoundary Second\nLogin\nend", DiagnosticCode.DuplicateIdentifier)]
    [InlineData("usecase-beta\n\"A B\"\n\"A-B\"", DiagnosticCode.DuplicateIdentifier)]
    [InlineData("usecase-beta\nA link@--> B\nB link@--> C", DiagnosticCode.DuplicateIdentifier)]
    [InlineData("usecase-beta\nsystemBoundary Shop(Store)\nend\nsystemBoundary Shop(Market)\nend", DiagnosticCode.DuplicateIdentifier)]
    [InlineData("usecase-beta\nnote for Ghost \"Missing\"", DiagnosticCode.InvalidNote)]
    [InlineData("usecase-beta\nclass Ghost important", DiagnosticCode.InvalidIdentifier)]
    [InlineData("usecase-beta\nGhost@{ type: package }", DiagnosticCode.InvalidIdentifier)]
    [InlineData("usecase-beta\nA --> B:::hot", DiagnosticCode.InvalidIdentifier)]
    [InlineData("usecase-beta\nactor User@{ type: giant }", DiagnosticCode.InvalidAttributes)]
    [InlineData("usecase-beta\nactor User@{ icon: \"fa:user\", type: awesome }", DiagnosticCode.InvalidAttributes)]
    [InlineData("usecase-beta\nReport[Generate report]@{ business: true }", DiagnosticCode.InvalidAttributes)]
    [InlineData("usecase-beta\nA link@--> B\nlink@{ animate: fast }", DiagnosticCode.InvalidAttributes)]
    [InlineData("usecase-beta\nsystemBoundary Shop\nend\nLogin --> Shop", DiagnosticCode.InvalidEdge)]
    [InlineData("usecase-beta\nactor A\nLogin ..> : extend A", DiagnosticCode.InvalidEdge)]
    [InlineData("usecase-beta\nactor User\nLogin\nUser --|> Login", DiagnosticCode.InvalidEdge)]
    [InlineData("usecase-beta\njson Payload@{}\nInspect --o Payload", DiagnosticCode.InvalidEdge)]
    [InlineData("usecase-beta\njson Payload@{}\nnote for Payload \"x\"", DiagnosticCode.InvalidNote)]
    [InlineData("usecase-beta\nactor A, B --> C", DiagnosticCode.UnexpectedToken)]
    [InlineData("usecase-beta\nactor A\nclass A c d", DiagnosticCode.UnexpectedToken)]
    [InlineData("usecase-beta\nactor A\nstyle A fill:red;stroke:blue", DiagnosticCode.UnexpectedToken)]
    [InlineData("usecase-beta\nactor A\nclassDef c fill:#f00;stroke:#000;", DiagnosticCode.UnexpectedToken)]
    [InlineData("usecase-beta\nactor A\nnote for A x \"y\"", DiagnosticCode.InvalidNote)]
    public void OutsideMermaidsModel_IsAnError(string source, DiagnosticCode code) {
        using MermaidDocument document = Parse(source);
        Assert.Equal(code, Errors(document)[0]);
    }

    [Fact]
    public void ReusedContext_ParsesWithoutAllocating() {
        const string source = "usecase-beta\nactor User@{ type: hollow }\n\"Sign in\" <<Primary>>\nsystemBoundary Shop\nBrowse\nend\nUser e1@--> \"Sign in\"\ne1@{ animate: true }\nnote for User \"x\"\nclassDef c fill:#f9f\nclass User c";
        using var context = new MermaidParserContext();
        for (int i = 0; i < 3; i++)
            Assert.False(context.Parse(source).HasErrors);
        Assert.Equal(0, Allocations.Measure(() => context.Parse(source)));
    }
}
