using Diagramma.Mermaid;
using System.Globalization;
using System.Text;
using Diagramma.Mermaid.Diagrams;

namespace Diagramma.Tests.Mermaid.Diagrams.Architecture;

public sealed class ArchitectureSyntaxTests {
    private static MermaidDocument Parse(string source) => SceneParser.Parse(source);

    private static string Text(MermaidDocument document, SourceSpan span) => document.Text(span).ToString();

    private static ArchitectureDiagram Diagram(MermaidDocument document) => document.Root.Children().GetEnumerator() is var e && e.MoveNext() ? e.Current.As<ArchitectureDiagram>() : default;

    private static List<T> All<T>(MermaidDocument document) where T : struct, ISyntaxNode<T> {
        var list = new List<T>();
        foreach (T item in document.Descendants<T>())
            list.Add(item);
        return list;
    }

    private static List<SyntaxKind> Kinds(SyntaxNode node) {
        var kinds = new List<SyntaxKind>();
        foreach (SyntaxNode child in node.Children())
            kinds.Add(child.Kind);
        return kinds;
    }

    private static DiagnosticCode[] Codes(MermaidDocument document) => [.. document.Diagnostics.ToArray().Select(diagnostic => diagnostic.Code)];

    [Fact]
    public void Tree_NestsItemsInGroupsAndKeepsEdges() {
        const string source = "architecture-beta\ngroup api(cloud)[API]\ngroup inner in api\nservice db(database)[Database] in inner\nservice s3(logos:aws-s3)[S3] in api\njunction j\ndb:L <--> R:j\nj:B -- T:s3\ndb{group}:R --> L:s3{group}";
        using MermaidDocument document = Parse(source);
        Assert.Empty(document.Diagnostics.ToArray());
        ArchitectureDiagram diagram = Diagram(document);
        Assert.Equal("architecture-beta", Text(document, diagram.KeywordSpan));
        Assert.Contains(ArchitectureParser.Instance, MermaidPipeline.Default.Parsers);
        Assert.Equal([SyntaxKind.ArchitectureGroup, SyntaxKind.ArchitectureJunction, SyntaxKind.ArchitectureEdge, SyntaxKind.ArchitectureEdge, SyntaxKind.ArchitectureEdge], Kinds(diagram.Node));
        List<ArchitectureGroup> groups = All<ArchitectureGroup>(document);
        Assert.Equal(["api", "inner"], groups.Select(group => group.Id.ToString()));
        Assert.Equal([SyntaxKind.ArchitectureGroup, SyntaxKind.ArchitectureService], Kinds(groups[0].Node));
        Assert.Equal("cloud", Text(document, groups[0].IconSpan));
        Assert.Equal("api", Text(document, groups[1].ParentSpan));
        Assert.EndsWith("in api", groups[0].Node.Text.ToString(), StringComparison.Ordinal);
        List<ArchitectureService> services = All<ArchitectureService>(document);
        Assert.Equal(["db", "s3"], services.Select(service => service.Id.ToString()));
        Assert.Equal(["database", "logos:aws-s3"], services.Select(service => service.Icon.ToString()));
        Assert.Equal(["Database", "S3"], services.Select(service => service.Title.ToString()));
        Assert.Equal(groups[1].Node, services[0].Node.Parent);
        List<ArchitectureEdge> edges = All<ArchitectureEdge>(document);
        Assert.Equal(["db", "j", "db"], edges.Select(edge => edge.From.ToString()));
        Assert.Equal(["j", "s3", "s3"], edges.Select(edge => edge.To.ToString()));
        Assert.Equal([ArchitecturePort.Left, ArchitecturePort.Bottom, ArchitecturePort.Right], edges.Select(edge => edge.FromPort));
        Assert.Equal([ArchitecturePort.Right, ArchitecturePort.Top, ArchitecturePort.Left], edges.Select(edge => edge.ToPort));
        Assert.Equal([true, false, false], edges.Select(edge => edge.FromEnd == FlowchartArrowHead.Arrow));
        Assert.Equal([true, false, true], edges.Select(edge => edge.ToEnd == FlowchartArrowHead.Arrow));
        Assert.Equal(["<-->", "--", "-->"], edges.Select(edge => Text(document, edge.OperatorSpan)));
        Assert.True(edges[2].IsFromGroup);
        Assert.True(edges[2].IsToGroup);
        Assert.True(diagram.TryFindItem("j", out SyntaxNode j));
        Assert.True(j.Is<ArchitectureJunction>());
    }

