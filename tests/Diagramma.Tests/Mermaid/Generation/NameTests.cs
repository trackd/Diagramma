namespace Diagramma.Tests.Mermaid.Generation;

/// <summary>The rules for names, which are the same in every diagram type.</summary>
public sealed class NameTests {
    private static string Error(MermaidBuilder builder) => Assert.Throws<InvalidOperationException>(builder.ToMermaid).Message;

    [Fact]
    public void TwoElementsWithOneLabel_NeedNamesOfTheirOwn() {
        FlowchartBuilder flow = MermaidDiagram.Flowchart().Node("Approve");
        Assert.StartsWith("The diagram already has 'Approve'. Names must differ but labels need not: give this one a name of its own and 'Approve' as its label.",
            Assert.Throws<ArgumentException>(() => flow.Node("Approve")).Message, StringComparison.Ordinal);
        flow.Node("second approval", "Approve").Edge("Approve", "second approval");
        Assert.Equal("ApproveApprove", GeneratedDiagram.DrawnText(flow));
        Assert.Throws<ArgumentException>(() => MermaidDiagram.Sequence().Actor("a").Queue("a"));
        Assert.Throws<ArgumentException>(() => MermaidDiagram.EntityDiagram().Entity("a").Entity("a"));
    }

    [Theory]
    [InlineData("Order API", "Order AIP", "Order API")]
    [InlineData("Order API", "order api", "Order API")]
    [InlineData("Orders", "Order", "Orders")]
    [InlineData("paid", "piad", "paid")]
    [InlineData("paid", "pay", null)]
    [InlineData("a", "b", null)]
    [InlineData("a", "ab", null)]
    [InlineData("a", "A", "a")]
    [InlineData("Order API", "Invoice", null)]
    public void AMisspelledName_IsReportedWithTheClosestOne(string added, string used, string? suggestion) {
        string hint = suggestion is null ? "" : $" (did you mean '{suggestion}'?)";
        Assert.Equal($"'{used}'{hint} is used but never added. Add it with Node, Path or Subgraph.", Error(MermaidDiagram.Flowchart().Node(added).Node("something else").Edge(added, used)));
    }

    [Fact]
    public void SeveralUnknownNames_AreListedUpToThree() {
        FlowchartBuilder flow = MermaidDiagram.Flowchart().Node("cart").Edge("cart", "Stock").Style(new() { Bold = true }, "crat");
        Assert.Equal("'Stock', 'crat' (did you mean 'cart'?) are used but never added. Add them with Node, Path or Subgraph.", Error(flow));
        flow.Edge("Bank", "Invoice");
        Assert.Equal("'Stock', 'crat' (did you mean 'cart'?), 'Bank' and others are used but never added. Add them with Node, Path or Subgraph.", Error(flow));
        GeneratedDiagram.Parse(flow.Nodes("Stock", "crat", "Bank", "Invoice"));
    }

    [Fact]
    public void AnEdge_MayComeBeforeItsNodes() {
        FlowchartBuilder flow = MermaidDiagram.Flowchart().Edge("first step", "end").Node("first step").Node("end");
        Assert.Equal("flowchart TB\nfirst_step[\"first step\"]\nend_[\"end\"]\nfirst_step --> end_\n", flow.ToMermaid());
        GeneratedDiagram.Parse(flow);
    }

    [Fact]
    public void ANodeInASubgraph_IsNamedFromAnywhereAndOnlyOnce() {
        FlowchartBuilder flow = MermaidDiagram.Flowchart().Edge("web", "db")
            .Subgraph("outer", outer => outer.Node("web").Edge("db", "web").Subgraph("inner", inner => inner.Node("db")))
            .Edge("web", "inner");
        Assert.Equal(3, GeneratedDiagram.All<FlowchartEdge>(flow).Count);
        Assert.Throws<ArgumentException>(() => flow.Node("db"));
        Assert.Throws<ArgumentException>(() => flow.Subgraph("other", other => other.Node("db")));
    }

    [Fact]
    public void AKeyOutsideTheCollection_IsAnUnknownNameLikeAnyOther() {
        (string Id, string[] Uses)[] services = [("web", ["billing", "S3"]), ("billing", [])];
        FlowchartBuilder flow = MermaidDiagram.Flowchart().Nodes(services, service => service.Id).Edges(services, service => service.Id, service => service.Uses);
        Assert.StartsWith("'S3' is used but never added.", Error(flow), StringComparison.Ordinal);
        GeneratedDiagram.Parse(flow.Node("S3"));
        var known = services.Select(service => service.Id).ToHashSet();
        GeneratedDiagram.Parse(MermaidDiagram.Flowchart().Nodes(services, service => service.Id).Edges(services, service => service.Id, service => service.Uses.Where(known.Contains)));
    }

    [Fact]
    public void TheFirstText_IsTheNameAndTheSecondTheLabel() {
        Assert.Equal("flowchart TB\na[\"b\"]\nsubgraph c [\"d\"]\nend\n", MermaidDiagram.Flowchart().Node("a", "b").Subgraph("c", "d", _ => { }).ToMermaid());
        Assert.Equal("sequenceDiagram\nparticipant a as b\nactor c as d\n", MermaidDiagram.Sequence().Participant("a", "b").Actor("c", "d").ToMermaid());
    }
}
