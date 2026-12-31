using System.Xml.Linq;
using Diagramma.Imaging;

namespace Diagramma.Tests.Mermaid.Diagrams.Flowchart;

public sealed class FlowchartMetadataLabelTypeTests {
    [Theory]
    [InlineData("markdown", true, false)]
    [InlineData("markdown", true, true)]
    [InlineData("text", false, false)]
    [InlineData("text", false, true)]
    [InlineData("string", false, false)]
    [InlineData("string", false, true)]
    [InlineData("mystery", true, false)]
    [InlineData("mystery", true, true)]
    [InlineData("1", true, false)]
    [InlineData("1", true, true)]
    [InlineData("null", true, false)]
    [InlineData("null", true, true)]
    public void ExplicitMetadataType_ControlsRunsWithoutChangingAuthoredQuotes(string type, bool styled, bool modern) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("flowchart LR\nA@{label: \"**Strong** and *soft*\", labelType: " + type + "}");
        PixelScene scene = Arrange(document, modern);
        var nodes = new List<FlowchartNode>();
        foreach (FlowchartNode candidate in document.Descendants<FlowchartNode>())
            nodes.Add(candidate);
        FlowchartNode node = Assert.Single(nodes);
        Assert.Equal(TextForm.Quoted, node.LabelForm);
        Assert.Equal("**Strong** and *soft*", document.Text(node.LabelSpan).ToString());
        Assert.Equal(styled ? "Strong and soft" : "**Strong** and *soft*", Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Node).Text);
        Assert.Equal(styled, BoldStrong(scene));
        AssertMarkdownNotRead(document, !styled);
    }

    [Theory]
    [InlineData("A@{labelType: markdown, label: \"**Strong**\"}", true)]
    [InlineData("A@{label: \"**Old**\", labelType: markdown}\nA@{label: \"**Strong**\"}", false)]
    [InlineData("A@{label: \"**Old**\", labelType: markdown}\nA[\"**Strong**\"]", false)]
    [InlineData("A@{labelType: markdown}\nA@{label: \"**Strong**\"}", false)]
    [InlineData("A[\"**Strong**\"]\nA@{labelType: markdown}", false)]
    public void Interpretation_BelongsToTheLabelDeclarationRatherThanTheVertexHistory(string body, bool styled) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("flowchart LR\n" + body);
        foreach (bool modern in new[] { false, true }) {
            PixelScene scene = Arrange(document, modern);
            Assert.Equal(styled ? "Strong" : "**Strong**", Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Node).Text);
            Assert.Equal(styled, BoldStrong(scene));
        }
        AssertMarkdownNotRead(document, !styled);
    }

    [Theory]
    [InlineData("flowchart LR", "A@{label: \"**Strong**\"}", "**Strong**")]
    [InlineData("agentflow-beta LR", "A@{label: \"**Strong**\"}", "**Strong**")]
    [InlineData("agentflow-beta LR", "A@{label: \"`**Strong**`\"}", "Strong")]
    [InlineData("flowchart LR", "A[\"**Strong**\"]", "**Strong**")]
    [InlineData("agentflow-beta LR", "A[\"**Strong**\"]", "**Strong**")]
    public void FamilyDefaults_AreStableAcrossAppearances(string header, string body, string expected) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(header + "\n" + body);
        foreach (bool modern in new[] { false, true })
            Assert.Equal(expected, Assert.Single(Arrange(document, modern).Parts, part => part.Kind == ScenePartKind.Node).Text);
        AssertMarkdownNotRead(document, expected.Contains('*'));
    }

    [Fact]
    public void AlwaysOnMarkdown_StillAppliesToExplicitTextAndParserReuseDropsTheType() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("%%{init:{\"markdownAlwaysOn\":true}}%%\nflowchart LR\nA@{label: \"**Strong**\", labelType: text}");
        Assert.True(BoldStrong(Arrange(document, true)));
        document = context.ParseReused("flowchart LR\nA@{label: \"**Strong**\"}");
        Assert.False(BoldStrong(Arrange(document, true)));
        Assert.Equal("**Strong**", Assert.Single(Arrange(document, true).Parts, part => part.Kind == ScenePartKind.Node).Text);
        AssertMarkdownNotRead(document, true);
    }

    [Fact]
    public void MetadataTypeParsing_DoesNotAllocateInterpretationStrings() {
        using var context = new MermaidParserContext();
        const string source = "flowchart LR\nA@{labelType: markdown, label: \"**Strong**\"} --> B@{label: \"*Literal*\", labelType: text}";
        for (int i = 0; i < 100; i++)
            context.ParseReused(source);
        Assert.Equal(0, Allocations.Measure(() => context.ParseReused(source), iterations: 1000));
        Assert.Empty(context.ParseReused(source).Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(", labelType: text", "`**Strong**`", false)]
    [InlineData(", labelType: text", "`**Strong**`", true)]
    [InlineData(", labelType: string", "`**Strong**`", false)]
    [InlineData(", labelType: string", "`**Strong**`", true)]
    [InlineData(", labelType: markdown", "**Strong**", false)]
    [InlineData(", labelType: markdown", "**Strong**", true)]
    public void MetadataBackticks_AreLabelContentUnderAnExplicitType(string mode, string expected, bool modern) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("flowchart LR\nA@{label: \"`**Strong**`\"" + mode + "}");
        PixelScene scene = Arrange(document, modern);
        Assert.Equal(expected, Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Node).Text);
        Assert.False(BoldStrong(scene));
        foreach (FlowchartNode node in document.Descendants<FlowchartNode>()) {
            Assert.Equal(TextForm.Quoted, node.LabelForm);
            Assert.Equal("`**Strong**`", node.Label.ToString());
        }
        Assert.Empty(document.Diagnostics.ToArray());
    }

    /// <summary>13.0.0's shape-data-labels.spec.ts: a value that is a markdown string is read as one, with <c>markdownAlwaysOn</c> or without.</summary>
    [Theory]
    [InlineData("\"`**Strong**`\"", "**Strong**", true)]
    [InlineData("'`**Strong**`'", "**Strong**", true)]
    [InlineData("\" `**Strong**` \"", "**Strong**", true)]
    [InlineData("|\n  `**Strong**`\n", "**Strong**", true)]
    [InlineData("\"`a` **Strong** `b`\"", "`a` **Strong** `b`", false)]
    public void MarkdownStringInMetadata_IsReadAsMarkdown(string value, string label, bool markdown) {
        using var context = new MermaidParserContext();
        foreach (string header in (string[])["flowchart LR", "swimlane-beta LR", "---\nconfig:\n  markdownAlwaysOn: true\n---\nflowchart LR"]) {
            MermaidDocument document = context.ParseReused(header + "\nA@{label: " + value + "}");
            FlowchartNode? node = null;
            foreach (FlowchartNode found in document.Descendants<FlowchartNode>())
                node = found;
            Assert.Equal((label, markdown), (node!.Value.Label.ToString(), (node.Value.LabelForm & TextForm.Markdown) != 0));
            Assert.Equal(markdown || header[0] == '-', BoldStrong(Arrange(document, true)));
            if (markdown)
                Assert.Empty(document.Diagnostics.ToArray());
        }
    }

    /// <summary>What YAML makes of a value is its text, as 13.0.0 draws each of these: no block header, no comment, folded lines as one, escapes read.</summary>
    [Theory]
    [InlineData("| # a ` tick\n  `**Strong**`\n", "Strong", true)]
    [InlineData("| # c\n  <b>Strong</b>\n", "Strong", true)]
    [InlineData("|\n  a &amp; b\n", "a & b", false)]
    [InlineData(">\n  `**Strong**\n  y`\n", "Strong y", true)]
    [InlineData("|\n  `**Strong**\n  y`\n", "Strong\ny", true)]
    [InlineData(">\n  a **x**\n  y\n", "a **x** y", false)]
    [InlineData("\"\\x60**Strong**\\x60\"", "Strong", true)]
    [InlineData("\"`a` **b** `c`\"", "`a` **b** `c`", false)]
    [InlineData("\"`a \\x60 **b**`\"", "`a ` **b**`", false)]
    public void MetadataLabel_IsTheTextOfItsYaml(string value, string text, bool boldAlone) {
        using var context = new MermaidParserContext();
        foreach (string header in (string[])["flowchart LR", "swimlane-beta LR"]) {
            MermaidDocument document = context.ParseReused(header + "\nA@{label: " + value + "}");
            PixelScene scene = Arrange(document, true);
            Assert.Equal(text, Assert.Single(scene.Parts, static part => part.Kind == ScenePartKind.Node).Text);
            Assert.Equal(boldAlone, BoldStrong(scene));
            string cells = MermaidDiagram.ArrangeText(document, new TextLayoutOptions { Width = 200 }).ToText();
            foreach (string line in text.Split('\n'))
                Assert.Contains(line, cells);
            Assert.DoesNotContain("tick", cells);
        }
    }

    // Mermaid 13 draws markdown outside a markdown string as written and warns MARKDOWN_NOT_READ once.
    private static void AssertMarkdownNotRead(MermaidDocument document, bool warned) {
        if (warned)
            Assert.Equal(DiagnosticCode.MarkdownNotRead, Assert.Single(document.Diagnostics.ToArray()).Code);
        else
            Assert.Empty(document.Diagnostics.ToArray());
    }

    private static bool BoldStrong(PixelScene scene) => XDocument.Parse(SvgEncoder.EncodeToString(scene, new RasterOptions())).Descendants()
        .Any(element => element.Name.LocalName == "text" && element.Value == "Strong" && (string?)element.Attribute("font-weight") == "bold");
    private static PixelScene Arrange(MermaidDocument document, bool modern) => Assert.IsType<PixelScene>(
        OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic }));
}
