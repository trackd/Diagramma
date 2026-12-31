using System.Globalization;
using System.Numerics;
using System.Xml.Linq;
using Diagramma.Charts;

namespace Diagramma.Tests.Mermaid.Diagrams.Pie;

public sealed class PieLegendSourceTests {
    [Theory]
    [InlineData(false, "left")]
    [InlineData(false, "right")]
    [InlineData(false, "top")]
    [InlineData(false, "bottom")]
    [InlineData(false, "center")]
    [InlineData(true, "left")]
    [InlineData(true, "right")]
    [InlineData(true, "top")]
    [InlineData(true, "bottom")]
    [InlineData(true, "center")]
    public void LegendTextAndSwatches_SelectTheirOwnSliceSource(bool modern, string position) {
        string source = "%%{init:{'pie':{'legendPosition':'" + position + "'}}}%%\npie showData\n\"Alpha\": 3\n\"Beta\": 1";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        PixelScene scene = Arrange(document, modern);
        foreach ((int Index, string Text, string Raw) item in new[] { (Index: 0, Text: "Alpha [3]", Raw: "\"Alpha\": 3"), (Index: 1, Text: "Beta [1]", Raw: "\"Beta\": 1") }) {
            SvgLabel label = Assert.Single(Labels(scene), label => label.Value == item.Text);
            Assert.Equal(item.Index, scene.HitTest(new(label.Left + 1, label.Y), 0));
            Assert.Equal(item.Index, scene.HitTest(new(label.Left - (modern ? 13 : label.FontSize * 0.9f), label.Y), 0));
            Assert.Equal(item.Raw, document.Text(scene.Parts[item.Index].SourceSpan!.Value).ToString());
        }
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ZeroSliceLegends_RemainSelectableWithoutInventingSectors(bool modern) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("pie\n\"Alpha\": 0\n\"Beta\": 0");
        PixelScene scene = Arrange(document, modern);
        for (int index = 0; index < scene.Parts.Count; index++) {
            SvgLabel label = Assert.Single(Labels(scene), label => label.Value == scene.Parts[index].Text);
            Assert.Equal(index, scene.HitTest(new(label.Left + 1, label.Y), 0));
            (Vector2 min, Vector2 max) = scene.PartBounds(index);
            Assert.True(max.X > min.X && max.Y > min.Y);
        }
        (Vector2 Min, Vector2 Max) plot = scene.Chart!.Plot;
        Assert.Equal(-1, scene.HitTest((plot.Min + plot.Max) / 2, 0));
    }

    [Fact]
    public void FilteredMultiColumnLegends_KeepEverySubjectAndAllocateNoHitTestMemory() {
        string source = "pie\n" + string.Join('\n', Enumerable.Range(0, 101).Select(index => string.Create(CultureInfo.InvariantCulture, $"\"Slice {index}\": 1")));
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        PixelScene scene = Arrange(document, true);
        var points = new Vector2[101];
        for (int index = 0; index < points.Length; index++) {
            string text = string.Create(CultureInfo.InvariantCulture, $"Slice {index}");
            SvgLabel label = Assert.Single(Labels(scene), label => label.Value == text);
            points[index] = new(label.Left + 1, label.Y);
            Assert.Equal(index, scene.HitTest(points[index], 0));
            Assert.Equal('"' + text + "\": 1", document.Text(scene.Parts[index].SourceSpan!.Value).ToString());
        }
        int hits = 0;
        void ReadHits() {
            hits = 0;
            foreach (Vector2 point in points)
                hits += scene.HitTest(point, 0) >= 0 ? 1 : 0;
        }
        for (int index = 0; index < 5; index++)
            ReadHits();
        Assert.Equal(0, Allocations.Measure(ReadHits));
        Assert.Equal(101, hits);
    }

