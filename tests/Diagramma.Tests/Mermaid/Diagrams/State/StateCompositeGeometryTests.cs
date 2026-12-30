using System.Globalization;
using System.Xml.Linq;
using Diagramma.Imaging;

namespace Diagramma.Tests.Mermaid.Diagrams.State;

/// <summary>
/// A composite state's frame, body, regions and dividers where Mermaid 13.0.0 puts them (diagram-state layout/prepare.ts,
/// layout/layout.ts and render/render.ts drawComposite), as it writes them for these sources.
/// </summary>
public sealed class StateCompositeGeometryTests {
    private static readonly XNamespace Svg = "http://www.w3.org/2000/svg";

    /// <summary>The corners are the theme's <c>radius</c>, at the top alone, and the body starts 4 px below the title, itself 8 px down.</summary>
    [Theory]
    [InlineData("default", 12, 28.1)]
    [InlineData("dark", 12, 28.1)]
    [InlineData("mc", 12, 28.1)]
    [InlineData("neo", 3, 28.1)]
    [InlineData("neo-dark", 3, 28.1)]
    [InlineData("base", 5, 30.4)]
    [InlineData("forest", 5, 30.4)]
    [InlineData("neutral", 5, 30.4)]
    [InlineData("classic", 5, 30.4)]
    public void ACompositesCornersAndTitleBand_AreItsThemes(string theme, float radius, float band) {
        XElement svg = Draw($"---\nconfig:\n  theme: {theme}\n---\nstateDiagram-v2\nstate Busy {{\n[*] --> Working\nstate Inner {{\nX --> Y\n}}\n}}\n");
        XElement[] frames = [.. Boxes(svg).Where(static box => Is(box, "height", static height => height > 60))];
        XElement[] rounded = [.. frames.Where(static box => box.Attribute("rx") is not null && box.Attribute("stroke") is not null)];
        Assert.Equal(2, rounded.Length);
        foreach (XElement frame in rounded) {
            Assert.Equal(radius, Number(frame, "rx"));
            Assert.Contains(frames, body => body.Attribute("rx") is null && body.Attribute("stroke") is not null && Near(Number(body, "x"), Number(frame, "x")) && Near(Number(body, "width"), Number(frame, "width"))
                && Near(Number(body, "y"), Number(frame, "y") + band) && Near(Number(body, "y") + Number(body, "height"), Number(frame, "y") + Number(frame, "height")));
        }
    }

    /// <summary>
    /// Concurrent regions take the whole body, 50 px apart, each with 20 px round what it holds, and a divider runs midway between
    /// two of them from the title to the foot.
    /// </summary>
    [Theory]
    [InlineData("state Active {\n[*] --> A\nA --> B\n--\n[*] --> C\n}\n", 418, 263, 402, 246.3, new float[] { 209 }, 36.1, 254.3)]
    [InlineData("[*] --> Active\nstate Active {\n[*] --> A\n--\n[*] --> C\nC --> D\n--\nE\n}\nActive --> Z\n", 644, 409, 628, 246.3, new float[] { 209, 435 }, 100.1, 318.3)]
    public void ConcurrentRegions_FillTheBody(string body, float width, float height, float frameWidth, float frameHeight, float[] dividers, float top, float foot) {
        XElement svg = Draw("stateDiagram-v2\n" + body);
        string[] view = ((string)svg.Attribute("viewBox")!).Split(' ');
        Assert.Equal((width, height), (MathF.Round(float.Parse(view[2], CultureInfo.InvariantCulture)), MathF.Round(float.Parse(view[3], CultureInfo.InvariantCulture))));
        XElement frame = Assert.Single(Boxes(svg), static box => Is(box, "height", static height => height > 60) && box.Attribute("rx") is not null && box.Attribute("stroke") is not null);
        Assert.Equal((frameWidth, frameHeight), (Number(frame, "width"), Number(frame, "height")));
        XElement[] lines = [.. svg.Descendants(Svg + "line").Where(static line => line.Attribute("stroke-dasharray") is not null)];
        Assert.Equal(dividers, lines.Select(static line => Number(line, "x1")));
        Assert.All(lines, line => Assert.True(Near(Number(line, "y1"), top) && Near(Number(line, "y2"), foot) && (string?)line.Attribute("stroke-dasharray") == "10 10", line.ToString()));
    }

    /// <summary>A composite reopened with plain states beside its regions keeps its padding round them (13.0.0: 644 x 303).</summary>
    [Fact]
    public void RegionsBesidePlainStates_KeepThePadding() {
        XElement svg = Draw("stateDiagram-v2\nstate Active {\n[*] --> A\n--\n[*] --> C\n}\nstate Active {\nQ --> R\n}\n");
        string[] view = ((string)svg.Attribute("viewBox")!).Split(' ');
        Assert.Equal((644f, 303f), (MathF.Round(float.Parse(view[2], CultureInfo.InvariantCulture)), MathF.Round(float.Parse(view[3], CultureInfo.InvariantCulture))));
    }

    private static IEnumerable<XElement> Boxes(XElement svg) => svg.Descendants(Svg + "rect").Where(static box => box.Attribute("x") is not null);
    private static bool Is(XElement element, string name, Func<float, bool> test) => element.Attribute(name) is not null && test(Number(element, name));
    private static bool Near(float a, float b) => MathF.Abs(a - b) < 0.15f;
    private static float Number(XElement element, string name) => float.Parse((string)element.Attribute(name)!, CultureInfo.InvariantCulture);

    private static XElement Draw(string source) => XDocument.Parse(FlatSvg.EncodeToString(Assert.IsType<PixelScene>(
        MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default })), new RasterOptions())).Root!;
}
