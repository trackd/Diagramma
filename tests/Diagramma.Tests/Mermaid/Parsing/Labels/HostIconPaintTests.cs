using System.Globalization;
using System.Xml.Linq;

namespace Diagramma.Tests.Mermaid.Parsing.Labels;

[Collection(SerialImaging.Name)]
public sealed class HostIconPaintTests {
    [Theory]
    [InlineData("mindmap", false)]
    [InlineData("mindmap", true)]
    [InlineData("kanban", false)]
    [InlineData("kanban", true)]
    public void HostIconFace_MeasuresAndPaintsTheSameGlyphAtBothRasterScales(string family, bool modern) {
        var resolver = new Resolver();
        string source = family == "mindmap" ? "mindmap\nroot[Root]\n  a[Alpha]\n  ::icon(custom logo)\n  :::ink"
            : "kanban\n  todo[To do]\n    a[Alpha]\n    ::icon(custom logo)\n    :::ink";
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, new PixelLayoutOptions {
            DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic,
            IconResolver = resolver,
            ClassResolver = resolver,
        }));
        var svg = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions()));
        XElement icon = Assert.Single(svg.Descendants(), element => element.Name.LocalName == "text" && element.Value == "\ue001");
        Assert.Equal("#a12345", (string?)icon.Attribute("fill"));
        float x = Number(icon, "x"), y = Number(icon, "y"), size = Number(icon, "font-size");
        foreach (int scale in new[] { 1, 2 }) {
            var raster = new RgbaRaster();
            scene.Rasterize(raster, new RasterOptions { Labels = RasterLabels.Bake, Scale = scale });
            int at = (((int)(y * scale) * raster.Width) + (int)(x * scale)) * 4;
            Assert.Equal(new byte[] { 0xa1, 0x23, 0x45, 255 }, raster.Pixels.Span.Slice(at, 4).ToArray());
        }
        Assert.Equal(new[] { size, size * 2 }, resolver.Face.Paints.Select(label => label.FontSize));
        Assert.All(resolver.Face.Paints, label => Assert.Equal("\ue001", label.Value));
        Assert.All(resolver.Face.Paints, label => Assert.Equal(label.FontSize * 1.25f, label.Width));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void KanbanTicketHit_RemainsBelowTheIconAndSelectsItsSourceValue(bool modern) {
        const string source = "%%{init:{'kanban':{'ticketBaseUrl':'https://example.test/#TICKET#'}}}%%\nkanban\n  todo[To do]\n    a[Alpha]@{ticket: '42', priority: 'High'}\n    ::icon(custom logo)";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions {
            DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic,
            IconResolver = new Resolver(),
        }));
        int ticket = Enumerable.Range(0, scene.Parts.Count).Single(i => scene.Parts[i].Link is not null);
        (System.Numerics.Vector2 min, System.Numerics.Vector2 max) = scene.PartBounds(ticket);
        Assert.Equal(ticket, scene.HitTest((min + max) / 2, 0));
        Assert.Contains("42", document.Text(scene.Parts[ticket].SourceSpan!.Value).ToString(), StringComparison.Ordinal);
        var svg = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions()));
        XElement icon = Assert.Single(svg.Descendants(), element => element.Name.LocalName == "text" && element.Value == "\ue001");
        // The icon square is one title line high, beside the title: the ticket starts where it ends.
        Assert.True(min.Y >= Number(icon, "y") + (Number(icon, "font-size") / 2) - 0.05f);
        Assert.Equal("https://example.test/42", scene.Parts[ticket].Link!.Url);
    }

    private static float Number(XElement element, string name) => float.Parse(element.Attribute(name)!.Value, CultureInfo.InvariantCulture);

    private sealed class Resolver : IDiagramIconResolver, IDiagramClassResolver {
        internal readonly Face Face = new();
        public bool TryResolve(ReadOnlySpan<char> reference, SourceSpan span, out DiagramIcon icon) {
            icon = new() { Glyph = "\ue001", Face = Face };
            return reference.SequenceEqual("custom logo");
        }
        public bool TryResolve(ReadOnlySpan<char> name, SourceSpan span, out SceneStyle style) {
            style = new() { Color = TextColor.FromRgb(0xa12345) };
            return name.SequenceEqual("ink");
        }
    }

    private sealed class Face : ILabelFontFace {
        internal readonly List<GeometryLabel> Paints = [];
        public string Family => "Diagramma Painted Icon";
        public float Measure(ReadOnlySpan<char> text, float size, LabelDecoration decoration) => size * 1.25f;
        public LabelInkBounds GetInkBounds(in GeometryLabel label) =>
            new(new(label.Left, label.Y - (label.FontSize / 2)), new(label.Left + label.Width, label.Y + (label.FontSize / 2)));
        public void Rasterize(in GeometryLabel label, Span<byte> coverage, int width, int height) {
            Paints.Add(label);
            coverage.Fill(255);
        }
    }
}
