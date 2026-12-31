using System.Globalization;
using System.Numerics;
using System.Xml.Linq;

namespace Diagramma.Tests.Mermaid.Parsing.Labels;

public sealed class HostIconResolverTests {
    public static TheoryData<string, bool, string> Families() {
        var data = new TheoryData<string, bool, string>();
        foreach (string family in new[] { "mindmap", "kanban" }) {
            foreach (bool modern in new[] { false, true }) {
                foreach (string newline in new[] { "\n", "\r\n" })
                    data.Add(family, modern, newline);
            }
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(Families))]
    public void HostIcon_HasItsOwnMeasuredFontAndRoomWithoutChangingNodeText(string family, bool modern, string newline) {
        string source = ("%% 😀\n" + Body(family, "custom logo")).Replace("\n", newline, StringComparison.Ordinal);
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.Empty(document.Diagnostics.ToArray());
        var resolver = new Resolver();
        PixelScene scene = Arrange(document, modern, resolver);
        Assert.Equal("custom logo", Assert.Single(resolver.Calls).Name);
        Assert.Equal("custom logo", document.Text(resolver.Calls[0].Span).ToString());
        Assert.Empty(document.Diagnostics.ToArray());
        XDocument svg = Svg(scene);
        XElement icon = Assert.Single(svg.Descendants(), element => element.Name.LocalName == "text" && element.Value == "\ue001");
        XElement label = Assert.Single(svg.Descendants(), element => element.Name.LocalName == "text" && element.Value == "Alpha");
        Assert.Equal("Diagramma Test Icons", (string?)icon.Attribute("font-family"));
        Assert.NotEqual((string?)icon.Attribute("font-family"), (string?)label.Attribute("font-family"));
        float iconSize = Number(icon, "font-size"), labelSize = Number(label, "font-size");
        if (family == "kanban") {
            // Mermaid 13 sets a kanban icon beside its title, a square one title line high (diagram-kanban layout/layout.ts).
            Assert.Equal((modern ? 14 : 16) * 1.15f, iconSize, 0.01f);
            Assert.True(Number(icon, "x") + (iconSize / 2) < Number(label, "x"));
            Assert.InRange(Number(icon, "y"), Number(label, "y") - (labelSize / 2), Number(label, "y") + (labelSize / 2));
        }
        else {
            Assert.Equal(modern ? 21 : 24, iconSize);
            Assert.True(Number(icon, "y") + (iconSize / 2) < Number(label, "y") - (labelSize / 2));
        }
        int part = Enumerable.Range(0, scene.Parts.Count).Single(i => scene.Parts[i].Id == "a");
        Assert.Equal("Alpha", scene.Parts[part].Text);
        (Vector2 min, Vector2 max) = scene.PartBounds(part);
        var point = new Vector2(Number(icon, "x"), Number(icon, "y"));
        Assert.Equal(part, scene.HitTest(point, 0));
        Assert.InRange(point.Y - (iconSize / 2), min.Y, max.Y);
        Assert.InRange(point.Y + (iconSize / 2), min.Y, max.Y);
        Assert.True(max.X - min.X >= iconSize * 1.25f);
        string before = FlatSvg.EncodeToString(scene, new RasterOptions());
        context.ParseReused("pie\n\"Different\":1");
        Assert.Equal(before, FlatSvg.EncodeToString(scene, new RasterOptions()));
    }