    [Fact]
    public void ClassicLegend_LongNameSelectsTheOriginalSlice() {
        const string text = "Wrapped alpha legend describes a long operation with several complete words across multiple display rows";
        string source = "pie\n\"" + text + "\": 1";
        using var context = new MermaidParserContext();
        PixelScene scene = Arrange(context.ParseReused(source), false);
        // Mermaid 13 writes a legend name on one line, whatever the theme.
        SvgLabel[] labels = Labels(scene).Where(label => !label.Value.EndsWith('%')).ToArray();
        Assert.Single(labels);
        foreach (SvgLabel label in labels)
            Assert.Equal(0, scene.HitTest(new(label.Left + 1, label.Y), 0));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SectorHitsAndTheGapBeforeTheLegend_RemainIndependent(bool modern) {
        using var context = new MermaidParserContext();
        PixelScene scene = Arrange(context.ParseReused("pie\n\"Alpha\": 3\n\"Beta\": 1"), modern);
        SceneArea sector = Assert.Single(scene.PartAreas.ToArray(), area => area.Part == 0 && area.Points is not null);
        Vector2 point = Vector2.Zero;
        foreach (Vector2 vertex in sector.Points!)
            point += vertex;
        point /= sector.Points!.Length;
        Assert.True(sector.Contains(point));
        Assert.Equal(0, scene.HitTest(point, 0));
        SvgLabel label = Assert.Single(Labels(scene), label => label.Value == "Alpha");
        float legendLeft = label.Left - (modern ? 22 : label.FontSize * 1.3f);
        (Vector2 Min, Vector2 Max) plot = scene.Chart!.Plot;
        Assert.True(legendLeft > plot.Max.X);
        Assert.Equal(-1, scene.HitTest(new((plot.Max.X + legendLeft) / 2, label.Y), 0));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void EmptyLegendCaption_KeepsItsSwatchAndRawEmptyLabelSource(bool modern) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("pie\n\"\": 1");
        PixelScene scene = Arrange(document, modern);
        var svg = XDocument.Parse(FlatSvg.Of(new ImageRenderer().RenderSvg(scene)));
        XElement swatch = svg.Descendants().First(element => element.Name.LocalName == "rect"
            && element.Attribute("x") is not null && element.Attribute("y") is not null
            && element.Attribute("fill") is { Value: not "none" } && element.Attribute("width")?.Value == element.Attribute("height")?.Value);
        float x = float.Parse(swatch.Attribute("x")!.Value, CultureInfo.InvariantCulture);
        float y = float.Parse(swatch.Attribute("y")!.Value, CultureInfo.InvariantCulture);
        float side = float.Parse(swatch.Attribute("width")!.Value, CultureInfo.InvariantCulture);
        Assert.Equal(0, scene.HitTest(new(x + (side / 2), y + (side / 2)), 0));
        Assert.Equal("\"\": 1", document.Text(Assert.Single(scene.Parts).SourceSpan!.Value).ToString());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void MonospaceLegend_UsesCurrentHostFontBounds(bool modern) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("pie\n\"Alpha\": 1\n\"Beta\": 1");
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions {
            DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic,
            Font = new LabelFont { Kind = LabelFontKind.Monospace, Size = 20 },
        }));
        SvgLabel label = Assert.Single(Labels(scene), label => label.Value == "Beta");
        Assert.Equal(1, scene.HitTest(new(label.Left + 1, label.Y), 0));
        Assert.Equal(1, scene.HitTest(new(label.Left - (modern ? 13 : label.FontSize * 0.9f), label.Y), 0));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void UnsourcedCharts_RetainTheirOwnHitTestingWithoutInventedSourceParts(bool modern) {
        var model = new ChartModel();
        model.XAxis.Categories = ["Alpha", "Beta"];
        model.Plots.Add(new ChartSeries(ChartData.From(new double[] { 1, 1 }), PlotKind.Pie));
        ChartView view = model.Arrange(new ChartSettings { Theme = modern ? DiagramTheme.Default : DiagramTheme.Classic });
        Assert.Empty(view.Scene.Parts);
        (Vector2 Min, Vector2 Max) plot = view.Plot;
        Vector2 center = (plot.Min + plot.Max) / 2;
        Assert.NotNull(view.HitTest(center + new Vector2((plot.Max.X - plot.Min.X) / 4, 0)));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RetainedLegendHits_SurviveParserContextReuse(bool modern) {
        const string source = "pie\n\"Alpha\": 0\n\"Beta\": 0";
        using var context = new MermaidParserContext();
        PixelScene scene = Arrange(context.ParseReused(source), modern);
        SvgLabel label = Assert.Single(Labels(scene), label => label.Value == "Beta");
        Assert.False(context.ParseReused("flowchart LR\nA-->B").HasErrors);
        Assert.Equal(1, scene.HitTest(new(label.Left + 1, label.Y), 0));
        SourceSpan span = scene.Parts[1].SourceSpan!.Value;
        Assert.Equal("\"Beta\": 0", source.AsSpan(span.Start, span.Length).ToString());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void LegendBreaksIntoColumnsOfTheCirclesHeight(bool modern) {
        // Mermaid 13 (diagram-pie layout/layout.ts legendColumns): 22 px rows into columns no taller than the 370 px circle,
        // so 16 one-line rows a column; a row of two lines is a line taller; a side legend taller than the circle starts at
        // its top, `max(-radius, -height / 2)`.
        using var context = new MermaidParserContext();
        string rows = string.Concat(Enumerable.Range(0, 17).Select(i => $"\n\"S{i}\": {i + 1}"));
        SvgLabel[] labels = Labels(Arrange(context.ParseReused("pie" + rows), modern));
        SvgLabel first = Assert.Single(labels, label => label.Value == "S0"), last = Assert.Single(labels, label => label.Value == "S15");
        SvgLabel next = Assert.Single(labels, label => label.Value == "S16");
        Assert.Equal(first.Left, last.Left, 2);
        Assert.Equal(15 * 22, last.Y - first.Y, 2);
        Assert.Equal(first.Y, next.Y, 2);
        Assert.True(next.Left > last.Left + 22);
        // The tallest column, 16 rows or 352 px, is centred on the circle (the y of a label is its middle, 9 px down its row).
        Assert.Equal(225 - 176 + 9, first.Y, 1.5);
    }

    private static PixelScene Arrange(MermaidDocument document, bool modern) => Assert.IsType<PixelScene>(OrNull.Arrange(document,
        new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic }));

    private readonly record struct SvgLabel(string Value, float Left, float Y, float FontSize);

    private static SvgLabel[] Labels(PixelScene scene) => XDocument.Parse(FlatSvg.Of(new ImageRenderer().RenderSvg(scene)))
        .Descendants().Where(element => element.Name.LocalName == "text").Select(element => new SvgLabel(element.Value,
            float.Parse(element.Attribute("x")!.Value, CultureInfo.InvariantCulture),
            float.Parse(element.Attribute("y")!.Value, CultureInfo.InvariantCulture),
            float.Parse(element.Attribute("font-size")!.Value, CultureInfo.InvariantCulture))).ToArray();

    /// <summary>A break before a legend entry's first letter leaves its text beside its swatch.</summary>
    [Fact]
    public void EntryThatStartsWithABreak_StandsBesideItsSwatch() {
        XElement svg = XDocument.Parse(FlatSvg.EncodeToString(MermaidDiagram.Arrange("pie\n\"One\" : 3\n\"<br>Two\" : 4\n", new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }), new RasterOptions())).Root!;
        XElement swatch = svg.Descendants().Last(static element => element.Name.LocalName == "rect"), entry = svg.Descendants().Single(static element => element.Value == "Two");
        Assert.Equal((float)swatch.Attribute("y")! + 9, (float)entry.Attribute("y")!, 0.01f);
    }
}
