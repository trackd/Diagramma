using Diagramma.Layout;
using System.Globalization;
using System.Text;
using Diagramma.Mermaid;
using Diagramma.Mermaid.Syntax;
using Diagramma.Rendering;
using Router = Diagramma.Layout.GraphLayout.Router;

namespace Diagramma.Tests.Mermaid;

/// <summary>A link of a text drawing that finds no way takes a plain route behind what is in its way, with a warning: it hides nothing, and the drawing is not refused.</summary>
public sealed class PlainLinkTextTests {
    /// <summary>Each box in one of six lanes in turn, and each linked to all after it, or to <paramref name="links"/> random others.</summary>
    private static string Lanes(int boxes, int links, int seed, bool labels) {
        var random = new Random(seed);
        var source = new StringBuilder("swimlane-beta TB\n");
        for (int lane = 0; lane < Math.Min(6, boxes); lane++) {
            source.Append(CultureInfo.InvariantCulture, $"subgraph L{lane}[Lane {lane}]\n");
            for (int box = lane; box < boxes; box += 6)
                source.Append(CultureInfo.InvariantCulture, $"n{box}[Box {box}.]\n");
            source.Append("end\n");
        }
        int link = 0;
        for (int from = 0; links == 0 && from < boxes; from++) {
            for (int to = from + 1; to < boxes; to++)
                Link(from, to);
        }
        for (int i = 0; i < links; i++) {
            int from = random.Next(boxes);
            Link(from, (from + 1 + random.Next(boxes - 1)) % boxes);
        }
        return source.ToString();

        void Link(int from, int to) =>
            source.Append(CultureInfo.InvariantCulture, $"n{from} -->{(labels ? $"|go {link}.|" : "")} n{to}\n").Append(link++ < 0 ? " " : "");
    }

    [Theory]
    [InlineData(61, 0, 1, false)]
    [InlineData(24, 0, 1, false)]
    [InlineData(14, 0, 1, true)]
    [InlineData(40, 200, 3, true)]
    [InlineData(30, 100, 3, false)]
    public void ShutInLink_TakesAPlainRoute(int boxes, int links, int seed, bool labels) {
        string source = Lanes(boxes, links, seed, labels);
        int drawn = source.Split("-->").Length - 1;
        using var context = new MermaidParserContext();
        MermaidDocument document = context.Parse(source);
        TextScene? scene = MermaidDiagram.ArrangeText(document, new TextLayoutOptions { Width = 160 });
        Assert.NotNull(scene);
        Assert.False(document.HasErrors);
        Diagnostic warning = Assert.Single(document.Diagnostics.ToArray(), static diagnostic => diagnostic.Code == DiagnosticCode.StraightRoutes);
        Assert.Contains("plain route", warning.Message, StringComparison.Ordinal);
        // Nothing is hidden: the titles, the boxes' texts and borders, and the links' labels.
        for (int box = 0; box < boxes; box++)
            Assert.Contains($"Box {box}.", scene.ToText(), StringComparison.Ordinal);
        for (int lane = 0; lane < 6; lane++)
            Assert.Contains($"Lane {lane}", scene.ToText(), StringComparison.Ordinal);
        for (int link = 0; labels && link < drawn; link++)
            Assert.Contains($"go {link}.", scene.ToText(), StringComparison.Ordinal);
        Assert.Equal(drawn, scene.Links.Length);
        string[] rows = scene.ToText().Split('\n');
        foreach (SceneShape shape in scene.Shapes.Span) {
            if (shape.Kind == ShapeKind.Cluster)
                continue;
            string top = rows[shape.Y].Substring(shape.X, shape.Width), bottom = rows[shape.Y + shape.Height - 1].Substring(shape.X, shape.Width);
            Assert.True(top is ['┌', .., '┐'] && bottom is ['└', .., '┘'], $"{shape.Id}: {top} {bottom}\n{scene.ToText()}");
        }
    }

