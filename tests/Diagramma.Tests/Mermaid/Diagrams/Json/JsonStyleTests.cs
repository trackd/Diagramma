using Diagramma.Mermaid.Diagrams.Json;

namespace Diagramma.Tests.Mermaid.Diagrams.Json;

[Collection(SerialImaging.Name)]
public sealed class JsonStyleTests {
    [Fact]
    public void WarmedStyleParsingAndEnumeration_AllocateNoDecodedClassOrPathStrings() {
        string source = "json\n{\"a b\":1}\nclassDef hot fill:#abcdef,color:#000000\nclass [\"a b\"] hot\nstyle [\"a b\"] stroke:#123456";
        using var context = new MermaidParserContext();
        for (int i = 0; i < 100; i++)
            context.ParseReused(source);
        int statements = 0, declarations = 0;
        long bytes = Allocations.Measure(() => {
            (statements, declarations) = (0, 0);
            MermaidDocument document = context.ParseReused(source);
            foreach (JsonStatement statement in document.Descendants<JsonStatement>()) {
                statements++;
                foreach (StyleDeclaration declaration in statement.Declarations)
                    declarations += declaration.Property.IsEmpty ? 0 : 1;
            }
        }, iterations: 100);
        Assert.Equal(3, statements);
        Assert.Equal(3, declarations);
        Assert.Equal(0, bytes);
    }

