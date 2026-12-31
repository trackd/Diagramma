using System.Numerics;
using System.Xml.Linq;
using Diagramma.Tests.Mermaid.Diagrams.Railroad;

namespace Diagramma.Tests.Mermaid.Diagrams.Wardley;

public sealed class WardleyWidthTests {
    private const string Body = "wardley-beta\ntitle Tea\nanchor User [0.95, 0.63]\ncomponent Tea [0.79, 0.61]\ncomponent Kettle [0.43, 0.35]\nUser -> Tea\nTea -> Kettle";

    [Theory]
    [InlineData(false, 300)]
    [InlineData(false, 600)]
    [InlineData(true, 300)]
    [InlineData(true, 600)]
    public void ImplicitMaps_FitHostWidthAndSeparateStageCaptions(bool modern, int width) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Body);
        var options = new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic, Width = width };
        Assert.True(WardleyLayout.Arrange(document, options, null, out PixelSceneBuilder? builder, out Vector2 size));
        Assert.Empty(document.Diagnostics.ToArray());
        Assert.InRange(size.X, width / 2f, width + 0.1f);
        PixelCommand axis = builder.Commands.First(command => command.Kind == PixelCommandKind.StrokeLine && command.A.X == command.B.X);
        PixelCommand floor = builder.Commands.First(command => command.Kind == PixelCommandKind.StrokeLine && command.A.Y == command.B.Y);
        PixelCommand[] circles = builder.Commands.Where(command => command.Kind == PixelCommandKind.StrokeEllipse).ToArray();
        Assert.Equal(2, circles.Length);
        Assert.Equal(axis.A.X + (0.61f * (floor.B.X - floor.A.X)), circles[0].A.X, 2);
        Assert.Equal(axis.B.Y - (0.79f * (axis.B.Y - axis.A.Y)), circles[0].A.Y, 2);
        Assert.Equal(axis.A.X + (0.35f * (floor.B.X - floor.A.X)), circles[1].A.X, 2);
        Assert.Equal(axis.B.Y - (0.43f * (axis.B.Y - axis.A.Y)), circles[1].A.Y, 2);
        foreach (IGrouping<float, GeometryLabel> row in builder.Labels.Where(label => label.Y > floor.A.Y).GroupBy(label => label.Y)) {
            GeometryLabel[] labels = row.OrderBy(label => label.Left).ToArray();
            for (int i = 1; i < labels.Length; i++)
                Assert.True(labels[i].Left >= labels[i - 1].Left + labels[i - 1].Width + 1, "Stage captions need separate measured columns.");
        }
        string text = string.Concat(builder.Labels.Select(label => label.Value.Replace(" ", "", StringComparison.Ordinal)));
        foreach (string value in new[] { "Genesis", "CustomBuilt", "Product", "Commodity", "Evolution", "Visibility", "User", "Tea", "Kettle" })
            Assert.Contains(value, text);
        foreach (string value in new[] { "Genesis", "Product", "Commodity" })
            Assert.Contains(builder.Labels, label => label.Value == value);
        PixelScene scene = builder.Build(size.X, size.Y);
        Assert.Equal(["User", "Tea", "Kettle"], scene.Parts.Where(part => part.Kind != ScenePartKind.Edge).Select(part => part.Text));
        Assert.All(scene.Parts, part => Assert.True(part.SourceSpan.HasValue));
        Assert.All(builder.Labels, label => {
            if (label.Rotation == 0) {
                Assert.InRange(label.Left, -0.5f, size.X);
                Assert.InRange(label.Left + label.Width, 0, size.X + 0.5f);
                Assert.InRange(label.Y - (label.LineHeight / 2), -0.5f, size.Y);
                Assert.InRange(label.Y + (label.LineHeight / 2), 0, size.Y + 0.5f);
            }
            else {
                Assert.Equal(-90, label.Rotation);
                Assert.InRange(label.X - (label.LineHeight / 2), -0.5f, size.X);
                Assert.InRange(label.X + (label.LineHeight / 2), 0, size.X + 0.5f);
                Assert.InRange(label.Y - (label.Width / 2), -0.5f, size.Y);
                Assert.InRange(label.Y + (label.Width / 2), 0, size.Y + 0.5f);
            }
        });
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void AuthoredCanvasAndWideHints_RetainTheirOriginalGeometry(bool modern, bool authored) {
        string source = authored ? Body + "\nsize [800, 500]" : Body;
        var options = new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic };
        PixelScene baseline = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, options));
        PixelScene hinted = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, options with { Width = authored ? 300 : 1200 }));
        Assert.Equal(FlatSvg.EncodeToString(baseline, new RasterOptions()), FlatSvg.EncodeToString(hinted, new RasterOptions()));
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void ExistingHitParts_RetainTheirExactDeclarationOwners(bool modern, bool crlf) {
        string source = "%% 📐 original UTF-16 ranges\n" + RailroadWardleyTests.Map;
        if (crlf)
            source = source.Replace("\n", "\r\n", StringComparison.Ordinal);
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions {
            DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic,
            Width = 300,
        }));
        Assert.Empty(document.Diagnostics.ToArray());
        Assert.All(scene.Parts, part => {
            SourceSpan span = Assert.IsType<SourceSpan>(part.SourceSpan);
            Assert.InRange(span.Start, 0, source.Length - 1);
            Assert.InRange(span.End, span.Start + 1, source.Length);
        });
        ScenePart pipeline = Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Group && part.Text == "Power");
        Assert.StartsWith("pipeline Power", Slice(pipeline));
        Assert.StartsWith("note ", Slice(Assert.Single(scene.Parts, part => part.Text == "Faster")));
        Assert.StartsWith("accelerator ", Slice(Assert.Single(scene.Parts, part => part.Text == "Funding")));
        Assert.StartsWith("deaccelerator ", Slice(Assert.Single(scene.Parts, part => part.Text == "Rules")));
        Assert.StartsWith("annotation 1", Slice(Assert.Single(scene.Parts, part => part.Text == "1. Watch")));
        ScenePart relationship = Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Edge && part.Text == "boils");
        Assert.Equal("Cup of Tea +'boils'> Kettle", Slice(relationship));
        Assert.Equal(source.IndexOf("Cup of Tea +'boils'> Kettle", StringComparison.Ordinal), relationship.SourceSpan!.Value.Start);

        string Slice(ScenePart part) {
            return source.Substring(part.SourceSpan!.Value.Start, part.SourceSpan.Value.Length);
        }
    }

    [Theory]
    [InlineData(false, false, 300)]
    [InlineData(false, true, 300)]
    [InlineData(true, false, 300)]
    [InlineData(true, true, 300)]
    [InlineData(false, false, 1200)]
    [InlineData(false, true, 1200)]
    [InlineData(true, false, 1200)]
    [InlineData(true, true, 1200)]
    public void MeasuredStageRoles_KeepWrappedCaptionsBelowThePlot(bool modern, bool uneven, int width) {
        string stages = uneven ? "evolution Exploration@0.1 -> Custom@0.45 / Pilot -> Product@0.75 -> Commodity@1.0\n" : "";
        string source = "%%{init: {\"wardley-beta\":{\"axisFontSize\":24,\"labelFontSize\":18,\"showGrid\":true}}}%%\nwardley-beta\ntitle Read this longer strategy title without losing visibility or evolution\n" + stages + "component Service [0.5, 0.5]";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        LayoutSettings options = ThemeReader.Apply(document, new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic, Width = width });
        Assert.True(WardleyLayout.Arrange(document, options, null, out PixelSceneBuilder? builder, out Vector2 size));
        Assert.Empty(document.Diagnostics.ToArray());
        Assert.InRange(size.X, 200, width + 0.1f);
        PixelCommand floor = builder.Commands.First(command => command.Kind == PixelCommandKind.StrokeLine && command.Width == PixelScene.LinePixel && command.A.Y == command.B.Y);
        GeometryLabel[] stageLabels = builder.Labels.Where(label => label.Y > floor.A.Y && label.Value != "Evolution").ToArray();
        Assert.NotEmpty(stageLabels);
        Assert.All(stageLabels, label => Assert.Equal(22, label.FontSize));
        GeometryLabel evolution = Assert.Single(builder.Labels, label => label.Value == "Evolution");
        Assert.Equal(24, evolution.FontSize);
        Assert.All(stageLabels, label => Assert.True(label.Y + (label.LineHeight / 2) + 1 <= evolution.Y - (evolution.LineHeight / 2)));
        Assert.InRange(evolution.Y + (evolution.LineHeight / 2), 0, size.Y);
        Assert.Equal(18, Assert.Single(builder.Labels, label => label.Value == "Service").FontSize);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void OversizedAutomaticNames_WrapWithoutLosingGraphemesOrSourceIdentity(bool modern, bool anchor) {
        string name = string.Concat(Enumerable.Repeat("LongLabel👩‍💻", 16));
        string source = "wardley-beta\n" + (anchor ? "anchor" : "component") + " \"" + name + "\" [0.5, 0.5]";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        var options = new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic, Width = 300 };
        Assert.True(WardleyLayout.Arrange(document, options, null, out PixelSceneBuilder? builder, out Vector2 size));
        Assert.Empty(document.Diagnostics.ToArray());
        PixelCommand vertical = builder.Commands.First(command => command.Kind == PixelCommandKind.StrokeLine && command.A.X == command.B.X);
        GeometryLabel[] labels = builder.Labels.Where(label => label.Rotation == 0 && label.Y > vertical.A.Y && label.Y < vertical.B.Y).ToArray();
        Assert.True(labels.Length > 1);
        Assert.Equal(name, string.Concat(labels.Select(label => label.Value)));
        Assert.All(labels, label => {
            Assert.InRange(label.Left, 0, size.X);
            Assert.InRange(label.Left + label.Width, 0, size.X + 0.5f);
            Assert.False(char.IsLowSurrogate(label.Value[0]));
            Assert.False(char.IsHighSurrogate(label.Value[^1]));
            Assert.DoesNotContain(label.Value[0], new[] { '\u200D', '\uFE0F' });
        });
        ScenePart part = Assert.Single(builder.Build(size.X, size.Y).Parts);
        Assert.Equal(name, part.Text);
        SourceSpan span = Assert.IsType<SourceSpan>(part.SourceSpan);
        Assert.Equal(source["wardley-beta\n".Length..], source.Substring(span.Start, span.Length));
    }

    [Theory]
    [InlineData("entities")]
    [InlineData("markdown")]
    [InlineData("html")]
    [InlineData("quotes")]
    public void ReferenceLookup_DecodesSpecialNamesOnlyWhenNeeded(string mode) {
        (string written, string expected) = mode switch {
            "entities" => ("A &amp; B", "A & B"),
            "markdown" => ("`**Name**`", "`**Name**`"), // an id is the name as written, as in Mermaid 13
            "html" => ("<b>Name</b>", "Name"),
            "quotes" => ("A \\\"B\\\"", "A \"B\""),
            _ => throw new ArgumentOutOfRangeException(nameof(mode)),
        };
        string source = "wardley-beta\ncomponent \"" + written + "\" [0.5, 0.3]\ncomponent Target [0.5, 0.8]\n\"" + written + "\" -> Target";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { Width = 300 }));
        Assert.Empty(document.Diagnostics.ToArray());
        ScenePart edge = Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Edge);
        Assert.Equal(expected, scene.Parts[edge.From].Id);
        Assert.Equal("Target", scene.Parts[edge.To].Id);
        Assert.Equal(source[(source.LastIndexOf('\n') + 1)..], source.Substring(edge.SourceSpan!.Value.Start, edge.SourceSpan.Value.Length));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ReferenceLookup_PrefersCanonicalPipelineIdsOverEarlierDisplayNames(bool modern) {
        const string source = "wardley-beta\ncomponent FirstParent [0.5, 0.3]\ncomponent SecondParent [0.5, 0.7]\ncomponent Target [0.9, 0.5]\npipeline FirstParent {\ncomponent SecondParent_Child [0.4]\n}\npipeline SecondParent {\ncomponent Child [0.8]\n}\nSecondParent_Child -> Target";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic, Width = 300 }));
        Assert.Empty(document.Diagnostics.ToArray());
        ScenePart edge = Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Edge);
        Assert.Equal("SecondParent_Child", scene.Parts[edge.From].Id);
        Assert.Equal("Child", scene.Parts[edge.From].Text);
        Assert.Equal("Target", scene.Parts[edge.To].Id);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ReopenedNames_KeepTheFinalDeclarationAndRetargetItsRelationships(bool modern) {
        const string source = "wardley-beta\ncomponent Repeat [0.1, 0.1]\ncomponent Target [0.5, 0.9]\ncomponent Repeat [0.8, 0.2]\nRepeat -> Target";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic, Width = 300 }));
        Assert.Empty(document.Diagnostics.ToArray());
        ScenePart repeated = Assert.Single(scene.Parts, part => part.Id == "Repeat");
        Assert.Equal(source.IndexOf("component Repeat [0.8", StringComparison.Ordinal), repeated.SourceSpan!.Value.Start);
        ScenePart edge = Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Edge);
        Assert.Equal(repeated, scene.Parts[edge.From]);
        Assert.Equal("Target", scene.Parts[edge.To].Id);
    }

    [Fact]
    public void Mermaid13_TheLastEvolutionWins() {
        // e2e wardley/nightly-check/parser-evolution-last-wins.mmd: only the second `evolution`'s stages are drawn.
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("wardley-beta\nevolution A@0.25 -> B -> C@0.75 -> D\ncomponent A [0.5, 0.5]\nevolution Genesis / Concept -> Custom@0.4 / Emerging -> Product");
        Assert.True(WardleyLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }, null, out PixelSceneBuilder? builder, out _));
        string[] labels = [.. builder.Labels.Select(static label => label.Value)];
        Assert.Contains("Genesis / Concept", labels);
        Assert.Contains("Custom / Emerging", labels);
        Assert.Contains("Product", labels);
        Assert.DoesNotContain("B", labels);
        Assert.DoesNotContain("D", labels);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ManyStageCaptions_UseBoundedPackingWithoutDroppingWords(bool modern) {
        string[] names = Enumerable.Range(0, 20).Select(index => "Stage" + index.ToString("D2", System.Globalization.CultureInfo.InvariantCulture)).ToArray();
        string source = "wardley-beta\nevolution " + string.Join(" -> ", names) + "\ncomponent Service [0.5, 0.5]";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.True(WardleyLayout.Arrange(document, new PixelLayoutOptions {
            DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic,
            Width = 300,
        }, null, out PixelSceneBuilder? builder, out Vector2 size));
        Assert.Empty(document.Diagnostics.ToArray());
        GeometryLabel[] captions = builder.Labels.Where(label => label.Value.StartsWith("Stage", StringComparison.Ordinal)).ToArray();
        Assert.Equal(names, captions.Select(label => label.Value));
        for (int i = 0; i < captions.Length; i++) {
            GeometryLabel a = captions[i];
            Assert.InRange(a.Left, 0, size.X);
            Assert.InRange(a.Left + a.Width, 0, size.X + 0.5f);
            for (int j = i + 1; j < captions.Length; j++) {
                GeometryLabel b = captions[j];
                bool horizontal = a.Left < b.Left + b.Width + 1 && a.Left + a.Width + 1 > b.Left;
                bool vertical = MathF.Abs(a.Y - b.Y) < ((a.LineHeight + b.LineHeight) / 2) + 1;
                Assert.False(horizontal && vertical, "Whole stage words must occupy distinct measured areas.");
            }
        }
    }

    // docs/syntax/wardley.md#3 and #19: 13.0.0 keeps a label or note beside its point and grows the canvas (layout.ts boundsOf).
    [Theory]
    [InlineData("component \"User Need\" [0.90, 0.95]", 900, 819.8f)]
    [InlineData("component \"A need with a longer name\" [0.90, 0.99]", 971, 852)]
    public void Labels_StayBesideTheirPointAndTheCanvasGrows(string statement, int width, float left) {
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange("wardley-beta\n" + statement, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
        string svg = FlatSvg.EncodeToString(scene, new RasterOptions());
        XElement root = XDocument.Parse(svg).Root!;
        Assert.InRange(float.Parse(root.Attribute("width")!.Value, System.Globalization.CultureInfo.InvariantCulture), width - 3, width + 3);
        XElement label = root.Descendants().Single(element => element.Name.LocalName == "text" && element.Value.Contains("need", StringComparison.OrdinalIgnoreCase));
        Assert.Equal(left, float.Parse(label.Attribute("x")!.Value, System.Globalization.CultureInfo.InvariantCulture), 1f);
    }

    /// <summary>The canvas grows for a name, an arrow or a note at its right end as far as the host's width goes; past that the name stands on the other side.</summary>
    [Theory]
    [InlineData("component \"A need with a longer name\" [0.90, 0.99]")]
    [InlineData("accelerator Fast [0.5, 0.99]")]
    [InlineData("note \"A long note that goes on\" [0.5, 0.95]")]
    public void WideHost_LetsTheCanvasGrow(string statement) {
        string Draw(float? width) {
            return FlatSvg.EncodeToString(Assert.IsType<PixelScene>(MermaidDiagram.Arrange("wardley-beta\n" + statement,
            new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default, Width = width })), new RasterOptions());
        }

        float Width(string svg) {
            return float.Parse(XDocument.Parse(svg).Root!.Attribute("width")!.Value, System.Globalization.CultureInfo.InvariantCulture);
        }

        Assert.True(Width(Draw(null)) > 902);
        Assert.Equal(Draw(null), Draw(1200));
        Assert.Equal(900, Width(Draw(902)), 1f);
    }

    /// <summary>A dashed line between two stages is open where a label lies on it, and whole elsewhere.</summary>
    [Fact]
    public void StageLines_LeaveTheLabelsFree() {
        XNamespace ns = "http://www.w3.org/2000/svg";
        XElement Draw(string body) {
            return XDocument.Parse(FlatSvg.EncodeToString(Assert.IsType<PixelScene>(
            MermaidDiagram.Arrange("wardley-beta\n" + body, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default })), new RasterOptions())).Root!;
        }

        int Dashed(XElement root) {
            return root.Descendants().Count(static element => (string?)element.Attribute("stroke-dasharray") == "5 5");
        }

        Assert.Equal(3, Dashed(Draw("component A [0.5, 0.05]")));
        Assert.Equal(4, Dashed(Draw("component Campfire Kettle [0.5, 0.2]")));
        Assert.Contains(Draw("component Campfire Kettle [0.5, 0.2]").Descendants(ns + "text"), static text => text.Value == "Campfire Kettle");
    }

    /// <summary>In a map narrower than Mermaid 13's no name lies on another, on a link or on a pipeline's frame.</summary>
    [Theory]
    [InlineData("title Test Anchors\nanchor Business [0.95, 0.63]\nanchor Public [0.95, 0.78]\ncomponent Tea [0.63, 0.81]")]
    [InlineData("title Notes\n\ncomponent API [0.60, 0.70]\ncomponent Database [0.40, 0.50]\n\nAPI -> Database\n\nnote \"Critical decision point\" [0.65, 0.55]\nnote \"High risk area\" [0.40, 0.35]")]
    [InlineData("component Database [0.40, 0.60]\npipeline Database {\ncomponent \"File System\" [0.25]\ncomponent \"SQL DB\" [0.50]\ncomponent \"NoSQL\" [0.70]\ncomponent \"Cloud DB\" [0.85]\n}")]
    public void NarrowMaps_KeepTheirNamesApartAndOffTheLines(string body) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("wardley-beta\n" + body);
        Assert.True(WardleyLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default, Width = 300 }, null, out PixelSceneBuilder? builder, out Vector2 size));
        PixelScene scene = builder.Build(size.X, size.Y);
        float floor = builder.Commands.First(command => command.Kind == PixelCommandKind.StrokeLine && command.A.Y == command.B.Y).A.Y;
        GeometryLabel[] names = builder.Labels.Where(label => label.Rotation == 0 && label.Y < floor).ToArray();
        for (int i = 0; i < names.Length; i++) {
            for (int j = i + 1; j < names.Length; j++) {
                bool across = names[i].Left < names[j].Left + names[j].Width && names[j].Left < names[i].Left + names[i].Width;
                Assert.False(across && MathF.Abs(names[i].Y - names[j].Y) < names[i].FontSize, names[i].Value + " over " + names[j].Value);
            }
            float low = names[i].Y - (names[i].FontSize * 0.35f), high = names[i].Y + (names[i].FontSize * 0.35f);
            for (int part = 0; part < scene.Parts.Count; part++) {
                (Vector2 min, Vector2 max) = scene.PartBounds(part);
                if (scene.Parts[part].Kind == ScenePartKind.Group && scene.Parts[part].Id.Length == 0)
                    Assert.False(names[i].Left < max.X && names[i].Left + names[i].Width > min.X && ((low < min.Y && high > min.Y) || (low < max.Y && high > max.Y)), names[i].Value + " on the frame");
            }
        }
        if (body.Contains("->", StringComparison.Ordinal)) {
            // The link comes from the upper right, so the name of its lower end stands left of it.
            int lower = scene.Parts.ToList().FindIndex(static part => part.Text == "Database");
            GeometryLabel database = names.Single(static label => label.Value == "Database");
            Assert.True(database.Left + database.Width < scene.PartBounds(lower).Max.X);
        }
    }

    /// <summary>The box with the annotations' texts covers what lies under it: a name that would be there stands on the other side of its circle.</summary>
    [Fact]
    public void ANameUnderTheAnnotations_StandsBesideTheBox() {
        const string body = "component SQL b [0.05, 0.73]\ncomponent Far [0.6, 0.2]\nannotation 1,[0.8, 0.8] \"a title\"\nannotation 2,[0.07, 0.28] \"text\"\n";
        static GeometryLabel Name(string source) {
            using var context = new MermaidParserContext();
            MermaidDocument document = context.ParseReused("wardley-beta\n" + source);
            Assert.True(WardleyLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }, null, out PixelSceneBuilder? builder, out _));
            return Assert.Single(builder.Labels, label => label.Value == "SQL b");
        }
        GeometryLabel free = Name(body), moved = Name("annotations [0.20, 0.77]\n" + body);
        Assert.True(moved.Left + moved.Width < free.Left);
        // One the author placed stays there.
        Assert.Equal(Name(body.Replace("0.73]", "0.73] label [12, -12]")).Left, Name("annotations [0.20, 0.77]\n" + body.Replace("0.73]", "0.73] label [12, -12]")).Left);
    }

    private static GeometryLabel[] Narrow(string body, float width, out Vector2 size) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("wardley-beta\n" + body);
        Assert.True(WardleyLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default, Width = width }, null, out PixelSceneBuilder? builder, out size));
        return [.. builder.Labels];
    }

    private static bool Across(in GeometryLabel first, in GeometryLabel second) =>
        first.Left < second.Left + second.Width && second.Left < first.Left + first.Width && MathF.Abs(first.Y - second.Y) < first.FontSize;

    /// <summary>A name at the left end of a narrow map keeps off the name written up its side.</summary>
    [Fact]
    public void NarrowMap_NameAtTheLeftEnd_LeavesTheAxisNameFree() {
        GeometryLabel[] labels = Narrow("component Cache [0.50, 0.0]\ncomponent Audit [0.88, 0.76]\ncomponent Web [0.1, 0.76]\nCache -> Audit\nCache -> Web\n", 600, out _);
        GeometryLabel cache = Assert.Single(labels, static label => label.Value == "Cache"), axis = Assert.Single(labels, static label => label.Value == "Visibility");
        // Written upwards, so its line height is its breadth.
        Assert.True(cache.Left > axis.Left + (axis.Width / 2) + (axis.LineHeight / 2) || MathF.Abs(cache.Y - axis.Y) > (axis.Width + cache.LineHeight) / 2, $"at {cache.Left}, {cache.Y}");
    }

    /// <summary>The annotations' texts wrap into a narrow map: the box began left of the canvas, and the words there were cut.</summary>
    [Fact]
    public void NarrowMap_AnnotationsWrap_InsideTheCanvas() {
        GeometryLabel[] labels = Narrow("component A [0.8, 0.3]\nannotation 1,[0.5, 0.5] \"Words enough that they have to wrap somewhere or run out of the narrow map\"\nannotation 2,[0.3, 0.3] \"Short\"\nannotations [0.4, 0.4]\n", 300, out Vector2 size);
        GeometryLabel[] lines = [.. labels.Where(static label => label.Value.StartsWith("1. ", StringComparison.Ordinal) || label.Value.EndsWith("map", StringComparison.Ordinal) || label.Value == "2. Short")];
        Assert.Equal(3, lines.Length);
        Assert.All(lines, line => Assert.True(line.Left >= 0 && line.Left + line.Width <= size.X, line.Value));
        Assert.True(lines[2].Y > lines[1].Y);
    }

    /// <summary>A name its author moved stays there in a narrow map, but not on another name that only lies there as the map is narrow.</summary>
    [Fact]
    public void NarrowMap_MovedName_GivesWayToAnother() {
        const string body = "component Payment provider [0.68, 0.10] label [0, 4]\ncomponent Mail [0.64, 0.22] label [-6, -4]\n";
        GeometryLabel[] labels = Narrow(body, 600, out _);
        Assert.False(Across(Assert.Single(labels, static label => label.Value == "Payment provider"), Assert.Single(labels, static label => label.Value == "Mail")));
        // Alone it is where the author put it.
        GeometryLabel alone = Assert.Single(Narrow("component Mail [0.64, 0.22] label [-6, -4]\n", 600, out _), static label => label.Value == "Mail");
        GeometryLabel mail = Assert.Single(labels, static label => label.Value == "Mail");
        Assert.Equal(alone.Left, mail.Left, 0.01f);
    }

    /// <summary>The caption under an arrow at the map's side stays on it, and one wider than the map breaks.</summary>
    [Theory]
    [InlineData("0.98", "Payment provider")]
    [InlineData("0.01", "Payment provider")]
    [InlineData("0.98", "https://a.example/b?c=d&e=f")]
    [InlineData("0.5", "Averyveryverylongwordwithoutanyplacetobreakitanywhereatallinthismap")]
    public void ArrowCaptions_StayOnTheMap(string evolution, string caption) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused($"wardley-beta\ncomponent A [0.5, 0.5]\naccelerator \"{caption}\" [0.6, {evolution}]\ndeaccelerator \"{caption}\" [0.3, {evolution}]");
        Assert.True(WardleyLayout.Arrange(document, new PixelLayoutOptions { Width = 300 }, null, out PixelSceneBuilder? builder, out Vector2 size));
        GeometryLabel[] lines = [.. builder.Labels.Where(static label => label.Decoration.HasFlag(LabelDecoration.Bold) && label.Value is not ("Evolution" or "Visibility"))];
        Assert.Equal(caption + caption, string.Concat(lines.Select(static label => label.Value)));
        Assert.All(lines, line => Assert.InRange(line.Left, 0, size.X - line.Width));
    }

    /// <summary>A link's label that would leave the map moves along its line.</summary>
    [Fact]
    public void LinkLabels_StayOnTheMap() {
        const string text = "Averyveryverylongwordwithoutanyplacetobreakitanywhere";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused($"wardley-beta\ncomponent API [0.81, 0.69]\ncomponent Billing [0.66, 0.51]\ncomponent Login [0.24, 0.72]\ncomponent Web [0.43, 0.0] (inertia)\nWeb +<> Billing; {text}\nLogin -> Billing");
        Assert.True(WardleyLayout.Arrange(document, new PixelLayoutOptions { Width = 300 }, null, out PixelSceneBuilder? builder, out Vector2 size));
        GeometryLabel label = Assert.Single(builder.Labels, static label => label.Value == text);
        float half = label.Width / 2 * MathF.Abs(MathF.Cos(label.Rotation * MathF.PI / 180)), middle = label.Left + (label.Width / 2);
        Assert.InRange(middle, half, size.X - half);
    }

    /// <summary>A long label on a steep link slides along the link until all of it is on the page.</summary>
    [Fact]
    public void LongLinkLabel_StaysOnThePage() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("wardley-beta\nsize [900, 500]\ncomponent a [0.79, 0.47]\ncomponent b [0.70, 0.49]\nb -.-> a; A label long enough that it has to wrap somewhere, or run past the box it was written for");
        Assert.True(WardleyLayout.Arrange(document, new PixelLayoutOptions(), null, out PixelSceneBuilder scene, out Vector2 size));
        GeometryLabel label = Assert.Single(scene.Labels, static label => label.Value.StartsWith("A label", StringComparison.Ordinal));
        float half = MathF.Abs(MathF.Sin(label.Rotation * MathF.PI / 180)) * label.Width / 2;
        Assert.InRange(label.Y, half, size.Y - half);
    }
}
