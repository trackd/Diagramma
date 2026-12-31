using System.Text;

namespace Diagramma.Tests.Mermaid.Diagrams.Gantt;

public sealed class GanttRecoveryTests {
    [Theory]
    [InlineData("a :a1, 1d\nclick a1 call f\nb :1d", 47)] // a callback without parentheses: at `call`
    [InlineData("a :a1, 1d\nclick a1 href \"never closed\nb :1d", 47)] // an unclosed link: at `href`
    [InlineData("a :a1, 1d\nclick a1 call f(never closed\nb :1d", 53)] // unclosed arguments: at `(`
    [InlineData("a :a1, 1d\nclick a1\nb :1d", 38)] // a click with no action: at `click`
    [InlineData("accDescr {\nnever closed\n", 28)] // a description never closed: at `accDescr {`
    public void Mermaid13_UnfinishedStatementErrorStartsWhereMermaidPoints(string body, int start) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("gantt\ndateFormat YYYY-MM-DD\n" + body);
        Assert.Equal(start, document.Diagnostics.ToArray().First(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error).Span.Start);
    }

    [Fact]
    public void SharedAndRepeatedDependencies_ResolveOnceWithoutFalseCycles() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("gantt\ntodayMarker off\nA: a, after b c c, 1d\nB: b, after d, 1d\nC: c, after d, 1d\nD: d, 2026-01-01, 2d");
        ScheduleContent content = Content(Arrange(document, true, new DateTime(2026, 1, 7)));
        Assert.Equal(new DateTime(2026, 1, 4), content.Items[0].Start);
        Assert.Equal(new DateTime(2026, 1, 3), content.Items[1].Start);
        Assert.Equal(content.Items[1].Start, content.Items[2].Start);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void UntilListParsing_RemainsAllocationFreeInAReusedContext() {
        const string source = "gantt\nA: a, 2026-01-01, until c b\nB: b, 2026-01-04, 1d\nC: c, 2026-01-03, 1d";
        using var context = new MermaidParserContext();
        for (int warmup = 0; warmup < 5; warmup++)
            Assert.False(context.ParseReused(source).HasErrors);
        Assert.Equal(0, Allocations.Measure(() => context.ParseReused(source)));
        Assert.Equal(new[] { "c", "b" }, References(context.ParseReused(source)).Select(reference => reference.Id.ToString()));
    }

    [Fact]
    public void EarlierCellFailure_DoesNotPoisonTheRetainedPixelRecovery() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("gantt\ntodayMarker off\nA: a, after missing, 1d");
        // The text, as Mermaid 13's, starts the task at midnight of now and warns of the unknown id.
        Assert.NotNull(MermaidDiagram.ArrangeText(document, new TextLayoutOptions { Now = new DateTime(2026, 1, 7) }));
        Assert.Equal(DiagnosticCode.GanttUnknownReference, Assert.Single(document.Diagnostics.ToArray()).Code);
        PixelScene scene = Arrange(document, true, new DateTime(2026, 1, 7));
        Assert.Equal(new DateTime(2026, 1, 7), Assert.Single(Content(scene).Items).Start);
        Assert.Single(document.Diagnostics.ToArray(), diagnostic => diagnostic.Code == DiagnosticCode.GanttUnknownReference);
    }

    [Fact]
    public void MissingAfter_UsesTheHostDateAndCanBeRearrangedWithoutRepeatingWarnings() {
        const string source = "gantt\ntodayMarker off\nA: a, after missing, 1d";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        foreach (int day in new[] { 7, 9 }) {
            PixelScene scene = Arrange(document, true, new DateTime(2026, 1, day, 14, 30, 0));
            ScheduleItem task = Assert.Single(Content(scene).Items);
            Assert.Equal(new DateTime(2026, 1, day), task.Start);
            Assert.Equal(new DateTime(2026, 1, day + 1), task.End);
            Diagnostic warning = Assert.Single(document.Diagnostics.ToArray());
            Assert.Equal(DiagnosticCode.GanttUnknownReference, warning.Code);
            Assert.Equal(DiagnosticSeverity.Warning, warning.Severity);
            Assert.Equal("missing", document.Text(warning.Span).ToString());
        }
        Assert.Equal(source, document.SourceText);
        Assert.Equal("missing", Assert.Single(References(document)).Id.ToString());
    }

    [Fact]
    public void UnknownReferences_DoNotOverrideKnownAfterOrUntilDates() {
        const string source = "gantt\ntodayMarker off\nA: a, 2026-01-01, 1d\nB: b, after missing a, until unknown c\nC: c, 2026-01-05, 1d";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        ScheduleContent content = Content(Arrange(document, true, new DateTime(2030, 1, 1)));
        Assert.Equal(new DateTime(2026, 1, 2), content.Items[1].Start);
        Assert.Equal(new DateTime(2026, 1, 5), content.Items[1].End);
        Assert.Equal(new[] { "missing", "unknown" }, document.Diagnostics.ToArray().Select(diagnostic => document.Text(diagnostic.Span).ToString()));
        Assert.All(document.Diagnostics.ToArray(), diagnostic => Assert.Equal(DiagnosticCode.GanttUnknownReference, diagnostic.Code));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void UntilLists_ChooseTheEarliestKnownStartAndRetainEachReferenceSpan(bool crlf) {
        string source = "gantt\ntodayMarker off\nA: a, 2026-01-01, until c b\nB: b, 2026-01-04, 1d\nC: c, 2026-01-03, 1d";
        if (crlf)
            source = source.Replace("\n", "\r\n", StringComparison.Ordinal);
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        ScheduleContent content = Content(Arrange(document, true, new DateTime(2026, 1, 7)));
        Assert.Equal(new DateTime(2026, 1, 3), content.Items[0].End);
        GanttReference[] references = References(document);
        Assert.Equal(new[] { "c", "b" }, references.Select(reference => reference.Id.ToString()));
        Assert.All(references, reference => Assert.True(reference.IsUntil));
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData("A: a, after a, 1d", "a")]
    [InlineData("A: a, after b, 1d\nB: b, after a, 1d", "a")]
    [InlineData("A: a, 2026-01-01, until b\nB: b, after a, 1d", "a")]
    public void DependencyCycles_IdentifyTheClosingReferenceAndDoNotInventDates(string tasks, string reference) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("gantt\ntodayMarker off\n" + tasks);
        Assert.False(document.HasErrors);
        for (int retry = 0; retry < 2; retry++) {
            Assert.Null(OrNull.Arrange(document));
            Diagnostic error = Assert.Single(document.Diagnostics.ToArray());
            Assert.Equal(DiagnosticCode.GanttDependencyCycle, error.Code);
            Assert.Equal(DiagnosticSeverity.Error, error.Severity);
            Assert.Equal(reference, document.Text(error.Span).ToString());
        }
    }

    [Fact]
    public void UntilReferences_OnlyNeedStartsAndDoNotCreateAFalseEndCycle() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("gantt\ntodayMarker off\nA: a, 2026-01-01, until b\nB: b, 2026-01-01, until a");
        ScheduleContent content = Content(Arrange(document, true, new DateTime(2026, 1, 7)));
        Assert.Equal(2, content.Items.Count);
        Assert.All(content.Items, task => {
            Assert.Equal(new DateTime(2026, 1, 1), task.Start);
            Assert.Equal(task.Start, task.End);
        });
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void MilestoneCentering_DoesNotChangeDatesUsedByItsDependants() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("gantt\ntodayMarker off\nMarker: milestone, m, 2026-01-01, 2d\nAfter: a, after m, 1d\nUntil: u, 2025-12-31, until m");
        ScheduleContent content = Content(Arrange(document, true, new DateTime(2026, 1, 7)));
        Assert.Equal(new DateTime(2026, 1, 2), content.Items[0].Start);
        Assert.Equal(content.Items[0].Start, content.Items[0].End);
        Assert.Equal(new DateTime(2026, 1, 3), content.Items[1].Start);
        Assert.Equal(new DateTime(2026, 1, 1), content.Items[2].End);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void MissingUntil_EndingBeforeTheStart_IsDrawnWithNoWidthUntilALaterHostDate() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("gantt\ntodayMarker off\nA: a, 2026-01-10, until missing");
        var options = new PixelLayoutOptions { Now = new DateTime(2026, 1, 7) };
        for (int retry = 0; retry < 2; retry++) {
            PixelScene early = Assert.IsType<PixelScene>(OrNull.Arrange(document, options));
            ScheduleItem task = Assert.Single(Content(early).Items);
            Assert.Equal(task.Start, task.End);
        }
        Assert.Single(document.Diagnostics.ToArray(), diagnostic => diagnostic.Code == DiagnosticCode.GanttUnknownReference);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, options with { Now = new DateTime(2026, 1, 12) }));
        Assert.Equal(new DateTime(2026, 1, 12), Assert.Single(Content(scene).Items).End);
    }

    [Fact]
    public void LongForwardDependencyChains_UseTheHostBudgetWithoutRecursiveStackGrowth() {
        const int count = 1000;
        var source = new StringBuilder("gantt\ntodayMarker off\n");
        for (int i = 0; i < count - 1; i++)
            source.Append("A:a").Append(i).Append(",after a").Append(i + 1).Append(",1d\n");
        source.Append("A:a999,2026-01-01,1d");
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source.ToString());
        var options = new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default, MaxNodes = count };
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, options));
        Assert.Equal(count, Content(scene).Items.Count);
        Assert.Equal(new DateTime(2026, 1, 1).AddDays(count - 1), Content(scene).Items[0].Start);
        Assert.Equal(new DateTime(2026, 1, 2), Content(scene).Items[^1].End);
        // A thousand tasks are over the 16-megapixel raster: the only warning is RasterTooLarge.
        Assert.DoesNotContain(document.Diagnostics.ToArray(), static diagnostic => diagnostic.Code != DiagnosticCode.RasterTooLarge);
        Assert.Null(OrNull.Arrange(document, options with { MaxNodes = count - 1 }));
        Diagnostic error = Assert.Single(document.Diagnostics.ToArray(), static diagnostic => diagnostic.Code != DiagnosticCode.RasterTooLarge);
        Assert.Equal(DiagnosticCode.TooManyNodes, error.Code);
        Assert.Contains("a999", document.Text(error.Span).ToString(), StringComparison.Ordinal);
    }

    private static PixelScene Arrange(MermaidDocument document, bool modern, DateTime now) => Assert.IsType<PixelScene>(
        OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic, Now = now }));
    private static ScheduleContent Content(PixelScene scene) => Assert.IsType<ScheduleContent>(scene.Chart!.Model.Content);
    private static GanttReference[] References(MermaidDocument document) {
        var references = new List<GanttReference>();
        foreach (GanttReference reference in document.Descendants<GanttReference>())
            references.Add(reference);
        return [.. references];
    }

    [Theory]
    [InlineData("A: 2024-01-31, 1M", 2024, 2, 29)]
    [InlineData("A: 2024-02-29, 1y", 2025, 2, 28)]
    [InlineData("A: 2024-01-01, 1.5y", 2025, 1, 1)]
    [InlineData("A: 2024-01-01, 1.5d", 2024, 1, 3)]
    [InlineData("A: 2024-01-01, 0.5w", 2024, 1, 5)]
    [InlineData("A: 2024-01-01, crit", 2024, 1, 1)]
    [InlineData("A: 2024-01-01, 1e1d", 2024, 1, 1)]
    [InlineData("A: 2024-01-01, -1d", 2024, 1, 1)]
    [InlineData("A: a, 2024-01-05, 1d\nB: 2024-01-08, until a", 2024, 1, 8)]
    public void TaskEnds_FollowMermaidsDurationsAndFallbacks(string tasks, int year, int month, int day) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("gantt\ntodayMarker off\ndateFormat YYYY-MM-DD\n" + tasks);
        Assert.False(document.HasErrors);
        Assert.Equal(new DateTime(year, month, day), Content(Arrange(document, true, new DateTime(2024, 1, 1))).Items[^1].End);
    }

    [Fact]
    public void TagAfterAField_IsTheField() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("gantt\ndateFormat YYYY-MM-DD\na :2024-01-01, crit");
        foreach (GanttTask task in document.Descendants<GanttTask>())
            Assert.Equal(GanttTags.None, task.Tags);
        Assert.Contains(document.Diagnostics.ToArray(), diagnostic => diagnostic is { Code: DiagnosticCode.InvalidDate, Severity: DiagnosticSeverity.Warning });
    }
}
