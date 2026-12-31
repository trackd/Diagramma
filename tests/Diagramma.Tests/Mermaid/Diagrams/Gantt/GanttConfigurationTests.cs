using System.Xml.Linq;
using Diagramma.Imaging;
using Diagramma.Tests.Mermaid.Parsing.Configuration;

namespace Diagramma.Tests.Mermaid.Diagrams.Gantt;

public sealed class GanttConfigurationTests {
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void IndentedConfiguration_PreservesTopAxisAndOpaqueCss(bool topAxis) {
        const string css = "\"/* host CSS */\n      topAxis: false\n    \"";
        string source = "---\n  config:\n    themeCSS: " + css + "\n    gantt:\n      topAxis: " +
            (topAxis ? "true" : "false") + "\n---\ngantt\naxisFormat %d\nTask : 2026-01-01, 3d";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.False(document.HasErrors);
        Assert.Equal(topAxis, GanttConfiguration.GanttOptions(document).TopAxis);
        Diagnostic warning = Assert.Single(document.Diagnostics.ToArray().WithoutConfigKeys());
        Assert.Equal(DiagnosticCode.NotRendered, warning.Code);
        Assert.Equal(css, document.Text(warning.Span).ToString());
        foreach (DiagramTheme theme in new[] { DiagramTheme.Classic, DiagramTheme.Default }) {
            PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = theme, Width = 600 }));
            XNamespace ns = "http://www.w3.org/2000/svg";
            string svg = SvgEncoder.EncodeToString(scene, new RasterOptions());
            // The dates are drawn above the tasks as well as below them. Mermaid 13 repeats a date on ticks hours apart.
            IEnumerable<string?> rows = XDocument.Parse(svg).Descendants(ns + "text")
                .Where(element => element.Value.Length == 2 && element.Value.All(char.IsAsciiDigit)).Select(element => (string?)element.Attribute("y")).Distinct();
            Assert.Equal(topAxis, rows.Count() > 1);
        }
        Assert.Single(document.Diagnostics.ToArray().WithoutConfigKeys());
        long allocated = Allocations.Measure(() => GanttConfiguration.GanttOptions(document));
        GanttConfiguration.GanttSettings options = GanttConfiguration.GanttOptions(document);
        Assert.Equal(topAxis, options.TopAxis);
        Assert.Equal(0, allocated);
    }

    [Theory]
    [InlineData("---\ndisplayMode: compact\n---\n", true)]
    [InlineData("---\ndisplayMode: \"compact\"\nconfig:\n  gantt:\n    displayMode: standard\n---\n", true)]
    [InlineData("---\ndisplayMode: standard\nconfig:\n  gantt:\n    displayMode: compact\n---\n", false)]
    [InlineData("---\ntitle: T\n---\n", false)]
    public void TopLevelFrontMatterDisplayMode_ReplacesTheGanttSetting(string preamble, bool compact) {
        const string tasks = "gantt\ndateFormat YYYY-MM-DD\nA : a, 2026-01-01, 4d\nB : b, after a, 4d\nC : c, 2026-01-02, 4d";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(preamble + tasks);
        Assert.Equal(compact, GanttConfiguration.GanttOptions(document).Compact == true);
        Assert.True(GanttLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }, null, out PixelSceneBuilder? builder, out _));
        float Row(string label) {
            return builder.Labels.Single(item => item.Value == label).Y;
        }
        // Compact packs B after A on one row; C overlaps A and takes the next.
        Assert.Equal(compact, Row("A") == Row("B"));
        Assert.NotEqual(Row("A"), Row("C"));
    }

    [Fact]
    public void SectionNames_ReadAndDrawAsMermaid13ReadsThem() {
        // layout/env.ts readLabel: "`…`" is markdown, bare backticks draw as written, tags draw; each statement is its own band.
        const string source = "gantt\ndateFormat YYYY-MM-DD\nsection <b>S</b> one\nA : a, 2026-01-01, 4d\nsection \"`<b>S</b> one`\"\nB : b, after a, 4d\nsection `x **y**`\nC : c, after b, 4d";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.True(GanttLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }, null, out PixelSceneBuilder? builder, out _));
        Assert.Equal(2, builder.Labels.Count(item => item.Value.Trim() == "S" && (item.Decoration & LabelDecoration.Bold) != 0));
        Assert.Contains(builder.Labels, item => item.Value == "`x **y**`");
        Assert.DoesNotContain(builder.Labels, item => item.Value.Contains('<'));
    }

    [Fact]
    public void SectionNames_BreakOnTheV12ClosingBreakTag() {
        // layout/env.ts RE_V12_CLOSE_BREAK: a section name breaks on `</br>` as v12 did.
        const string source = "gantt\ndateFormat YYYY-MM-DD\nsection Three<br/>four</br>five\nA : a, 2026-01-01, 4d";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.True(GanttLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }, null, out PixelSceneBuilder? builder, out _));
        Assert.Contains(builder.Labels, item => item.Value.Trim() == "four");
        Assert.Contains(builder.Labels, item => item.Value.Trim() == "five");
    }

    [Fact]
    public void TickLabels_AreAsFaintAsTheirGridLines() {
        // Mermaid 13.0.0 draws the whole tick at 0.8 opacity (diagram-gantt render/render.ts).
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("gantt\ndateFormat YYYY-MM-DD\nA : a, 2026-01-01, 4d");
        Assert.True(GanttLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }, null, out PixelSceneBuilder? builder, out _));
        Assert.All(builder.Labels.Where(item => item.Value.StartsWith("2026-", StringComparison.Ordinal)), item => Assert.Equal((byte)204, item.Color.Alpha));
        Assert.True(Assert.Single(builder.Labels, item => item.Value == "A").Color.IsOpaque);
    }
}
