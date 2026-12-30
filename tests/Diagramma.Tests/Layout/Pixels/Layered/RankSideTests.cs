using Diagramma.Layout.Pixels;

namespace Diagramma.Tests.Layout.Pixels.Layered;

/// <summary>
/// A rank whose boxes only send links stands on one line, and one whose boxes only receive them hangs from one, groups counted
/// as boxes, as Mermaid 13.0.0 places them (core/src/layout/layered/layered.ts).
/// </summary>
public sealed class RankSideTests {
    private static readonly LayeredSpacing Spacing = new(50, 50, 10, 8, 100_000);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ASendingRank_StandsOnOneLine_AndAReceivingOneHangsFromOne(bool stepped) {
        var graph = new LayeredGraph { Stepped = stepped };
        int tall = graph.AddNode(80, 120), low = graph.AddNode(80, 40), end = graph.AddNode(80, 40), tallEnd = graph.AddNode(80, 100);
        graph.AddEdge(tall, end);
        graph.AddEdge(low, tallEnd);
        graph.Arrange(FlowDirection.Down, Spacing);
        Assert.Equal(graph.Items[tall].Bottom, graph.Items[low].Bottom, 0.01f);
        Assert.Equal(graph.Items[end].Top, graph.Items[tallEnd].Top, 0.01f);
    }

    [Fact]
    public void AGroup_CountsAsABoxOfItsRank() {
        var graph = new LayeredGraph { Stepped = true };
        int start = graph.AddNode(80, 40), group = graph.AddCluster(new Insets(20, 20, 20, 20)), low = graph.AddNode(80, 40);
        int first = graph.AddNode(80, 40, group), second = graph.AddNode(80, 40, group);
        graph.AddEdge(first, second);
        graph.AddEdge(start, group);
        graph.AddEdge(start, low);
        graph.Arrange(FlowDirection.Down, Spacing);
        Assert.Equal(graph.Items[group].Top, graph.Items[low].Top, 0.01f);
    }

    [Fact]
    public void ARankWithBothKinds_IsCentred() {
        var graph = new LayeredGraph { Stepped = true };
        int start = graph.AddNode(80, 40), tall = graph.AddNode(80, 120), low = graph.AddNode(80, 40), end = graph.AddNode(80, 40);
        graph.AddEdge(start, tall);
        graph.AddEdge(start, low);
        graph.AddEdge(tall, end);
        graph.Arrange(FlowDirection.Down, Spacing);
        Assert.Equal(graph.Items[tall].Y, graph.Items[low].Y, 0.01f);
    }
}
