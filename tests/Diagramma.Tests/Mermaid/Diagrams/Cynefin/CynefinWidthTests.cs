using System.Numerics;
using Diagramma.Imaging;

namespace Diagramma.Tests.Mermaid.Diagrams.Cynefin;

public sealed class CynefinWidthTests {
    private const string Body = "cynefin-beta\ntitle Work\ncomplex\n\"Discovery\"\ncomplicated\n\"Tuning\"\ncomplex --> complicated: \"learn\"";

    [Theory]
    [InlineData(300)]
    [InlineData(600)]
    [InlineData(1200)]
    public void ClassicTransitionCaptions_RemainDistinctAndOwnTheirSourceHits(int width) {
        const string source = "cynefin-beta\ncomplex \"A\"\ncomplicated \"B\"\nclear \"C\"\nchaotic \"D\"\ncomplex --> complicated: \"Learn\"\ncomplicated --> clear: \"Codify\"\nclear --> chaotic: \"Complacency\"\nchaotic --> complex: \"Stabilize\"\nconfusion --> clear: \"Classify\"";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.True(CynefinLayout.Arrange(document, new PixelLayoutOptions { Width = width }, null, out PixelSceneBuilder? builder, out Vector2 size));
        Assert.Empty(document.Diagnostics.ToArray());
        PixelScene scene = builder.Build(size.X, size.Y);
        Assert.Equal(5, scene.Parts.Count(part => part.Kind == ScenePartKind.Edge));
        foreach (ScenePart? edge in scene.Parts.Where(part => part.Kind == ScenePartKind.Edge)) {
            GeometryLabel caption = Assert.Single(builder.Labels, label => label.Value == edge.Text);
            foreach (GeometryLabel other in builder.Labels.Where(label => label != caption)) {
                bool horizontal = caption.Left < other.Left + other.Width + 1 && caption.Left + caption.Width + 1 > other.Left;
                bool vertical = MathF.Abs(caption.Y - other.Y) < ((caption.LineHeight + other.LineHeight) / 2) + 1;
                Assert.False(horizontal && vertical, edge.Text + " must remain distinct from framework, item and other transition text.");
            }
            int hit = scene.HitTest(new Vector2(caption.Left + (caption.Width / 2), caption.Y), 0);
            Assert.InRange(hit, 0, scene.Parts.Count - 1);
            Assert.Equal(edge, scene.Parts[hit]);
            SourceSpan span = Assert.IsType<SourceSpan>(edge.SourceSpan);
            Assert.Contains(edge.Text, source.Substring(span.Start, span.Length));
        }
    }

