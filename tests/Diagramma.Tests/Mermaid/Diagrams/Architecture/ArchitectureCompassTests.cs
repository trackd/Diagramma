using System.Numerics;

namespace Diagramma.Tests.Mermaid.Diagrams.Architecture;

/// <summary>
/// Mermaid 13's compass layout (core layout/compass): every end meets its side's middle, so edges into one side merge into one
/// trunk; services aligned across groups share their column; the routes are compass.ts's own cases. The crossings are Mermaid
/// 13's, counted on its rendering of the same sources (docs/syntax/architecture.md, grammar/architecture).
/// </summary>
public sealed class ArchitectureCompassTests {
    private const string FanIn = "architecture\nservice src1(server)[Source 1]\nservice src2(server)[Source 2]\nservice src3(server)[Source 3]\nservice proc(server)[Processor]\nsrc1:B --> T:proc\nsrc2:B --> T:proc\nsrc3:B --> T:proc";

    private const string Groups = """
        architecture
        group sources(cloud)[Sources]
        service src_a(server)[Source A] in sources
        service src_b(server)[Source B] in sources
        service src_c(server)[Source C] in sources
        group storage(database)[Storage]
        service db_one(database)[DB One] in storage
        service db_two(database)[DB Two] in storage
        service db_three(database)[DB Three] in storage
        group output(disk)[Output]
        service brief(disk)[Brief] in output
        service analyst(server)[Analyst] in output
        service delivery(cloud)[Delivery] in output
        src_a:B --> T:db_one
        src_b:B --> T:db_two
        src_c:B --> T:db_three
        db_two:B --> T:brief
        brief:R --> L:analyst
        analyst:R --> L:delivery
        align row src_a src_b src_c
        align row db_one db_two db_three
        align row brief analyst delivery
        align column src_a db_one
        align column src_b db_two brief
        align column src_c db_three
        """;

    private const string Nested = """
        architecture-beta
        group cloud(cloud)[Cloud]
        group api(server)[API] in cloud
        service db(database)[Database] in api
        service disk1(disk)[Storage] in api
        service web "WWW"[Web] in cloud
        junction hub in cloud
        db:L -- R:disk1
        disk1:T --> B:hub
        hub:R <-[reads]-> L:web
        web{group}:B -- T:db{group}
        align row db disk1
        """;

    public static TheoryData<bool> Themes => new() { false, true };

    [Theory]
    [MemberData(nameof(Themes))]
    public void FanIn_EndsAtTheSidesMiddleOnOneTrunk(bool modern) {
        (PixelScene _, Vector2[][]? routes) = Render(FanIn, modern);
        Assert.Equal(3, routes.Length);
        Vector2 end = routes[0][^1];
        Assert.All(routes, route => Assert.Equal(end, route[^1]));
        // Source 2 is right above the processor: its line is straight into the side's middle.
        Assert.Single(routes, route => route.Length == 2 && MathF.Abs(route[0].X - end.X) < 0.01f);
        // Mermaid turns each midway between the rows: one level run, one upright trunk into the processor.
        Assert.All(routes.Where(route => route.Length > 2), route => Assert.Equal(route[1].Y, route[2].Y, 0.01f));
        Assert.Single(routes.Select(route => route.Length > 2 ? route[1].Y : float.NaN).Where(float.IsFinite).Distinct());
        Assert.Equal(0, Crossings(routes));
    }

    [Theory]
    [MemberData(nameof(Themes))]
    public void AlignedAcrossGroups_SharesTheColumn(bool modern) {
        (PixelScene? scene, Vector2[][]? routes) = Render(Groups, modern);
        (Vector2 twoMin, Vector2 twoMax) = Bounds(scene, "db_two");
        (Vector2 briefMin, Vector2 briefMax) = Bounds(scene, "brief");
        Assert.Equal((twoMin.X + twoMax.X) / 2, (briefMin.X + briefMax.X) / 2, 0.5f);
        Assert.Equal(0, Crossings(routes));
        if (!modern)
            return;
        // db_two to brief is one upright line, as Mermaid draws it; the classic theme's larger group title stands in its way.
        Vector2[] down = routes[3];
        Assert.Equal(2, down.Length);
        Assert.Equal(down[0].X, down[1].X, 0.01f);
    }