    [Fact]
    public void CollectionStyles_PaintTheTableAndPortsWithoutStylingItsParentSummary() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("json\n{\"child\":{\"value\":42,\"next\":{\"end\":0}}}\nstyle child fill:#112233,stroke:#445566,color:#ffffff,stroke-width:3");
        Assert.True(JsonLayout.Arrange(document, new PixelLayoutOptions(), null, out PixelSceneBuilder? builder, out _));
        Assert.Empty(document.Diagnostics.ToArray());
        Assert.Single(builder.Commands.Where(c => c.Kind == PixelCommandKind.FillRectangle && c.Ink.Rgb == 0x112233));
        PixelCommand border = Assert.Single(builder.Commands.Where(c => c.Kind == PixelCommandKind.StrokeRectangle && c.Ink.Rgb == 0x445566));
        Assert.Equal(3 * PixelScene.LinePixel, border.Width);
        Assert.Equal(0xffffff, Assert.Single(builder.Labels.Where(l => l.Value == "42")).Color);
        Assert.NotEqual(0xffffff, Assert.Single(builder.Labels.Where(l => l.Value == "{2 keys}")).Color);
        Assert.Single(builder.Commands.Where(c => c.Kind == PixelCommandKind.StrokeEllipse && c.Ink.Rgb == 0x445566));
        Assert.DoesNotContain(builder.Commands, c => c.Kind == PixelCommandKind.StrokeRectangle && c.Radius == 8);
    }

    [Fact]
    public void TextStyles_AreMeasuredAndInheritedWhileRowColorsOverrideTheBox() {
        const string data = "json\n{\"child\":{\"a\":\"wwwwwwwwww\",\"b\":null}}";
        using var context = new MermaidParserContext();
        MermaidDocument plain = context.ParseReused(data);
        Assert.True(JsonLayout.Arrange(plain, new PixelLayoutOptions(), null, out PixelSceneBuilder? regular, out _));
        float width = Assert.Single(regular.Labels.Where(l => l.Value == "wwwwwwwwww")).Width;
        MermaidDocument document = context.ParseReused(data + "\nstyle child color:#000000,font-weight:bold,font-style:italic\nstyle child.a color:#880000,text-decoration:underline\nstyle child.b stroke:#123456,stroke-dasharray:6 4");
        Assert.True(JsonLayout.Arrange(document, new PixelLayoutOptions(), null, out PixelSceneBuilder? builder, out _));
        Assert.Empty(document.Diagnostics.ToArray());
        GeometryLabel value = Assert.Single(builder.Labels.Where(l => l.Value == "wwwwwwwwww"));
        Assert.Equal(0x880000, value.Color);
        Assert.Equal(LabelDecoration.Bold | LabelDecoration.Italic | LabelDecoration.Underline, value.Decoration);
        Assert.True(value.Width > width);
        GeometryLabel nil = Assert.Single(builder.Labels.Where(l => l.Value == "null"));
        Assert.Equal(LabelDecoration.Bold | LabelDecoration.Italic, nil.Decoration);
        PixelCommand dashed = Assert.Single(builder.Commands.Where(c => c.Kind is PixelCommandKind.StrokeRectangle or PixelCommandKind.StrokePolygon && c.Ink.Rgb == 0x123456));
        Assert.Equal((6f, 4f), dashed.Pattern);
    }

    [Fact]
    public void FoldedCollectionsAndFanOutArrays_StyleTheirSummaryRows() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("json\n{\"folded\":{\"n\":1},\"items\":[{\"a\":2}]}\nfolded@{ view: collapsed }\nstyle folded fill:#abcdef\nstyle items fill:#fedcba");
        Assert.True(JsonLayout.Arrange(document, new PixelLayoutOptions(), null, out PixelSceneBuilder? builder, out _));
        Assert.Empty(document.Diagnostics.ToArray());
        Assert.Contains(builder.Commands, c => c.Kind == PixelCommandKind.FillPolygon && c.Ink.Rgb == 0xabcdef);
        Assert.Contains(builder.Commands, c => c.Kind == PixelCommandKind.FillPolygon && c.Ink.Rgb == 0xfedcba);
    }

    [Fact]
    public void DuplicatePaths_StyleOnlyTheFirstValue() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("json\n{\"a\":1,\"a\":2}\nstyle a color:#880000");
        Assert.True(JsonLayout.Arrange(document, new PixelLayoutOptions(), null, out PixelSceneBuilder? builder, out _));
        Assert.Equal(DiagnosticCode.DuplicateDataKey, Assert.Single(document.Diagnostics.ToArray()).Code);
        Assert.Equal(0x880000, Assert.Single(builder.Labels.Where(l => l.Value == "1")).Color);
        Assert.NotEqual(0x880000, Assert.Single(builder.Labels.Where(l => l.Value == "2")).Color);
    }

    [Fact]
    public void Classes_ResolveForwardDefinitionsAndDirectStylesWinRegardlessOfStatementOrder() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("json\nstyle a fill:#ff0000\nclass a hot\n{\"a\":1,\"b\":2}\nclassDef hot fill:#00ff00,stroke:#123456\nclassDef hot color:#000000\nclass b hot");
        Assert.True(JsonLayout.Arrange(document, new PixelLayoutOptions(), null, out PixelSceneBuilder? builder, out _));
        Assert.Empty(document.Diagnostics.ToArray());
        Assert.Single(builder.Commands.Where(c => c.Kind is PixelCommandKind.FillRectangle or PixelCommandKind.FillPolygon && c.Ink.Rgb == 0xff0000));
        Assert.Single(builder.Commands.Where(c => c.Kind is PixelCommandKind.FillRectangle or PixelCommandKind.FillPolygon && c.Ink.Rgb == 0x00ff00));
        Assert.Equal(2, builder.Commands.Count(c => c.Kind is PixelCommandKind.StrokeRectangle or PixelCommandKind.StrokePolygon && c.Ink.Rgb == 0x123456));
        Assert.Equal(0, Assert.Single(builder.Labels.Where(l => l.Value == "2")).Color);
    }

    [Fact]
    public void QuotedCommaPaths_AndClassNameListsKeepTheirSourceBoundaries() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("json\n{\"a, b\":1,\"other\":2}\nclassDef hot,cold fill:#abcdef\nclass [\"a, b\"],other hot");
        Assert.True(JsonLayout.Arrange(document, new PixelLayoutOptions(), null, out PixelSceneBuilder? builder, out _));
        Assert.Empty(document.Diagnostics.ToArray());
        Assert.Equal(2, builder.Commands.Count(c => c.Kind is PixelCommandKind.FillRectangle or PixelCommandKind.FillPolygon && c.Ink.Rgb == 0xabcdef));
        foreach (JsonStatement statement in document.Descendants<JsonStatement>()) {
            foreach (StyleDeclaration declaration in statement.Declarations) {
                Assert.Equal("fill", declaration.Property.ToString());
                Assert.Equal("#abcdef", declaration.Value.ToString());
                Assert.Equal("fill:#abcdef", declaration.Node.Text.ToString());
            }
        }
    }

    [Fact]
    public void DefaultClass_AppliesToBoxesWithoutCreatingRowBands() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("json\n{\"a\":{\"n\":1},\"b\":2}\nclassDef default fill:#112233,color:#ffffff,stroke:#abcdef");
        Assert.True(JsonLayout.Arrange(document, new PixelLayoutOptions(), null, out PixelSceneBuilder? builder, out _));
        Assert.Empty(document.Diagnostics.ToArray());
        Assert.Equal(2, builder.Commands.Count(c => c.Kind == PixelCommandKind.StrokeRectangle && c.Ink.Rgb == 0xabcdef));
        Assert.DoesNotContain(builder.Commands, c => c.Kind == PixelCommandKind.StrokeRectangle && c.Radius == 8);
        Assert.Equal(0xffffff, Assert.Single(builder.Labels.Where(l => l.Value == "2")).Color);
    }

    [Theory]
    [InlineData("style a,b fill:red")]
    [InlineData("class a hot,cold")]
    [InlineData("classDef 1bad fill:red")]
    [InlineData("classDef hot, fill:red")]
    [InlineData("class a[01] hot")]
    [InlineData("style a")]
    public void InvalidStatementGrammar_IsRejected(string statement) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("json\n{\"a\":1}\n" + statement);
        Assert.Equal(DiagnosticCode.InvalidJson, Assert.Single(document.Diagnostics.ToArray()).Code);
    }

    [Fact]
    public void UnknownPathsAndUnsupportedDeclarations_AreReportedAtTheirSource() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("json\n{\"a\":1}\nstyle missing fill:red\nstyle a cursor:pointer,fill:#abcdef");
        Assert.True(JsonLayout.Arrange(document, new PixelLayoutOptions(), null, out PixelSceneBuilder? builder, out _));
        Diagnostic[] warnings = document.Diagnostics.ToArray();
        Assert.Equal(2, warnings.Length);
        Assert.Contains(warnings, d => d.Code == DiagnosticCode.InvalidDataPath && document.Text(d.Span).SequenceEqual("missing"));
        Assert.Contains(warnings, d => d.Code == DiagnosticCode.NotRendered && document.Text(d.Span).SequenceEqual("cursor:pointer"));
        Assert.Contains(builder.Commands, c => c.Kind is PixelCommandKind.FillRectangle or PixelCommandKind.FillPolygon && c.Ink.Rgb == 0xabcdef);
    }

    [Theory]
    [InlineData("classDef hot fill:red,stroke:blue,color:white\nclassDef hot stroke-width:2px\nclass a hot\nclass a hot", 1, true)]
    [InlineData("classDef hot fill:red\nclassDef cold fill:blue", 1, false)]
    [InlineData("classDef hot,cold fill:red", 2, true)]
    [InlineData("style a fill:red,stroke:blue\nstyle a color:white", 1, true)]
    [InlineData("style a fill:red\nstyle b fill:red", 1, false)]
    [InlineData("classDef hot fill:red\nclass a,b hot", 1, false)]
    [InlineData("classDef hot fill:red\nstyle a fill:red\nclass b hot", 1, true)]
    public void StyleBudget_CountsClassesAndStyledPathsOnce(string styles, int limit, bool expected) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("json\n{\"a\":1,\"b\":2}\n" + styles);
        Assert.Equal(expected, JsonLayout.Arrange(document, new PixelLayoutOptions { MaxStyleEntries = limit }, null, out _, out _));
        if (expected)
            Assert.Empty(document.Diagnostics.ToArray());
        else
            Assert.Equal(DiagnosticCode.StyleLimitExceeded, Assert.Single(document.Diagnostics.ToArray()).Code);
    }
}