    [Theory]
    [InlineData(600)]
    [InlineData(300)]
    public void ImplicitModernCanvas_PreservesFrameworkMeaningAtReadableHostWidths(int width) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Body);
        var options = new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default, Width = width };
        Assert.True(CynefinLayout.Arrange(document, options, null, out PixelSceneBuilder? builder, out Vector2 size));
        Assert.Empty(document.Diagnostics.ToArray());
        Assert.InRange(size.X, width / 2f, width + 0.1f);
        Assert.True(builder.Labels.Min(label => label.FontSize) >= 10);
        PixelScene scene = builder.Build(size.X, size.Y);
        Assert.Equal(["complex", "complicated", "clear", "chaotic", "confusion"], scene.Parts.Where(part => part.Kind == ScenePartKind.Group).Select(part => part.Id));
        ScenePart edge = Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Edge);
        Assert.Equal("complex", scene.Parts[edge.From].Id);
        Assert.Equal("complicated", scene.Parts[edge.To].Id);
        Assert.Equal("learn", edge.Text);
        Assert.Equal("complex --> complicated: \"learn\"", Body.Substring(edge.SourceSpan!.Value.Start, edge.SourceSpan.Value.Length));
        foreach (string value in new[] { "Complex", "Complicated", "Clear", "Chaotic", "Confusion", "Discovery", "Tuning" })
            Assert.Contains(builder.Labels, label => label.Value == value);
        var domains = scene.Parts.Select((part, index) => (part, index)).Where(item => item.part.Kind == ScenePartKind.Group).ToDictionary(item => item.part.Id, item => scene.PartBounds(item.index));
        Assert.True(domains["complex"].Min.X < domains["complicated"].Min.X);
        Assert.True(domains["complex"].Min.Y < domains["chaotic"].Min.Y);
        Assert.True(domains["complicated"].Min.Y < domains["clear"].Min.Y);
        Assert.InRange(domains["confusion"].Min.X, domains["complex"].Min.X, domains["clear"].Max.X);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ExplicitCanvasAndWideHints_RetainTheirOriginalOutput(bool explicitCanvas) {
        string source = (explicitCanvas ? "%%{init:{\"cynefin\":{\"width\":900,\"height\":700,\"padding\":20}}}%%\n" : "") + Body;
        var options = new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default };
        PixelScene baseline = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, options));
        PixelScene hinted = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, options with { Width = explicitCanvas ? 300 : 1200 }));
        Assert.Equal(SvgEncoder.EncodeToString(baseline, new RasterOptions()), SvgEncoder.EncodeToString(hinted, new RasterOptions()));
    }

    [Theory]
    [InlineData("dense", 300)]
    [InlineData("dense", 600)]
    [InlineData("transitions", 300)]
    [InlineData("transitions", 600)]
    public void TransitionCaptions_AvoidFrameworkTextAndItemBadges(string mode, int width) {
        string source = mode == "dense"
            ? "cynefin-beta\n" + string.Join('\n', new[] { "complex", "complicated", "clear", "chaotic", "confusion" }.Select(domain => domain + "\n" + string.Join('\n', Enumerable.Range(0, domain == "confusion" ? 7 : 5).Select(i => "\"Task " + i + " in " + domain + "\"")))) + "\ncomplex --> complicated: \"Learn\"\nconfusion --> clear: \"Classify\""
            : "cynefin-beta\ncomplex \"A\"\ncomplicated \"B\"\nclear \"C\"\nchaotic \"D\"\ncomplex --> complicated: \"Learn\"\ncomplicated --> clear: \"Codify\"\nclear --> chaotic: \"Complacency\"\nchaotic --> complex: \"Stabilize\"\nconfusion --> clear: \"Classify\"";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.True(CynefinLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default, Width = width }, null, out PixelSceneBuilder? builder, out Vector2 size));
        Assert.Empty(document.Diagnostics.ToArray());
        Assert.InRange(size.X, width / 2f, width + 0.1f);
        PixelScene scene = builder.Build(size.X, size.Y);
        foreach (ScenePart? edge in scene.Parts.Where(part => part.Kind == ScenePartKind.Edge)) {
            GeometryLabel caption = Assert.Single(builder.Labels, label => label.Value == edge.Text);
            foreach (GeometryLabel other in builder.Labels.Where(label => label != caption)) {
                bool horizontal = caption.Left < other.Left + other.Width + 1 && caption.Left + caption.Width + 1 > other.Left;
                bool vertical = MathF.Abs(caption.Y - other.Y) < ((caption.LineHeight + other.LineHeight) / 2) + 1;
                Assert.False(horizontal && vertical, "A transition caption must remain distinct from framework and item text.");
            }
            int hit = scene.HitTest(new Vector2(caption.Left + (caption.Width / 2), caption.Y), 0);
            Assert.InRange(hit, 0, scene.Parts.Count - 1);
            Assert.Equal(edge, scene.Parts[hit]);
            SourceSpan span = Assert.IsType<SourceSpan>(edge.SourceSpan);
            Assert.Contains("-->", source.Substring(span.Start, span.Length));
        }
    }

    [Theory]
    [InlineData(300)]
    [InlineData(600)]
    public void ConfusionBadgesAndOverflow_StayInsideTheirMeasuredEllipse(int width) {
        string source = "cynefin-beta\nconfusion\n" + string.Join('\n', Enumerable.Range(0, 7).Select(i => "\"Unknown " + i + "\""));
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.True(CynefinLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default, Width = width }, null, out PixelSceneBuilder? builder, out Vector2 size));
        Assert.Empty(document.Diagnostics.ToArray());
        PixelCommand ellipse = Assert.Single(builder.Commands, command => command.Kind == PixelCommandKind.StrokeEllipse);
        PixelScene scene = builder.Build(size.X, size.Y);
        (ScenePart part, int index)[] badges = scene.Parts.Select((part, index) => (part, index)).Where(item => item.part.Kind == ScenePartKind.Node).ToArray();
        Assert.Equal(4, badges.Length);
        Assert.Contains(badges, item => item.part.Text.Contains("+4 more", StringComparison.Ordinal) && item.part.Text.Contains("Unknown 6", StringComparison.Ordinal));
        foreach ((ScenePart _, int index) in badges) {
            (Vector2 min, Vector2 max) = scene.PartBounds(index);
            foreach (Vector2 point in new[] { min, max, new Vector2(min.X, max.Y), new Vector2(max.X, min.Y) }) {
                float x = (point.X - ellipse.A.X) / ellipse.B.X, y = (point.Y - ellipse.A.Y) / ellipse.B.Y;
                Assert.True((x * x) + (y * y) <= 1.001f, "Every confusion badge corner must lie within the confusion region.");
            }
        }
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void FittedFramework_PreservesDescriptionVisibilityFontContextAndOriginalItems(bool descriptions, bool monospace) {
        string source = "%%{init:{\"cynefin\":{\"showDomainDescriptions\":" + (descriptions ? "true" : "false") + "}}}%%\ncynefin-beta\ncomplex \"Experiment\"\ncomplicated \"Analyze\"\nclear \"Routine\"\nchaotic \"Act\"\nconfusion \"Investigate\"";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        var font = new LabelFont { Kind = monospace ? LabelFontKind.Monospace : LabelFontKind.Sans, Size = monospace ? 20 : 16 };
        LayoutSettings options = ThemeReader.Apply(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default, Font = font, Width = 300 });
        Assert.True(CynefinLayout.Arrange(document, options, null, out PixelSceneBuilder? builder, out Vector2 size));
        Assert.Empty(document.Diagnostics.ToArray());
        Assert.InRange(size.X, 250, monospace ? 450 : 300.1f);
        Assert.Equal(descriptions, builder.Labels.Any(label => label.Value.Contains("Respond", StringComparison.Ordinal)));
        foreach (string value in new[] { "Experiment", "Analyze", "Routine", "Act", "Investigate" }) {
            GeometryLabel label = Assert.Single(builder.Labels, label => label.Value == value);
            Assert.Equal(12 * font.Size / 16, label.FontSize);
            Assert.Equal(font.Family, label.FontFamily);
        }
        PixelScene scene = builder.Build(size.X, size.Y);
        Assert.Equal(["Experiment", "Analyze", "Routine", "Act", "Investigate"], scene.Parts.Where(part => part.Kind == ScenePartKind.Node).Select(part => part.Text));
        Assert.All(scene.Parts.Where(part => part.Kind == ScenePartKind.Node), part => {
            SourceSpan span = Assert.IsType<SourceSpan>(part.SourceSpan);
            Assert.Contains(part.Text, source.Substring(span.Start, span.Length));
        });
    }

    [Theory]
    [InlineData(300)]
    [InlineData(600)]
    public void WrappedIdentifiers_RetainTheirOriginalSemanticTextAndSourceRange(int width) {
        string value = string.Concat(Enumerable.Repeat("IdentifierSegment", 16));
        string source = "cynefin-beta\ncomplex \"" + value + "\"";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.True(CynefinLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default, Width = width }, null, out PixelSceneBuilder? builder, out Vector2 size));
        Assert.Empty(document.Diagnostics.ToArray());
        PixelScene scene = builder.Build(size.X, size.Y);
        ScenePart part = Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Node);
        Assert.Equal(value, part.Text);
        Assert.Contains(value, source.Substring(part.SourceSpan!.Value.Start, part.SourceSpan.Value.Length));
        string visible = string.Concat(builder.Labels.Where(label => label.Value.StartsWith("Identifier", StringComparison.Ordinal) || value.Contains(label.Value, StringComparison.Ordinal)).Where(label => label.FontSize == 12).Select(label => label.Value));
        Assert.Equal(value, visible);
        Assert.InRange(size.X, width / 2f, width + 0.1f);
    }

    /// <summary>A transition's caption stands in or beside the area of confusion, never on its outline.</summary>
    [Theory]
    [InlineData("complex\n\"Probe\"\ncomplex --> clear : \"stabilise\"", "stabilise")]
    [InlineData("confusion --> chaotic : \"x\"\ncomplex --> clear : \"diagonal\"", "diagonal")]
    public void NarrowCaptions_StayOffTheOutlineOfConfusion(string body, string caption) {
        using var context = new MermaidParserContext();
        Assert.True(CynefinLayout.Arrange(context.ParseReused("cynefin-beta\n" + body), new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default, Width = 300 }, null, out PixelSceneBuilder? builder, out _));
        GeometryLabel label = Assert.Single(builder.Labels, label => label.Value == caption);
        PixelCommand outline = Assert.Single(builder.Commands, command => command.Kind == PixelCommandKind.StrokeEllipse);
        var near = Vector2.Abs(new Vector2(label.Left + (label.Width / 2), label.Y) - outline.A);
        var half = new Vector2(label.Width / 2, label.FontSize * 0.35f);
        float inside = (Vector2.Max(near - half, Vector2.Zero) / outline.B).Length(), outside = ((near + half) / outline.B).Length();
        Assert.False(inside < 1 && outside > 1);
    }
}
