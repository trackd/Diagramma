using System.Globalization;
using System.Xml.Linq;
using Diagramma.Imaging;

namespace Diagramma.Tests.Mermaid.Diagrams.ZenUml;

/// <summary>Mermaid 13 draws a ZenUML comment as text alone beside the sender's lifeline (diagram-zenuml/src/render/render.ts:205-250).</summary>
public sealed class ZenUmlCommentTests {
    private static readonly XNamespace Svg = "http://www.w3.org/2000/svg";

    private static XElement Root(string source) => XDocument.Parse(SvgEncoder.EncodeToString(
        Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default })), new RasterOptions())).Root!;

    [Fact]
    public void Comment_IsUnboxedUnwrappedTextAboveItsMessage() {
        const string comment = "assign a variable from a sync message, which is a long comment";
        XElement root = Root("zenuml\n  A\n  B\n  // " + comment + "\n  A->B.call()");
        XElement text = Assert.Single(root.Descendants(Svg + "text"), static text => text.Value.Contains("assign", StringComparison.Ordinal));
        // One line: no wrapping.
        Assert.Equal(comment, text.Value);
        Assert.Equal("start", (string?)text.Attribute("text-anchor") ?? "start");
        XElement call = Assert.Single(root.Descendants(Svg + "text"), static text => text.Value == "call()");
        Assert.True(Y(text) < Y(call));
        // No note box: the only rectangles are the participants, their activation and the frame.
        Assert.DoesNotContain(root.Descendants(Svg + "rect"), rect => Covers(rect, X(text) + 5, Y(text)));
    }

    private static double X(XElement text) => double.Parse((string)text.Attribute("x")!, CultureInfo.InvariantCulture);
    private static double Y(XElement text) => double.Parse((string)text.Attribute("y")!, CultureInfo.InvariantCulture);

    private static bool Covers(XElement rect, double x, double y) {
        double Read(string name) {
            return double.TryParse((string?)rect.Attribute(name) ?? "0", NumberStyles.Float, CultureInfo.InvariantCulture, out double value) ? value : 1e6;
        }

        double left = Read("x"), top = Read("y"), width = Read("width"), height = Read("height");
        return width < 300 && x >= left && x <= left + width && y >= top && y <= top + height;
    }
}
