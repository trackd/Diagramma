namespace Diagramma.Tests.Mermaid.Diagrams.State;

[Collection(SerialImaging.Name)]
public sealed class StateDiagnosticStabilityTests {
    [Theory]
    [InlineData("nodes", DiagnosticCode.TooManyNodes)]
    [InlineData("edges", DiagnosticCode.TooManyEdges)]
    [InlineData("groups", DiagnosticCode.SubgraphTooDeep)]
    [InlineData("text", DiagnosticCode.TextTooLong)]
    [InlineData("styles", DiagnosticCode.StyleLimitExceeded)]
    [InlineData("geometry", DiagnosticCode.TooManyVertices)]
    public void RepeatedLayoutFailure_RetainsOneDiagnosticForTheSameFailure(string kind, DiagnosticCode expected) {
        string source = kind switch {
            "edges" => "stateDiagram-v2\nA --> B\nA --> B",
            "groups" => "stateDiagram-v2\nstate G {\nstate H {\nA\n}\n}",
            "text" => "stateDiagram-v2\nstate \"Long label\" as A",
            "styles" => "stateDiagram-v2\nA\nclassDef hot fill:red\nclassDef cold fill:blue",
            "controls" => "stateDiagram-v2\nA: bad&#7;text",
            _ => "stateDiagram-v2\nA\nB",
        };
        var options = new PixelLayoutOptions {
            MaxNodes = kind == "nodes" ? 1 : 2000,
            MaxEdges = kind == "edges" ? 1 : 4000,
            MaxDepth = kind == "groups" ? 1 : 32,
            MaxLabelLength = kind == "text" ? 1 : 16_384,
            MaxStyleEntries = kind == "styles" ? 1 : 4096,
            MaxVertices = kind == "geometry" ? 1 : 200_000,
        };
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.False(document.HasErrors);
        int rows = document.NodeCount;
        Diagnostic? first = null;
        for (int i = 0; i < 8; i++) {
            Assert.Null(OrNull.Arrange(document, options));
            Diagnostic actual = Assert.Single(document.Diagnostics.ToArray());
            Assert.Equal(expected, actual.Code);
            Assert.Equal(DiagnosticSeverity.Error, actual.Severity);
            Assert.False(actual.Span.IsEmpty);
            first ??= actual;
            Assert.Equal(first.Value, actual);
        }
        Assert.True(document.HasErrors);
        Assert.Equal(source, document.SourceText);
        Assert.Equal(rows, document.NodeCount);
    }

    [Fact]
    public void DifferentExcessStates_RetainTheirDistinctSourceLocations() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("stateDiagram-v2\nA\nB\nC");
        for (int i = 0; i < 6; i++) {
            Assert.Null(OrNull.Arrange(document, new PixelLayoutOptions { MaxNodes = (i % 2) + 1 }));
            Diagnostic error = Assert.Single(document.Diagnostics.ToArray());
            Assert.Equal(DiagnosticCode.TooManyNodes, error.Code);
            Assert.Equal(i % 2 == 0 ? "B" : "C", document.Text(error.Span).ToString());
        }
        PixelScene? scene = OrNull.Arrange(document, new PixelLayoutOptions { MaxNodes = 3 });
        Assert.NotNull(scene);
        Assert.Equal(3, scene.Parts.Count(part => part.Kind == ScenePartKind.Node));
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void DifferentCodes_AtTheSameSpanRemainDistinct() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("stateDiagram-v2\nA\nBB");
        for (int i = 0; i < 3; i++) {
            Assert.Null(OrNull.Arrange(document, new PixelLayoutOptions { MaxNodes = 1 }));
            Diagnostic nodes = Assert.Single(document.Diagnostics.ToArray());
            Assert.Null(OrNull.Arrange(document, new PixelLayoutOptions { MaxLabelLength = 1 }));
            Diagnostic text = Assert.Single(document.Diagnostics.ToArray());
            Assert.Equal(DiagnosticCode.TooManyNodes, nodes.Code);
            Assert.Equal(DiagnosticCode.TextTooLong, text.Code);
            Assert.Equal(nodes.Span, text.Span);
            Assert.Equal("BB", document.Text(nodes.Span).ToString());
        }
        Assert.NotNull(MermaidDiagram.Arrange(document));
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void Reparse_ClearsPreviousFailuresAndRestoresANewDiagnosticLifetime() {
        using var context = new MermaidParserContext();
        const string source = "stateDiagram-v2\nA\nB";
        var options = new PixelLayoutOptions { MaxNodes = 1 };
        MermaidDocument document = context.ParseReused(source);
        Assert.Null(OrNull.Arrange(document, options));
        Assert.Null(OrNull.Arrange(document, options));
        Assert.Single(document.Diagnostics.ToArray());
        document = context.ParseReused("stateDiagram-v2\nA");
        Assert.False(document.HasErrors);
        Assert.Empty(document.Diagnostics.ToArray());
        Assert.NotNull(MermaidDiagram.Arrange(document, options));
        document = context.ParseReused(source);
        Assert.Empty(document.Diagnostics.ToArray());
        Assert.Null(OrNull.Arrange(document, options));
        Assert.Single(document.Diagnostics.ToArray());
    }
}
