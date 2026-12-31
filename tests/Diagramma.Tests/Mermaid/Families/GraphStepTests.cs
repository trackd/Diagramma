using System.Globalization;
using System.Text;
using Diagramma.Mermaid;
using Diagramma.Mermaid.Syntax;
using Diagramma.Rendering;
using Router = Diagramma.Layout.Cells.GraphLayout.Router;

namespace Diagramma.Tests.Mermaid.Families;

/// <summary>
/// How much searching a text drawing's links take, in steps, which are the same on every machine: a drawing of nested groups whose links cross
/// their frames is laid out many times, and each link searches the grid. A 3,849-character source took 14 s so.
/// </summary>
public sealed class GraphStepTests {
    private static readonly int[] s_widths = [38, 50, 80, 120, 240];

    /// <summary>Groups in one another, with links from the outermost to each of the others.</summary>
    internal static string Nested(string type, string direction, int groups, int size, int links) {
        bool state = type == "state";
        var source = new StringBuilder(state ? "stateDiagram-v2\ndirection " : "flowchart ").Append(direction).Append('\n');
        for (int group = 0; group < groups; group++) {
            source.Append(CultureInfo.InvariantCulture, $"{(state ? "state" : "subgraph")} G{group}{(state ? " {" : "")}\n");
            for (int i = 0; i < size; i++)
                source.Append(CultureInfo.InvariantCulture, $"{(state ? $"state \"N{group}x{i}\" as " : "")}N{group}x{i}\n");
        }
        for (int group = 0; group < groups; group++)
            source.Append(state ? "}\n" : "end\n");
        for (int group = 1; group < groups; group++) {
            for (int i = 0; i < links; i++)
                source.Append(CultureInfo.InvariantCulture, $"N0x{i % size} -->{(state ? "" : "|crossing label|")} N{group}x{i * 7 % size}{(state ? " : crossing label" : "")}\n");
        }
        return source.ToString();
    }

    /// <summary>However many layouts a render tries, all their searches share one budget, and at every width.</summary>
    [Theory]
    [InlineData("flowchart", "LR", 5, 12, 24)]
    [InlineData("flowchart", "RL", 3, 6, 8)]
    [InlineData("flowchart", "TB", 3, 6, 8)]
    [InlineData("state", "RL", 3, 6, 8)]
    [InlineData("state", "TB", 3, 6, 8)]
    public void NestedCrossingLinks_StayInTheRenderBudget(string type, string direction, int groups, int size, int links) {
        string source = Nested(type, direction, groups, size, links);
        foreach (int width in s_widths)
            Steps(source, width);
    }

    /// <summary>The source that took 14 s at 50 columns: it is drawn, in the budget.</summary>
    [Fact]
    public void SlowestKnownSource_IsDrawnInTheRenderBudget() {
        string source = Fixture("nested-crossing-links.txt");
        foreach (int width in s_widths)
            Assert.NotNull(Steps(source, width).Scene);
    }

    /// <summary>
    /// A group is laid out once for the same columns and attempt, not again each time the layout round it goes back to an earlier choice:
    /// well under the budget, so this shows the repeats it would hide.
    /// </summary>
    [Fact]
    public void NestedGroups_AreNotLaidOutAgain() {
        (TextScene? scene, long steps) = Steps(Nested("flowchart", "LR", 3, 6, 8), 38);
        Assert.NotNull(scene);
        Assert.InRange(steps, 1, 600_000);
    }

    /// <summary>With many goals the search reads each cell's distance from a table: it holds what measuring to every goal gives.</summary>
    [Fact]
    public void DistanceTable_HoldsTheDistanceToTheNearestGoal() {
        var random = new Random(1);
        var router = new Router(40, 25, 1);
        try {
            for (int round = 0; round < 20; round++) {
                int[] goals = [.. Enumerable.Range(0, 1 + random.Next(30)).Select(_ => (random.Next(3, 20) * 40) + random.Next(5, 35))];
                ReadOnlySpan<int> distance = router.Distances(goals, 5, 3, 34, 19);
                for (int y = 3; y <= 19; y++) {
                    for (int x = 5; x <= 34; x++)
                        Assert.Equal(goals.Min(goal => Math.Abs(x - (goal % 40)) + Math.Abs(y - (goal / 40))), distance[(y * 40) + x]);
                }
            }
        }
        finally {
            router.Release();
        }
    }

