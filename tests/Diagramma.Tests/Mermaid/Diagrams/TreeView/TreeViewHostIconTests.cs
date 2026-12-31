using System.Globalization;
using System.Numerics;
using System.Xml.Linq;

namespace Diagramma.Tests.Mermaid.Diagrams.TreeView;

[Collection(SerialImaging.Name)]
public sealed class TreeViewHostIconTests {
    [Theory]
    [InlineData(false, "\n")]
    [InlineData(true, "\n")]
    [InlineData(false, "\r\n")]
    [InlineData(true, "\r\n")]
    public void ExplicitHostIcons_PreserveSpansHierarchyAndSemanticText(bool modern, string newline) {
        string source = "%% 😀\ntreeView-beta\nsrc/ icon(pack:folder)\n  app.js icon(pack:code) ## Entry point\n  hidden.txt icon(none)".Replace("\n", newline, StringComparison.Ordinal);
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        var host = new Resolver();
        PixelScene baseline = Arrange(document, modern, null);
        PixelScene actual = Arrange(document, modern, host);
        Assert.Equal(baseline.Parts, actual.Parts);
        Assert.Equal(new[] { "pack:folder", "pack:code" }, host.Calls.Select(call => call.Name));
        Assert.All(host.Calls, call => Assert.Equal(call.Name, document.Text(call.Span).ToString()));
        Assert.Equal(2, Glyphs(actual).Length);
        Assert.All(Glyphs(actual), glyph => Assert.Equal("TreeView Test Icons", (string?)glyph.Attribute("font-family")));
        Assert.Equal("src", actual.Parts[1].Text);
        Assert.Equal(1, actual.Parts[2].From);
        Assert.Equal("app.js\nEntry point", actual.Parts[2].Text);
        foreach (XElement glyph in Glyphs(actual)) {
            Vector2 point = new(Number(glyph, "x"), Number(glyph, "y"));
            Assert.InRange(actual.HitTest(point, 0), 1, 2);
        }
        string before = FlatSvg.EncodeToString(actual, new RasterOptions());
        context.ParseReused("pie\n\"Different\":1");
        Assert.Equal(before, FlatSvg.EncodeToString(actual, new RasterOptions()));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void MappedHostIcons_KeepFilenameExtensionAndExplicitPrecedence(bool modern) {
        const string source = "%%{init:{'treeView':{'showIcons':true,'filenameIcons':{\"first.js\":\"pack:name\",\"folder\":\"pack:ignored\"},'extensionIcons':{'js':\"pack:extension\"}}}}%%\ntreeView-beta\nfirst.js\nsecond.JS\nexplicit.js icon(pack:explicit)\nhidden.js icon(none)\nfolder/";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        var host = new Resolver();
        PixelScene actual = Arrange(document, modern, host);
        Assert.Equal(new[] { "pack:name", "pack:extension", "pack:explicit" }, host.Calls.Select(call => call.Name));
        Assert.Equal(new[] { "\"pack:name\"", "\"pack:extension\"", "pack:explicit" }, host.Calls.Select(call => document.Text(call.Span).ToString()));
        Assert.Equal(3, Glyphs(actual).Length);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData("%%{init:{'treeView':{'showIcons':true,'extensionIcons':{'js':\"pack\\u003acode\"}}}}%%\n", "\"pack\\u003acode\"")]
    [InlineData("---\nconfig:\n  treeView:\n    showIcons: true\n    extensionIcons:\n      js: 'pack:co''de'\n---\n", "'pack:co''de'")]
    [InlineData("%%{init:{'treeView':{'showIcons':true,'extensionIcons':{'js':'pack:code'}}}}%%\n", "'pack:code'")]
    public void EscapedMappingValues_ResolveDecodedNamesAtOriginalValueSpans(string configuration, string original) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(configuration + "treeView-beta\napp.js");
        var host = new Resolver();
        Arrange(document, true, host);
        (string Name, SourceSpan Span) call = Assert.Single(host.Calls);
        Assert.Equal(original.Contains("''", StringComparison.Ordinal) ? "pack:co'de" : "pack:code", call.Name);
        Assert.Equal(original, document.Text(call.Span).ToString());
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void EscapedBuiltinMappings_AllowHostOverridesWhileNoneSkipsResolution(bool modern) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("%%{init:{'treeView':{'showIcons':true,'filenameIcons':{\"a.js\":\"\\u0066ile\",\"b.js\":\"\\u006eone\"}}}}%%\ntreeView-beta\na.js\nb.js");
        var host = new Resolver { AllNames = true };
        PixelScene actual = Arrange(document, modern, host);
        (string Name, SourceSpan Span) call = Assert.Single(host.Calls);
        Assert.Equal("file", call.Name);
        Assert.Equal("\"\\u0066ile\"", document.Text(call.Span).ToString());
        Assert.Single(Glyphs(actual));
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DisabledAutomaticIcons_StillResolveExplicitReferences(bool modern) {
        const string source = "%%{init:{'treeView':{'showIcons':false,'extensionIcons':{'js':\"pack:mapped\"}}}}%%\ntreeView-beta\na.js\nb.js icon(pack:explicit)\nc.js icon(none)";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        var host = new Resolver();
        PixelScene actual = Arrange(document, modern, host);
        Assert.Equal("pack:explicit", Assert.Single(host.Calls).Name);
        Assert.Single(Glyphs(actual));
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void MissingOrInvalidHostAnswers_KeepLabelsAndDeduplicateWarnings(bool modern, bool invalid) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("treeView-beta\na icon(pack:missing)\nb icon(file)\nc icon(none)");
        var host = new Resolver { Available = invalid, Invalid = invalid };
        for (int retry = 0; retry < 2; retry++) {
            PixelScene actual = Arrange(document, modern, host);
            Assert.Empty(Glyphs(actual));
            Assert.Equal(new[] { "/", "a", "b", "c" }, actual.Parts.Select(part => part.Text));
            Diagnostic warning = Assert.Single(document.Diagnostics.ToArray());
            Assert.Equal("pack:missing", document.Text(warning.Span).ToString());
            Assert.Equal(DiagnosticSeverity.Info, warning.Severity);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void HostAnswers_AreResolvedAgainWithoutChangingEarlierScenes(bool modern) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("treeView-beta\na icon(pack:code)");
        var host = new Resolver();
        PixelScene first = Arrange(document, modern, host);
        string before = FlatSvg.EncodeToString(first, new RasterOptions());
        host.Glyph = "\ue002";
        PixelScene second = Arrange(document, modern, host);
        Assert.Equal("\ue002", Assert.Single(Glyphs(second)).Value);
        Assert.Equal(before, FlatSvg.EncodeToString(first, new RasterOptions()));
        Assert.Equal(2, host.Calls.Count);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void WideHostIcons_FitTheExistingSlotAndPaintAtBothRasterScales(bool modern) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("treeView-beta\nitem icon(pack:code)");
        var host = new Resolver();
        PixelScene actual = Arrange(document, modern, host);
        XElement glyph = Assert.Single(Glyphs(actual));
        XElement label = Svg(actual).Descendants().Single(element => element.Name.LocalName == "text" && element.Value == "item");
        float side = modern ? 14 : 16;
        float width = Number(glyph, "font-size") * host.Face.Advance;
        Assert.InRange(width, 0.01f, side + 0.01f);
        Assert.True(Number(glyph, "x") + (width / 2) <= Number(label, "x"));
        int color = int.Parse(glyph.Attribute("fill")!.Value.AsSpan(1), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        foreach (int scale in new[] { 1, 2 }) {
            var raster = new RgbaRaster();
            actual.Rasterize(raster, new RasterOptions { Labels = RasterLabels.Bake, Scale = scale });
            int x = (int)(Number(glyph, "x") * scale), y = (int)(Number(glyph, "y") * scale);
            int offset = ((y * raster.Width) + x) * 4;
            Assert.Equal(new byte[] { (byte)(color >> 16), (byte)(color >> 8), (byte)color, 255 }, raster.Pixels.Span.Slice(offset, 4).ToArray());
        }
        Assert.Equal(2, host.Face.Paints.Count);
        Assert.All(host.Face.Paints, paint => Assert.Equal(paint.FontSize * host.Face.Advance, paint.Width));
    }

    [Fact]
    public void PlainMappingReferences_StaySourceBackedAndWarmedLookupDoesNotAllocate() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("%%{init:{'treeView':{'extensionIcons':{'js':\"pack:code\"}}}}%%\ntreeView-beta\na.js");
        ReadOnlySpan<ThemeReader.TreeViewIconMapping> mappings = TreeViewConfiguration.TreeViewIconMappings(document);
        Assert.Null(Assert.Single(mappings.ToArray()).DecodedReference);
        int matches = 0;
        long allocated = Allocations.Measure(() => {
            matches = 0;
            ReadOnlySpan<ThemeReader.TreeViewIconMapping> warmed = TreeViewConfiguration.TreeViewIconMappings(document);
            for (int i = 0; i < 1000; i++) {
                TreeViewConfiguration.DetectTreeViewIcon(warmed, "a.JS", out SourceSpan span, out string? decoded);
                ReadOnlySpan<char> reference = decoded is not null ? decoded : TreeViewConfiguration.TreeViewIconReference(document, span);
                if (reference.SequenceEqual("pack:code"))
                    matches++;
            }
        });
        Assert.Equal(1000, matches);
        Assert.Equal(0, allocated);
    }

    [Fact]
    public void DecliningHost_DoesNotAddArrangementAllocations() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("%%{init:{'treeView':{'showIcons':true,'extensionIcons':{'js':\"pack:code\"}}}}%%\ntreeView-beta\na.js\nb icon(pack:other)");
        var options = new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default };
        PixelLayoutOptions hosted = options with { IconResolver = new DecliningHost() };
        PixelScene? last = null;
        long baseline = Allocations.Measure(() => last = OrNull.Arrange(document, options));
        long actual = Allocations.Measure(() => last = OrNull.Arrange(document, hosted));
        Assert.Equal(baseline, actual);
        Assert.Equal(3, last!.Parts.Count);
    }

