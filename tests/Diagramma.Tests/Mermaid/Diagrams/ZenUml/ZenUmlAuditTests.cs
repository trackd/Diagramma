using System.Numerics;
using Diagramma.Imaging;
using Diagramma.Mermaid.Diagrams.ZenUml;

namespace Diagramma.Tests.Mermaid.Diagrams.ZenUml;

/// <summary>ZenUML's audit rows, probed against Mermaid 13.0.0's own parser (<c>mermaid.prepare</c>, verify-11).</summary>
public sealed class ZenUmlAuditTests {
    /// <summary>
    /// The one header is <c>zenuml</c> as a whole word, on a line of its own, after comments (diagram-zenuml parser/detect.ts
    /// <c>/^\s*zenuml(?![\w-])/</c>): 13.0.0 detects no diagram in <c>ZenUML</c>, <c>zenuml-beta</c> or <c>zenumlx</c>, and wants a
    /// line break after the header.
    /// </summary>
    [Theory]
    [InlineData("zenuml\nA->B: x", true)]
    [InlineData("%% c\nzenuml\nA->B: x", true)]
    [InlineData("zenuml A->B: x", false)]
    [InlineData("zenuml-beta\nA->B: x", false)]
    [InlineData("zenumlx\nA->B: x", false)]
    public void Header_IsZenumlAloneAsMermaid13Detects(string source, bool accepted) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.Equal(accepted, !document.HasErrors);
        int diagrams = 0;
        foreach (ZenUmlDiagram diagram in document.Descendants<ZenUmlDiagram>())
            diagrams++;
        Assert.Equal(accepted ? 1 : diagrams, diagrams);
    }

    /// <summary>
    /// Mermaid 13.0.0's ZenUML limits (diagram-zenuml limits.spec.ts): participants count against maxNodes, messages (calls,
    /// creations, asyncs and returns) against maxEdges, nested calls and fragments against maxDepth; one error names the limit.
    /// </summary>
    [Theory]
    [InlineData(false, 7, 0, 0, null)]
    [InlineData(false, 6, 0, 0, DiagnosticCode.TooManyNodes)]
    [InlineData(false, 1, 0, 0, DiagnosticCode.TooManyNodes)]
    [InlineData(false, 0, 6, 0, null)]
    [InlineData(false, 0, 5, 0, DiagnosticCode.TooManyEdges)]
    [InlineData(false, 0, 1, 0, DiagnosticCode.TooManyEdges)]
    [InlineData(true, 0, 0, 4, null)]
    [InlineData(true, 0, 0, 2, DiagnosticCode.NestingTooDeep)]
    public void Limits_AreMermaid13s(bool nested, int maxNodes, int maxEdges, int maxDepth, DiagnosticCode? expected) {
        string source = nested ? "zenuml\nA.m1() {\n  B.m2() {\n    if(x) {\n      C.m3()\n    }\n  }\n}"
            : "zenuml\n  P0->P1: msg0\n  P1->P2: msg1\n  P2->P3: msg2\n  P3->P4: msg3\n  P4->P5: msg4\n  P5->P6: msg5";
        var options = new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default };
        if (maxNodes > 0)
            options = options with { MaxNodes = maxNodes };
        if (maxEdges > 0)
            options = options with { MaxEdges = maxEdges };
        if (maxDepth > 0)
            options = options with { MaxDepth = maxDepth };
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        PixelScene? scene = OrNull.Arrange(document, options);
        Diagnostic[] errors = document.Diagnostics.ToArray().Where(static d => d.Severity == DiagnosticSeverity.Error).ToArray();
        if (expected is null) {
            Assert.Empty(errors);
            Assert.NotNull(scene);
            return;
        }
        Assert.Null(scene);
        Assert.Equal(expected, Assert.Single(errors).Code);
    }

    /// <summary>
    /// A participant's width is a number above 0 that 13.0.0 can draw (limits.spec.ts: 180 is kept; 0, 1000000000 and 400 nines
    /// are dropped with one ZENUML_INVALID_WIDTH warning each).
    /// </summary>
    [Theory]
    [InlineData("180", true)]
    [InlineData("0", false)]
    [InlineData("1000000000", false)]
    [InlineData("99999999999999999999999999999999999999999999999999999999999999999999999999999999", false)]
    public void ParticipantWidth_IsBoundedWithOneWarning(string width, bool kept) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("zenuml\n  A " + width + "\n  A.go()");
        Assert.False(document.HasErrors);
        Diagnostic[] warnings = document.Diagnostics.ToArray();
        if (kept)
            Assert.Empty(warnings);
        else
            Assert.Equal(DiagnosticCode.ZenUmlInvalidWidth, Assert.Single(warnings).Code);
    }

    /// <summary>The sizes of 13.0.0's drawings: a call and a return to oneself, collections with a long name or a stereotype, and a fragment that names nobody.</summary>
    [Theory]
    [InlineData("B->B.aVeryLongMethodNameThatWraps()", 334, 216)]
    [InlineData("r = B->B.get(1)", 149, 216)]
    [InlineData("try {\n@return B->B: https://a.example\n}", 237, 252)]
    [InlineData("@Collections <<s>> Users\nA->Users.b()", 222, 201)]
    [InlineData("if(x){\n}", 142, 228)]
    [InlineData("loop(x){\n if(y){\n}\n}", 162, 325)]
    public void Drawings_HaveMermaidsSize(string body, float width, float height) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("zenuml\ntitle T\n" + body);
        Assert.True(((IPixelLayout)document.Parser!).Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }, null, out _, out Vector2 size));
        Assert.Equal((width, height), (MathF.Ceiling(size.X), size.Y));
    }

    /// <summary>13.0.0 outlines a group of participants with dashes and square corners (render/core-group.ts).</summary>
    [Fact]
    public void AGroup_HasADashedSquareOutline() {
        string svg = SvgEncoder.EncodeToString(MermaidDiagram.Arrange("zenuml\ngroup Backend {\n A\n B\n}\nA->B.run()"), new RasterOptions());
        string outline = Assert.Single(svg.Split('<'), static tag => tag.StartsWith("rect ", StringComparison.Ordinal) && tag.Contains("stroke-dasharray", StringComparison.Ordinal));
        Assert.Contains("stroke-dasharray=\"4 3\"", outline, StringComparison.Ordinal);
        Assert.DoesNotContain("rx=", outline, StringComparison.Ordinal);
    }
}
