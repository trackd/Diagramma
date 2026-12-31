using System.Text;
using Diagramma.Imaging;

namespace Diagramma.Tests.Mermaid.Diagrams.Flowchart;

/// <summary>
/// A swimlane's routes have a budget of steps, by the drawing's size and never by a clock. Past it the drawing stays whole, on
/// plain routes, and one warning says how many links that is; a profile with a deadline has a quarter of it.
/// </summary>
public sealed class SwimlaneBudgetTests {
    // Links between pseudo-random steps of six lanes.
    private static string Source(int steps, int links) {
        var source = new StringBuilder("swimlane-beta TB\n");
        for (int lane = 0; lane < 6; lane++) {
            source.Append("subgraph L").Append(lane).Append('\n');
            for (int i = lane; i < steps; i += 6)
                source.Append('s').Append(i).Append("[Step ").Append(i).Append("]\n");
            source.Append("end\n");
        }
        uint state = 7;
        for (int e = 0; e < links; e++) {
            uint from = Next() % (uint)steps, to = Next() % (uint)steps;
            source.Append('s').Append(from).Append(" --> s").Append(to == from ? (to + 1) % (uint)steps : to).Append('\n');
        }
        return source.ToString();

        uint Next() {
            return (state = (state * 1664525) + 1013904223) >> 8;
        }
    }