    [Theory]
    [InlineData("architecture-beta\nservice !bad", DiagnosticCode.InvalidIdentifier)]
    [InlineData("architecture-beta\nservice a\nservice a", DiagnosticCode.DuplicateIdentifier)]
    [InlineData("architecture-beta\nservice a(server", DiagnosticCode.UnterminatedShape)]
    [InlineData("architecture-beta\nservice a[Title", DiagnosticCode.UnterminatedShape)]
    [InlineData("architecture-beta\njunction j(cloud)", DiagnosticCode.UnexpectedToken)]
    [InlineData("architecture-beta\njunction j[Title]", DiagnosticCode.UnexpectedToken)]
    [InlineData("architecture-beta\nservice a in nowhere", DiagnosticCode.InvalidIdentifier)]
    [InlineData("architecture-beta\nservice b\nservice a in b", DiagnosticCode.InvalidIdentifier)]
    [InlineData("architecture-beta\nservice a extra", DiagnosticCode.UnexpectedToken)]
    [InlineData("architecture-beta\nnonsense", DiagnosticCode.InvalidEdge)]
    [InlineData("architecture-beta\na:X --> L:b", DiagnosticCode.InvalidEdge)]
    [InlineData("architecture-beta\na --> b", DiagnosticCode.InvalidEdge)]
    [InlineData("architecture-beta\n{group}:R --> L:b", DiagnosticCode.UnexpectedToken)]
    public void MalformedStatements_ReportOnceAndResume(string source, DiagnosticCode code) {
        using MermaidDocument document = new MermaidParserContext().ParseReused(source + "\nservice later", ArchitectureParser.Instance);
        Assert.Equal(code, Assert.Single(Codes(document)));
        Assert.Equal("later", All<ArchitectureService>(document).Last().Id.ToString());
        Assert.False(MermaidDiagram.TryArrangeText(source, out _));
    }

    [Theory]
    // Statements follow tokens, not lines: one may share the header's line.
    [InlineData("architecture-beta service a")]
    // A service may name a group declared later, and an edge a service declared later.
    [InlineData("architecture\nservice a in g\ngroup g")]
    // `architecture` after the header is an id.
    [InlineData("architecture-beta\nservice architecture\nservice b\narchitecture:L -- R:b")]
    [InlineData("architecture-beta\nservice a\nservice b\na:L <-[x]-> R:b")]
    [InlineData("architecture-beta\naccTitle : t\naccDescr\n{\nz\n}")]
    // A string label and a text icon may span lines.
    [InlineData("architecture-beta\nservice a \"x\ny\"[\"p\nq\"]")]
    public void InMermaidsGrammar_IsRead(string source) {
        using MermaidDocument document = Parse(source);
        Assert.Empty(Codes(document).Where(static code => code != DiagnosticCode.MultilineString));
    }

