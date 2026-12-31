using System.Globalization;
using System.Text;

namespace Diagramma.Tests.Mermaid.Diagrams.Gantt;

public sealed class GanttSyntaxTests {
    private static MermaidDocument Parse(string source) => SceneParser.Parse(source);

    private static string Text(MermaidDocument document, SourceSpan span) => document.Text(span).ToString();

    private static GanttDiagram Diagram(MermaidDocument document) => document.Root.Children().GetEnumerator() is var e && e.MoveNext() ? e.Current.As<GanttDiagram>() : default;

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

    private static List<string> Texts(SyntaxNode node) {
        var texts = new List<string>();
        foreach (SyntaxNode child in node.Children())
            texts.Add(child.Text.ToString());
        return texts;
    }

    private static DiagnosticCode[] Codes(MermaidDocument document) => [.. document.Diagnostics.ToArray().Select(diagnostic => diagnostic.Code)];

    [Fact]
    public void Tree_HoldsSettingsSectionsTasksAndReferences() {
        const string source = "gantt\ntitle Plan\ndateFormat DD/MM/YYYY\naxisFormat %d/%m\nexcludes weekends, friday, 08/01/2020\ntodayMarker off\nsection Build\nDesign: done, des1, 06/01/2020, 1.4d\nCode: active, crit, code, after des1, 5d\nsection Ship\nRelease: milestone, rel, after des1 code, 0d\nWrap: until rel";
        using MermaidDocument document = Parse(source);
        Assert.Empty(document.Diagnostics.ToArray());
        GanttDiagram diagram = Diagram(document);
        Assert.Equal("gantt", Text(document, diagram.KeywordSpan));
        Assert.Contains(GanttParser.Instance, MermaidPipeline.Default.Parsers);
        Assert.Equal([SyntaxKind.Title, SyntaxKind.GanttSetting, SyntaxKind.GanttSetting, SyntaxKind.GanttSetting, SyntaxKind.GanttSetting, SyntaxKind.GanttSection, SyntaxKind.GanttSection], Kinds(diagram.Node));
        List<GanttSetting> settings = All<GanttSetting>(document);
        Assert.Equal([GanttSettingKind.DateFormat, GanttSettingKind.AxisFormat, GanttSettingKind.Excludes, GanttSettingKind.TodayMarker], settings.Select(setting => setting.Kind));
        Assert.Equal(["DD/MM/YYYY", "%d/%m", "weekends, friday, 08/01/2020", "off"], settings.Select(setting => setting.Value.ToString()));
        List<GanttExclusion> exclusions = All<GanttExclusion>(document);
        Assert.Equal([GanttExclusionKind.Weekends, GanttExclusionKind.Day, GanttExclusionKind.Date], exclusions.Select(exclusion => exclusion.Kind));
        Assert.Equal(DayOfWeek.Friday, exclusions[1].Day);
        Assert.Equal(new DateTime(2020, 1, 8), exclusions[2].Date);

        List<GanttTask> tasks = All<GanttTask>(document);
        Assert.Equal(["Design", "Code", "Release", "Wrap"], tasks.Select(task => task.Label.ToString()));
        Assert.Equal(["des1", "code", "rel", ""], tasks.Select(task => Text(document, task.IdSpan)));
        Assert.Equal([GanttTags.Done, GanttTags.Active | GanttTags.Critical, GanttTags.Milestone, GanttTags.None], tasks.Select(task => task.Tags));
        Assert.Equal((GanttStartKind.Date, new DateTime(2020, 1, 6)), (tasks[0].StartKind, tasks[0].StartDate));
        Assert.Equal((GanttEndKind.Duration, TimeSpan.FromDays(1)), (tasks[0].EndKind, tasks[0].Duration));
        Assert.Equal(GanttStartKind.After, tasks[2].StartKind);
        Assert.Equal(["des1", "code"], Texts(tasks[2].Node));
        Assert.Equal((GanttStartKind.Previous, GanttEndKind.Until), (tasks[3].StartKind, tasks[3].EndKind));
        GanttReference until = All<GanttReference>(document)[^1];
        Assert.True(until.IsUntil);
        Assert.Equal("rel", until.Id.ToString());
        Assert.True(diagram.TryFindTask("code", out GanttTask code));
        Assert.Equal(tasks[1].Node, code.Node);
        Assert.Equal(All<GanttSection>(document)[0].Node, tasks[1].Node.Parent);

        TextScene scene = MermaidDiagram.ArrangeText(source)!;
        ScheduleTask[] schedule = scene.Schedule.ToArray();
        Assert.Equal(new DateTime(2020, 1, 6), schedule[0].Start);
        Assert.Equal(schedule[0].End, schedule[1].Start);
        Assert.Equal(schedule[2].Start, schedule[3].End);
    }