    private static (PixelScene Scene, Diagnostic[] Diagnostics) Arrange(string source, SecurityProfile? security) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default, Security = security }));
        return (scene, document.Diagnostics.ToArray());
    }

    private static string Svg(PixelScene scene) => SvgEncoder.EncodeToString(scene, new RasterOptions());

    private static readonly SecurityProfile s_strict = SecurityProfile.Standard with { Deadline = TimeSpan.FromMinutes(5) };

    [Theory]
    [InlineData(48, 300)]
    [InlineData(90, 300)]
    public void ProfileWithADeadline_HasFewerSteps(int steps, int links) {
        string source = Source(steps, links);
        (PixelScene scene, Diagnostic[] none) = Arrange(source, null);
        long allowance = LaneWork.Allowance(steps + 6, links);
        Assert.InRange(LaneWork.Spent, allowance * 4 / 13, allowance);
        Assert.Empty(none);
        (PixelScene strict, Diagnostic[] said) = Arrange(source, s_strict);
        Diagnostic only = Assert.Single(said);
        Assert.Equal((DiagnosticCode.StraightRoutes, DiagnosticSeverity.Warning), (only.Code, only.Severity));
        Assert.Equal(scene.Parts.Select(static part => part.Id), strict.Parts.Select(static part => part.Id));
        // The search is what most steps go to before the tidying begins, so all of these links still have a searched route.
        Assert.Contains($"The routes of {links} links", only.Message, StringComparison.Ordinal);
        // The next drawing on the thread has the whole budget again.
        Assert.Equal(Svg(scene), Svg(Arrange(source, null).Scene));
    }

    [Fact]
    public void DrawingWithinTheSmallerBudget_IsTheSameUnderEveryProfile() {
        string source = Source(48, 90);
        (PixelScene scene, Diagnostic[] none) = Arrange(source, null);
        (PixelScene strict, Diagnostic[] nothing) = Arrange(source, s_strict);
        Assert.Empty(none);
        Assert.Empty(nothing);
        Assert.Equal(Svg(scene), Svg(strict));
    }

    /// <summary>Far past the budget every link is still drawn, and the drawing is the same each time.</summary>
    [Fact]
    public void DrawingPastTheBudget_SaysHowManyLinksAreOnPlainRoutes() {
        const int Links = 700;
        string source = Source(150, Links);
        (PixelScene scene, Diagnostic[] said) = Arrange(source, s_strict);
        Diagnostic only = Assert.Single(said);
        Assert.Equal(DiagnosticCode.StraightRoutes, only.Code);
        Assert.InRange(int.Parse(only.Message.Split(' ')[0], System.Globalization.CultureInfo.InvariantCulture), 1, Links);
        Assert.Equal(Links, scene.Parts.Count(static part => part.Kind == ScenePartKind.Edge));
        Assert.Equal(Svg(scene), Svg(Arrange(source, s_strict).Scene));
    }

    /// <summary>Labels are placed after the routes: they too keep to the budget, and a drawing is never refused for them.</summary>
    [Theory]
    [InlineData(660, false)]
    [InlineData(660, true)]
    [InlineData(1500, false)]
    public void ManyLabels_AreOnTheirLinks_WithinTheBudget(int steps, bool strict) {
        var source = new StringBuilder("swimlane-beta TB\n");
        for (int lane = 0; lane < 6; lane++) {
            source.Append("subgraph L").Append(lane).Append('\n');
            for (int i = lane; i < steps; i += 6)
                source.Append('a').Append(i).Append("[a]\n");
            source.Append("end\n");
        }
        for (int i = 1; i < steps; i++)
            source.Append('a').Append(i - 1).Append("-->|x|a").Append(i).Append('\n');
        for (int i = 2; i < steps; i++)
            source.Append('a').Append(i).Append("-->|x|a0\n");
        int links = (2 * steps) - 3;
        (PixelScene scene, Diagnostic[] said) = Arrange(source.ToString(), strict ? s_strict : null);
        // The picture is also too large for a PNG, which another warning says.
        Assert.Single(said, static one => one.Code == DiagnosticCode.StraightRoutes);
        Assert.DoesNotContain(said, static one => one.Severity == DiagnosticSeverity.Error);
        long allowance = LaneWork.Allowance(steps + 6, links) * (strict ? 4 : 13) / 13;
        // Placing them took several times the allowance; what is left to do is bounded by the size.
        Assert.InRange(LaneWork.Spent, allowance, 2 * allowance);
        Assert.Equal(links, scene.Parts.Count(static part => part.Kind == ScenePartKind.Edge));
        int labels = 0;
        foreach (SceneArea area in scene.PartAreas)
            labels += !area.Line && scene.Parts[area.Part].Kind == ScenePartKind.Edge ? 1 : 0;
        Assert.Equal(links, labels);
    }

    /// <summary>
    /// One link after another through 15 lanes leaves dozens of runs beside each other outside their boxes. Every exchange of two
    /// was tried by counting all of them anew: steps grew twelvefold with twice the frames, and 500 frames had too few.
    /// </summary>
    [Fact]
    public void ManyRunsBesideEachOther_TakeAFractionOfTheBudget() {
        const int Frames = 500;
        ReadOnlySpan<string> kinds = ["cmd", "evt", "rmo", "ui"];
        var source = new StringBuilder("%%{init: {\"layout\": \"swimlane\"}}%%\neventmodeling\n");
        uint state = 1;
        for (int i = 1; i <= Frames; i++)
            source.Append("tf ").Append(i).Append(' ').Append(kinds[(i - 1) % 4]).Append(" S").Append((((state = (state * 1664525) + 1013904223) >> 8) & 0xFFFF) % 5).Append(".B").Append(i).Append('\n');
        (_, Diagnostic[] said) = Arrange(source.ToString(), null);
        Assert.DoesNotContain(said, static one => one.Code == DiagnosticCode.StraightRoutes);
        Assert.InRange(LaneWork.Spent, 1, LaneWork.Allowance(Frames + 15, Frames - 1) / 2);
    }

    /// <summary>A layout stops when what is certain to come is more than is left. So one that is drawn took at least all that was foreseen.</summary>
    [Fact]
    public void ForeseenSteps_AreAllTaken() {
        List<string> sources = ["swimlane-beta TB\na --> b\n", "swimlane-beta LR\nsubgraph L\na --> a\na --> b\nend\nb --> c\na --> c\n",
            "swimlane-beta TB\n" + string.Concat(Enumerable.Range(1, 60).Select(static i => $"n0 --> n{i}\n")), "swimlane-beta TB\n" + string.Concat(Enumerable.Range(1, 60).Select(static i => $"n{i} -->|x| n0\n")),
            "swimlane-beta TB\n" + string.Concat(Enumerable.Range(0, 60).Select(static i => $"n{i} --> n{i + 1}\n")), "swimlane-beta RL\n" + string.Concat(Enumerable.Range(0, 60).Select(static i => $"a --> b\n"))];
        foreach (int steps in (int[])[6, 12, 30, 48])
            sources.AddRange([Source(steps, steps / 2), Source(steps, steps * 3), Source(steps, steps * 3).Replace("-beta TB", "-beta LR", StringComparison.Ordinal)]);
        long most = 0;
        foreach (string source in sources) {
            Arrange(source, null);
            Assert.InRange(LaneWork.Foreseen, 1, LaneWork.Spent);
            most = Math.Max(most, 100 * LaneWork.Foreseen / LaneWork.Spent);
        }
        Assert.InRange(most, 20, 100);
    }

    /// <summary>A table a large drawing made room for served the next ones whole: they took fewer steps, and one near the end of its budget came out otherwise.</summary>
    [Fact]
    public void Steps_AreThoseOfTheDrawingAlone() {
        string source = Source(30, 60);
        long alone = 0, after = 0;
        // On a thread of its own: the tests before this one left theirs as they liked.
        var thread = new Thread(() => {
            alone = Steps();
            Arrange(Source(90, 100), null);
            after = Steps();
        });
        thread.Start();
        thread.Join();
        Assert.True(alone > 0);
        Assert.Equal(alone, after);

        long Steps() {
            Arrange(source, null);
            return LaneWork.Spent;
        }
    }

    // Outside a render nothing is armed, whatever the last one spent: a sum with "no limit" would turn negative.
    [Fact]
    public void TheReserve_HasNoEndWhereNothingIsArmed() {
        (long Left, bool Armed, long Allowance, long Beyond, int Plain, int Links) saved = LaneWork.Begin(true);
        LaneWork.Allow(10, 10);
        LaneWork.Spend(1_000);
        long armed = LaneWork.ReserveEnd;
        LaneWork.GiveBack(0);
        (long Left, bool Armed, long Allowance, long Beyond, int Plain, int Links) inner = LaneWork.Begin(true);
        LaneWork.Allow(10, 10);
        LaneWork.End(inner);
        bool affords = LaneWork.Affords(LaneWork.Granted(10, 10) - 1);
        LaneWork.End(saved);
        Assert.Equal(1_000 + (LaneWork.Granted(10, 10) / 4), armed);
        Assert.True(affords, "A diagram in a label takes what its host was given back.");
        Assert.True(LaneWork.Spent > 0);
        Assert.Equal(long.MaxValue, LaneWork.ReserveEnd);
    }

    /// <summary>What the hops of a drawing take is known before the first is looked for: one that has not that much left stops there.</summary>
    [Fact]
    public void HopsPastTheBudget_AreNotLookedFor() {
        List<List<System.Numerics.Vector2>> routes = [];
        for (int i = 0; i < 40; i++) {
            routes.Add([new(0, 10 * i), new(400, 10 * i)]);
            routes.Add([new((10 * i) + 5, -5), new((10 * i) + 5, 400 - i), new((10 * i) + 25, 400 - i)]);
        }
        (long Left, bool Armed, long Allowance, long Beyond, int Plain, int Links) saved = LaneWork.Begin(true);
        LaneWork.Allow(10, 10);
        LineHops.Find(routes, indexedFrom: 0);
        long steps = LaneWork.Spent;
        LaneWork.End(saved);
        saved = LaneWork.Begin(true);
        LaneWork.Allow(10, 10);
        LaneWork.Spend(LaneWork.Budget - steps);
        LineHops.Find(routes, indexedFrom: 0);
        (long, long) enough = (LaneWork.Spent, LaneWork.Foreseen);
        LaneWork.End(saved);
        saved = LaneWork.Begin(true);
        LaneWork.Allow(10, 10);
        LaneWork.Spend(LaneWork.Budget - steps + 1);
        Exception? stopped = Record.Exception(() => LineHops.Find(routes, indexedFrom: 0));
        LaneWork.End(saved);
        Assert.Equal((LaneWork.Budget, LaneWork.Budget), enough);
        Assert.IsType<LaneWork.Exhausted>(stopped);
        Assert.Equal(LaneWork.Budget - steps + 1, LaneWork.Spent);
    }

    /// <summary>A round that moves a link to another track is followed by one that looks at as many pairs: with a hub's links that is most of the work.</summary>
    [Fact]
    public void ASecondRoundOverTheTracks_IsForeseen() {
        var boxes = new LaneBox[20];
        for (int i = 0; i < boxes.Length; i++)
            boxes[i] = new() { X = 200 * (i % 5), Y = 150 * (i / 5), Width = 80, Height = 40 };
        var links = new LaneLink[1_200];
        var routes = new List<LanePoint>[links.Length];
        for (int i = 0; i < links.Length; i++)
            (links[i], routes[i]) = (new() { From = i % 20, To = ((i * 7) + 1) % 20 }, []);
        (long Left, bool Armed, long Allowance, long Beyond, int Plain, int Links) saved = LaneWork.Begin(true);
        LaneWork.Allow(boxes.Length, links.Length);
        new LaneRouter().Route(boxes, boxes.Length, links, links.Length, routes);
        LaneWork.End(saved);
        long share = 100 * LaneWork.Foreseen / LaneWork.Spent;
        Assert.InRange(share, 85, 100);
    }
}