    [Theory]
    // A capital L, R, T or B is a side, so an id cannot start with one.
    [InlineData("architecture-beta\nservice Backend", DiagnosticCode.InvalidIdentifier)]
    // Keywords are not ids, and `title` needs no word boundary.
    [InlineData("architecture-beta\nservice row", DiagnosticCode.InvalidIdentifier)]
    [InlineData("architecture-beta\nservice titlex", DiagnosticCode.InvalidIdentifier)]
    [InlineData("architecture-beta\nservice héllo", DiagnosticCode.UnexpectedToken)]
    // A group's parent is declared before it.
    [InlineData("architecture-beta\ngroup a in b\ngroup b", DiagnosticCode.InvalidIdentifier)]
    // The icon comes before the label; a service has one icon; a label holds text.
    [InlineData("architecture-beta\nservice a \"x\"(server)", DiagnosticCode.UnexpectedToken)]
    [InlineData("architecture-beta\nservice d[]", DiagnosticCode.UnterminatedShape)]
    [InlineData("architecture-beta\nservice a\narchitecture", DiagnosticCode.InvalidEdge)]
    [InlineData("architecture-beta\nservice a\nservice b\nalign row a b a", DiagnosticCode.InvalidIdentifier)]
    [InlineData("architecture-beta\nservice a\nservice b\na:L -- R:b b:L -- R:a", DiagnosticCode.InvalidEdge)]
    [InlineData("architecture-beta\ngroup g\nservice a in g\nservice b in g\na{group}:L -- R:b", DiagnosticCode.InvalidEdge)]
    // A "\" before a line separator escapes nothing.
    [InlineData("architecture-beta\nservice b \"a\\\u2028b\"", DiagnosticCode.UnterminatedString)]
    public void OutsideMermaidsGrammar_IsAnError(string source, DiagnosticCode code) {
        using MermaidDocument document = Parse(source);
        Assert.Equal(code, Codes(document)[0]);
        Assert.False(MermaidDiagram.TryArrange(source, out _));
    }

    [Theory]
    [InlineData("architecture-beta\nservice a\na:R --> L:missing", DiagnosticCode.InvalidEdge)]
    [InlineData("architecture-beta\ngroup g\nservice a\ng:R --> L:a", DiagnosticCode.InvalidEdge)]
    public void Layout_ReportsRendererLimits(string source, DiagnosticCode code) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source, ArchitectureParser.Instance);
        Assert.Equal(code == DiagnosticCode.InvalidEdge, document.HasErrors);
        Assert.False(ArchitectureLayout.Arrange(document, 80, out _));
        Assert.Equal(code, Assert.Single(Codes(document)));
    }

    [Fact]
    public void Layout_LimitsGroupDepthToTheSharedLimit() {
        const int Depth = MermaidLimits.MaxDepth + 1;
        string source = "architecture-beta\n" + string.Concat(Enumerable.Range(0, Depth).Select(i => $"group g{i}" + (i > 0 ? $" in g{i - 1}" : "") + "\n")) + $"service s in g{Depth - 1}";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source, ArchitectureParser.Instance);
        Assert.False(ArchitectureLayout.Arrange(document, 240, out _));
        Assert.Equal(DiagnosticCode.NestingTooDeep, Assert.Single(Codes(document)));
    }

    [Fact]
    public void Edges_MayNameServicesDeclaredLater() =>
        Assert.NotNull(MermaidDiagram.ArrangeText("architecture-beta\nservice a\nb:L --> R:a\nservice b"));

    [Fact]
    public void ReusedContext_ParsesWithoutAllocating() {
        var builder = new StringBuilder("architecture-beta\ngroup g(cloud)[Group]\n");
        for (int i = 0; i < 30; i++)
            builder.Append(CultureInfo.InvariantCulture, $"service s{i}(server)[Service {i}] in g\n");
        for (int i = 1; i < 30; i++)
            builder.Append(CultureInfo.InvariantCulture, $"s{i - 1}:R --> L:s{i}\n");
        string source = builder.ToString();
        using var context = new MermaidParserContext();
        for (int i = 0; i < 3; i++)
            Assert.False(context.ParseReused(source).HasErrors);
        Assert.Equal(0, Allocations.Measure(() => context.ParseReused(source)));
        MermaidDocument document = context.ParseReused(source);
        Assert.Equal(30, All<ArchitectureService>(document).Count);
        Assert.Equal(29, All<ArchitectureEdge>(document).Count);
    }
}