    [Theory]
    [InlineData("gantt\nno colon", DiagnosticCode.InvalidTask)]
    [InlineData("gantt\nA: done", DiagnosticCode.InvalidTask)]
    [InlineData("gantt\nA:", DiagnosticCode.InvalidTask)]
    [InlineData("gantt\n2024-01-01 x :1d", DiagnosticCode.InvalidTask)]
    [InlineData("gantt\naccDescription text", DiagnosticCode.InvalidTask)]
    [InlineData("gantt\ndisplayMode compact", DiagnosticCode.InvalidTask)]
    [InlineData("gantt\ncall me :1d", DiagnosticCode.InvalidTask)]
    [InlineData("gantt\nA: a1, 2020-01-01, 1d\nclick a1 href \"\"", DiagnosticCode.InvalidClick)]
    [InlineData("gantt\nA: a1, 2020-01-01, 1d\nclick a1", DiagnosticCode.InvalidClick)]
    [InlineData("gantt\n  %%{ :1d", DiagnosticCode.InvalidDirective)]
    [InlineData("gantt\ngantt", DiagnosticCode.UnexpectedToken)]
    public void MalformedLines_ReportOnceAndResume(string source, DiagnosticCode code) {
        using MermaidDocument document = new MermaidParserContext().ParseReused(source + "\nLater: 2021-01-01, 1d", GanttParser.Instance);
        Assert.Equal(code, Assert.Single(Codes(document)));
        Assert.Equal("Later", All<GanttTask>(document).Last().Label.ToString());
        Assert.False(MermaidDiagram.TryArrangeText(source + "\nLater: 2021-01-01, 1d", out _));
    }

    [Theory]
    [InlineData("gantt\naccDescr {\nx")]
    [InlineData("gantt\nA: a1, 2020-01-01, 1d\nclick a1 href \"u")]
    [InlineData("gantt\nA: a1, 2020-01-01, 1d\nclick a1 call f(x")]
    [InlineData("gantt\nA: a1, 2020-01-01, 1d\nclick a1 call f\nB :1d")]
    public void TextEndingInsideAValue_IsAnError(string source) {
        using MermaidDocument document = new MermaidParserContext().ParseReused(source, GanttParser.Instance);
        Assert.True(document.HasErrors);
    }

