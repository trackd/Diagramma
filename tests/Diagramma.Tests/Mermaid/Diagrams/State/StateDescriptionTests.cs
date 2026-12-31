using System.Numerics;
using System.Xml.Linq;

namespace Diagramma.Tests.Mermaid.Diagrams.State;

[Collection(SerialImaging.Name)]
public sealed class StateDescriptionTests {
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DescribedMembers_KeepCompositeContainmentAndHits(bool modern) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("stateDiagram-v2\nstate Outer {\nA: First\nA: Second\nA --> B\n}\nOuter --> Done");
        var options = new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic };
        PixelGraph? graph = StateLayout.Arrange(document, options);
        Assert.NotNull(graph);
        var builder = new PixelSceneBuilder();
        Vector2 size = graph.Draw(builder, null);
        GeometryLabel[] labels = builder.Labels.Where(label => label.Value is "First" or "Second").ToArray();
        Assert.Equal(new[] { "First", "Second" }, labels.Select(label => label.Value));
        PixelScene scene = builder.Build(size.X, size.Y, null, null, options.DefaultTheme);
        int member = scene.Parts.ToList().FindIndex(part => part.Id == "A");
        int group = scene.Parts.ToList().FindIndex(part => part.Id == "Outer");
        (Vector2 Min, Vector2 Max) inner = scene.PartBounds(member);
        (Vector2 Min, Vector2 Max) outer = scene.PartBounds(group);
        Assert.True(inner.Min.X >= outer.Min.X && inner.Min.Y >= outer.Min.Y && inner.Max.X <= outer.Max.X && inner.Max.Y <= outer.Max.Y);
        Assert.All(labels, label => Assert.Equal(member, scene.HitTest(new Vector2(label.X, label.Y), 0)));
        StateNode state = Assert.Single(All<StateNode>(document), node => node.Id.SequenceEqual("A"));
        Assert.True(state.TryGetParent(out _));
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void MultipleShortLabels_CanExceedTheOldSingleLabelTotal() {
        string[] labels = Enumerable.Range(0, 14).Select(i => new string('x', 40) + " " + i).ToArray();
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("stateDiagram-v2\n" + string.Join('\n', labels.Select(label => "A: " + label)));
        PixelGraph? graph = StateLayout.Arrange(document, new PixelLayoutOptions { WrapWidth = 1000 });
        Assert.NotNull(graph);
        var builder = new PixelSceneBuilder();
        graph.Draw(builder, null);
        Assert.Equal(labels, builder.Labels.Select(label => label.Value));
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void CellDescriptions_AreTheHeaderAndTheLinesBelowItsRule() {
        // As Mermaid 13's text draws them, and as the pixel path does: the first description heads the box, the rest below a rule.
        TextScene scene = MermaidDiagram.ArrangeText("stateDiagram-v2\nA: First line\nA: Second line\nA --> B", new TextLayoutOptions { Width = 100 });
        Assert.NotNull(scene);
        Assert.StartsWith("┌─────────────┐\n│ First line  │\n├─────────────┤\n│ Second line │\n└─────────────┘", scene.ToText(CellCharset.Unicode), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("empty-description", DiagnosticCode.EmptyStateLabel)]
    [InlineData("empty-alias", DiagnosticCode.EmptyStateLabel)]
    [InlineData("composite-descriptions", DiagnosticCode.CompositeStateDescriptions)]
    [InlineData("composite-alias", DiagnosticCode.CompositeStateDescriptions)]
    public void InvalidLabels_ReportTheirSourceAndRetainFollowingStatements(string scenario, DiagnosticCode expected) {
        string body = scenario switch {
            "empty-description" => "A:",
            "empty-alias" => "state \"\" as A",
            "composite-descriptions" => "state M {\nA\n}\nM: First\nM: Second",
            _ => "state \"Machine\" as M {\nA\n}\nM: Another title",
        };
        using var context = new MermaidParserContext();
        string source = "stateDiagram-v2\n" + body + "\nRecovered --> Done";
        MermaidDocument document = context.ParseReused(source);
        Diagnostic diagnostic = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal(expected, diagnostic.Code);
        Assert.Equal(DiagnosticSeverity.Error, diagnostic.Severity);
        Assert.InRange(diagnostic.Span.Start, source.IndexOf(body, StringComparison.Ordinal), source.Length - 1);
        Assert.Contains(All<StateNode>(document), node => node.Id.SequenceEqual("Recovered"));
        Assert.Contains(All<StateNode>(document), node => node.Id.SequenceEqual("Done"));
        Assert.Null(OrNull.Arrange(document));
        Assert.Equal(source, document.SourceText);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void MultilineHeaderAndBody_FitTheirOwnStateAndDivider(bool modern) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("stateDiagram-v2\nA: First<br/>Header\nA: Body<br/>Tail\nA --> B");
        PixelGraph? graph = StateLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic, WrapWidth = 100 });
        Assert.NotNull(graph);
        var builder = new PixelSceneBuilder();
        graph.Draw(builder, null);
        GeometryLabel[] labels = builder.Labels.Where(label => label.Value != "B").ToArray();
        Assert.Equal(new[] { "First", "Header", "Body", "Tail" }, labels.Select(label => label.Value));
        LayeredGraph.Item box = graph.Graph.Items[0];
        Assert.All(labels, label => {
            Assert.InRange(label.Left, box.Left, box.Right - label.Width);
            Assert.InRange(label.Y - (label.LineHeight / 2), box.Top - 0.01f, box.Bottom);
            Assert.InRange(label.Y + (label.LineHeight / 2), box.Top, box.Bottom + 0.01f);
        });
        Assert.Contains(builder.Commands, command => command.Kind == PixelCommandKind.StrokeLine
            && command.A.Y > labels[1].Y && command.A.Y < labels[2].Y);
        Assert.Equal(new[] { "First<br/>Header", "Body<br/>Tail" }, All<StateDescription>(document).Select(description => description.Text.ToString()));
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void ReusedContext_DoesNotLeakLabelsIntoAnotherDocument() {
        using var context = new MermaidParserContext();
        PixelScene? first = OrNull.Arrange(context.ParseReused("stateDiagram-v2\nA: First\nA: Second"));
        Assert.NotNull(first);
        PixelScene? second = OrNull.Arrange(context.ParseReused("stateDiagram-v2\nA --> B"));
        Assert.NotNull(second);
        Assert.Equal("A", Assert.Single(second.Parts, part => part.Id == "A").Text);
        Assert.Equal("First\nSecond", Assert.Single(first.Parts, part => part.Id == "A").Text);
        Assert.Equal("A", Assert.Single(All<StateNode>(context.ParseReused("stateDiagram-v2\nA"))).Label.ToString());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void StyledHeaderAndBody_ReachSvgAndCpu(bool modern) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("stateDiagram-v2\nA: Header\nA: Body\nA --> B\nstyle A color:#ff0000,stroke:#0000ff,font-weight:bold");
        var options = new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic };
        PixelGraph? graph = StateLayout.Arrange(document, options);
        Assert.NotNull(graph);
        var builder = new PixelSceneBuilder();
        Vector2 size = graph.Draw(builder, null);
        GeometryLabel[] labels = builder.Labels.Where(label => label.Value != "B").ToArray();
        Assert.Equal(new[] { "Header", "Body" }, labels.Select(label => label.Value));
        Assert.All(labels, label => {
            Assert.Equal(0xff0000, label.Color);
            Assert.True((label.Decoration & LabelDecoration.Bold) != 0);
        });
        PixelScene scene = builder.Build(size.X, size.Y, null, null, options.DefaultTheme);
        var svg = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions()));
        foreach (string value in new[] { "Header", "Body" })
            Assert.Equal("#ff0000", (string?)Assert.Single(svg.Descendants(), element => element.Name.LocalName == "text" && element.Value == value).Attribute("fill"));
        var raster = new RgbaRaster();
        scene.Rasterize(raster, new RasterOptions { Labels = RasterLabels.Bake });
        bool[] found = new bool[2];
        ReadOnlySpan<byte> pixels = raster.Pixels.Span;
        for (int i = 0; i < pixels.Length; i += 4) {
            if (pixels[i] != 255 || pixels[i + 1] != 0 || pixels[i + 2] != 0 || pixels[i + 3] != 255)
                continue;
            Vector2 point = new(i / 4 % raster.Width, i / 4 / raster.Width);
            for (int label = 0; label < labels.Length; label++) {
                found[label] |= point.X >= labels[label].Left - 2 && point.X <= labels[label].Left + labels[label].Width + 2
                    && MathF.Abs(point.Y - labels[label].Y) <= (labels[label].LineHeight / 2) + 2;
            }
        }
        Assert.All(found, Assert.True);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void ControlsInDescriptions_AreDroppedAsMermaidDrawsThem() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("stateDiagram-v2\nA: bad&#7;text\nA: Good");
        Assert.False(document.HasErrors);
        Assert.NotNull(MermaidDiagram.Arrange(document));
        Assert.Empty(document.Diagnostics.ToArray());
    }

    private static List<T> All<T>(MermaidDocument document) where T : struct, ISyntaxNode<T> {
        var result = new List<T>();
        foreach (T node in document.Descendants<T>())
            result.Add(node);
        return result;
    }

    [Theory]
    [InlineData(false, "descriptions")]
    [InlineData(true, "descriptions")]
    [InlineData(false, "alias-first")]
    [InlineData(true, "alias-first")]
    [InlineData(false, "alias-middle")]
    [InlineData(true, "alias-middle")]
    [InlineData(false, "repeated")]
    [InlineData(true, "repeated")]
    public void MultipleLabels_RenderAllAuthoredLinesWithAHeaderDivider(bool modern, string scenario) {
        (string? body, string[]? expected) = scenario switch {
            "alias-first" => ("state \"Alias\" as A\nA: First line\nA: Second line", new[] { "Alias", "First line", "Second line" }),
            "alias-middle" => ("A: First line\nstate \"Alias\" as A\nA: Second line", new[] { "First line", "Alias", "Second line" }),
            "repeated" => ("A: First line\nA: First line", new[] { "First line", "First line" }),
            _ => ("A: First line\nA: Second line", new[] { "First line", "Second line" }),
        };
        using var context = new MermaidParserContext();
        string source = "stateDiagram-v2\n" + body + "\nA --> B";
        MermaidDocument document = context.ParseReused(source);
        Assert.Empty(document.Diagnostics.ToArray());
        PixelGraph? graph = StateLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic });
        Assert.NotNull(graph);
        var builder = new PixelSceneBuilder();
        Vector2 size = graph.Draw(builder, null);
        GeometryLabel[] labels = builder.Labels.Where(label => label.Value != "B").ToArray();
        Assert.Equal(expected, labels.Select(label => label.Value));
        Assert.True(labels[0].Y < labels[1].Y);
        Assert.Contains(builder.Commands, command => command.Kind == PixelCommandKind.StrokeLine
            && MathF.Abs(command.A.Y - command.B.Y) < 0.01f && command.A.Y > labels[0].Y && command.A.Y < labels[1].Y);
        PixelScene scene = builder.Build(size.X, size.Y, null, null, modern ? DiagramTheme.Default : DiagramTheme.Classic);
        ScenePart part = Assert.Single(scene.Parts, part => part.Id == "A");
        Assert.Equal(string.Join('\n', expected), part.Text);
        ScenePart edge = Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Edge);
        Assert.Equal("A", scene.Parts[edge.From].Id);
        Assert.Equal("B", scene.Parts[edge.To].Id);
        Assert.True(edge.Directed);
        Assert.Equal(source, document.SourceText);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void AuthoredLabels_KeepAnOrdinaryStateDespiteChoiceDeclaration(bool alias, bool labelFirst) {
        using var context = new MermaidParserContext();
        string label = alias ? "state \"Label\" as A" : "A: Label";
        const string choice = "state A <<choice>>";
        MermaidDocument document = context.ParseReused("stateDiagram-v2\n" + (labelFirst ? label + "\n" + choice : choice + "\n" + label) + "\nA --> B");
        StateNode state = Assert.Single(All<StateNode>(document), node => node.Id.SequenceEqual("A"));
        Assert.Equal(StateNodeKind.State, state.Kind);
        Assert.Equal("Label", state.Label.ToString());
        Assert.Contains(All<StateDeclaration>(document), declaration => declaration.Stereotype == StateNodeKind.Choice);
        PixelGraph? graph = StateLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default });
        Assert.NotNull(graph);
        Assert.Equal(ShapeKind.RoundedRectangle, graph.Boxes[0].Shape);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    /// <summary>
    /// A described state is its title, 8 px, its description and 8 px round them (diagram-state layout/metrics.ts descGap): 141.3 by
    /// 56.2 in 13.0.0. A larger font does not widen the gap.
    /// </summary>
    [Theory]
    [InlineData("", 56.2f)]
    [InlineData("\nstyle S font-size:28px", 88.4f)]
    public void DescribedState_HasEightPixelsUnderItsTitle(string style, float height) {
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange("stateDiagram-v2\nS : this is a string\nS : this is another string" + style, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
        (Vector2 min, Vector2 max) = scene.PartBounds(0);
        Assert.Equal(height, max.Y - min.Y, 0.1f);
        if (style.Length == 0)
            Assert.Equal(141.3f, max.X - min.X, 0.1f);
    }

    /// <summary>A character reference keeps its semicolon to itself; 13.0.0 ends the text there and makes states of the rest.</summary>
    [Fact]
    public void CharacterReference_IsPartOfTheText() {
        string svg = FlatSvg.EncodeToString(MermaidDiagram.Arrange(
            "stateDiagram-v2\nA: a &lt; b\nA --> B: c &lt; d\nnote right of A: raw &lt; x"), new RasterOptions());
        Assert.All((string[])[">a &lt; b<", ">c &lt; d<", ">raw &lt; x<"], text => Assert.Contains(text, svg, StringComparison.Ordinal));
    }
}
