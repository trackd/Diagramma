using System.Buffers;
using Diagramma.Imaging;
using Diagramma.Mermaid;

namespace Diagramma.Tests.Mermaid.Allocation;

/// <summary>A layout's row maps are rented and not cleared: an entry read before it is written holds what an earlier user left.</summary>
public sealed class PoisonedPoolTests {
    [Theory]
    [InlineData("stateDiagram-v2\nstate X {\n direction LR\n a --> c\n --\n b --> d\n}")]
    [InlineData("stateDiagram-v2\nstate X {\n a --> c\n direction LR\n --\n direction TB\n b --> d\n --\n e\n}")]
    [InlineData("stateDiagram-v2\nstate X {\n direction LR\n [*] --> a\n --\n}")]
    [InlineData("stateDiagram-v2\nstate X {\n state Y {\n  direction LR\n  a --> c\n  --\n  [*] --> b\n  b --> [*]\n }\n --\n d:::k\n note right of d : n\n}\nclassDef k fill:red\nX --> Z")]
    [InlineData("stateDiagram-v2\na --> b\nstate b {\n direction RL\n c --> a\n}\nstate b {\n direction LR\n d --> e\n --\n f\n}")]
    [InlineData("flowchart TD\na:::k --> s\nsubgraph s\n direction LR\n b --> c\n a\nend\nc --> t\nsubgraph t\n d\nend\nclassDef k fill:red")]
    public void RowMaps_AreReadOnlyAfterTheyAreWritten(string source) {
        using var context = new MermaidParserContext();
        string? cells = OrNull.ArrangeText(context.ParseReused(source), new TextLayoutOptions { Width = 200 })?.ToText();
        PixelScene? scene = OrNull.Arrange(context.ParseReused(source));
        Assert.NotNull(cells);
        Assert.NotNull(scene);
        Poison();
        Assert.Equal(cells, OrNull.ArrangeText(context.ParseReused(source), new TextLayoutOptions { Width = 200 })?.ToText());
        Poison();
        Assert.Equal(SvgEncoder.EncodeToString(scene, new RasterOptions()), SvgEncoder.EncodeToString(MermaidDiagram.Arrange(context.ParseReused(source)), new RasterOptions()));
    }

    /// <summary>Mermaid 13: a direction before the first <c>--</c> is the first region's, not the composite's nor the other regions'.</summary>
    [Fact]
    public void DirectionBeforeTheFirstDivider_IsOfTheFirstRegion() {
        Poison();
        PixelScene scene = MermaidDiagram.Arrange("stateDiagram-v2\nstate X {\n direction LR\n a --> c\n --\n b --> d\n}");
        Assert.Equal(Center("a").Y, Center("c").Y, 1f);
        Assert.Equal(Center("b").X, Center("d").X, 1f);

        System.Numerics.Vector2 Center(string id) {
            (System.Numerics.Vector2 min, System.Numerics.Vector2 max) = scene.PartBounds(scene.Parts.ToList().FindIndex(part => part.Id == id));
            return (min + max) / 2;
        }
    }

    /// <summary>Fills the arrays that this thread gets from the pool with a value that is no index.</summary>
    private static void Poison() {
        for (int size = 16; size <= 4096; size *= 2) {
            var rented = new int[32][];
            for (int i = 0; i < rented.Length; i++) {
                rented[i] = ArrayPool<int>.Shared.Rent(size);
                Array.Fill(rented[i], int.MaxValue);
            }
            foreach (int[] array in rented)
                ArrayPool<int>.Shared.Return(array);
        }
    }
}