    private static PixelScene Arrange(MermaidDocument document, bool modern, IDiagramIconResolver? resolver) =>
        Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions {
            DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic,
            IconResolver = resolver,
        }));
    private static XDocument Svg(PixelScene scene) => XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions()));
    private static XElement[] Glyphs(PixelScene scene) => Svg(scene).Descendants().Where(element => element.Name.LocalName == "text" && element.Value is "\ue001" or "\ue002").ToArray();
    private static float Number(XElement element, string name) => float.Parse(element.Attribute(name)!.Value, CultureInfo.InvariantCulture);

    private sealed class Resolver : IDiagramIconResolver {
        internal readonly List<(string Name, SourceSpan Span)> Calls = [];
        internal readonly Face Face = new();
        internal bool Available = true, Invalid, AllNames;
        internal string Glyph = "\ue001";
        public bool TryResolve(ReadOnlySpan<char> reference, SourceSpan span, out DiagramIcon icon) {
            Calls.Add((reference.ToString(), span));
            icon = new() { Glyph = Invalid ? "invalid" : Glyph, Face = Face };
            return Available && (AllNames || reference.StartsWith("pack:"));
        }
    }
    private sealed class DecliningHost : IDiagramIconResolver {
        public bool TryResolve(ReadOnlySpan<char> reference, SourceSpan span, out DiagramIcon icon) {
            icon = default;
            return false;
        }
    }
    private sealed class Face : ILabelFontFace {
        internal readonly float Advance = 3.5f;
        internal readonly List<GeometryLabel> Paints = [];
        public string Family => "TreeView Test Icons";
        public float Measure(ReadOnlySpan<char> text, float size, LabelDecoration decoration) => size * Advance;
        public LabelInkBounds GetInkBounds(in GeometryLabel label) =>
            new(new(label.Left, label.Y - (label.FontSize / 2)), new(label.Left + label.Width, label.Y + (label.FontSize / 2)));
        public void Rasterize(in GeometryLabel label, Span<byte> coverage, int width, int height) {
            Paints.Add(label);
            coverage.Fill(255);
        }
    }
}
