using Diagramma.Mermaid;
using System.Globalization;
using System.Numerics;
using System.Xml.Linq;

namespace Diagramma.Tests.Mermaid.Diagrams.Flowchart;

[Collection(SerialImaging.Name)]
public sealed class FlowchartIconPaintTests {
    [Theory]
    [InlineData("flowchart", false)]
    [InlineData("flowchart", true)]
    [InlineData("swimlane", false)]
    [InlineData("swimlane", true)]
    [InlineData("agentflow", false)]
    [InlineData("agentflow", true)]
    public void MetadataIcon_SvgAndCpuUseTheSameMeasuredHostGlyphAtBothScales(string family, bool modern) {
        var resolver = new Resolver();
        var scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(FlowchartMetadataIconTests.Source(family,
            "icon: \"test:service\", label: \"Alpha\", form: \"rounded\", h: 60"), new PixelLayoutOptions {
                DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic, IconResolver = resolver,
            }));
        var svg = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions()));
        var icon = Assert.Single(svg.Descendants(), element => element.Name.LocalName == "text" && element.Value == "\ue001");
        float x = float.Parse(icon.Attribute("x")!.Value, CultureInfo.InvariantCulture);
        float y = float.Parse(icon.Attribute("y")!.Value, CultureInfo.InvariantCulture);
        Assert.Equal("#a12345", (string?)icon.Attribute("fill"));
        foreach (int scale in new[] { 1, 2 }) {
            var raster = new RgbaRaster();
            scene.Rasterize(raster, new RasterOptions { Labels = RasterLabels.Bake, Scale = scale });
            int pixel = ((int)(y * scale) * raster.Width + (int)(x * scale)) * 4;
            Assert.Equal(new byte[] { 0xa1, 0x23, 0x45, 255 }, raster.Pixels.Span.Slice(pixel, 4).ToArray());
        }
        Assert.Equal(new[] { 60f, 120f }, resolver.Face.Paints.Select(label => label.FontSize));
        Assert.All(resolver.Face.Paints, label => {
            Assert.Equal("\ue001", label.Value);
            Assert.Equal(label.FontSize * 0.75f, label.Width);
        });
    }

    private sealed class Resolver : IDiagramIconResolver {
        internal readonly Face Face = new();
        public bool TryResolve(ReadOnlySpan<char> reference, SourceSpan span, out DiagramIcon icon) {
            icon = new() { Glyph = "\ue001", Face = Face };
            return true;
        }
    }

    private sealed class Face : ILabelFontFace {
        internal readonly List<GeometryLabel> Paints = [];
        public string Family => "Diagramma Painted Metadata Icons";
        public float Measure(ReadOnlySpan<char> text, float size, LabelDecoration decoration) => size * 0.75f;
        public LabelInkBounds GetInkBounds(in GeometryLabel label) =>
            new(new(label.Left, label.Y - label.FontSize / 2), new(label.Left + label.Width, label.Y + label.FontSize / 2));
        public void Rasterize(in GeometryLabel label, Span<byte> coverage, int width, int height) {
            Paints.Add(label);
            coverage.Fill(255);
        }
    }
}