    /// <summary>Mermaid 13 accepts these; what its schedule rejects is not drawn.</summary>
    [Theory]
    [InlineData("gantt\nA: a, b, 2020-01-01, 1d", false)]
    [InlineData("gantt\nA: , 1d", false)]
    [InlineData("gantt\nA: 2020-13-01, 1d", false)]
    [InlineData("gantt\nA: a b, 2020-01-01, 1d", true)]
    [InlineData("gantt\ndateFormat [\nA: 2020-01-01, 1d", true)]
    [InlineData("gantt\naxisFormat %k\nA: 2020-01-01, 1d", true)]
    [InlineData("gantt\nexcludes someday, Friday 2020-01-03\nA: 2020-01-01, 1d", true)]
    [InlineData("gantt\nDATEFORMAT YYYY-MM-DD\nSECTION s\nA :2024-01-01,1d", true)]
    [InlineData("gantt a :2024-01-01,1d", true)]
    [InlineData("gantt\naccTitle:\n\nT\naccDescr{x}\nA :2024-01-01,1d", true)]
    [InlineData("gantt\nA :2024-01-01,1d\n5% buffer :3d\n% single\nB :1d", true)]
    [InlineData("gantt\nA :a1, 2024-01-01, 1d\nCLICK a1 HREF \"u\" call f(x) B :1d", true)] // the terminal drops the click, as Mermaid 13 does
    [InlineData("gantt\nA :1d; B :2d", false)]
    public void SemanticProblems_AreNotSyntaxErrors(string source, bool drawn) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source, GanttParser.Instance);
        Assert.False(document.HasErrors);
        Assert.Equal(drawn, MermaidDiagram.TryArrangeText(source, out _));
    }

    [Fact]
    public void DuplicateIdsRetainTasks_TheLastDateFormatReadsEveryDate() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("gantt\nA: a, 01/02/2020, 1d\nB: a, 2020-01-02, 1d\ndateFormat DD/MM/YYYY\nexcludes 03/02/2020", GanttParser.Instance);
        Assert.False(document.HasErrors);
        List<GanttTask> tasks = All<GanttTask>(document);
        Assert.Equal(["A", "B"], tasks.Select(task => task.Label.ToString()));
        Assert.Equal(new DateTime(2020, 2, 1), tasks[0].StartDate);
        Assert.Equal(new DateTime(2020, 1, 2), tasks[1].StartDate); // not the format: read as the JavaScript Date constructor reads it
        Assert.Equal(new DateTime(2020, 2, 3), All<GanttExclusion>(document)[0].Date);
    }

    [Theory]
    [InlineData("gantt\nA: 1d", DiagnosticCode.GanttScheduleUnresolved)]
    [InlineData("gantt\nA: a, after b, 1d\nB: b, after a, 1d", DiagnosticCode.GanttDependencyCycle)]
    [InlineData("gantt\nexcludes monday, tuesday, wednesday, thursday, friday, weekends\nA: 2020-01-01, 1d", DiagnosticCode.InvalidValue)]
    public void Layout_ReportsRendererLimits(string source, DiagnosticCode code) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source, GanttParser.Instance);
        Assert.False(document.HasErrors);
        Assert.False(GanttLayout.Arrange(document, 80, null, null, null, out _));
        Assert.Equal(code, Assert.Single(Codes(document)));
    }

    /// <summary>
    /// The settings and clicks the text drew nothing for (it failed with NotRendered) are drawn as Mermaid 13's text draws them
    /// (diagram-gantt ascii.ts): a tick interval, a week start, a Friday weekend, included days and inclusive end dates change
    /// what is written; the top axis is not drawn as text; a click and the today line's style are dropped with
    /// an <see cref="DiagnosticCode.AsciiDropped"/> warning.
    /// </summary>
    [Theory]
    [InlineData("gantt\ndateFormat YYYY-MM-DD\ntickInterval 1day\nA: 2020-01-01, 3d", "2020-01-02", null)]
    [InlineData("gantt\ndateFormat YYYY-MM-DD\ninclusiveEndDates\nA: 2020-01-01, 2020-01-03", "2020-01-01 .. 2020-01-04", null)]
    [InlineData("gantt\ndateFormat YYYY-MM-DD\nexcludes weekends\nweekend friday\nincludes 2020-01-04\nA: 2020-01-02, 3d", "2020-01-02 .. 2020-01-06", null)]
    [InlineData("gantt\ndateFormat YYYY-MM-DD\nweekday monday\ntopAxis\nA: 2020-01-01, 1d", "2020-01-01 .. 2020-01-02", null)]
    [InlineData("gantt\ndateFormat YYYY-MM-DD\ntodayMarker stroke:#00f\nA: 2020-01-01, 1d", "2020-01-01 .. 2020-01-02", "Text output has no support for some visual styling; dropped.")]
    [InlineData("gantt\ndateFormat YYYY-MM-DD\nA: a, 2020-01-01, 1d\nclick a href \"https://example.com\"", "2020-01-01 .. 2020-01-02", "Text output has no links and callbacks; dropped.")]
    public void Text_DrawsTheSettingsAndClicksMermaidDraws(string source, string written, string? warning) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source, GanttParser.Instance);
        Assert.True(GanttLayout.Arrange(document, 80, null, null, new DateTime(2026, 1, 7), out TextScene? scene));
        Assert.Contains(written, scene!.ToText(CellCharset.Unicode), StringComparison.Ordinal);
        Diagnostic[] diagnostics = document.Diagnostics.ToArray();
        if (warning is null)
            Assert.Empty(diagnostics);
        else
            Assert.Equal(warning, Assert.Single(diagnostics).Message);
    }

    [Fact]
    public void ReusedContext_ParsesWithoutAllocating() {
        var builder = new StringBuilder("gantt\ntitle Big\ndateFormat YYYY-MM-DD\naxisFormat %m-%d\nexcludes weekends, 2020-12-25\n");
        for (int i = 0; i < 100; i++) {
            if (i % 10 == 0)
                builder.Append(CultureInfo.InvariantCulture, $"section S{i}\n");
            if (i == 0)
                builder.Append("Task 0: done, t0, 2020-01-01, 2d\n");
            else
                builder.Append(CultureInfo.InvariantCulture, $"Task {i}: crit, t{i}, after t{i - 1}, {(i % 5) + 1}d\n");
        }
        string source = builder.ToString();
        using var context = new MermaidParserContext();
        for (int i = 0; i < 3; i++)
            Assert.False(context.ParseReused(source).HasErrors);
        Assert.Equal(0, Allocations.Measure(() => context.ParseReused(source)));
        MermaidDocument document = context.ParseReused(source);
        Assert.Equal(100, All<GanttTask>(document).Count);
        Assert.Equal(99, All<GanttReference>(document).Count);
    }

    [Theory]
    [InlineData("Sunday", DayOfWeek.Sunday)]
    [InlineData("monday", DayOfWeek.Monday)]
    [InlineData("tuesday", DayOfWeek.Tuesday)]
    [InlineData("wednesday", DayOfWeek.Wednesday)]
    [InlineData("thursday", DayOfWeek.Thursday)]
    [InlineData("friday", DayOfWeek.Friday)]
    [InlineData("SATURDAY", DayOfWeek.Saturday)]
    [InlineData("fri", null)]
    [InlineData("-1", null)]
    public void ExcludedDays(string written, DayOfWeek? day) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused($"gantt\ndateFormat YYYY-MM-DD\nexcludes {written}\nA: a, 2020-01-01, 2d");
        Assert.False(document.HasErrors);
        if (day is not null)
            Assert.Equal(day, All<GanttExclusion>(document)[0].Day);
        else
            Assert.Empty(All<GanttExclusion>(document));
    }
}
