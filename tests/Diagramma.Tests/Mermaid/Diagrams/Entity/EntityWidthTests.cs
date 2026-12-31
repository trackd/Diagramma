using System.Numerics;
using Diagramma.Imaging;

namespace Diagramma.Tests.Mermaid.Diagrams.Entity;

public sealed class EntityWidthTests {
    private const string Source = "erDiagram\nA ||--o| B : optional\nA ||--|{ C : required\nA ||--o{ D : several";

    /// <summary>The pages of Mermaid 13.0.0 for a line that ends at a group's frame, or crosses it to an entity inside.</summary>
    [Theory]
    [InlineData("TB", "g ||--o{ B : has", 180, 289)]
    [InlineData("TB", "B ||--o{ g : has", 180, 289)]
    [InlineData("TB", "g ||--|| B : \"\"", 180, 265)]
    [InlineData("TB", "A ||--o{ B : has", 180, 309)]
    [InlineData("LR", "g ||--o{ B : has", 399, 139)]
    [InlineData("LR", "A ||--o{ B : has", 419, 139)]
    public void LineOverAFramesBorder_HasMermaidsPage(string direction, string line, int width, int height) {
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange($"erDiagram\ndirection {direction}\nsubgraph g [Shop]\nA\nend\nB\n{line}\n", new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
        (int pageWidth, int pageHeight) = scene.GetSize();
        Assert.InRange(pageWidth, width - 1, width + 1);
        Assert.InRange(pageHeight, height - 1, height + 1);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void CompactedForks_KeepHostFontsAndSourceThemeContext(bool dark, bool monospace) {
        string source = (dark ? "%%{init:{\"theme\":\"dark\"}}%%\n" : "") + Source;
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        var font = new LabelFont { Kind = monospace ? LabelFontKind.Monospace : LabelFontKind.Sans, Size = 20 };
        LayoutSettings options = ThemeReader.Apply(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default, Font = font, Width = 300 });
        PixelGraph graph = Assert.IsType<PixelGraph>(EntityLayout.Arrange(document, options));
        float expectedSize = options.Theme!.ReduxColorSlots ? font.Size * 14 / 16 : font.Size;
        Assert.All(graph.Boxes, box => {
            Assert.Equal(font.Family, box.Text.Font.Family);
            Assert.Equal(expectedSize, box.Text.Font.Size);
        });
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData("TB", 200)]
    [InlineData("BT", 200)]
    [InlineData("LR", 50)]
    [InlineData("RL", 50)]
    public void CustomHostSpacingAndHorizontalLayouts_AreTightenedToo(string direction, int spacing) {
        string source = Source.Replace("erDiagram\n", "erDiagram\ndirection " + direction + "\n", StringComparison.Ordinal);
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        var natural = new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default, NodeSpacing = spacing };
        PixelGraph first = Assert.IsType<PixelGraph>(EntityLayout.Arrange(document, natural));
        PixelGraph second = Assert.IsType<PixelGraph>(EntityLayout.Arrange(document, natural with { Width = 300 }));
        Assert.True(second.Graph.Width < first.Graph.Width, $"{second.Graph.Width} is not less than {first.Graph.Width}.");
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false, 1600)]
    [InlineData(true, 1600)]
    public void AlreadyFittingLayouts_RetainTheirOutput(bool modern, int width) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Source);
        var natural = new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic };
        PixelScene first = Assert.IsType<PixelScene>(OrNull.Arrange(document, natural));
        PixelScene second = Assert.IsType<PixelScene>(OrNull.Arrange(document, natural with { Width = width }));
        Assert.Equal(SvgEncoder.EncodeToString(first, new RasterOptions()), SvgEncoder.EncodeToString(second, new RasterOptions()));
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void UnsetNodeSpacing_IsVersion12Gap(bool modern) {
        // Mermaid 13 diagram-er layout/size-keys.ts: an unset `er.nodeSpacing` draws as V12_NODE_GAP (40 px) in every theme.
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Source);
        var natural = new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic };
        string unset = SvgEncoder.EncodeToString(Assert.IsType<PixelScene>(OrNull.Arrange(document, natural)), new RasterOptions());
        string gap40 = SvgEncoder.EncodeToString(Assert.IsType<PixelScene>(OrNull.Arrange(document, natural with { NodeSpacing = 40 })), new RasterOptions());
        string gap140 = SvgEncoder.EncodeToString(Assert.IsType<PixelScene>(OrNull.Arrange(document, natural with { NodeSpacing = 140 })), new RasterOptions());
        Assert.Equal(gap40, unset);
        Assert.NotEqual(gap140, unset);
    }

    /// <summary>Half of the gap is left, as in Mermaid 13.0.0 (core/src/layout/layered/index.ts).</summary>
    [Fact]
    public void ExplicitSourceSpacing_IsHalvedOnAPageTooWide() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("%%{init:{\"er\":{\"nodeSpacing\":140}}}%%\n" + Source);
        var natural = new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default };
        PixelGraph first = Assert.IsType<PixelGraph>(EntityLayout.Arrange(document, natural));
        PixelGraph second = Assert.IsType<PixelGraph>(EntityLayout.Arrange(document, natural with { Width = 300 }));
        Assert.Equal(first.Graph.Width - (2 * 140 / 2), second.Graph.Width, 1f);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData("TB")]
    [InlineData("BT")]
    public void ImplicitModernForks_KeepReadableFontsCardinalitiesAndSourceOwners(string direction) {
        string source = Source.Replace("erDiagram\n", "erDiagram\ndirection " + direction + "\n", StringComparison.Ordinal);
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        PixelGraph graph = Assert.IsType<PixelGraph>(EntityLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default, Width = 300 }));
        Assert.True(graph.Graph.Width <= 450, $"The implicit modern spacing should leave readable text; actual {graph.Graph.Width}.");
        Assert.All(graph.Boxes, box => Assert.Equal(14, box.Text.Font.Size));
        Assert.Equal(new[] { "A", "B", "C", "D" }, graph.Boxes.Select(box => box.Id));
        Assert.Equal(new[] { "optional", "required", "several" }, graph.Lines.Select(line => line.Label));
        Assert.All(graph.Lines, line => Assert.Equal(EdgeMarker.ExactlyOne, line.Start));
        Assert.Equal(new[] { EdgeMarker.ZeroOrOne, EdgeMarker.OneOrMore, EdgeMarker.ZeroOrMore }, graph.Lines.Select(line => line.End));
        string[] relations = ["A ||--o| B : optional", "A ||--|{ C : required", "A ||--o{ D : several"];
        for (int i = 0; i < graph.Lines.Count; i++) {
            SourceSpan span = Assert.IsType<SourceSpan>(graph.Lines[i].SourceSpan);
            Assert.Equal(relations[i], source.Substring(span.Start, span.Length));
            Assert.True(direction == "TB" ? graph.Graph.Items[i + 1].Center.Y > graph.Graph.Items[0].Center.Y : graph.Graph.Items[i + 1].Center.Y < graph.Graph.Items[0].Center.Y);
        }
        Assert.Empty(document.Diagnostics.ToArray());
    }

    /// <summary>
    /// Three relations in one gap each need to go over the next, so no order of the tracks keeps them all apart: the one to the payment
    /// provider came in on the line by which the one to Stock goes on, and slides a track's width along its box.
    /// </summary>
    [Fact]
    public void RelationsThatEachNeedToGoOverTheNext_DoNotShareALine() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("erDiagram\ndirection LR\nN6[\"Queue\"]\nN8[\"Search index\"]\nN9[\"Audit\"]\nN11[\"Login\"]\nN17[\"Export\"]\nsubgraph G0 [\"Group 0\"]\nN0[\"Orders\"]\nN1[\"Users\"]\nN2[\"Cache\"]\nN3[\"Billing\"]\nN4[\"API gateway\"]\nN5[\"SQL\"]\nsubgraph G1 [\"Group 1\"]\nN7[\"Mail\"]\nN10[\"Report\"]\nend\nend\nsubgraph G2 [\"Group 2\"]\nN12[\"Stock\"]\nN13[\"Web\"]\nN14[\"Payment provider\"]\nN15[\"Log\"]\nN16[\"Sync\"]\nend\nN0 }o--|| N1 : \"\"\nN0 ||--|| N2 : \"sends to\"\nN2 }o--|| N3 : \"\"\nN3 }|..|{ N4 : \"no\"\nN5 }|..|{ N6 : \"\"\nN4 }|..|{ N7 : \"\"\nN6 ||--|| N8 : \"no\"\nN7 ||--o{ N9 : \"sends to\"\nN8 ||--|| N10 : \"\"\nN10 }o--|| N11 : \"yes\"\nN8 ||--o{ N12 : \"\"\nN11 }o--|| N14 : \"\"\nN14 }o--|| N15 : \"\"\nN13 }o--|| N16 : \"\"\nN15 ||--o{ N17 : \"\"\nN5 }o--|| N16 : \"yes\"\nN5 ||--o{ N15 : \"\"\nN1 ||--|| N17 : \"\"\nN7 ||--o{ N13 : \"\"\n");
        LayeredGraph graph = Assert.IsType<PixelGraph>(EntityLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default })).Graph;
        for (int a = 0; a < graph.Edges.Length; a++) {
            for (int b = a + 1; b < graph.Edges.Length; b++)
                Assert.True(Shared(graph.Route(a), graph.Route(b)) < 1, $"{a} and {b}");
        }

        static float Shared(ReadOnlySpan<Vector2> one, ReadOnlySpan<Vector2> other) {
            float most = 0;
            for (int i = 1; i < one.Length; i++) {
                for (int j = 1; j < other.Length; j++) {
                    var low = Vector2.Max(Vector2.Min(one[i - 1], one[i]), Vector2.Min(other[j - 1], other[j]));
                    var high = Vector2.Min(Vector2.Max(one[i - 1], one[i]), Vector2.Max(other[j - 1], other[j]));
                    // On one line, or less than a pixel beside it.
                    if (high.Y - low.Y > -1 && high.X - low.X > -1 && Across(one[i - 1], one[i]) == Across(other[j - 1], other[j]))
                        most = MathF.Max(most, Across(one[i - 1], one[i]) ? high.X - low.X : high.Y - low.Y);
                }
            }
            return most;
        }

        static bool Across(Vector2 a, Vector2 b) {
            return MathF.Abs(a.X - b.X) > MathF.Abs(a.Y - b.Y);
        }
    }
}
