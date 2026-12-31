using Diagramma.Mermaid;
using Diagramma.Mermaid.Diagrams;

namespace Diagramma.Tests.Mermaid.Limits;

/// <summary>What a refused diagram is told: the limit in force, the option that raises it where a host can, and how many there are where that is known.</summary>
public sealed class LimitMessageTests {
    private static string Lines(string header, int count, Func<int, string> line, string end = "") =>
        header + "\n" + string.Concat(Enumerable.Range(0, count).Select(i => line(i) + "\n")) + end;

    private static readonly string s_long = new('x', 17_000), s_identifier = new('i', 600);

    private static Diagnostic Refused(string source, DiagnosticCode code, PixelLayoutOptions? options, SecurityProfile? security = null) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        if (options is { } pixels)
            Assert.Null(OrNull.Arrange(document, pixels));
        else
            Assert.Null(OrNull.ArrangeText(document, new TextLayoutOptions { Width = 100, Security = security }));
        return Assert.Single(document.Diagnostics.ToArray(), d => d.Code == code);
    }

    public static TheoryData<string, DiagnosticCode, string> Text => new() {
        { Lines("erDiagram", 2001, i => "E" + i), DiagnosticCode.TooManyNodes, "At most 2,000 entities are drawn." },
        { Lines("flowchart TD", 5001, _ => "a-->b"), DiagnosticCode.TooManyEdges, "At most 5,000 links are drawn." },
        { Lines("classDiagram\nclass A {", 129, i => "+m" + i, "}"), DiagnosticCode.TooManyStatements, "At most 128 members of a class are drawn." },
        { Lines("sequenceDiagram", 101, _ => "loop x", "A->>B: x\n" + Lines("", 101, _ => "end")), DiagnosticCode.NestingTooDeep, "Frames nest at most 100 levels deep." },
        { Lines("flowchart TD", 101, i => "subgraph s" + i, "a\n" + Lines("", 101, _ => "end")), DiagnosticCode.SubgraphTooDeep, "Subgraphs nest at most 100 levels deep." },
        { "flowchart TD\n" + s_identifier, DiagnosticCode.IdentifierTooLong, "An identifier has at most 512 characters; this one has 600." },
        { $"flowchart TD\na[{s_long}]", DiagnosticCode.TextTooLong, "A label has at most 16,384 characters; this one has 17,000." },
        { $"stateDiagram-v2\na\nnote right of a\n{s_long}\nend note", DiagnosticCode.LabelTooLong, "A note has at most 16,384 characters." },
        { $"flowchart TD\naccTitle: {new string('x', 5000)}\na", DiagnosticCode.MetadataTooLong, "A title or accessibility text has at most 4,096 characters; this one has 5,000." },
        { $"C4Context\nPerson({string.Join(',', Enumerable.Range(0, 14).Select(i => $"\"a{i}\""))})", DiagnosticCode.TooManyArguments, "A call takes at most 12 arguments; this one has 14." },
        { "flowchart TD\n%%" + new string('x', 50_000) + "\na", DiagnosticCode.SourceTooLarge, "A source drawn as text has at most 50,000 characters; this one has 50,017." },
    };

    [Theory]
    [MemberData(nameof(Text))]
    public void ATextDrawing_NamesTheLimitItIsOver(string source, DiagnosticCode code, string message) =>
        Assert.Equal(message, Refused(source, code, null).Message);

    [Theory]
    [InlineData("flowchart TD\na\nb\nc", DiagnosticCode.TooManyNodes, "At most 2 nodes are drawn (MaxNodes).")]
    [InlineData("flowchart TD\na-->b\nb-->a", DiagnosticCode.TooManyEdges, "At most 1 link is drawn (MaxEdges).")]
    [InlineData("flowchart TD\nsubgraph a\nsubgraph b\nc\nend\nend", DiagnosticCode.SubgraphTooDeep, "Subgraphs nest at most 1 level deep (MaxDepth).")]
    [InlineData("flowchart TD\na[a long label]", DiagnosticCode.TextTooLong, "A label has at most 9 characters (MaxLabelLength); this one has 12.")]
    [InlineData("erDiagram\nA\nB\nC", DiagnosticCode.TooManyNodes, "At most 2 boxes are drawn (MaxNodes); this diagram has 3.")]
    public void ALimitAHostSets_IsNamedWithItsOption_UnderAnyProfile(string source, DiagnosticCode code, string message) {
        var options = new PixelLayoutOptions { MaxNodes = 2, MaxEdges = 1, MaxDepth = 1, MaxLabelLength = 9 };
        Assert.Equal(message, Refused(source, code, options).Message);
        Assert.Equal(message, Refused(source, code, options with { Security = SecurityProfile.Strict }).Message);
        // The option named is the one that helps: raised, under the same profile, the diagram is drawn.
        string option = message[(message.IndexOf('(') + 1)..message.IndexOf(')')];
        PixelLayoutOptions raised = option switch {
            nameof(PixelLayoutOptions.MaxNodes) => options with { MaxNodes = 100 },
            nameof(PixelLayoutOptions.MaxEdges) => options with { MaxEdges = 100 },
            nameof(PixelLayoutOptions.MaxDepth) => options with { MaxDepth = 100 },
            _ => options with { MaxLabelLength = 100 },
        };
        using var context = new MermaidParserContext();
        Assert.NotNull(MermaidDiagram.Arrange(context.ParseReused(source), raised with { Security = SecurityProfile.Strict }));
    }

    [Fact]
    public void ALimitOfTheTypeItself_NamesNoOption() {
        string relations = Lines("C4Context\nPerson(a, \"A\")\nPerson(b, \"B\")", 2001, _ => "Rel(a, b, \"x\")");
        Assert.Equal("At most 2,000 relations are drawn.", Refused(relations, DiagnosticCode.TooManyEdges, new() { MaxEdges = 5000 }).Message);
        Assert.Equal("At most 900 relations are drawn (MaxEdges).", Refused(relations, DiagnosticCode.TooManyEdges, new() { MaxEdges = 900 }).Message);
    }

    [Fact]
    public void ASourceLongerThanTheProfileAllows_NamesTheProfilesLimit() =>
        Assert.Equal("A source has at most 10 characters (SecurityProfile.MaxSourceLength); this one has 14.",
            Refused("flowchart TD\na", DiagnosticCode.SourceOverSecurityLimit, null, new SecurityProfile { MaxSourceLength = 10 }).Message);

    [Theory]
    [InlineData("services, groups and junctions", "At most 1 service, group or junction is drawn.")]
    [InlineData("entities", "At most 1 entity is drawn.")]
    [InlineData("branches and commits", "At most 1 branch or commit is drawn.")]
    [InlineData("axes and curves", "At most 1 axis or curve is drawn.")]
    [InlineData("boxes and notes", "At most 1 box or note is drawn.")]
    [InlineData("classes", "At most 1 class is drawn.")]
    [InlineData("members of a class", "At most 1 member of a class is drawn.")]
    [InlineData("links between commits", "At most 1 link between commits is drawn.")]
    [InlineData("series", "At most 1 series is drawn.")]
    public void ALimitOfOne_ReadsAsOne(string what, string message) =>
        Assert.Equal(message, new Cap(1, what).Message(DiagnosticCode.TooManyNodes));

    [Fact]
    public void Numbers_AreWrittenTheSameInEveryCulture() {
        var before = System.Globalization.CultureInfo.CurrentCulture;
        try {
            System.Globalization.CultureInfo.CurrentCulture = System.Globalization.CultureInfo.GetCultureInfo("de-DE");
            Assert.Equal("At most 1,000 entities are drawn (MaxNodes); this diagram has 1,204.", Cap.Nodes(1000, "entities", host: true, 1204).Message(DiagnosticCode.TooManyNodes));
        }
        finally {
            System.Globalization.CultureInfo.CurrentCulture = before;
        }
    }
}
