using System.Numerics;
using System.Xml.Linq;

namespace Diagramma.Tests.Mermaid.Diagrams.Cartesian;

public sealed class CartesianPointLabelTests {
    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void PointLabels_PreserveNumbersSourceAndPaint(bool modern, bool horizontal) {
        string source = "xychart" + (horizontal ? " horizontal" : "") + "\nx-axis [Q1,Q2,Q3]\ny-axis 0 --> 100\nline [25 \"Launch\",45,90 \"Target, Hit\"]";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.False(document.HasErrors);
        var values = new List<CartesianValue>();
        foreach (CartesianValue value in document.Descendants<CartesianValue>())
            values.Add(value);
        Assert.Equal(new double[] { 25, 45, 90 }, values.Select(value => value.Value));
        Assert.Equal(new[] { "25", "45", "90" }, values.Select(value => document.Text(value.ValueSpan).ToString()));
        Assert.True(values[0].TryGetLabel(out CartesianValueLabel first));
        Assert.Equal("Launch", first.Text.ToString());
        Assert.Equal("\"Launch\"", first.Node.Text.ToString());
        Assert.False(values[1].TryGetLabel(out _));
        Assert.True(values[2].TryGetLabel(out CartesianValueLabel last));
        Assert.Equal("Target, Hit", last.Text.ToString());
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions {
            DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic,
            Width = 600,
        }));
        Assert.False(document.HasErrors);
        string svg = FlatSvg.EncodeToString(scene, new RasterOptions());
        XNamespace ns = "http://www.w3.org/2000/svg";
        string[] painted = XDocument.Parse(svg).Descendants(ns + "text").Select(element => element.Value).ToArray();
        Assert.Contains("Launch", painted);
        Assert.Contains("Target, Hit", painted);
        int labeled = Assert.Single(scene.Parts.Select((part, index) => (Part: part, Index: index)), item => item.Part.Text == "Launch").Index;
        Assert.Equal(values[0].Node.Span, scene.Parts[labeled].SourceSpan);
        (Vector2 Min, Vector2 Max) bounds = scene.PartBounds(labeled);
        Assert.True(bounds.Max.X > bounds.Min.X && bounds.Max.Y > bounds.Min.Y);
        for (int i = 0; i < 4; i++)
            Assert.False(context.ParseReused(source).HasErrors);
        long allocated = Allocations.Measure(() => context.ParseReused(source));
        MermaidDocument reused = context.ParseReused(source);
        Assert.False(reused.HasErrors);
        Assert.Equal(0, allocated);
    }

    [Theory]
    [InlineData("1 \"a\" garbage")]
    [InlineData("NaN \"caption\"")]
    public void InvalidLabeledValue_DoesNotCommitAPartialSeries(string invalid) {
        string source = "xychart\nline [" + invalid + "]\nline [2,3]";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.Single(document.Diagnostics.ToArray());
        int count = 0;
        foreach (CartesianSeries series in document.Descendants<CartesianSeries>()) {
            Assert.Equal("line [2,3]", series.Node.Text.ToString());
            count++;
        }
        Assert.Equal(1, count);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void FirstCaption_ClearsTheRisingLine(bool modern) {
        const string source = "xychart\nx-axis [Q1,Q2,Q3,Q4]\ny-axis 0 --> 100\nline [25 \"Launch\",45,72,90 \"Target Hit\"]";
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, new PixelLayoutOptions {
            DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic,
            Width = 600,
        }));
        XNamespace ns = "http://www.w3.org/2000/svg";
        XElement root = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Root!;
        XElement caption = Assert.Single(root.Descendants(ns + "text"), element => element.Value == "Launch");
        XElement line = root.Descendants(ns + "polyline").First();
        string first = line.Attribute("points")!.Value.Split(' ', StringSplitOptions.RemoveEmptyEntries)[0];
        float pointY = float.Parse(first.Split(',')[1], System.Globalization.CultureInfo.InvariantCulture);
        float captionY = (float)caption.Attribute("y")!;
        Assert.True(captionY > pointY);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DenseCaptions_KeepAReadableIntrinsicFloorWithoutColliding(bool modern) {
        const string source = "xychart\nx-axis [A,B,C,D,E]\ny-axis 0 --> 600\nline [540 \"PaLM\",65 \"LLaMA-65B\",34 \"Llama 2 34B\",7 \"Mistral 7B\",3.8 \"Phi-3-mini\"]";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.True(CartesianLayout.Arrange(document, new PixelLayoutOptions {
            DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic,
            Width = 300,
        }, null, out PixelSceneBuilder? builder, out Vector2 size));
        Assert.Empty(document.Diagnostics.ToArray());
        string[] names = ["PaLM", "LLaMA-65B", "Llama 2 34B", "Mistral 7B", "Phi-3-mini"];
        GeometryLabel[] labels = builder.Labels.Where(label => names.Contains(label.Value)).ToArray();
        Assert.Equal(5, labels.Length);
        Assert.True(size.X > 300);
        for (int i = 0; i < labels.Length; i++) {
            GeometryLabel a = labels[i];
            Assert.InRange(a.Left, 0, size.X);
            Assert.InRange(a.Left + a.Width, 0, size.X);
            for (int j = i + 1; j < labels.Length; j++) {
                GeometryLabel b = labels[j];
                bool overlap = a.Left < b.Left + b.Width && a.Left + a.Width > b.Left &&
                    a.Y - (a.LineHeight / 2) < b.Y + (b.LineHeight / 2) && a.Y + (a.LineHeight / 2) > b.Y - (b.LineHeight / 2);
                Assert.False(overlap);
            }
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AuthoredSmallCanvas_KeepsItsWidthAndReportsUnplacedCaptions(bool modern) {
        const string caption = "A deliberately long point caption without enough room";
        string source = "---\nconfig:\n  xyChart:\n    width: 220\n    height: 100\n---\nxychart\nx-axis [A,B,C]\ny-axis 0 --> 100\nline [50 \"" + caption + "\",50 \"" + caption + "\",50 \"" + caption + "\"]";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        var options = new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic, Width = 600 };
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, options));
        Assert.False(document.HasErrors);
        Assert.InRange(scene.GetSize().Width, 0, 230);
        Diagnostic[] warnings = document.Diagnostics.ToArray().Where(diagnostic => diagnostic.Code == DiagnosticCode.NotRendered).ToArray();
        Assert.NotEmpty(warnings);
        Assert.All(warnings, warning => Assert.Contains(caption, document.Text(warning.Span).ToString()));
        Assert.NotNull(MermaidDiagram.Arrange(document, options));
        Assert.Equal(warnings.Length, document.Diagnostics.ToArray().Count(diagnostic => diagnostic.Code == DiagnosticCode.NotRendered));
    }

    // A caption on a bar's edge could not be read against either the bar or the page.
    [Theory]
    [InlineData("default")]
    [InlineData("dark")]
    public void PointLabel_StandsClearOfItsBar_OrReadsOnIt(string theme) {
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(
            $"---\nconfig:\n  theme: {theme}\n---\nxychart\nx-axis [a, b]\ny-axis -50 --> 50\nbar [5, -27 \"note\"]\n", new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
        XElement root = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Root!;
        XNamespace ns = "http://www.w3.org/2000/svg";
        XElement caption = Assert.Single(root.Descendants(ns + "text"), element => element.Value == "note"),
            bar = root.Descendants(ns + "rect").Where(rect => rect.Attribute("x") is not null).MaxBy(rect => (double)rect.Attribute("height")!)!;
        double top = (double)bar.Attribute("y")!, bottom = top + (double)bar.Attribute("height")!, y = (double)caption.Attribute("y")!;
        Assert.True(y > bottom || (y - 8 > top && y + 8 < bottom), $"caption at {y}, bar {top} to {bottom}");
    }

    // A label wider than its bar, whose top is at the plot's, had the bar's edge through it.
    [Theory]
    [InlineData("x-axis 0 --> 100\nbar [69 \"note\", .5, 33]", 500)]
    [InlineData("horizontal\ny-axis -40 --> 1200\nbar [-36 \"note\", 20]\nbar [30, 10]", 600)]
    [InlineData("x-axis [a, b, c, d, e, f, g, h]\nbar [10, 80, 87 \"note\", 70, 86, 72, 80, 84]", 300)]
    public void PointLabel_StandsBesideItsBar_OnNoOther(string body, float width) {
        ((double Left, double Top, double Right, double Bottom) caption, (double Left, double Top, double Right, double Bottom)[]? bars, XElement? plate) = Drawn($"xychart{(body.StartsWith('h') ? " " : "\n")}{body}\n", width);
        Assert.Null(plate);
        Assert.DoesNotContain(bars, bar => Meets(caption, bar));
    }

    // Bars on every side leave no clear place: the label stands on the page's colour, so no bar's edge runs through it.
    [Theory]
    [InlineData("", "#ffffff")]
    [InlineData("---\nconfig:\n  themeVariables:\n    xyChart:\n      backgroundColor: '#ffeedd'\n---\n", "#ffeedd")]
    public void PointLabel_BetweenBars_StandsOnThePage(string front, string page) {
        const string body = "xychart\nx-axis [a, b, c, d, e, f, g, h, i, j, k, l]\ny-axis 0 --> 100\nbar [99, 99, 99, 99, 99, 99 \"note\", 99, 99, 99, 99, 99, 99]\n";
        ((double Left, double Top, double Right, double Bottom) caption, (double Left, double Top, double Right, double Bottom)[]? bars, XElement? plate) = Drawn(front + body, 300);
        Assert.Contains(bars, bar => Meets(caption, bar));
        XElement ground = Assert.IsType<XElement>(plate);
        Assert.Equal(page, (string?)ground.Attribute("fill"));
        (double left, double top, double right, double bottom) = Box(ground);
        Assert.True(left <= caption.Left && right >= caption.Right && top <= caption.Top && bottom >= caption.Bottom);
    }

    private static ((double Left, double Top, double Right, double Bottom) Caption, (double Left, double Top, double Right, double Bottom)[] Bars, XElement? Plate) Drawn(string source, float width) {
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default, Width = width }));
        XElement root = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Root!;
        XNamespace ns = "http://www.w3.org/2000/svg";
        XElement text = Assert.Single(root.Descendants(ns + "text"), element => element.Value == "note");
        double x = (double)text.Attribute("x")!, y = (double)text.Attribute("y")!;
        XElement[] rects = root.Descendants(ns + "rect").Where(rect => rect.Attribute("x") is not null).ToArray();
        // Bars are sharp; the ground of a label is rounded.
        return ((x, y - 5, x + 31, y + 5), [.. rects.Where(rect => rect.Attribute("rx") is null).Select(Box)], rects.SingleOrDefault(rect => rect.Attribute("rx") is not null));
    }

    private static (double Left, double Top, double Right, double Bottom) Box(XElement rect) {
        double x = (double)rect.Attribute("x")!, y = (double)rect.Attribute("y")!;
        return (x, y, x + (double)rect.Attribute("width")!, y + (double)rect.Attribute("height")!);
    }

    private static bool Meets((double Left, double Top, double Right, double Bottom) a, (double Left, double Top, double Right, double Bottom) b) =>
        a.Left < b.Right && a.Right > b.Left && a.Top < b.Bottom && a.Bottom > b.Top;
}
