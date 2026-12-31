using System.Xml.Linq;

namespace Diagramma.Tests.Mermaid.Diagrams.State;

[Collection(SerialImaging.Name)]
public sealed class StateTextBudgetTests {
    private static string Source(string kind, string label) => kind switch {
        "id" => "stateDiagram-v2\n" + label,
        "alias" => "stateDiagram-v2\nstate \"" + label + "\" as A",
        "description" => "stateDiagram-v2\nA: " + label,
        "composite" => "stateDiagram-v2\nstate \"" + label + "\" as G {\nA\n}",
        "transition" => "stateDiagram-v2\nA --> B: " + label,
        "inline-note" => "stateDiagram-v2\nA\nnote right of A: " + label,
        _ => "stateDiagram-v2\nA\nnote right of A\n" + label + "\nend note",
    };

    [Theory]
    [InlineData("id")]
    [InlineData("alias")]
    [InlineData("description")]
    [InlineData("composite")]
    [InlineData("transition")]
    [InlineData("inline-note")]
    [InlineData("block-note")]
    public void TextBudget_IsInclusiveAndCanBeRaisedWithoutReparsing(string kind) {
        foreach (int length in new[] { 7, 8, 9 }) {
            using var context = new MermaidParserContext();
            string label = new('x', length);
            string source = Source(kind, label);
            MermaidDocument document = context.ParseReused(source);
            Assert.False(document.HasErrors);
            int rows = document.NodeCount;
            PixelScene? scene = OrNull.Arrange(document, new PixelLayoutOptions { MaxLabelLength = 8 });
            if (length > 8) {
                Assert.Null(scene);
                Diagnostic diagnostic = Assert.Single(document.Diagnostics.ToArray());
                Assert.Equal(DiagnosticCode.TextTooLong, diagnostic.Code);
                Assert.Contains(label, document.Text(diagnostic.Span).ToString());
                scene = OrNull.Arrange(document, new PixelLayoutOptions { MaxLabelLength = 9 });
            }
            Assert.NotNull(scene);
            Assert.Contains(">" + label + "</text>", FlatSvg.EncodeToString(scene, new RasterOptions()));
            Assert.Equal(rows, document.NodeCount);
            Assert.Equal(source, document.SourceText);
        }
    }