    [Theory]
    [MemberData(nameof(Families))]
    public void UnavailableIcon_RetainsTheNodeAndReportsItsOriginalDecoration(string family, bool modern, string newline) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Body(family, "custom missing").Replace("\n", newline, StringComparison.Ordinal));
        var resolver = new Resolver { Available = false };
        PixelScene scene = Arrange(document, modern, resolver);
        Diagnostic diagnostic = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal(DiagnosticCode.NotRendered, diagnostic.Code);
        Assert.Equal("::icon(custom missing)", document.Text(diagnostic.Span).ToString());
        Assert.Equal("Alpha", Assert.Single(scene.Parts, part => part.Id == "a").Text);
        Assert.DoesNotContain(Svg(scene).Descendants(), element => element.Value == "\ue001");
        Arrange(document, modern, resolver);
        Assert.Single(document.Diagnostics.ToArray());
    }

    [Theory]
    [MemberData(nameof(Families))]
    public void RepeatedIcons_UseTheLastDeclarationWithoutStackingGlyphs(string family, bool modern, string newline) {
        using var context = new MermaidParserContext();
        string source = (Body(family, "custom first") + "\n    ::icon(custom logo)").Replace("\n", newline, StringComparison.Ordinal);
        MermaidDocument document = context.ParseReused(source);
        PixelScene scene = Arrange(document, modern, new Resolver());
        Assert.Single(Svg(scene).Descendants(), element => element.Name.LocalName == "text" && element.Value == "\ue001");
        Assert.DoesNotContain(Svg(scene).Descendants(), element => element.Name.LocalName == "text" && element.Value == "\ue002");
        Assert.Equal("Alpha", Assert.Single(scene.Parts, part => part.Id == "a").Text);
    }

    [Theory]
    [InlineData("mindmap", "empty")]
    [InlineData("mindmap", "multiple")]
    [InlineData("mindmap", "control")]
    [InlineData("mindmap", "unpaired")]
    [InlineData("mindmap", "missing-font")]
    [InlineData("kanban", "empty")]
    [InlineData("kanban", "multiple")]
    [InlineData("kanban", "control")]
    [InlineData("kanban", "unpaired")]
    [InlineData("kanban", "missing-font")]
    public void UnusableHostGlyph_UsesTheSameFallbackAsAnUnavailableIcon(string family, string id) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Body(family, "custom missing"));
        PixelScene baseline = Arrange(document, false, null);
        PixelScene actual = Arrange(document, false, new Resolver { Invalid = id });
        Assert.Equal(FlatSvg.EncodeToString(baseline, new RasterOptions()), FlatSvg.EncodeToString(actual, new RasterOptions()));
        Assert.Single(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData("mindmap", false)]
    [InlineData("mindmap", true)]
    [InlineData("kanban", false)]
    [InlineData("kanban", true)]
    public void PortableFallback_IsDrawnWhenTheHostDoesNotHaveThePack(string family, bool modern) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Body(family, "fa fa-star"));
        PixelScene scene = Arrange(document, modern, new Resolver { Available = false });
        Assert.Single(Svg(scene).Descendants(), element => element.Name.LocalName == "text" && element.Value == "*");
        Assert.Empty(document.Diagnostics.ToArray());
        Assert.Equal("Alpha", Assert.Single(scene.Parts, part => part.Id == "a").Text);
    }

    [Theory]
    [InlineData("mindmap")]
    [InlineData("kanban")]
    public void Cells_DoNotCallHostIconResolvers(string family) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Body(family, "fa fa-star"));
        var resolver = new Resolver();
        OrNull.Arrange(document, new PixelLayoutOptions { Mode = LayoutMode.Cells, IconResolver = resolver });
        Assert.Empty(resolver.Calls);
    }

    [Theory]
    [InlineData("mindmap")]
    [InlineData("kanban")]
    public void ChangedHostAnswers_DoNotMutatePreviouslyArrangedScenes(string family) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Body(family, "custom logo"));
        var resolver = new Resolver();
        var options = new PixelLayoutOptions { IconResolver = resolver, Theme = DiagramTheme.Default };
        PixelScene first = Assert.IsType<PixelScene>(OrNull.Arrange(document, options));
        string original = FlatSvg.EncodeToString(first, new RasterOptions());
        resolver.Glyph = "\ue002";
        PixelScene second = Assert.IsType<PixelScene>(OrNull.Arrange(document, options));
        Assert.Single(Svg(second).Descendants(), element => element.Name.LocalName == "text" && element.Value == "\ue002");
        Assert.Equal(original, FlatSvg.EncodeToString(first, new RasterOptions()));
        Assert.Equal(2, resolver.Calls.Count);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void KanbanColumnIcons_SitBesideTheTitleAboveCards(bool modern) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("kanban\n  todo[To do]\n  ::icon(custom logo)\n    a[Alpha]");
        PixelScene scene = Arrange(document, modern, new Resolver());
        XDocument svg = Svg(scene);
        XElement icon = Assert.Single(svg.Descendants(), element => element.Name.LocalName == "text" && element.Value == "\ue001");
        XElement header = Assert.Single(svg.Descendants(), element => element.Name.LocalName == "text" && element.Value == "To do");
        (Vector2 min, Vector2 _) = scene.PartBounds(1);
        Assert.True(Number(icon, "x") + (Number(icon, "font-size") / 2) < Number(header, "x"));
        Assert.True(Number(icon, "y") + (Number(icon, "font-size") / 2) < min.Y);
        Assert.True(Number(header, "y") + (Number(header, "font-size") / 2) < min.Y);
        Assert.Equal(0, scene.HitTest(new(Number(icon, "x"), Number(icon, "y")), 0));
    }

    [Theory]
    [InlineData("mindmap")]
    [InlineData("kanban")]
    public void SupplementaryGlyphs_UseTheHostFaceWithoutSplittingSurrogatePairs(string family) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Body(family, "custom logo"));
        PixelScene scene = Arrange(document, false, new Resolver { Glyph = "\U0001f4a1" });
        Assert.Single(Svg(scene).Descendants(), element => element.Name.LocalName == "text" && element.Value == "\U0001f4a1");
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(1f, 1.5f)]
    [InlineData(256f, 256f)]
    public void IconFontSize_StaysInsideTheSupportedFontRange(float size, float expected) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Body("mindmap", "custom logo"));
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions {
            Font = new LabelFont { Size = size },
            IconResolver = new Resolver(),
        }));
        XElement icon = Assert.Single(Svg(scene).Descendants(), element => element.Name.LocalName == "text" && element.Value == "\ue001");
        Assert.Equal(expected, Number(icon, "font-size"));
    }

    [Fact]
    public void ResolvingAndMeasuringIcons_DoesNotCopySourceNamesOrGlyphs() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Body("mindmap", "custom logo"));
        SourceSpan span = default;
        foreach (MindmapIcon icon in document.Descendants<MindmapIcon>())
            span = icon.ValueSpan;
        var resolver = new FixedResolver();
        DiagramIcon resolved = default;
        Assert.Equal(0, Allocations.Measure(() => {
            for (int i = 0; i < 100; i++) {
                PixelIcons.Resolve(document, span, resolver, out resolved);
                PixelIcons.Size(resolved.Glyph, resolved.Face, new LabelFont());
            }
        }));
        Assert.Same(resolver.Glyph, resolved.Glyph);
    }

    private static string Body(string family, string icon) => family == "mindmap"
        ? "mindmap\n  root[Root]\n    a[Alpha]\n    ::icon(" + icon + ")"
        : "kanban\n  root[Root]\n    a[Alpha]\n    ::icon(" + icon + ")";

    private static PixelScene Arrange(MermaidDocument document, bool modern, IDiagramIconResolver? resolver) =>
        Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions {
            DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic,
            IconResolver = resolver,
        }));

    private static XDocument Svg(PixelScene scene) => XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions()));
    private static float Number(XElement element, string name) => float.Parse(element.Attribute(name)!.Value, CultureInfo.InvariantCulture);

    private sealed class Resolver : IDiagramIconResolver {
        internal readonly List<(string Name, SourceSpan Span)> Calls = [];
        internal readonly TestFace Face = new();
        internal bool Available = true;
        internal string? Invalid;
        internal string? Glyph;

        public bool TryResolve(ReadOnlySpan<char> reference, SourceSpan span, out DiagramIcon icon) {
            Calls.Add((reference.ToString(), span));
            icon = Invalid switch {
                "empty" => default,
                "multiple" => new() { Glyph = "ab", Face = Face },
                "control" => new() { Glyph = "\n", Face = Face },
                "unpaired" => new() { Glyph = "\ud800", Face = Face },
                "missing-font" => new() { Glyph = "\ue001" },
                _ => new() { Glyph = Glyph ?? (reference.SequenceEqual("custom first") ? "\ue002" : "\ue001"), Face = Face },
            };
            return Available;
        }
    }

    private sealed class FixedResolver : IDiagramIconResolver {
        internal readonly string Glyph = "+";
        public bool TryResolve(ReadOnlySpan<char> reference, SourceSpan span, out DiagramIcon icon) {
            icon = new() { Glyph = Glyph };
            return reference.SequenceEqual("custom logo");
        }
    }

    private sealed class TestFace : ILabelFontFace {
        public string Family => "Diagramma Test Icons";
        public float Measure(ReadOnlySpan<char> text, float size, LabelDecoration decoration) => size * 1.25f;
        public LabelInkBounds GetInkBounds(in GeometryLabel label) =>
            new(new(label.Left, label.Y - (label.FontSize / 2)), new(label.Left + label.Width, label.Y + (label.FontSize / 2)));
        public void Rasterize(in GeometryLabel label, Span<byte> coverage, int width, int height) => coverage.Fill(255);
    }
}