    /// <summary>
    /// A chain of boxes, each but the first two with a link back to the first, a third of them in each of three subgraphs one in another:
    /// every link back crosses their frames, and is searched.
    /// </summary>
    internal static string BackGroups(int count) {
        var source = new StringBuilder("flowchart TD\n");
        for (int group = 0; group < 3; group++) {
            source.Append(CultureInfo.InvariantCulture, $"subgraph g{group}\n");
            for (int i = group * (count / 3); i < (group < 2 ? (group + 1) * (count / 3) : count); i++)
                source.Append(CultureInfo.InvariantCulture, $"a{i}\n");
        }
        source.Append("end\nend\nend\n");
        for (int i = 0; i < count - 1; i++)
            source.Append(CultureInfo.InvariantCulture, $"a{i} --> a{i + 1}\n");
        for (int i = 2; i < count; i++)
            source.Append(CultureInfo.InvariantCulture, $"a{i} --> a0\n");
        return source.ToString();
    }

    /// <summary>
    /// Drawings that took 9 to 13 million steps, the second with plain links, before a search looked back from its goals: a link shut in
    /// was looked for all over the grid. Every link finds a way.
    /// </summary>
    [Theory]
    [InlineData(40, 80, 87, 278)]
    [InlineData(48, 80, 103, 332)]
    [InlineData(56, 120, 119, 384)]
    public void LinksShutInAtFirst_AreGivenUpEarly(int count, int width, int columns, int rows) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(BackGroups(count));
        TextScene? scene = OrNull.ArrangeText(document, new TextLayoutOptions { Width = width });
        Assert.NotNull(scene);
        Assert.Equal((columns, rows), (scene.Width, scene.Height));
        Assert.InRange(Router.Spent, 1, Router.StrictRenderSteps);
        Assert.DoesNotContain(document.Diagnostics.ToArray(), static diagnostic => diagnostic.Code == DiagnosticCode.StraightRoutes);
    }

    /// <summary>
    /// Looking back from the goals changes no answer: a search that does it from its first step on finds a way where one that never does
    /// finds one, and the same way. The grids are random boxes, walls and routes.
    /// </summary>
    [Fact]
    public void LookBack_ChangesNoAnswer() {
        var random = new Random(3);
        int found = 0, shut = 0;
        try {
            for (int round = 0; round < 400; round++) {
                int seed = random.Next();
                (bool Found, List<int> Cells) never = Route(seed, int.MaxValue), always = Route(seed, 1);
                Assert.Equal(never.Found, always.Found);
                Assert.Equal(never.Cells, always.Cells);
                (found, shut) = never.Found ? (found + 1, shut) : (found, shut + 1);
            }
        }
        finally {
            Router.t_firstLook = 0;
        }
        Assert.InRange(found, 50, 350);
        Assert.InRange(shut, 50, 350);

        static (bool, List<int>) Route(int seed, int firstLook) {
            const int width = 90, height = 60;
            Router.t_firstLook = firstLook;
            var random = new Random(seed);
            var router = new Router(width, height, 4);
            var cells = new List<int>();
            try {
                for (int i = random.Next(700); i > 0; i--)
                    router.Wall(random.Next(width - 8), random.Next(height - 5), random.Next(1, 8), random.Next(1, 5));
                for (int edge = 2; edge < 8; edge++) {
                    if (router.TryRoute(edge, Ends(random), Ends(random), cells))
                        router.Use(cells, 0, cells.Count);
                    cells.Clear();
                }
                return (router.TryRoute(1, Ends(random), Ends(random), cells, widen: true), cells);
            }
            finally {
                router.Release();
            }
        }

        static int[] Ends(Random random) =>
            [.. Enumerable.Range(0, random.Next(1, 14)).Select(_ => (((random.Next(60) * 90) + random.Next(90)) * 4) + random.Next(4))];
    }

    /// <summary>A goal in a closed room is given up after a few steps, on however large a grid, and not looked for in a wider window.</summary>
    [Fact]
    public void GoalShutIn_IsGivenUpEarly() {
        // First, for a router takes its budget from what the render has left.
        Router.StartRender();
        var router = new Router(400, 400, 50);
        try {
            router.Wall(300, 300, 21, 1);
            router.Wall(300, 320, 21, 1);
            router.Wall(300, 300, 1, 21);
            router.Wall(320, 300, 1, 21);
            Assert.False(router.TryRoute(1, [(200 * 400 + 200) * 4 + 1], [(310 * 400 + 310) * 4 + 1], [], widen: true));
        }
        finally {
            router.Release();
            Router.EndRender();
        }
        Assert.InRange(Router.Spent, 1, 3_000);
    }

    /// <summary>
    /// A graph whose links have hardly any room leaves its searches early: each link has its share of the steps, and the layout with
    /// plain links searches only while that finds ways. It took all 13 million steps, and routed no more links.
    /// </summary>
    [Theory]
    [InlineData(81, 81)]
    [InlineData(70, 70)]
    public void DenseLanes_LeaveStepsOver(int count, int links) {
        (TextScene? scene, long steps) = Steps(Lanes(count, links), 80);
        Assert.NotNull(scene);
        Assert.InRange(steps, 1, 7_000_000);
    }

    /// <summary>
    /// Boxes in six lanes, each linked to the next and the tenth after it. The layout with plain links gets the steps that a whole layout
    /// of the graph takes: 231 boxes had all 451 links plain with the few steps left before. And the width asked for leaves some for a
    /// wider drawing: 108 boxes have every link routed in 170 columns, where 160 have room for all but a few.
    /// </summary>
    [Theory]
    [InlineData(231, 200, 307)]
    [InlineData(108, 0, 170)]
    public void LinksOverTenBoxes_MostlyFindAWay(int count, int mostPlain, int columns) {
        var source = new StringBuilder(Lanes(count, 1, "[a]"));
        for (int i = 0; i + 10 < count; i++)
            source.Append(CultureInfo.InvariantCulture, $"a{i} --> a{i + 10}\n");
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source.ToString());
        TextScene? scene = OrNull.ArrangeText(document, new TextLayoutOptions { Width = 160 });
        Assert.NotNull(scene);
        Assert.InRange(scene.Width, 1, columns);
        string? warning = document.Diagnostics.ToArray().Where(static diagnostic => diagnostic.Code == DiagnosticCode.StraightRoutes).Select(static diagnostic => diagnostic.Message).SingleOrDefault();
        Assert.InRange(warning is null ? 0 : int.Parse(warning.AsSpan(0, warning.IndexOf(' ', StringComparison.Ordinal)), CultureInfo.InvariantCulture), 0, mostPlain);
    }

    /// <summary>
    /// Drawings that took 6 to 12 million steps while every link was searched: most now run on the tracks kept for them, with no search, and
    /// at 50 columns the last is drawn with its last links straight.
    /// </summary>
    [Theory]
    [InlineData("many-steps-agentflow.txt", 38, 181, 209, 2_000_000)]
    [InlineData("many-steps-agentflow.txt", 50, 181, 209, 2_000_000)]
    [InlineData("many-steps-flowchart-groups.txt", 80, 80, 512, 4_000_000)]
    // Wider than asked, with its words whole: it fitted 120 columns only by the last resort, words broken in the middle.
    [InlineData("many-steps-flowchart.txt", 120, 157, 366, 3_000_000)]
    [InlineData("many-steps-state.txt", 50, 140, 298, Router.RenderSteps)]
    [InlineData("many-steps-state.txt", 160, 140, 298, 4_000_000)]
    public void DrawingOnItsTracks_TakesFewerSteps(string file, int width, int columns, int rows, long most) {
        (TextScene? scene, long steps) = Steps(Fixture(file), width);
        Assert.NotNull(scene);
        Assert.Equal((columns, rows), (scene.Width, scene.Height));
        Assert.InRange(steps, 1, most);
    }

    /// <summary>
    /// 120 boxes in three nested subgraphs with their links back take more steps than there are. The graph is laid out once more, with
    /// the steps held back for that, where a link without a way takes a plain route, and a warning tells how many did.
    /// </summary>
    [Fact]
    public void DrawingPastTheSteps_IsDrawnWithPlainLinks() {
        string source = BackGroups(120);
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        TextScene? scene = OrNull.ArrangeText(document);
        Assert.NotNull(scene);
        Assert.False(document.HasErrors);
        Assert.InRange(Router.Spent, Router.RenderSteps * 2 / 3, Router.RenderSteps);
        Diagnostic warning = Assert.Single(document.Diagnostics.ToArray(), diagnostic => diagnostic.Code == DiagnosticCode.StraightRoutes);
        Assert.Contains("13,000,000 search steps", warning.Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// Six lanes with a box in turn, each linked to the next and to one further on. A link is shut in between boxes two cells apart, and
    /// every attempt that keeps them so fails at it after as many steps: the graph is laid out again with its boxes four apart, and no plan
    /// that failed is searched twice. Refused at 45 and 67 boxes before.
    /// </summary>
    [Theory]
    [InlineData(45, true, 600_000)]
    [InlineData(67, false, 3_000_000)]
    public void LinkShutInBetweenLanes_IsDrawnWithTheBoxesApart(int count, bool skip, long most) {
        var source = new StringBuilder("swimlane-beta TB\n");
        for (int lane = 0; lane < 6; lane++) {
            source.Append(CultureInfo.InvariantCulture, $"subgraph L{lane}\n");
            for (int i = lane; i < count; i += 6)
                source.Append(CultureInfo.InvariantCulture, $"a{i}[a]\n");
            source.Append("end\n");
        }
        for (int i = 1; i < count; i++)
            source.Append(CultureInfo.InvariantCulture, $"a{i - 1}-->a{i}\n");
        for (int i = 0; i < (skip ? count - 10 : count / 2); i++)
            source.Append(CultureInfo.InvariantCulture, $"a{i}-->a{(skip ? i + 10 : count - 1 - i)}\n");
        (TextScene? scene, long steps) = Steps(source.ToString(), 160);
        Assert.NotNull(scene);
        Assert.InRange(scene.Width, 1, 160);
        Assert.InRange(steps, GraphLayout.KeptFrom, most);
    }

    /// <summary>Seven labelled links between each pair of 24 classes: refused past the steps before links ran on tracks of their own.</summary>
    [Fact]
    public void ManyParallelLinks_AreDrawnOnTheirTracks() {
        (TextScene? scene, long steps) = Steps(Fixture("too-many-steps-class.txt"), 80);
        Assert.NotNull(scene);
        Assert.InRange(steps, 1, 2_000_000);
    }

    /// <summary>A strict profile has fewer steps: where they run out, links take a plain route, which a wider budget finds a way for.</summary>
    [Fact]
    public void StrictProfile_DrawsPlainLinksPastItsOwnSteps() {
        string source = BackGroups(72);
        var options = new PixelLayoutOptions { Mode = LayoutMode.Cells, CellColumns = 120 };
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        // Strict's steps without its two seconds, which a loaded machine may take.
        Assert.NotNull(MermaidDiagram.Arrange(document, options with { Security = SecurityProfile.Strict with { Deadline = TimeSpan.FromMinutes(5) } }));
        Assert.InRange(Router.Spent, Router.StrictRenderSteps * 2 / 3, Router.StrictRenderSteps);
        Diagnostic warning = Assert.Single(document.Diagnostics.ToArray(), diagnostic => diagnostic.Code == DiagnosticCode.StraightRoutes);
        Assert.Contains("4,000,000 search steps", warning.Message, StringComparison.Ordinal);

        foreach (PixelLayoutOptions wider in (PixelLayoutOptions[])[options, options with { Security = SecurityProfile.Standard }]) {
            document = context.ParseReused(source);
            Assert.NotNull(MermaidDiagram.Arrange(document, wider));
            Assert.InRange(Router.Spent, Router.StrictRenderSteps + 1, Router.RenderSteps);
            Assert.DoesNotContain(document.Diagnostics.ToArray(), diagnostic => diagnostic.Code == DiagnosticCode.StraightRoutes);
        }
    }

    /// <summary>However a graph grows, no render takes more steps than its limit, the last layout with plain links counted.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void GrowingGraphs_NeverTakeMoreThanTheLimit(bool strict) {
        long most = strict ? Router.StrictRenderSteps : Router.RenderSteps, largest = 0;
        PixelLayoutOptions options = new() { Mode = LayoutMode.Cells, CellColumns = 120 };
        if (strict)
            options = options with { Security = SecurityProfile.Strict with { Deadline = TimeSpan.FromMinutes(5) } };
        using var context = new MermaidParserContext();
        foreach (int count in (int[])[12, 48, 80, 160]) {
            foreach (string source in (string[])[BackGroups(count), Lanes(count, 1), Lanes(count, 8), Lanes(Math.Min(count, 80), count)]) {
                MermaidDocument document = context.ParseReused(source);
                // Refused for its size alone, which strict has less of.
                if (OrNull.Arrange(document, options) is null)
                    Assert.Contains(" over the ", Assert.Single(document.Diagnostics.ToArray(), static diagnostic => diagnostic.Severity == DiagnosticSeverity.Error).Message, StringComparison.Ordinal);
                Assert.InRange(Router.Spent, 0, most);
                largest = Math.Max(largest, Router.Spent);
            }
        }
        // Some come to where the last layout takes what was held back for it.
        Assert.True(largest > most * 2 / 3, $"{largest}");
    }

    /// <summary>Boxes in six lanes in turn, each linked to the next ones.</summary>
    private static string Lanes(int count, int links, string label = "") {
        var source = new StringBuilder("swimlane-beta TB\n");
        for (int lane = 0; lane < 6; lane++) {
            source.Append(CultureInfo.InvariantCulture, $"subgraph L{lane}\n");
            for (int i = lane; i < count; i += 6)
                source.Append(CultureInfo.InvariantCulture, $"a{i}{label}\n");
            source.Append("end\n");
        }
        for (int i = 0; i < count; i++) {
            for (int to = i + 1; to <= Math.Min(i + links, count - 1); to++)
                source.Append(CultureInfo.InvariantCulture, $"a{i} --> a{to}\n");
        }
        return source.ToString();
    }

    /// <summary>
    /// A placement routed once in a render is not routed again (<see cref="GraphLayout.t_routed"/>), and that changes nothing: every
    /// attempt whose links have other ports, tracks or label places is another placement, though its boxes stand where they stood. In the
    /// first two, the attempts differ in nothing else.
    /// </summary>
    [Theory]
    [InlineData("flowchart LR\nsubgraph g0\nn1[wwwwwwww]\nn0 --> n0\nn0 --> n0\nn0 -->|lab lab lab | n1\nsubgraph h0\nn2\nend\nend\nsubgraph g1\nend\nsubgraph g2[Title Title Title Title Title Title ]\nsubgraph h2\nend\nend\n", 40)]
    [InlineData("flowchart BT\nsubgraph g0[Title Title Title Title Title Title Title Title Title ]\nn0[w]\nn1[wwww]\nn1 --> n4\nn0 --> n5\nn3 --> n3\nn4 --> n2\nn5 --> n3\nn3 --> n3\nsubgraph h0\nend\nend\nsubgraph g1\nn7\nn10 --> n9\nn11 --> n9\nsubgraph h1\nend\nend\nsubgraph g2\ndirection LR\nn13[wwwwwwwwwww]\nn17\nn20 --> n19\nn13 --> n14\nn20 --> n19\nn17 --> n18\nn14 --> n16\nn14 --> n16\nn20 --> n13\nn16 --> n13\nn19 --> n19\nsubgraph h2\nn21\nend\nend\nn1 --> n9\n", 160)]
    [InlineData("flowchart TB\nsubgraph A[A title of several words]\na --> b\na -->|one| c\nb -->|two| c\nend\nsubgraph B[Another title of several words]\nd --> e\nend\na -->|across| e\nc --> d\n", 40)]
    public void PlacementRoutedBefore_DrawsAsRoutedAgain(string source, int width) {
        try {
            GraphLayout.t_keptFrom = long.MaxValue;
            TextScene? routed = Steps(source, width).Scene;
            GraphLayout.t_keptFrom = 0;
            GraphLayout.t_reused = 0;
            TextScene? kept = Steps(source, width).Scene;
            Assert.True(GraphLayout.t_reused > 0);
            Assert.NotNull(routed);
            Assert.Equal(routed.ToText(), kept!.ToText());
        }
        finally {
            GraphLayout.t_keptFrom = null;
        }
    }

    private static string Fixture(string name) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", name));

    /// <summary>An embedded diagram counts with the render it is in.</summary>
    [Fact]
    public void RenderInARender_CountsWithIt() {
        // A link across a frame is searched; one between neighbouring ranks is not.
        const string source = "flowchart LR\nsubgraph S\nB\nend\nA --> B\n";
        Steps(source, 80);
        long one = Router.Spent;
        Assert.True(one > 0);
        Router.StartRender();
        try {
            using var context = new MermaidParserContext();
            OrNull.ArrangeText(context.ParseReused(source));
            OrNull.ArrangeText(context.ParseReused(source));
            Assert.Equal(2 * one, Router.Spent);
        }
        finally {
            Router.EndRender();
        }
    }

    private static (TextScene? Scene, long Steps) Steps(string source, int width) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.False(document.HasErrors, source);
        TextScene? scene = OrNull.ArrangeText(document, new TextLayoutOptions { Width = width });
        Assert.InRange(Router.Spent, 0, Router.RenderSteps);
        return (scene, Router.Spent);
    }
}
