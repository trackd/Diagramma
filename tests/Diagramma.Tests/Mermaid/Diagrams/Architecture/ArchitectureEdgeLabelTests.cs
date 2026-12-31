using System.Numerics;
using Diagramma.Imaging;
using Diagramma.Mermaid;

namespace Diagramma.Tests.Mermaid.Diagrams.Architecture;

/// <summary>An edge's label stands where Mermaid 13.0.0 puts it (diagram-architecture/src/render/edges.ts), or on its line where that is taken.</summary>
public sealed class ArchitectureEdgeLabelTests {
    private const string Services = "architecture-beta\nservice a(server)[Alpha]\nservice b(database)[Beta]\n";

    [Theory]
    [InlineData("reads")]
    [InlineData("reads every record of it")]
    public void LevelLine_HasItsLabelUnderItAndStaysAsShort(string text) {
        (List<GeometryLabel> labels, Vector2[] line, _) = Draw(Services + "a:R -[" + text + "]-> L:b");
        Assert.Equal(60, line[1].X - line[0].X, 0.1f);
        Assert.Equal(text, string.Join(' ', labels.Select(static label => label.Value)));
        // 13.0.0 writes the first line 18.62 px under the edge, by its baseline.
        Assert.Equal(line[0].Y + 14, labels[0].Y, 1f);
        Assert.All(labels, label => {
            Assert.Equal(0, label.Rotation);
            Assert.True(label.Width <= 60.1f);
        });
    }

    [Fact]
    public void UprightLine_HasItsLabelTurnedBesideIt() {
        (List<GeometryLabel> labels, Vector2[] line, _) = Draw(Services + "a:B -[writes it]-> T:b");
        Assert.Equal(["writes", "it"], labels.Select(static label => label.Value));
        Assert.All(labels, static label => Assert.Equal(-90, label.Rotation));
        Assert.Equal(line[0].X + 14, Center(labels[0]).X, 1f);
        Assert.True(Center(labels[1]).X > Center(labels[0]).X);
    }

    [Fact]
    public void LabelThatWouldLieOnTheNextLine_GoesToTheOtherSide() {
        (List<GeometryLabel> labels, Vector2[] line, _) = Draw(Services + "a:B -[note 2]-> T:b\na:B --> T:b");
        GeometryLabel label = Assert.Single(labels);
        Assert.Equal(-90, label.Rotation);
        Assert.Equal(line[0].X - 14, label.Left + (label.Width / 2), 1f);
    }

    [Fact]
    public void LongLabelsOfSeveralEdges_WidenTheGapAndStayWhole() {
        (List<GeometryLabel> labels, Vector2[] line, _) = Draw(Services + "a:R -[Reads every record of it]-> L:b\na:R -[Writes the changed ones]-> L:b");
        Assert.Equal(["Reads every record of it", "Writes the changed ones"], labels.Select(static label => label.Value));
        Assert.True(line[1].X - line[0].X > labels[0].Width);
    }

    [Fact]
    public void LineWithABend_CarriesItsLabelLevel() {
        (List<GeometryLabel> labels, Vector2[] line, _) = Draw(Services + "a:R -[a bend]-> T:b");
        GeometryLabel label = Assert.Single(labels);
        Assert.Equal(0, label.Rotation);
        Assert.Equal(line[0].Y, label.Y, 1f);
    }

    [Fact]
    public void Lines_HaveSquareCorners() {
        (_, Vector2[] line, PixelScene scene) = Draw(Services + "a:R -- T:b");
        Assert.Equal(3, line.Length);
        string corner = FormattableString.Invariant($"{MathF.Round(line[1].X, 2)},{MathF.Round(line[1].Y, 2)}");
        Assert.Contains(" " + corner + " ", SvgEncoder.EncodeToString(scene, new RasterOptions()), StringComparison.Ordinal);
    }

    private static Vector2 Center(in GeometryLabel label) => new(label.Left + (label.Width / 2), label.Y);

    // The edges' labels, and the first edge's line.
    private static (List<GeometryLabel> Labels, Vector2[] Line, PixelScene Scene) Draw(string source) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.False(document.HasErrors);
        Assert.True(ArchitectureLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }, null, out var builder, out var size));
        List<GeometryLabel> labels = [.. builder.Labels.Where(static label => label.Value is not ("Alpha" or "Beta"))];
        PixelScene scene = builder.Build(size.X, size.Y);
        return (labels, scene.PartAreas.ToArray().First(static area => area.Line).Points!, scene);
    }
}