    /// <summary>
    /// An invisible link that has to take a plain route shows its label and no line, and the warning does not count it: here no link
    /// across a lane has steps for a search, and at most the last is to be seen.
    /// </summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ShutInInvisibleLink_ShowsItsLabelAlone(bool lastSeen) {
        string source = Lanes(14, 0, 1, labels: true).Replace("-->", "~~~", StringComparison.Ordinal);
        int labels = source.Split("~~~").Length - 1;
        if (lastSeen) {
            source = $"{source[..source.LastIndexOf("n12 ~~~", StringComparison.Ordinal)]}n12 --> n13\n";
            labels--;
        }
        try {
            Router.t_renderSteps = 25;
            using var context = new MermaidParserContext();
            MermaidDocument document = context.Parse(source);
            TextScene? scene = MermaidDiagram.ArrangeText(document, new TextLayoutOptions { Width = 160 });
            Assert.NotNull(scene);
            Assert.False(document.HasErrors);
            for (int link = 0; link < labels; link++)
                Assert.Contains($"go {link}.", scene.ToText(), StringComparison.Ordinal);
            Assert.Equal(lastSeen ? 1 : 0, scene.ToText().Count(static cell => cell is '▼' or '▲' or '◀' or '▶'));
            Diagnostic[] warnings = [.. document.Diagnostics.ToArray().Where(static diagnostic => diagnostic.Code == DiagnosticCode.StraightRoutes)];
            if (lastSeen) {
                Assert.StartsWith("1 link is ", Assert.Single(warnings).Message, StringComparison.Ordinal);
                return;
            }
            Assert.Empty(warnings);
            // Without the borders of the boxes and frames no line is left.
            char[][] rows = [.. scene.ToText().Split('\n').Select(static row => row.ToCharArray())];
            foreach (SceneShape shape in scene.Shapes.Span) {
                for (int y = shape.Y; y < shape.Y + shape.Height; y++) {
                    for (int x = shape.X; x < shape.X + shape.Width && x < rows[y].Length; x++) {
                        if (y == shape.Y || y == shape.Y + shape.Height - 1 || x == shape.X || x == shape.X + shape.Width - 1)
                            rows[y][x] = ' ';
                    }
                }
            }
            Assert.DoesNotContain(rows, static row => row.Any(static cell => cell is >= '─' and <= '╿'));
        }
        finally {
            Router.t_renderSteps = 0;
        }
    }

    /// <summary>
    /// An invisible link places its ends as any other link does, as in Mermaid 13 (each drawing below has the rows and columns of its boxes from
    /// there), and draws nothing.
    /// </summary>
    [Theory]
    [InlineData("flowchart LR\nA ~~~ B\n", "A B")]
    [InlineData("flowchart LR\nA ~~~ B\nB --> C\nD ~~~ E\n", "A B C|D E")]
    [InlineData("flowchart TB\nA --> B\nD ~~~ E\n", "A D|B E")]
    [InlineData("flowchart LR\nsubgraph S\nA ~~~ B\nend\nB --> C\n", "A B C")]
    [InlineData("flowchart LR\nsubgraph S\nA\nend\nsubgraph T\nB\nend\nA ~~~ B\n", "A B")]
    [InlineData("flowchart TB\nsubgraph S\nA\nend\nsubgraph T\nB\nend\nS ~~~ T\n", "A|B")]
    [InlineData("flowchart LR\nA ~~~ A\nA --> B\n", "A B")]
    [InlineData("flowchart LR\nA ~~~|note| B\nB --> C\n", "A note B C")]
    public void InvisibleLink_PlacesItsBoxes(string source, string rows) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.Parse(source);
        TextScene? scene = MermaidDiagram.ArrangeText(document);
        Assert.NotNull(scene);
        Assert.True(document.Diagnostics.IsEmpty);
        IEnumerable<string> drawn = scene.ToText().Split('\n').Select(static row => string.Join(' ', row.Split([' ', '│', '─', '┼', '▶', '┌', '┐'], StringSplitOptions.RemoveEmptyEntries)))
            .Where(static row => row.Length > 0 && row.Any(static cell => cell is >= 'A' and <= 'E'));
        Assert.Equal(rows, string.Join('|', drawn));
        Assert.Equal(source.Split("-->").Length - 1, scene.ToText().Count(static cell => cell is '▼' or '▲' or '◀' or '▶'));
    }

    /// <summary>
    /// A title the links leave no room in its border has another place on its frame, and the links stay as they are: 144 boxes in six lanes,
    /// each linked to the next and to one ten further on, were refused for one title.
    /// </summary>
    [Fact]
    public void TitleWithoutRoomInItsBorder_StaysOnItsFrame() {
        var source = new StringBuilder("swimlane-beta TB\n");
        for (int lane = 0; lane < 6; lane++) {
            source.Append(CultureInfo.InvariantCulture, $"subgraph L{lane}\n");
            for (int box = lane; box < 144; box += 6)
                source.Append(CultureInfo.InvariantCulture, $"a{box}[a]\n");
            source.Append("end\n");
        }
        for (int box = 1; box < 144; box++)
            source.Append(CultureInfo.InvariantCulture, $"a{box - 1}-->a{box}\n");
        for (int box = 0; box < 134; box++)
            source.Append(CultureInfo.InvariantCulture, $"a{box}-->a{box + 10}\n");
        using var context = new MermaidParserContext();
        MermaidDocument document = context.Parse(source.ToString());
        TextScene? scene = MermaidDiagram.ArrangeText(document, new TextLayoutOptions { Width = 160 });
        Assert.NotNull(scene);
        Assert.DoesNotContain(document.Diagnostics.ToArray(), static diagnostic => diagnostic.Code == DiagnosticCode.StraightRoutes);
        foreach (SceneShape lane in scene.Shapes.ToArray().Where(static shape => shape.Kind == ShapeKind.Cluster))
            Assert.Contains(scene.Labels.ToArray(), label => label.Text == lane.Id && label.X > lane.X && label.X < lane.X + lane.Width && label.Y >= lane.Y && label.Y < lane.Y + lane.Height);
    }

    /// <summary>
    /// What plain links look at for their routes and labels, in cells, grows with their number and no faster: all of it counts as search
    /// steps, and once those are gone the first route is taken. 1,000 labelled links took 5.6 s while each looked over all labels and boxes.
    /// </summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void PlainLinks_LookAtFewCells(bool labels) {
        long before = 0;
        foreach (int links in (int[])[500, 1_000, 2_000]) {
            using var context = new MermaidParserContext();
            MermaidDocument document = context.Parse(Lanes(60, links, 1, labels));
            Router.t_looks = 0;
            Assert.NotNull(MermaidDiagram.ArrangeText(document, new TextLayoutOptions { Width = 160 }));
            Assert.InRange(Router.Spent, 1, Router.RenderSteps);
            Assert.Contains(document.Diagnostics.ToArray(), static diagnostic => diagnostic.Code == DiagnosticCode.StraightRoutes);
            Assert.InRange(Router.t_looks, 1, 20_000L * links);
            Assert.True(before == 0 || Router.t_looks < 3 * before, $"{links}: {Router.t_looks} after {before}");
            before = Router.t_looks;
        }
    }

    /// <summary>
    /// A drawing with many plain links cut by boxes is not refused for its strokes, 210 boxes in 13 layers with 2,744 links; one too large
    /// with plain links too says how large, not that the steps are gone.
    /// </summary>
    [Fact]
    public void ManyPlainLinks_AreRefusedForTheirSizeAlone() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.Parse(Layers(15, 14));
        Assert.NotNull(MermaidDiagram.ArrangeText(document, new TextLayoutOptions { Width = 160 }));

        // No steps, and the smaller drawings of a profile with fewer.
        document = context.Parse(Lanes(64, 0, 1, false));
        Router.t_renderSteps = 100;
        try {
            Assert.Null(MermaidDiagram.ArrangeText(document, new TextLayoutOptions { Width = 160 }));
            Assert.InRange(Router.Spent, 96, 100);
        }
        finally {
            Router.t_renderSteps = 0;
        }
        Diagnostic refused = Assert.Single(document.Diagnostics.ToArray(), static diagnostic => diagnostic.Severity == DiagnosticSeverity.Error);
        Assert.Equal(DiagnosticCode.DrawingTooLarge, refused.Code);
        Assert.Contains(" over the ", refused.Message, StringComparison.Ordinal);

        // Each box of a layer linked to all of the next, and the boxes in six lanes in turn.
        static string Layers(int layers, int size) {
            var source = new StringBuilder("swimlane-beta TB\n");
            for (int lane = 0; lane < 6; lane++) {
                source.Append(CultureInfo.InvariantCulture, $"subgraph L{lane}\n");
                for (int box = lane; box < layers * size; box += 6)
                    source.Append(CultureInfo.InvariantCulture, $"a{box}\n");
                source.Append("end\n");
            }
            for (int box = 0; box < (layers - 1) * size; box++) {
                for (int next = 0; next < size; next++)
                    source.Append(CultureInfo.InvariantCulture, $"a{box}-->a{(((box / size) + 1) * size) + next}\n");
            }
            return source.ToString();
        }
    }

    /// <summary>The same graph draws the same: the plain links take steps, not time.</summary>
    [Fact]
    public void PlainRoutes_AreTheSameEachTime() {
        string source = Lanes(14, 0, 1, true);
        using var context = new MermaidParserContext();
        Assert.Equal(MermaidDiagram.ArrangeText(context.Parse(source), new TextLayoutOptions { Width = 160 })!.ToText(), MermaidDiagram.ArrangeText(context.Parse(source), new TextLayoutOptions { Width = 160 })!.ToText());
    }
}
