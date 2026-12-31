using Diagramma.Mermaid;
using Diagramma.Mermaid.Diagrams.Packet;

namespace Diagramma.Tests.Mermaid.Generation;

/// <summary>A packet diagram: a field has a width, and its place is counted.</summary>
public sealed class PacketBuilderTests {
    [Fact]
    public void Fields_FollowEachOther() {
        (string Name, int Bits)[] rest = [("Length", 16), ("Data", 64)];
        var packet = MermaidDiagram.Packet().Field("Version", 4).Field("Is \"new\"", 1).Fields(rest, field => field.Name, field => field.Bits);
        Assert.Equal("packet\n+4: \"Version\"\n+1: \"Is #quot;new#quot;\"\n+16: \"Length\"\n+64: \"Data\"\n", packet.ToMermaid());
        Assert.Equal([0, 4, 5, 21], GeneratedDiagram.All<PacketField>(packet).Select(field => field.Start));
        Assert.Throws<ArgumentOutOfRangeException>(() => packet.Field("a", 0));
    }
}