    [Theory]
    [InlineData("alias")]
    [InlineData("description")]
    [InlineData("transition")]
    [InlineData("inline-note")]
    [InlineData("block-note")]
    public void EntityText_IsBudgetedAfterDecoding(string kind) {
        using var context = new MermaidParserContext();
        string encoded = string.Concat(Enumerable.Repeat("&#65;", 8));
        MermaidDocument document = context.ParseReused(Source(kind, encoded));
        PixelScene? scene = OrNull.Arrange(document, new PixelLayoutOptions { MaxLabelLength = 8 });
        Assert.NotNull(scene);
        Assert.Contains(">AAAAAAAA</text>", FlatSvg.EncodeToString(scene, new RasterOptions()));
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void TextBudget_CountsUtf16CodeUnitsForSupplementaryCharacters() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Source("alias", "😀"));
        Assert.Null(OrNull.Arrange(document, new PixelLayoutOptions { MaxLabelLength = 1 }));
        Assert.Equal(DiagnosticCode.TextTooLong, Assert.Single(document.Diagnostics.ToArray()).Code);
        PixelScene? scene = OrNull.Arrange(document, new PixelLayoutOptions { MaxLabelLength = 2 });
        Assert.NotNull(scene);
        Assert.Contains(scene.Parts, part => part.Id == "A" && part.Text == "😀");
    }

    [Theory]
    [InlineData("description")]
    [InlineData("block-note")]
    public void JoinedText_CountsItsDecodedNewlineSeparators(string kind) {
        using var context = new MermaidParserContext();
        string source = kind == "description" ? "stateDiagram-v2\nA: abc\nA: defg"
            : Source("block-note", "abc\ndefg");
        MermaidDocument document = context.ParseReused(source);
        PixelScene? scene = OrNull.Arrange(document, new PixelLayoutOptions { MaxLabelLength = 8 });
        Assert.NotNull(scene);
        string svg = FlatSvg.EncodeToString(scene, new RasterOptions());
        Assert.Contains(">abc</text>", svg);
        Assert.Contains(">defg</text>", svg);
        document = context.ParseReused(source.Replace("defg", "defgh", StringComparison.Ordinal));
        Assert.Null(OrNull.Arrange(document, new PixelLayoutOptions { MaxLabelLength = 8 }));
        Assert.Equal(DiagnosticCode.TextTooLong, Assert.Single(document.Diagnostics.ToArray()).Code);
        Assert.NotNull(MermaidDiagram.Arrange(document, new PixelLayoutOptions { MaxLabelLength = 9 }));
    }

    [Theory]
    [InlineData("alias")]
    [InlineData("description")]
    [InlineData("transition")]
    [InlineData("inline-note")]
    [InlineData("block-note")]
    public void DecodedControls_AreDroppedAsMermaidDrawsThem(string kind) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Source(kind, "bad&#7;text"));
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { MaxLabelLength = 100_000 }));
        Assert.DoesNotContain(document.Diagnostics.ToArray(), diagnostic => diagnostic.Code == DiagnosticCode.InvalidLabelText);
        Assert.Contains(scene.Parts, part => part.Text?.Contains("badtext", StringComparison.Ordinal) == true);
    }

    [Theory]
    [InlineData(false, "alias")]
    [InlineData(true, "alias")]
    [InlineData(false, "block-note")]
    [InlineData(true, "block-note")]
    public void DefaultPixels_WrapMoreThan512CharactersWithoutDroppingText(bool modern, string kind) {
        using var context = new MermaidParserContext();
        string label = string.Join(' ', Enumerable.Repeat("word", 110)) + " End";
        MermaidDocument document = context.ParseReused(Source(kind, label));
        PixelScene? scene = OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic });
        Assert.NotNull(scene);
        var svg = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions()));
        string painted = string.Join(' ', svg.Descendants().Where(element => element.Name.LocalName == "text").Select(element => element.Value));
        Assert.Equal(110, painted.Split(' ', StringSplitOptions.RemoveEmptyEntries).Count(word => word == "word"));
        Assert.Contains("End", painted);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData("definitions")]
    [InlineData("direct")]
    [InlineData("targets")]
    [InlineData("assigned")]
    [InlineData("inline")]
    public void StyleBudget_RejectsTheFirstNewExcessEntryAndCanBeRaised(string kind) {
        using var context = new MermaidParserContext();
        string styles = kind switch {
            "definitions" => "classDef c0 fill:red\nclassDef c1 fill:blue\nclassDef c2 fill:green",
            "direct" => "style A fill:red\nstyle B fill:blue\nstyle C fill:green",
            "targets" => "class A,B,C hot",
            "assigned" => "class A c0,c1,c2",
            _ => "A:::c0\nA:::c1\nA:::c2",
        };
        MermaidDocument document = context.ParseReused("stateDiagram-v2\nA\nB\nC\n" + styles);
        Assert.False(document.HasErrors);
        Assert.Null(OrNull.Arrange(document, new PixelLayoutOptions { MaxStyleEntries = 2 }));
        Diagnostic diagnostic = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal(DiagnosticCode.StyleLimitExceeded, diagnostic.Code);
        Assert.False(diagnostic.Span.IsEmpty);
        Assert.Contains(document.Text(diagnostic.Span).ToString(), styles);
        Assert.NotNull(MermaidDiagram.Arrange(document, new PixelLayoutOptions { MaxStyleEntries = 3 }));
    }

    [Fact]
    public void ExistingStyleUpdates_DoNotConsumeAnotherTableEntry() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("stateDiagram-v2\nA:::hot\nclassDef hot fill:red\nclassDef hot fill:blue\nstyle A stroke:red\nstyle A stroke:green");
        PixelScene? scene = OrNull.Arrange(document, new PixelLayoutOptions { MaxStyleEntries = 1 });
        Assert.NotNull(scene);
        string svg = FlatSvg.EncodeToString(scene, new RasterOptions());
        Assert.Contains("fill=\"#0000ff\"", svg);
        Assert.Contains("stroke=\"#008000\"", svg);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DefaultPixels_ResolveMoreThan32DefinitionsAndEightInlineClasses(bool modern) {
        using var context = new MermaidParserContext();
        string definitions = string.Join('\n', Enumerable.Range(0, 33).Select(i => $"classDef c{i} fill:#{i:x6}"));
        string classes = string.Join('\n', Enumerable.Range(24, 9).Select(i => $"A:::c{i}"));
        MermaidDocument document = context.ParseReused("stateDiagram-v2\nA\n" + definitions + "\n" + classes);
        PixelScene? scene = OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic });
        Assert.NotNull(scene);
        Assert.Contains("fill=\"#000020\"", FlatSvg.EncodeToString(scene, new RasterOptions()));
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DefaultPixels_StyleMoreThan64StateTargets(bool assignment) {
        using var context = new MermaidParserContext();
        string nodes = string.Join('\n', Enumerable.Range(0, 65).Select(i => "S" + i));
        string styles = assignment ? "classDef hot fill:red\nclass " + string.Join(',', Enumerable.Range(0, 65).Select(i => "S" + i)) + " hot"
            : string.Join('\n', Enumerable.Range(0, 65).Select(i => $"style S{i} fill:red"));
        MermaidDocument document = context.ParseReused("stateDiagram-v2\n" + nodes + "\n" + styles);
        PixelScene? scene = OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default });
        Assert.NotNull(scene);
        Assert.Equal(65, scene.Parts.Count(part => part.Kind == ScenePartKind.Node));
        var svg = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions()));
        Assert.Equal(65, svg.Descendants().Count(element => (string?)element.Attribute("fill") == "#ff0000"));
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void DefaultPixels_ResolveMoreThanEightAssignedClassesInOrder() {
        using var context = new MermaidParserContext();
        string definitions = string.Join('\n', Enumerable.Range(0, 9).Select(i => $"classDef c{i} fill:#{i:x6}"));
        MermaidDocument document = context.ParseReused("stateDiagram-v2\nA\n" + definitions + "\nclass A " + string.Join(',', Enumerable.Range(0, 9).Select(i => "c" + i)));
        PixelScene? scene = OrNull.Arrange(document);
        Assert.NotNull(scene);
        Assert.Contains("fill=\"#000008\"", FlatSvg.EncodeToString(scene, new RasterOptions()));
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CellStyleBudgets_AreThePixelDefaults(bool definitions) {
        string styles = definitions ? string.Join('\n', Enumerable.Range(0, 33).Select(i => $"classDef c{i} fill:red"))
            : string.Join('\n', Enumerable.Range(0, 9).Select(i => $"A:::c{i}"));
        Assert.True(MermaidDiagram.TryArrangeText("stateDiagram-v2\nA\n" + styles, out _, new TextLayoutOptions { Width = 120 }));
        string many = definitions ? string.Join('\n', Enumerable.Range(0, 4097).Select(i => $"classDef c{i} fill:red"))
            : "class A " + string.Join(',', Enumerable.Range(0, 4097).Select(i => $"c{i}"));
        Assert.False(MermaidDiagram.TryArrangeText("stateDiagram-v2\nA\n" + many, out _, new TextLayoutOptions { Width = 120 }));
    }

    [Fact]
    public void PixelTextBudgets_KeepCellAndMetadataLimitsSeparate() {
        string label = new('x', Diagramma.Mermaid.Diagrams.MermaidLimits.MaxLabelLength + 1);
        Assert.False(MermaidDiagram.TryArrangeText(Source("alias", label), out _, new TextLayoutOptions { Width = 120 }));
        string source = "---\ntitle: Long metadata title\n---\nstateDiagram-v2\nA";
        PixelScene scene = MermaidDiagram.Arrange(source, new PixelLayoutOptions { MaxLabelLength = 1 });
        Assert.NotNull(scene);
        Assert.Equal("Long metadata title", scene.AccessibleTitle);
        Assert.Contains("Long metadata title", FlatSvg.EncodeToString(scene, new RasterOptions()));
    }
}
