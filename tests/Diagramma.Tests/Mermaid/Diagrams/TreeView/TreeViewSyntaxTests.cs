using Diagramma.Imaging;
using Diagramma.Mermaid;

namespace Diagramma.Tests.Mermaid.Diagrams.TreeView;

public sealed class TreeViewSyntaxTests {
    private static MermaidDocument Parse(string source) => SceneParser.Parse(source);

    [Theory]
    [InlineData("treeView-beta\n  a\n   \n  b", 18)] // a line of blanks: Mermaid's STRAY_BLANK, at the blanks
    [InlineData("treeView-beta\n\"a\"  \n  b", 17)] // blanks at the end of a line
    [InlineData("treeView-beta\n\u251c\u2500\u2500 \"a\" %% c\n\u2514\u2500\u2500 b", 21)] // a blank before a comment, in box drawing
    public void Mermaid13_StrayBlankErrorStartsAtTheBlank(string source, int start) {
        using MermaidDocument document = Parse(source);
        Assert.Equal(start, document.Diagnostics.ToArray().First(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error).Span.Start);
    }

    /// <summary>Each node as <c>depth:name</c>, with its class after <c>:::</c>.</summary>
    private static string Nodes(MermaidDocument document) {
        var parts = new List<string>();
        foreach (TreeViewNode node in document.Descendants<TreeViewNode>()) {
            int depth = 0;
            for (SyntaxNode? parent = node.Node.Parent; parent is { Kind: SyntaxKind.TreeViewNode } up; parent = up.Parent)
                depth++;
            string name = $"{depth}:{node.Name}";
            foreach (StyleClassReference reference in node.Node.Children<StyleClassReference>())
                name += ":::" + reference.Node.Text.ToString();
            parts.Add(name);
        }
        return string.Join('|', parts);
    }

    [Theory]
    // Line breaks end nothing: names on one line are nodes, and an annotation may sit on the next line.
    [InlineData("treeView-beta\n  \"q x\" trailing", "0:q x|0:trailing")]
    [InlineData("treeView-beta\n  \"a\"b", "0:a|0:b")]
    [InlineData("treeView-beta\n  a :::x rest", "0:a:::x|0:rest")]
    [InlineData("treeView-beta\na\n  :::hl", "0:a:::hl")]
    // The last class written is the node's class.
    [InlineData("treeView-beta\na :::x :::y", "0:a:::y")]
    // With no branch glyph, continuation glyphs are names.
    [InlineData("treeView-beta\n  a\n│\n┃\n  b", "0:a|0:│|0:┃|1:b")]
    // Comment lines are removed before the blanks are read.
    [InlineData("treeView-beta\na\n%% note\n  b", "0:a|1:b")]
    [InlineData("treeView-beta\na\n%%{init: {}}%%\n  b", "0:a|1:b")]
    public void NodesFollowMermaidsTokens_NotLines(string source, string nodes) {
        using MermaidDocument document = Parse(source);
        Assert.DoesNotContain(document.Diagnostics.ToArray(), diagnostic => diagnostic.Severity is DiagnosticSeverity.Error);
        Assert.Equal(nodes, Nodes(document));
        Assert.NotNull(MermaidDiagram.Arrange(source));
    }

    [Theory]
    [InlineData("treeView-beta\na\n   \n  b")]
    [InlineData("treeView-beta\na\ntitle b")]
    [InlineData("treeView-beta\nSection ─ A.txt\n  b")]
    [InlineData("treeView-beta\n├── a\n├──\n└── c")]
    [InlineData("treeView-beta\u2028a")]
    public void OutsideMermaidsGrammar_IsAnError(string source) {
        using MermaidDocument document = Parse(source);
        Assert.Contains(document.Diagnostics.ToArray(), diagnostic => diagnostic.Severity is DiagnosticSeverity.Error);
    }

