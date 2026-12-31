using System.Xml.Linq;
using Diagramma.Mermaid.Diagrams;

namespace Diagramma.Tests.Mermaid.Diagrams.Flowchart;

[Collection(SerialImaging.Name)]
public sealed class FlowchartBudgetTests {
    [Theory]
    [InlineData("flowchart LR\na[Target]:::a:::b:::c")]
    [InlineData("agentflow LR\na[Target]:::a\na:::b\na:::c")]
    public void InlineClasses_RespectTheHostBudget(string source) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.False(document.HasErrors);
        Assert.Null(OrNull.Arrange(document, new PixelLayoutOptions { MaxStyleEntries = 2 }));
        Assert.Equal(DiagnosticCode.StyleLimitExceeded, Assert.Single(document.Diagnostics.ToArray()).Code);
        Assert.NotNull(MermaidDiagram.Arrange(document, new PixelLayoutOptions { MaxStyleEntries = 3 }));
    }

    [Fact]
    public void LabelBudget_CountsDecodedTextRatherThanAuthoredEntities() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("flowchart LR\na[\"&#65;&#65;&#65;&#65;&#65;&#65;&#65;&#65;\"]");
        PixelScene? scene = OrNull.Arrange(document, new PixelLayoutOptions { MaxLabelLength = 8 });
        Assert.NotNull(scene);
        Assert.Contains(">AAAAAAAA</text>", FlatSvg.EncodeToString(scene, new RasterOptions()));
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DefaultPixels_PreserveOrderBeyondEightAssignedClasses(bool modern) {
        using var context = new MermaidParserContext();
        string definitions = string.Join('\n', Enumerable.Range(0, 9).Select(index => $"classDef c{index} fill:#{index:x6}"));
        MermaidDocument document = context.ParseReused("flowchart LR\na[Target]\n" + definitions + "\nclass a " + string.Join(',', Enumerable.Range(0, 9).Select(i => $"c{i}")));
        PixelScene? scene = OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic });
        Assert.NotNull(scene);
        Assert.Contains("fill=\"#000008\"", FlatSvg.EncodeToString(scene, new RasterOptions()));
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DefaultPixels_StyleMoreThan64Targets(bool assignment) {
        using var context = new MermaidParserContext();
        string nodes = string.Join('\n', Enumerable.Range(0, 65).Select(index => $"n{index}[Target{index}]"));
        string styles = assignment
            ? "classDef hot fill:red\nclass " + string.Join(',', Enumerable.Range(0, 65).Select(i => $"n{i}")) + " hot"
            : string.Join('\n', Enumerable.Range(0, 65).Select(i => $"style n{i} fill:red"));
        MermaidDocument document = context.ParseReused("flowchart LR\n" + nodes + "\n" + styles);
        PixelScene? scene = OrNull.Arrange(document);
        Assert.NotNull(scene);
        var svg = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions()));
        Assert.Equal(65, svg.Descendants().Count(element => (string?)element.Attribute("fill") == "#ff0000"));
        Assert.Contains(scene.Parts, part => part.Id == "n64" && part.Text == "Target64");
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData("node")]
    [InlineData("edge")]
    [InlineData("group")]
    public void LabelBudget_IsInclusiveAndCanBeRaisedOnTheSameDocument(string kind) {
        foreach (int length in new[] { 7, 8, 9 }) {
            using var context = new MermaidParserContext();
            string label = new('x', length);
            string source = kind switch {
                "node" => "flowchart LR\na[\"" + label + "\"]",
                "edge" => "flowchart LR\na -->|" + label + "| b",
                _ => "flowchart LR\nsubgraph g[\"" + label + "\"]\na\nend",
            };
            MermaidDocument document = context.ParseReused(source);
            Assert.False(document.HasErrors);
            PixelScene? scene = OrNull.Arrange(document, new PixelLayoutOptions { MaxLabelLength = 8 });
            if (length <= 8) {
                Assert.NotNull(scene);
                Assert.Empty(document.Diagnostics.ToArray());
            }
            else {
                Assert.Null(scene);
                Diagnostic diagnostic = Assert.Single(document.Diagnostics.ToArray());
                Assert.Equal(DiagnosticCode.TextTooLong, diagnostic.Code);
                Assert.Contains(label, document.Text(diagnostic.Span).ToString());
                Assert.NotNull(MermaidDiagram.Arrange(document, new PixelLayoutOptions { MaxLabelLength = 9 }));
            }
            Assert.Equal(source, document.SourceText);
        }
    }

    [Theory]
    [InlineData("definitions")]
    [InlineData("styles")]
    [InlineData("targets")]
    [InlineData("classes")]
    public void StyleBudget_IsInclusiveAndReportsALayoutLimit(string kind) {
        foreach (int count in new[] { 1, 2, 3 }) {
            using var context = new MermaidParserContext();
            string styles = kind switch {
                "definitions" => string.Join('\n', Enumerable.Range(0, count).Select(i => $"classDef c{i} fill:red")),
                "styles" => string.Join('\n', Enumerable.Range(0, count).Select(i => $"style n{i} fill:red")),
                "targets" => "class " + string.Join(',', Enumerable.Range(0, count).Select(i => $"n{i}")) + " hot",
                _ => "class n0 " + string.Join(',', Enumerable.Range(0, count).Select(i => $"c{i}")),
            };
            MermaidDocument document = context.ParseReused("flowchart LR\nn0 --> n1 --> n2\n" + styles);
            Assert.False(document.HasErrors);
            PixelScene? scene = OrNull.Arrange(document, new PixelLayoutOptions { MaxStyleEntries = 2 });
            if (count <= 2) {
                Assert.NotNull(scene);
                Assert.Empty(document.Diagnostics.ToArray());
            }
            else {
                Assert.Null(scene);
                Diagnostic diagnostic = Assert.Single(document.Diagnostics.ToArray());
                Assert.Equal(DiagnosticCode.StyleLimitExceeded, diagnostic.Code);
                Assert.False(diagnostic.Span.IsEmpty);
                Assert.NotNull(MermaidDiagram.Arrange(document, new PixelLayoutOptions { MaxStyleEntries = 3 }));
            }
        }
    }

    [Fact]
    public void UpdatingAnExistingStyle_DoesNotConsumeANewTableEntry() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("flowchart LR\na[Target]\nclassDef hot fill:red\nclassDef hot fill:blue\nstyle a stroke:red\nstyle a stroke:green\nclass a hot");
        PixelScene? scene = OrNull.Arrange(document, new PixelLayoutOptions { MaxStyleEntries = 1 });
        Assert.NotNull(scene);
        string svg = FlatSvg.EncodeToString(scene, new RasterOptions());
        Assert.Contains("fill=\"#0000ff\"", svg);
        Assert.Contains("stroke=\"#008000\"", svg);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void BiggerPixelBudgets_PreserveCellLimitsAndDropControlCharacters() {
        string source = "flowchart LR\na[\"" + new string('x', MermaidLimits.MaxLabelLength + 1) + "\"]";
        Assert.False(MermaidDiagram.TryArrangeText(source, out _, new TextLayoutOptions { Width = 120 }));
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("flowchart LR\na[\"bad&#7;text\"]");
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { MaxLabelLength = 1000 }));
        Assert.Contains(scene.Parts, part => part.Text == "badtext");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void HostBudgets_RequirePositiveValues(int invalid) {
        Assert.Throws<ArgumentOutOfRangeException>(() => MermaidDiagram.Arrange("flowchart LR\na", new PixelLayoutOptions { MaxLabelLength = invalid }));
        Assert.Throws<ArgumentOutOfRangeException>(() => MermaidDiagram.Arrange("flowchart LR\na", new PixelLayoutOptions { MaxStyleEntries = invalid }));
    }

    [Theory]
    [InlineData("flowchart LR")]
    [InlineData("swimlane-beta LR")]
    [InlineData("agentflow LR")]
    public void DefaultPixels_RenderLabelsBeyondTheOld512CharacterCap(string header) {
        using var context = new MermaidParserContext();
        string label = string.Concat(Enumerable.Repeat("word ", 102)) + "End";
        MermaidDocument document = context.ParseReused(header + "\na[\"" + label + "\"]");
        Assert.False(document.HasErrors);
        PixelScene? scene = OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default });
        Assert.NotNull(scene);
        Assert.Contains(scene.Parts, part => part.Id == "a" && part.Text == label);
        var svg = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions()));
        string painted = string.Join(' ', svg.Descendants().Where(element => element.Name.LocalName == "text").Select(element => element.Value));
        Assert.Equal(102, painted.Split(' ', StringSplitOptions.RemoveEmptyEntries).Count(word => word == "word"));
        Assert.EndsWith("End", painted, StringComparison.Ordinal);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData("flowchart LR")]
    [InlineData("swimlane-beta LR")]
    [InlineData("agentflow LR")]
    public void DefaultPixels_RenderMoreThan32ClassDefinitions(string header) {
        using var context = new MermaidParserContext();
        string definitions = string.Join('\n', Enumerable.Range(0, 33).Select(index => $"classDef c{index} fill:#{index:x6}"));
        MermaidDocument document = context.ParseReused(header + "\na[Target]\n" + definitions + "\nclass a c32");
        Assert.False(document.HasErrors);
        PixelScene? scene = OrNull.Arrange(document);
        Assert.NotNull(scene);
        string svg = FlatSvg.EncodeToString(scene, new RasterOptions());
        Assert.Contains("fill=\"#000020\"", svg);
        Assert.Contains(">Target</text>", svg);
        Assert.Empty(document.Diagnostics.ToArray());
    }
}
