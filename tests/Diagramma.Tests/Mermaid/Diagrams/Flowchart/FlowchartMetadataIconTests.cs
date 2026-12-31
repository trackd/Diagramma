using System.Globalization;
using System.Numerics;
using System.Xml.Linq;

namespace Diagramma.Tests.Mermaid.Diagrams.Flowchart;

public sealed class FlowchartMetadataIconTests {
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void MetadataIcon_AgentflowConnectorReplacementDropsObsoleteAssets(bool redeclare, bool modern) {
        string source = "agentflow-beta LR\nservice@{icon: \"test:old\", form: \"circle\", label: \"Old\"}\nconnector service[Replacement]\n"
            + (redeclare ? "service@{icon: \"test:service\", form: \"rounded\", label: \"Current\"}\n" : "")
            + "A[Task] --> service";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        var resolver = new Resolver();
        PixelScene scene = Arrange(document, modern, resolver);
        Assert.Equal("Replacement", Assert.Single(scene.Parts, part => part.Id == "service").Text);
        Assert.Empty(resolver.Calls);
        Assert.DoesNotContain(Svg(scene).Descendants(), element => element.Name.LocalName == "text" && element.Value == "\ue001");
        Assert.Equal(redeclare, document.Diagnostics.ToArray().Any(diagnostic => diagnostic.Code == DiagnosticCode.NotRendered));
    }

    public static TheoryData<string, bool, string, bool> Forms {
        get {
            var data = new TheoryData<string, bool, string, bool>();
            foreach (string family in new[] { "flowchart", "swimlane", "agentflow" }) {
                foreach (bool modern in new[] { false, true }) {
                    foreach (string form in new[] { "", "square", "circle", "rounded" }) {
                        foreach (bool above in new[] { false, true })
                            data.Add(family, modern, form, above);
                    }
                }
            }

            return data;
        }
    }