    [Theory]
    [InlineData("treeView-beta\n\"a\" b", 1)]
    [InlineData("treeView-beta\na :::x rest", 1)]
    [InlineData("treeView-beta\na\nb", 0)]
    public void ASecondNodeOnALine_IsAWarning(string source, int warnings) {
        using MermaidDocument document = Parse(source);
        Assert.Equal(warnings, document.Diagnostics.ToArray().Count(d => d.Code is DiagnosticCode.StatementsOnOneLine && d.Severity is DiagnosticSeverity.Warning));
        Assert.False(document.HasErrors);
    }

    [Theory]
    [InlineData("treeView-beta\n\"a", DiagnosticCode.UnterminatedString)]
    [InlineData("treeView-beta\n'a", DiagnosticCode.UnterminatedString)]
    [InlineData("treeView-beta\na icon(b", DiagnosticCode.UnbalancedBracket)]
    [InlineData("treeView-beta\na icon(b c)", DiagnosticCode.InvalidIdentifier)]
    public void UnclosedNamesAndIcons_SayWhatIsMissing(string source, DiagnosticCode code) {
        using MermaidDocument document = Parse(source);
        Assert.Equal(code, Assert.Single(document.Diagnostics.ToArray()).Code);
    }

    [Fact]
    public void AMalformedLine_ReportsOnceAndResumes() {
        using MermaidDocument document = Parse("treeView-beta\na\n:::x\nb");
        Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal("0:a|0:b", Nodes(document));
    }

    [Fact]
    public void ReusedContext_ParsesBoxesAndCommentsWithoutAllocating() {
        const string source = "treeView-beta\n%% a comment\napp/\n├── src/\n│   ├── index.js :::x\n│   └── lib/ ## code\n└── README\nn#35;1";
        using var context = new MermaidParserContext();
        for (int i = 0; i < 3; i++)
            Assert.False(context.ParseReused(source).HasErrors);
        Assert.Equal(0, Allocations.Measure(() => context.ParseReused(source)));
        Assert.Equal("0:app|1:src|2:index.js:::x|2:lib|1:README|0:n#35;1", Nodes(context.ParseReused(source)));
    }

    /// <summary>An icon reference in a name or description is drawn as written, as Mermaid 13 draws them: plain text.</summary>
    [Fact]
    public void IconReferences_AreText() {
        PixelScene? scene = MermaidDiagram.Arrange("treeView-beta\n\"fa:fa-car\" ## fa:fa-car");
        Assert.NotNull(scene);
        Assert.Equal("fa:fa-car\nfa:fa-car", Assert.Single(scene.Parts, static part => part.Kind == ScenePartKind.Node).Text);
    }

    /// <summary>A description stands beside its name on one line: its breaks are blanks, so it does not lie over the rows around it.</summary>
    [Fact]
    public void Description_WithBreaks_StaysOnItsRow() {
        PixelScene? broken = MermaidDiagram.Arrange("treeView-beta\n\"SQL\" ## one<br>two<br/>three\nlib");
        PixelScene? plain = MermaidDiagram.Arrange("treeView-beta\n\"SQL\" ## one two three\nlib");
        Assert.NotNull(broken);
        Assert.NotNull(plain);
        Assert.Contains(broken.Parts, static part => part.Text == "SQL\none two three");
        Assert.Equal(plain.GetSize(), broken.GetSize());
    }

    /// <summary>A flat theme variable wins over the nested key of the same one, in either order; a nested key alone still counts.</summary>
    [Theory]
    [InlineData("    treeViewLabelColor: '#1565c0'\n    treeView:\n      labelColor: '#2e7d32'\n      descriptionColor: '#6a1b9a'\n")]
    [InlineData("    treeView:\n      labelColor: '#2e7d32'\n      descriptionColor: '#6a1b9a'\n    treeViewLabelColor: '#1565c0'\n")]
    public void FlatThemeVariable_WinsOverTheNestedKey(string variables) {
        string svg = SvgEncoder.EncodeToString(MermaidDiagram.Arrange("---\nconfig:\n  themeVariables:\n" + variables + "---\ntreeView-beta\n  pkg/\n    index.js ## exports"), new RasterOptions());
        Assert.Contains("#1565c0", svg, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("#6a1b9a", svg, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("#2e7d32", svg, StringComparison.OrdinalIgnoreCase);
    }
}
