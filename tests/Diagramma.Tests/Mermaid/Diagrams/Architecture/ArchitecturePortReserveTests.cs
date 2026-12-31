using System.Globalization;
using System.Numerics;
using System.Text;
using System.Xml.Linq;
using Diagramma.Imaging;

namespace Diagramma.Tests.Mermaid.Diagrams.Architecture;

public sealed class ArchitecturePortReserveTests {
    [Fact]
    public void FramedCaptions_UseTheHostNodeTextRole() {
        const string source = "architecture-beta\nservice a(server)[Alpha]\nservice b(database)[Beta]\na:T -[Flow 1]-> B:b\na:T -[Flow 2]-> B:b\na:T -[Flow 3]-> B:b\na:T -[Flow 4]-> B:b\na:T -[Flow 5]-> B:b";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        DiagramTheme theme = DiagramTheme.Default with { NodeFill = 0x101010, NodeText = 0xffffff, Text = 0x112233 };
        Assert.True(ArchitectureLayout.Arrange(document, new PixelLayoutOptions { Theme = theme }, null, out PixelSceneBuilder? builder, out _));
        GeometryLabel[] captions = builder.Labels.Where(label => label.Value is "Alpha" or "Beta").ToArray();
        Assert.Equal(2, captions.Length);
        Assert.All(captions, label => Assert.Equal(0xffffff, label.Color));
    }

    [Theory]
    [InlineData(2, 'T', 'B', false)]
    [InlineData(3, 'T', 'B', false)]
    [InlineData(4, 'B', 'T', false)]
    [InlineData(6, 'R', 'L', false)]
    [InlineData(8, 'R', 'L', false)]
    [InlineData(8, 'T', 'B', false)]
    [InlineData(8, 'T', 'B', true)]
    [InlineData(8, 'T', 'T', true)]
    public void MeasuredSideRoom_KeepsBundleCaptionsReadableWithoutShrinkingFonts(int count, char from, char to, bool grouped) {
        var source = new StringBuilder("architecture-beta\n");
        if (grouped)
            source.Append("group g1(cloud)[Left]\ngroup g2(cloud)[Right]\n");
        source.Append("service a(server)[Alpha]").Append(grouped ? " in g1" : "").Append('\n');
        source.Append("service b(database)[Beta]").Append(grouped ? " in g2" : "").Append('\n');
        string modifier = grouped ? "{group}" : "";
        for (int i = 0; i < count; i++)
            source.Append('a').Append(modifier).Append(':').Append(from).Append(" -[Flow ").Append(i + 1).Append("]-> ").Append(to).Append(":b").Append(modifier).Append('\n');
        string text = source.ToString();
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(text);
        foreach (DiagramTheme? theme in new[] { DiagramTheme.Classic, DiagramTheme.Default }) {
            Assert.True(ArchitectureLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = theme, Width = 300 }, null, out PixelSceneBuilder? builder, out Vector2 size));
            Assert.All(builder.Labels, label => Assert.Equal(theme == DiagramTheme.Default ? 14 : 16, label.FontSize));
            for (int i = 0; i < builder.Labels.Count; i++) {
                (Vector2 low, Vector2 high) = Box(builder.Labels[i]);
                for (int j = i + 1; j < builder.Labels.Count; j++) {
                    (Vector2 min, Vector2 max) = Box(builder.Labels[j]);
                    Assert.False(MathF.Min(high.X, max.X) - MathF.Max(low.X, min.X) > 1 && MathF.Min(high.Y, max.Y) - MathF.Max(low.Y, min.Y) > 1);
                }
            }
            PixelScene scene = builder.Build(size.X, size.Y);
            if (theme == DiagramTheme.Default) {
                XNamespace svg = "http://www.w3.org/2000/svg";
                XElement[] rectangles = XDocument.Parse(SvgEncoder.EncodeToString(scene, new RasterOptions())).Descendants(svg + "rect").ToArray();
                XElement[] icons = rectangles
                    .Where(rect => (string?)rect.Attribute("fill") == "#087ebf" && (string?)rect.Attribute("width") == "80").ToArray();
                Assert.Equal(2, icons.Length);
                Assert.All(icons, icon => Assert.Equal("80", icon.Attribute("height")!.Value));
                XElement[] frames = rectangles.Where(rect => (string?)rect.Attribute("rx") == "5" && (string?)rect.Attribute("fill") is not (null or "none")).ToArray();
                if (frames.Length > 0) {
                    foreach (GeometryLabel label in builder.Labels.Where(label => label.Value is "Alpha" or "Beta")) {
                        Assert.Contains(frames, frame => label.Left >= Number(frame, "x") - 0.02f
                            && label.Left + label.Width <= Number(frame, "x") + Number(frame, "width") + 0.02f
                            && label.Y - (label.FontSize / 2) >= Number(frame, "y") - 0.02f
                            && label.Y + (label.FontSize / 2) <= Number(frame, "y") + Number(frame, "height") + 0.02f);
                    }
                }
            }
            Assert.Equal(count, scene.Parts.Count(part => part.Kind == ScenePartKind.Edge));
            foreach (ScenePart part in scene.Parts) {
                Assert.NotNull(part.SourceSpan);
                Assert.InRange(part.SourceSpan.Value.Start, 0, text.Length);
                Assert.InRange(part.SourceSpan.Value.End, part.SourceSpan.Value.Start, text.Length);
            }
            float fittedFont = (theme == DiagramTheme.Default ? 14 : 16) * MathF.Min(1, 300 / size.X);
            Assert.True(fittedFont >= 8);
        }
        Assert.Empty(document.Diagnostics.ToArray());

        // A label beside an upright line is turned to read up it.
        static (Vector2 Min, Vector2 Max) Box(in GeometryLabel label) {
            Assert.True(label.Rotation is 0 or -90);
            Vector2 center = new(label.Left + (label.Width / 2), label.Y), half = new Vector2(label.Width, label.FontSize) / 2;
            return label.Rotation == 0 ? (center - half, center + half) : (center - new Vector2(half.Y, half.X), center + new Vector2(half.Y, half.X));
        }

        static float Number(XElement element, string name) {
            return float.Parse(element.Attribute(name)!.Value, CultureInfo.InvariantCulture);
        }
    }
}