    [Theory]
    [MemberData(nameof(Themes))]
    public void GroupToNestedGroup_GoesRoundTheOuterGroupNotThroughTheInner(bool modern) {
        (PixelScene? scene, Vector2[][]? routes) = Render(Nested, modern);
        (Vector2 min, Vector2 max) = Bounds(scene, "api");
        Vector2[] route = routes[3];
        // From the cloud's bottom to the API group's top: out past the cloud's side, as Mermaid's around() lane goes, and never
        // through the API group.
        for (int i = 1; i < route.Length; i++) {
            Vector2 a = route[i - 1], b = route[i];
            bool inside = MathF.Max(a.X, b.X) > min.X + 0.5f && MathF.Min(a.X, b.X) < max.X - 0.5f
                && MathF.Max(a.Y, b.Y) > min.Y + 0.5f && MathF.Min(a.Y, b.Y) < max.Y - 0.5f;
            Assert.False(inside, $"The run {a} to {b} goes through the API group.");
        }
        Assert.True(route.Max(point => point.X) > Bounds(scene, "cloud").Max.X);
    }

    private static (Vector2 Min, Vector2 Max) Bounds(PixelScene scene, string id) =>
        scene.PartBounds(scene.Parts.Select((part, index) => (part, index)).Single(item => item.part.Id == id).index);

    // Counted on whole pixels, as the eye sees them: a line in line within half a pixel crosses nothing.
    private static int Crossings(Vector2[][] exact) {
        Vector2[][] routes = [.. exact.Select(route => route.Select(point => new Vector2(MathF.Round(point.X), MathF.Round(point.Y))).ToArray())];
        int count = 0;
        for (int i = 0; i < routes.Length; i++) {
            for (int j = i + 1; j < routes.Length; j++) {
                for (int a = 1; a < routes[i].Length; a++) {
                    for (int b = 1; b < routes[j].Length; b++) {
                        if (Turn(routes[i][a - 1], routes[i][a], routes[j][b - 1]) * Turn(routes[i][a - 1], routes[i][a], routes[j][b]) < 0
                            && Turn(routes[j][b - 1], routes[j][b], routes[i][a - 1]) * Turn(routes[j][b - 1], routes[j][b], routes[i][a]) < 0) {
                            count++;
                        }
                    }
                }
            }
        }

        return count;

        static float Turn(Vector2 a, Vector2 b, Vector2 c) {
            return ((b.X - a.X) * (c.Y - a.Y)) - ((b.Y - a.Y) * (c.X - a.X));
        }
    }

