using System.Globalization;
using System.Numerics;
using System.Xml.Linq;
using Diagramma.Imaging;

namespace Diagramma.Tests.Mermaid.Parsing.Configuration;

public sealed class TrackGeometryConfigurationTests {
    private const string Railroad = "railroad-ebnf-beta\nexpr = word, { '+', word } ;\nword = 'a' | 'b' ;";
    private const string Tree = "treeView-beta\nsrc/\n  first.txt\n  second.txt";

    [Theory]
    [InlineData("railroad", "padding", Railroad)]
    [InlineData("railroad", "arcRadius", Railroad)]
    [InlineData("railroad", "horizontalSeparation", Railroad)]
    [InlineData("railroad", "verticalSeparation", Railroad)]
    [InlineData("railroad", "markerRadius", Railroad)]
    [InlineData("railroad", "strokeWidth", Railroad)]
    [InlineData("treeView", "paddingX", Tree)]
    [InlineData("treeView", "paddingY", Tree)]
    [InlineData("treeView", "rowIndent", Tree)]
    [InlineData("treeView", "lineThickness", Tree)]
    public void ZeroMetrics_KeepFiniteDrawings(string family, string key, string body) {
        foreach (bool modern in new[] { false, true }) {
            PixelScene scene = Render(family, key, "0", body, modern);
            (int Width, int Height) size = scene.GetSize();
            Assert.True(size.Width > 0 && size.Height > 0);
            string svg = Xml(scene).ToString();
            Assert.DoesNotContain("NaN", svg, StringComparison.Ordinal);
            Assert.DoesNotContain("Infinity", svg, StringComparison.Ordinal);
            Assert.Contains(scene.Parts, part => part.Kind == ScenePartKind.Node);
        }
    }

    [Theory]
    [InlineData("padding", false)]
    [InlineData("padding", true)]
    [InlineData("verticalSeparation", false)]
    [InlineData("verticalSeparation", true)]
    [InlineData("horizontalSeparation", false)]
    [InlineData("horizontalSeparation", true)]
    [InlineData("arcRadius", false)]
    [InlineData("arcRadius", true)]
    public void RailroadMetrics_ExpandTheirTrackDimension(string key, bool modern) {
        PixelScene small = Render("railroad", key, "4", Railroad, modern);
        PixelScene large = Render("railroad", key, "35", Railroad, modern);
        (int Width, int Height) before = small.GetSize();
        (int Width, int Height) after = large.GetSize();
        if (key == "verticalSeparation")
            Assert.True(after.Height > before.Height);
        else
            Assert.True(after.Width > before.Width);
        Assert.Equal(small.Parts.Select(part => part.Text), large.Parts.Select(part => part.Text));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RailroadMarkerRadius_ReachesBothEndpointsOfEveryRule(bool modern) {
        XDocument svg = Xml(Render("railroad", "markerRadius", "12", Railroad, modern));
        XElement[] markers = svg.Descendants().Where(element => element.Name.LocalName == "circle").ToArray();
        Assert.Equal(4, markers.Length);
        Assert.All(markers, marker => {
            Assert.Equal(12, Number(marker, "r"));
        });
    }

    [Theory]
    [InlineData("railroad", "strokeWidth", Railroad, false)]
    [InlineData("railroad", "strokeWidth", Railroad, true)]
    [InlineData("treeView", "lineThickness", Tree, false)]
    [InlineData("treeView", "lineThickness", Tree, true)]
    public void StrokeMetrics_ReachTheVisibleConnectors(string family, string key, string body, bool modern) {
        XDocument svg = Xml(Render(family, key, "7", body, modern));
        XElement[] tracks = svg.Descendants().Where(element => element.Attribute("stroke-width") is not null).ToArray();
        Assert.NotEmpty(tracks);
        // Both widths are in px, as Mermaid draws them: 0.8 of it in scene units, which an SVG at line width 1 writes.
        Assert.All(tracks, track => Assert.Equal(7 * 0.8f, Number(track, "stroke-width"), 3));
    }

    [Theory]
    [InlineData("rowIndent", false)]
    [InlineData("rowIndent", true)]
    [InlineData("paddingX", false)]
    [InlineData("paddingX", true)]
    [InlineData("paddingY", false)]
    [InlineData("paddingY", true)]
    public void TreeMetrics_SeparateDepthsAndRows(string key, bool modern) {
        PixelScene small = Render("treeView", key, "10", Tree, modern);
        PixelScene large = Render("treeView", key, "35", Tree, modern);
        (Vector2 Min, Vector2 Max) beforeParent = small.PartBounds(1);
        (Vector2 Min, Vector2 Max) afterParent = large.PartBounds(1);
        (Vector2 Min, Vector2 Max) beforeChild = small.PartBounds(2);
        (Vector2 Min, Vector2 Max) afterChild = large.PartBounds(2);
        if (key == "paddingY")
            Assert.True(afterChild.Min.Y - afterParent.Min.Y > beforeChild.Min.Y - beforeParent.Min.Y);
        else
            Assert.True(afterChild.Min.X - afterParent.Min.X > beforeChild.Min.X - beforeParent.Min.X);
        Assert.Equal(small.Parts.Select(part => part.SourceSpan), large.Parts.Select(part => part.SourceSpan));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TreeAutomaticIcons_RespectExplicitNoneAndExplicitOverrides(bool modern) {
        const string body = "treeView-beta\nplain.txt\nhidden.txt icon(none)\nexplicit.txt icon(file)";
        XDocument enabled = Xml(Render("treeView", "showIcons", "true", body, modern));
        XDocument disabled = Xml(Render("treeView", "showIcons", "false", body, modern));
        static int Count(XDocument svg) {
            return svg.Descendants().Count(element => element.Name.LocalName == "polygon");
        }
        // One polygon for the folder and one for each file, its folded corner cut out.
        Assert.Equal(3, Count(enabled));
        Assert.Equal(1, Count(disabled));
        Assert.Equal(enabled.Descendants().Count(element => element.Name.LocalName == "text"),
            disabled.Descendants().Count(element => element.Name.LocalName == "text"));
    }

    private static PixelScene Render(string family, string key, string value, string body, bool modern) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("%%{init:{\"" + family + "\":{\"" + key + "\":" + value + "}}}%%\n" + body);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions {
            DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic,
        }));
        Assert.Empty(document.Diagnostics.ToArray());
        return scene;
    }

    private static XDocument Xml(PixelScene scene) => XDocument.Parse(SvgEncoder.EncodeToString(scene, new RasterOptions { LineWidth = 1 }));
    private static float Number(XElement element, string attribute) => float.Parse(element.Attribute(attribute)!.Value, CultureInfo.InvariantCulture);
}