    [Theory]
    [MemberData(nameof(Forms))]
    public void MetadataIcon_FormsAndLabelPositionsKeepBothInsideTheNode(string family, bool modern, string form, bool above) {
        string metadata = "icon: \"test:service\", label: \"Alpha\", h: 60, pos: \"" + (above ? "t" : "b") + "\"" + (form.Length == 0 ? "" : ", form: \"" + form + "\"");
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Source(family, metadata));
        PixelScene scene = Arrange(document, modern, new Resolver());
        XDocument svg = Svg(scene);
        XElement icon = Text(svg, "\ue001");
        XElement label = Text(svg, "Alpha");
        float x = Number(icon, "x"), y = Number(icon, "y"), height = Number(icon, "font-size");
        Assert.Equal(above, Number(label, "y") < y);
        Assert.True(MathF.Abs(Number(label, "y") - y) >= (height / 2) + (Number(label, "font-size") / 2) + 3);
        XElement? frame = IconFrame(svg, scene, icon);
        if (form.Length == 0) {
            Assert.Null(frame);
        }
        else {
            Assert.NotNull(frame);
            Assert.True(form == "circle" ? frame.Name.LocalName is "circle" or "ellipse" : frame.Name.LocalName == "rect");
            if (form != "circle")
                Assert.Equal(form == "rounded", (float?)frame.Attribute("rx") > 0);
        }
        int part = Enumerable.Range(0, scene.Parts.Count).Single(index => scene.Parts[index].Id == "A");
        (Vector2 Min, Vector2 Max) bounds = scene.PartBounds(part);
        Assert.InRange(x - (height * 0.375f), bounds.Min.X, bounds.Max.X);
        Assert.InRange(x + (height * 0.375f), bounds.Min.X, bounds.Max.X);
        Assert.InRange(y - (height / 2), bounds.Min.Y - 0.01f, bounds.Max.Y);
        Assert.InRange(y + (height / 2), bounds.Min.Y, bounds.Max.Y + 0.01f);
        Assert.Equal(part, scene.HitTest(new Vector2(x, y), 0));
        Assert.Equal(part, scene.HitTest(new Vector2(Number(label, "x"), Number(label, "y")), 0));
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData("flowchart", false)]
    [InlineData("flowchart", true)]
    [InlineData("swimlane", false)]
    [InlineData("swimlane", true)]
    [InlineData("agentflow", false)]
    [InlineData("agentflow", true)]
    public void MetadataIcon_ResolvesAtItsSourceValueAndKeepsItsSemanticLabel(string family, bool modern) {
        string source = Source(family, "icon: \"test:service\", form: \"circle\", label: \"Alpha\", pos: \"t\", h: 60");
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        var resolver = new Resolver();
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions {
            DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic,
            IconResolver = resolver,
        }));
        (string Name, SourceSpan Span) call = Assert.Single(resolver.Calls);
        Assert.Equal("test:service", call.Name);
        Assert.Equal("test:service", document.Text(call.Span).ToString());
        ScenePart part = Assert.Single(scene.Parts, part => part.Id == "A");
        Assert.Equal("Alpha", part.Text);
        Assert.DoesNotContain("\ue001", part.Text, StringComparison.Ordinal);
        var svg = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions()));
        XElement icon = Assert.Single(svg.Descendants(), element => element.Name.LocalName == "text" && element.Value == "\ue001");
        XElement label = Assert.Single(svg.Descendants(), element => element.Name.LocalName == "text" && element.Value == "Alpha");
        Assert.Equal("Diagramma Metadata Icons", (string?)icon.Attribute("font-family"));
        Assert.Equal(60, Number(icon, "font-size"));
        Assert.Equal("#a12345", (string?)icon.Attribute("fill"));
        Assert.True(Number(label, "y") < Number(icon, "y"));
        Assert.Empty(document.Diagnostics.ToArray());
        Assert.Equal(source, document.SourceText);
    }

    public static TheoryData<string, bool, bool> References {
        get {
            var data = new TheoryData<string, bool, bool>();
            foreach (string family in new[] { "flowchart", "swimlane", "agentflow" }) {
                foreach (bool escaped in new[] { false, true }) {
                    foreach (bool crlf in new[] { false, true })
                        data.Add(family, escaped, crlf);
                }
            }

            return data;
        }
    }

    [Theory]
    [MemberData(nameof(References))]
    public void MetadataIcon_DecodesReferencesWhileKeepingOriginalUtf16Spans(string family, bool escaped, bool crlf) {
        string reference = escaped ? "test\\u003Aservice" : "test:service";
        string source = Source(family, "icon: \"" + reference + "\", label: \"Alpha\"");
        if (crlf)
            source = source.Replace("\n", "\r\n", StringComparison.Ordinal);
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        var resolver = new Resolver();
        Arrange(document, true, resolver);
        (string Name, SourceSpan Span) call = Assert.Single(resolver.Calls);
        Assert.Equal("test:service", call.Name);
        Assert.Equal(source.IndexOf(reference, StringComparison.Ordinal), call.Span.Start);
        Assert.Equal(reference, document.Text(call.Span).ToString());
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData("flowchart")]
    [InlineData("swimlane")]
    [InlineData("agentflow")]
    public void MetadataIcon_LastDeclarationAndPerRenderHostAnswersStayIndependent(string family) {
        string source = Source(family, "icon: \"test:first\", label: \"Earlier\", form: \"circle\", pos: \"t\", h: 60")
            + "\nA@{ icon: \"test:second\", label: \"Later\", form: null, pos: \"b\", h: null }";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        var resolver = new Resolver();
        PixelScene first = Arrange(document, true, resolver);
        Assert.Equal("test:second", Assert.Single(resolver.Calls).Name);
        Assert.Equal(source.LastIndexOf("test:second", StringComparison.Ordinal), resolver.Calls[0].Span.Start);
        XElement firstIcon = Text(Svg(first), "\ue001");
        Assert.Equal(48, Number(firstIcon, "font-size"));
        Assert.True(Number(Text(Svg(first), "Later"), "y") > Number(firstIcon, "y"));
        Assert.Null(IconFrame(Svg(first), first, firstIcon));
        resolver.Glyph = "\ue002";
        PixelScene second = Arrange(document, true, resolver);
        Assert.Equal(2, resolver.Calls.Count);
        Assert.NotNull(Text(Svg(second), "\ue002"));
        context.ParseReused("flowchart TB\nUnrelated");
        Assert.NotNull(Text(Svg(first), "\ue001"));
        Assert.Equal("Later", Assert.Single(first.Parts, part => part.Id == "A").Text);
    }

    [Theory]
    [InlineData("flowchart", "null")]
    [InlineData("flowchart", "false")]
    [InlineData("flowchart", "\"\"")]
    [InlineData("swimlane", "null")]
    [InlineData("swimlane", "false")]
    [InlineData("swimlane", "\"\"")]
    [InlineData("agentflow", "null")]
    [InlineData("agentflow", "false")]
    [InlineData("agentflow", "\"\"")]
    public void MetadataIcon_ExplicitResetDoesNotResolveOrRetainTheOldGlyph(string family, string reset) {
        string source = Source(family, "icon: \"test:service\", label: \"Alpha\"") + "\nA@{ icon: " + reset + " }";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        var resolver = new Resolver();
        PixelScene scene = Arrange(document, true, resolver);
        Assert.Empty(resolver.Calls);
        Assert.DoesNotContain(Svg(scene).Descendants(), element => element.Name.LocalName == "text" && element.Value == "\ue001");
        Assert.Equal("Alpha", Assert.Single(scene.Parts, part => part.Id == "A").Text);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData("flowchart")]
    [InlineData("swimlane")]
    [InlineData("agentflow")]
    public void MetadataIcon_WithoutALabelDoesNotInventVisibleIdentifierText(string family) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Source(family, "icon: \"test:service\""));
        PixelScene scene = Arrange(document, true, new Resolver());
        Assert.Empty(Assert.Single(scene.Parts, part => part.Id == "A").Text);
        Assert.DoesNotContain(Svg(scene).Descendants(), element => element.Name.LocalName == "text" && element.Value == "A");
        Assert.NotNull(Text(Svg(scene), "\ue001"));
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData("24", 48, false)]
    [InlineData("60.5", 60.5f, false)]
    [InlineData("256", 256, false)]
    [InlineData("1024", 256, true)]
    [InlineData("0", 48, true)]
    [InlineData("-1", 48, true)]
    [InlineData("NaN", 48, true)]
    [InlineData("1e309", 48, true)]
    public void MetadataIcon_HeightKeepsReadableBoundsAndWarnsAtUnsupportedValues(string value, float expected, bool warning) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Source("flowchart", "icon: \"test:service\", label: \"Alpha\", h: " + value));
        PixelScene scene = Arrange(document, true, new Resolver());
        Assert.Equal(expected, Number(Text(Svg(scene), "\ue001"), "font-size"));
        if (warning) {
            Diagnostic diagnostic = Assert.Single(document.Diagnostics.ToArray());
            Assert.Equal(DiagnosticSeverity.Warning, diagnostic.Severity);
            Assert.Equal(DiagnosticCode.InvalidValue, diagnostic.Code);
            Assert.Equal(value, document.Text(diagnostic.Span).ToString());
        }
        else {
            Assert.Empty(document.Diagnostics.ToArray());
        }
    }

    [Theory]
    [InlineData("flowchart")]
    [InlineData("swimlane")]
    [InlineData("agentflow")]
    public void MetadataIcon_UnavailableHostAnswerKeepsTheLabelAndAVisiblePlaceholder(string family) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Source(family, "icon: \"test:service\", label: \"Alpha\""));
        var resolver = new Resolver { Available = false };
        for (int retry = 0; retry < 2; retry++) {
            PixelScene scene = Arrange(document, true, resolver);
            Assert.NotNull(Text(Svg(scene), "?"));
            Assert.Equal("Alpha", Assert.Single(scene.Parts, part => part.Id == "A").Text);
        }
        Diagnostic diagnostic = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal(DiagnosticCode.NotRendered, diagnostic.Code);
        Assert.Equal("test:service", document.Text(diagnostic.Span).ToString());
    }

    [Theory]
    [InlineData("empty")]
    [InlineData("multiple")]
    [InlineData("control")]
    [InlineData("unpaired")]
    [InlineData("missing-font")]
    public void MetadataIcon_UnusableHostGlyphFallsBackAtTheAuthoredReference(string invalid) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Source("flowchart", "icon: \"test:service\", label: \"Alpha\""));
        PixelScene scene = Arrange(document, true, new Resolver { Invalid = invalid });
        Assert.NotNull(Text(Svg(scene), "?"));
        Assert.NotNull(Text(Svg(scene), "Alpha"));
        Diagnostic diagnostic = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal(DiagnosticCode.NotRendered, diagnostic.Code);
        Assert.Equal("test:service", document.Text(diagnostic.Span).ToString());
    }

    [Theory]
    [InlineData("flowchart")]
    [InlineData("swimlane")]
    [InlineData("agentflow")]
    public void MetadataIcon_PortableFallbackWorksWithoutAnIconPack(string family) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Source(family, "icon: \"fa-star\", label: \"Alpha\""));
        PixelScene scene = Arrange(document, true, null);
        Assert.NotNull(Text(Svg(scene), "*"));
        Assert.Equal("Alpha", Assert.Single(scene.Parts, part => part.Id == "A").Text);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData("flowchart")]
    [InlineData("swimlane")]
    [InlineData("agentflow")]
    public void MetadataIcon_MissingFormAndPositionFallBackWithoutLosingTheGlyph(string family) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Source(family, "icon: \"test:service\", label: \"Alpha\", form: \"triangle\", pos: \"side\""));
        PixelScene scene = Arrange(document, true, new Resolver());
        XDocument svg = Svg(scene);
        XElement icon = Text(svg, "\ue001");
        Assert.Null(IconFrame(svg, scene, icon));
        Assert.True(Number(Text(svg, "Alpha"), "y") > Number(icon, "y"));
        Assert.Contains(document.Diagnostics.ToArray(), diagnostic => diagnostic.Code == DiagnosticCode.NotRendered && document.Text(diagnostic.Span).SequenceEqual("triangle"));
        Assert.Contains(document.Diagnostics.ToArray(), diagnostic => diagnostic.Code == DiagnosticCode.InvalidValue && document.Text(diagnostic.Span).SequenceEqual("side"));
        Assert.Equal(2, document.Diagnostics.Length);
    }

    [Theory]
    [InlineData("flowchart", false)]
    [InlineData("flowchart", true)]
    [InlineData("swimlane", false)]
    [InlineData("swimlane", true)]
    [InlineData("agentflow", false)]
    [InlineData("agentflow", true)]
    public void MetadataIcon_NarrowLayoutsKeepMeasuredGlyphRoomAndLabelOwnership(string family, bool modern) {
        const string label = "A readable task with enough words to wrap inside a narrow panel";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Source(family, "icon: \"test:service\", form: \"circle\", label: \"" + label + "\", h: 60"));
        foreach (int width in new[] { 180, 600 }) {
            PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions {
                DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic,
                IconResolver = new Resolver(),
                Width = width,
            }));
            XDocument svg = Svg(scene);
            XElement icon = Text(svg, "\ue001");
            Assert.Equal(60, Number(icon, "font-size"));
            ScenePart part = Assert.Single(scene.Parts, part => part.Id == "A");
            Assert.Equal(label, part.Text);
            Assert.NotNull(part.SourceSpan);
            Assert.Equal("A", document.Text(part.SourceSpan.Value).ToString());
            Assert.NotNull(IconFrame(svg, scene, icon));
        }
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false, "TB")]
    [InlineData(true, "TB")]
    [InlineData(false, "BT")]
    [InlineData(true, "BT")]
    public void MetadataIcon_VerticalSwimlaneWrappingKeepsGlyphAndLabelHitOwnership(bool modern, string direction) {
        string source = Source("swimlane", "icon: \"test:service\", form: \"circle\", label: \"A readable task with enough words to wrap inside a narrow panel\", h: 60")
            .Replace("swimlane-beta LR", "swimlane-beta " + direction, StringComparison.Ordinal);
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions {
            DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic,
            IconResolver = new Resolver(),
            Width = 180,
        }));
        XDocument svg = Svg(scene);
        XElement icon = Text(svg, "\ue001");
        Assert.Equal(60, Number(icon, "font-size"));
        Assert.NotNull(IconFrame(svg, scene, icon));
        int node = Enumerable.Range(0, scene.Parts.Count).Single(index => scene.Parts[index].Id == "A");
        (Vector2 Min, Vector2 Max) bounds = scene.PartBounds(node);
        float y = Number(icon, "y");
        Assert.InRange(y - 30, bounds.Min.Y, bounds.Max.Y);
        Assert.InRange(y + 30, bounds.Min.Y, bounds.Max.Y);
        Assert.Equal(node, scene.HitTest(new Vector2(Number(icon, "x"), y), 0));
        Assert.Contains("enough words", scene.Parts[node].Text, StringComparison.Ordinal);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData("flowchart")]
    [InlineData("swimlane")]
    [InlineData("agentflow")]
    public void MetadataIcon_SingleQuotedPropertiesKeepTheirUnquotedSourceValue(string family) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Source(family, "icon: 'test:service', form: 'rounded', pos: 't', h: '60', label: \"Alpha\""));
        var resolver = new Resolver();
        PixelScene scene = Arrange(document, true, resolver);
        (string Name, SourceSpan Span) call = Assert.Single(resolver.Calls);
        Assert.Equal("test:service", call.Name);
        Assert.Equal("test:service", document.Text(call.Span).ToString());
        XDocument svg = Svg(scene);
        XElement icon = Text(svg, "\ue001");
        Assert.Equal(60, Number(icon, "font-size"));
        Assert.True(Number(Text(svg, "Alpha"), "y") < Number(icon, "y"));
        Assert.NotNull(IconFrame(svg, scene, icon));
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData("flowchart")]
    [InlineData("swimlane")]
    [InlineData("agentflow")]
    public void MetadataIcon_CellModeDoesNotCallThePixelHostResolver(string family) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Source(family, "icon: \"test:service\", label: \"Alpha\""));
        var resolver = new Resolver();
        OrNull.Arrange(document, new PixelLayoutOptions { Mode = LayoutMode.Cells, IconResolver = resolver });
        Assert.Empty(resolver.Calls);
    }

    private static PixelScene Arrange(MermaidDocument document, bool modern, IDiagramIconResolver? resolver) =>
        Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions {
            DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic,
            IconResolver = resolver,
        }));

    private static XDocument Svg(PixelScene scene) => XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions()));
    private static XElement Text(XDocument svg, string value) => Assert.Single(svg.Descendants(), element => element.Name.LocalName == "text" && element.Value == value);

    private static bool Covers(XElement element, float x, float y) {
        if (element.Name.LocalName == "circle")
            return MathF.Abs(Number(element, "cx") - x) < Number(element, "r") && MathF.Abs(Number(element, "cy") - y) < Number(element, "r");
        if (element.Name.LocalName == "ellipse")
            return MathF.Abs(Number(element, "cx") - x) < Number(element, "rx") && MathF.Abs(Number(element, "cy") - y) < Number(element, "ry");
        return element.Name.LocalName == "rect" && element.Attribute("x") is not null &&
            x > Number(element, "x") && x < Number(element, "x") + Number(element, "width") &&
            y > Number(element, "y") && y < Number(element, "y") + Number(element, "height");
    }

    private static XElement? IconFrame(XDocument svg, PixelScene scene, XElement icon) {
        int part = Enumerable.Range(0, scene.Parts.Count).Single(index => scene.Parts[index].Id == "A");
        (Vector2 Min, Vector2 Max) bounds = scene.PartBounds(part);
        return svg.Descendants().SingleOrDefault(element => {
            if (element.Attribute("stroke") is null || !Covers(element, Number(icon, "x"), Number(icon, "y")))
                return false;
            Vector2 min, max;
            if (element.Name.LocalName == "rect") {
                min = new(Number(element, "x"), Number(element, "y"));
                max = min + new Vector2(Number(element, "width"), Number(element, "height"));
            }
            else {
                Vector2 center = new(Number(element, "cx"), Number(element, "cy"));
                Vector2 half = element.Name.LocalName == "circle" ? new(Number(element, "r")) : new(Number(element, "rx"), Number(element, "ry"));
                min = center - half;
                max = center + half;
            }
            return min.X >= bounds.Min.X - 0.1f && min.Y >= bounds.Min.Y - 0.1f && max.X <= bounds.Max.X + 0.1f && max.Y <= bounds.Max.Y + 0.1f;
        });
    }

    internal static string Source(string family, string metadata) {
        string node = "A@{ " + metadata + " }\nA --> B[Beta]";
        return "%% 😀\n" + (family == "swimlane" ? "swimlane-beta LR\nsubgraph Lane[Lane]\n" + node + "\nend"
            : (family == "agentflow" ? "agentflow TB\n" : "flowchart TB\n") + node) + "\nstyle A color:#a12345";
    }

    private static float Number(XElement element, string name) => float.Parse(element.Attribute(name)!.Value, CultureInfo.InvariantCulture);

    private sealed class Resolver : IDiagramIconResolver {
        internal readonly List<(string Name, SourceSpan Span)> Calls = [];
        internal readonly Face Face = new();
        internal bool Available = true;
        internal string Glyph = "\ue001";
        internal string? Invalid;
        public bool TryResolve(ReadOnlySpan<char> reference, SourceSpan span, out DiagramIcon icon) {
            Calls.Add((reference.ToString(), span));
            icon = Invalid switch {
                "empty" => default,
                "multiple" => new() { Glyph = "ab", Face = Face },
                "control" => new() { Glyph = "\n", Face = Face },
                "unpaired" => new() { Glyph = "\ud800", Face = Face },
                "missing-font" => new() { Glyph = "\ue001" },
                _ => new() { Glyph = Glyph, Face = Face },
            };
            return Available;
        }
    }

    private sealed class Face : ILabelFontFace {
        public string Family => "Diagramma Metadata Icons";
        public float Measure(ReadOnlySpan<char> text, float size, LabelDecoration decoration) => size * 0.75f;
        public LabelInkBounds GetInkBounds(in GeometryLabel label) =>
            new(new(label.Left, label.Y - (label.FontSize / 2)), new(label.Left + label.Width, label.Y + (label.FontSize / 2)));
        public void Rasterize(in GeometryLabel label, Span<byte> coverage, int width, int height) => coverage.Fill(255);
    }
}