    private static (PixelScene Scene, Vector2[][] Routes) Render(string source, bool modern) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        var options = new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic };
        Assert.True(ArchitectureLayout.Arrange(document, options, null, out PixelSceneBuilder? builder, out Vector2 size));
        PixelScene scene = builder.Build(size.X, size.Y);
        Vector2[][] routes = [.. scene.PartAreas.ToArray().Where(area => area.Line).OrderBy(area => area.Part).Select(area => area.Points!)];
        Assert.Empty(document.Diagnostics.ToArray());
        return (scene, routes);
    }

    /// <summary>Mermaid 13's canvas, one row for each rule of its grid (core layout/compass/grid.ts, compass.ts).</summary>
    [Theory]
    [InlineData("service a\nservice b\nservice c\nservice d", 440, 300)] // Unconnected parts wrap into rows.
    [InlineData("service f[h]\ngroup g(server)[G]", 380, 265)]
    [InlineData("group api(cloud)[API]", 240, 202)] // An empty group is an icon wide and half as tall.
    [InlineData("service a\nservice b\na:R -- L:b\na:T -- B:b", 300, 192)] // 4 px round a route.
    [InlineData("group f(cloud)[F]\ngroup b(cloud)[B]\nservice web in f\nservice app in f\nservice api in b\nservice auth in b\nservice db in b\nservice files in b\nweb:R --> L:api\napp:R --> L:api\napi:R --> L:auth\napi:B --> T:db\ndb:R -- L:files", 740, 422)] // In line with the middle of those that reach it.
    [InlineData("service a\nservice b\nservice c\na:R --> L:b\na:R --> L:c\nb:B --> T:c", 300, 300)] // Moved to where every link holds.
    [InlineData("service o\ngroup g(cloud)[G]\nservice a in g\nservice b in g\no:R --> L:a\no:B --> T:b", 520, 382)] // Two members one service reaches by two sides.
    public void Canvas_IsMermaids(string body, int width, int height) =>
        Assert.Equal((width, height), Assert.IsType<PixelScene>(MermaidDiagram.Arrange("architecture-beta\n" + body, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default })).GetSize());

    /// <summary>A line that comes down through a group's top has the title beside it (compass.ts <c>groupBox</c>).</summary>
    [Fact]
    public void Title_StandsBesideTheLineThroughItsPlace() {
        using var context = new MermaidParserContext();
        Assert.True(ArchitectureLayout.Arrange(context.ParseReused("architecture-beta\nservice o\nservice p\ngroup g(cloud)[Store]\nservice a[A] in g\nservice b in g\no:B --> T:a\no:R -- L:p\na:R -- L:b"), new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }, null, out PixelSceneBuilder? builder, out _));
        GeometryLabel title = Assert.Single(builder.Labels, static label => label.Value == "Store"), service = Assert.Single(builder.Labels, static label => label.Value == "A");
        // The line comes down over the middle of the service, and the title's icon, 30 px wide, stands before its text.
        Assert.True(title.Left - 34 > service.Left + (service.Width / 2), $"{title.Left} {service.Left}");
    }

    /// <summary>
    /// Five services on fixed sides of a hub, with a line in and lines out on one side: no two lines run along one another but from an
    /// end they share (compass.ts <c>blockers</c>), and none crosses another.
    /// </summary>
    [Theory]
    [MemberData(nameof(Themes))]
    public void Hub_LinesKeepOffEachOther(bool modern) {
        (PixelScene _, Vector2[][]? routes) = Render("architecture-beta\nservice hub(server)[Hub]\nservice a(database)[A]\nservice b(disk)[B]\nservice c(server)[C]\nservice d(cloud)[D]\nservice e(internet)[E]\n"
            + "a:R --> L:hub\nhub:R --> L:b\nc:B --> T:hub\nhub:B --> T:d\nhub:R --> L:e\ne:T --> R:hub", modern);
        Assert.Equal(6, routes.Length);
        for (int i = 0; i < routes.Length; i++) {
            for (int j = i + 1; j < routes.Length; j++)
                Assert.True(routes[i][0] == routes[j][0] || routes[i][^1] == routes[j][^1] || Along(routes[i], routes[j]) <= 12, $"Lines {i} and {j} run along one another.");
        }

        Assert.Equal(0, Crossings(routes));
        // The line in ends apart from the two out, whose trunk would else carry its arrowhead; the one to B stays straight.
        Assert.NotEqual(routes[5][^1], routes[1][0]);
        Assert.Equal(2, routes[1].Length);
    }

    /// <summary>A second line between the same two sides runs beside the first (route.ts <c>slid</c>, <c>foldJog</c>), as Mermaid draws it: 12 px off.</summary>
    [Fact]
    public void TwoLinesBetweenTheSameSides_RunSideBySide() {
        (PixelScene _, Vector2[][]? routes) = Render("architecture-beta\nservice a(server)[A]\nservice b(server)[B]\na:R --> L:b\na:R --> L:b", true);
        Assert.All(routes, static route => Assert.Equal(2, route.Length));
        Assert.Equal(12, MathF.Abs(routes[0][0].Y - routes[1][0].Y), 0.01f);
    }

    /// <summary>A straight line that would cross the title of a narrow group moves aside along both services and stays straight.</summary>
    [Fact]
    public void StraightLine_MovesAsideForATitle() {
        (PixelScene _, Vector2[][]? routes) = Render("architecture-beta\ngroup g(cloud)[Zone 1]\nservice a(server)[A] in g\nservice b(server)[B]\na:T -- B:b", true);
        Vector2[] route = Assert.Single(routes);
        Assert.Equal(2, route.Length);
        Assert.Equal(route[0].X, route[1].X, 0.01f);
    }

    private static float Along(Vector2[] a, Vector2[] b) {
        float longest = 0;
        for (int i = 1; i < a.Length; i++) {
            for (int j = 1; j < b.Length; j++) {
                Vector2 low = Vector2.Max(Vector2.Min(a[i - 1], a[i]), Vector2.Min(b[j - 1], b[j])), high = Vector2.Min(Vector2.Max(a[i - 1], a[i]), Vector2.Max(b[j - 1], b[j]));
                Vector2 shared = high - low;
                if (MathF.Min(shared.X, shared.Y) > -0.5f)
                    longest = MathF.Max(longest, MathF.Max(shared.X, shared.Y));
            }
        }

        return longest;
    }
}
