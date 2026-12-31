using System.Text;

namespace Diagramma.Tests.Mermaid.Limits;

public sealed class PixelFamilyBudgetTests {
    [Theory]
    [InlineData("architecture")]
    [InlineData("block")]
    public void GroupDepth_AllowsLeavesInsideTheLastPermittedGroup(string family) {
        string source = family == "architecture"
            ? "architecture-beta\ngroup outer[Outer]\ngroup inner[Inner] in outer\nservice s(server)[Service] in inner"
            : "block-beta\nblock\nblock\ns\nend\nend";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.False(document.HasErrors);
        Assert.Null(OrNull.Arrange(document, Options(true) with { MaxDepth = 1 }));
        Assert.Equal(DiagnosticCode.NestingTooDeep, Assert.Single(document.Diagnostics.ToArray()).Code);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, Options(true) with { MaxDepth = 2 }));
        Assert.Equal(2, scene.Parts.Count(part => part.Kind == ScenePartKind.Group));
        Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Node);
    }

    private static readonly string[] Families = ["architecture", "block", "mindmap", "kanban", "git", "journey", "timeline"];

    public static TheoryData<string, int> Boundaries() {
        var data = new TheoryData<string, int>();
        foreach (string family in Families) {
            foreach (int delta in new[] { -1, 0, 1 })
                data.Add(family, delta);
        }

        return data;
    }

    public static TheoryData<string> Appearances() => new(Families);

    [Theory]
    [MemberData(nameof(Boundaries))]
    public void NodeBudget_UsesTheHostBoundaryAndReportsTheFirstOverflow(string family, int delta) {
        string source = Source(family, 3);
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.False(document.HasErrors);
        int cost = Cost(family, 3);
        PixelScene? scene = OrNull.Arrange(document, Options(true) with { MaxNodes = cost + delta });
        if (delta < 0) {
            Assert.Null(scene);
            Diagnostic error = Assert.Single(document.Diagnostics.ToArray());
            Assert.Equal(DiagnosticCode.TooManyNodes, error.Code);
            Assert.Equal(Overflow(family), document.Text(error.Span).Trim().ToString());
        }
        else {
            PixelScene drawn = Assert.IsType<PixelScene>(scene);
            Assert.Equal(Parts(family, 3), drawn.Parts.Count(part => part.Kind is ScenePartKind.Node or ScenePartKind.Group));
            Assert.Empty(document.Diagnostics.ToArray());
        }
        Assert.Equal(source, document.SourceText);
    }

    [Theory]
    [MemberData(nameof(Appearances))]
    public void MoreThanSixtyFourItems_RenderWhenTheHostBudgetAllowsThem(string family) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Source(family, 65));
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, Options(true)));
        Assert.Equal(Parts(family, 65), scene.Parts.Count(part => part.Kind is ScenePartKind.Node or ScenePartKind.Group));
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [MemberData(nameof(Appearances))]
    public void RetainedDocument_CanRetryWithALargerBudgetWithoutRepeatingDiagnostics(string family) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Source(family, 3));
        int cost = Cost(family, 3);
        for (int retry = 0; retry < 2; retry++) {
            Assert.Null(OrNull.Arrange(document, Options(true) with { MaxNodes = cost - 1 }));
            Assert.Equal(DiagnosticCode.TooManyNodes, Assert.Single(document.Diagnostics.ToArray()).Code);
        }
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, Options(true) with { MaxNodes = cost }));
        Assert.Equal(Parts(family, 3), scene.Parts.Count(part => part.Kind is ScenePartKind.Node or ScenePartKind.Group));
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData("architecture")]
    [InlineData("block")]
    [InlineData("mindmap")]
    [InlineData("git")]
    public void EdgeBudget_ReportsTheFirstExcessConnection(string family) {
        string source = family switch {
            "architecture" => Source(family, 3) + "\nn0:R --> L:n1\nn1:R --> L:n2",
            "block" => Source(family, 3) + "\nn0 --> n1\nn1 --> n2",
            _ => Source(family, 3),
        };
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.Null(OrNull.Arrange(document, Options(true) with { MaxEdges = 1 }));
        Diagnostic error = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal(DiagnosticCode.TooManyEdges, error.Code);
        Assert.Contains("2", document.Text(error.Span).ToString(), StringComparison.Ordinal);
        Assert.IsType<PixelScene>(OrNull.Arrange(document, Options(true) with { MaxEdges = 2 }));
    }

    [Fact]
    public void Timeline_HasNoEdgeBudget_AsMermaid13() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Source("timeline", 3));
        Assert.IsType<PixelScene>(OrNull.Arrange(document, Options(true) with { MaxEdges = 0 }));
        Assert.Empty(document.Diagnostics.ToArray());
    }

    private static PixelLayoutOptions Options(bool modern) => new() { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic };
    private static int Cost(string family, int count) => Parts(family, count);
    private static int Parts(string family, int count) => family == "timeline" ? count * 2 : family == "git" ? count + 1 : count;
    private static string Overflow(string family) => family switch {
        "architecture" => "service n2(server)[Node2]",
        "block" => "n2",
        "mindmap" => "n2[Node2]",
        "kanban" => "n2[Node2]",
        "git" => "commit id: \"n2\"",
        "journey" => "Node2: 3",
        // Mermaid 13 reports an event at its colon.
        _ => ": Event2",
    };

    private static string Source(string family, int count) {
        var source = new StringBuilder(family switch {
            "architecture" => "architecture-beta\n",
            "block" => "block-beta\ncolumns 4\n",
            "mindmap" => "mindmap\nn0[Root]\n",
            "kanban" => "kanban\nn0[Column]\n",
            "git" => "gitGraph\n",
            _ => family + "\n",
        });
        for (int i = family is "mindmap" or "kanban" ? 1 : 0; i < count; i++) {
            source.AppendLine(family switch {
                "architecture" => $"service n{i}(server)[Node{i}]",
                "block" => $"n{i}",
                "mindmap" or "kanban" => $"  n{i}[Node{i}]",
                "git" => $"commit id: \"n{i}\"",
                "journey" => $"Node{i}: 3",
                _ => $"Period{i}: Event{i}",
            });
        }

        return source.ToString();
    }
}
