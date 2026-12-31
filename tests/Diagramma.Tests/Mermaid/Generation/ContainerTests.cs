using System.Globalization;

namespace Diagramma.Tests.Mermaid.Generation;

/// <summary>The builder an element is added with decides where it stands, whenever and from wherever it is called.</summary>
public sealed class ContainerTests {
    [Fact]
    public void AnyOuterBuilder_AddsToItsOwnSubgraph() {
        FlowchartBuilder flow = MermaidDiagram.Flowchart().Subgraph("one", one => {
            one.Node("a1");
            one.Subgraph("two", two => {
                two.Node("a2").Subgraph("three", three => {
                    three.Node("a3");
                    two.Node("b2");
                    one.Node("b1");
                    three.Node("b3");
                });
                one.Node("c1");
                two.Node("c2");
            });
            one.Node("d1");
        });
        Assert.Equal("""
            flowchart TB
            subgraph one ["one"]
              a1
              subgraph two ["two"]
                a2
                subgraph three ["three"]
                  a3
                  b3
                end
                b2
                c2
              end
              b1
              c1
              d1
            end

            """, flow.ToMermaid(), ignoreLineEndingDifferences: true);
        GeneratedDiagram.Parse(flow);
    }

    [Fact]
    public void TheFlowchart_AddsToTheTopLevelFromEveryDepth() {
        FlowchartBuilder flow = MermaidDiagram.Flowchart();
        flow.Subgraph("Team", team => {
            team.Node("Api");
            flow.Node("Bank");
            team.Subgraph("Data", data => {
                data.Node("Db");
                flow.Subgraph("Partner", partner => partner.Node("Shop"));
            });
        }).Node("last");
        Assert.Equal("flowchart TB\nsubgraph Team [\"Team\"]\n  Api\n  subgraph Data [\"Data\"]\n    Db\n  end\nend\nBank\nsubgraph Partner [\"Partner\"]\n  Shop\nend\nlast\n", flow.ToMermaid());
    }

    [Fact]
    public void ASubgraph_GoesOnAtEveryLevel() {
        FlowchartBuilder flow = MermaidDiagram.Flowchart();
        for (int index = 0; index < 3; index++) {
            string node = index.ToString(CultureInfo.InvariantCulture);
            flow.Subgraph("one", "One", one => one
                .Subgraph("two", two => two
                    .Subgraph("three", three => three.Node("c" + node))
                    .Node("b" + node))
                .Node("a" + node));
            if (index % 2 == 0)
                _ = flow.ToMermaid(); // gives the memory back in between
            flow.Node("top" + node);
        }
        Assert.Equal("""
            flowchart TB
            subgraph one ["One"]
              subgraph two ["two"]
                subgraph three ["three"]
                  c0
                  c1
                  c2
                end
                b0
                b1
                b2
              end
              a0
              a1
              a2
            end
            top0
            top1
            top2

            """, flow.ToMermaid(), ignoreLineEndingDifferences: true);
        GeneratedDiagram.Parse(flow);
    }

    [Fact]
    public void GoingOn_NeedsTheSamePlaceTitleAndDirection() {
        FlowchartBuilder flow = MermaidDiagram.Flowchart().Node("node")
            .Subgraph("one", "Title", one => one.Subgraph("two", _ => { }), DiagramDirection.LeftToRight)
            .Subgraph("one", "Title", _ => { }, DiagramDirection.LeftToRight).Subgraph("one", _ => { });
        string before = flow.ToMermaid();
        Assert.Contains("has the title 'Title' already", Assert.Throws<ArgumentException>(() => flow.InSubgraph("one", "Other")).Message, StringComparison.Ordinal);
        Assert.Throws<ArgumentException>(() => flow.InSubgraph("one", MermaidLabel.Markdown("Title")));
        Assert.Throws<ArgumentException>(() => flow.InSubgraph("one", direction: DiagramDirection.TopToBottom));
        Assert.Contains("stands in 'Title'", Assert.Throws<ArgumentException>(() => flow.InSubgraph("two")).Message, StringComparison.Ordinal);
        Assert.Throws<ArgumentException>(() => flow.InSubgraph("node"));
        Assert.Throws<ArgumentException>(() => flow.InSubgraph("one").Node("one"));
        Assert.Equal(before, flow.ToMermaid());
    }

    [Fact]
    public void AnException_LeavesWhatWasAddedInItsPlace() {
        FlowchartBuilder flow = MermaidDiagram.Flowchart();
        Assert.Throws<InvalidCastException>(() => flow.Subgraph("one", one => one.Subgraph("two", two => {
            two.Node("a").Subgraph("three", three => {
                flow.Node("top");
                three.Node("b");
                throw new InvalidCastException();
            });
        })));
        flow.Node("after").Subgraph("one", one => one.Node("late"));
        Assert.Equal("flowchart TB\nsubgraph one [\"one\"]\n  subgraph two [\"two\"]\n    a\n    subgraph three [\"three\"]\n      b\n    end\n  end\n  late\nend\ntop\nafter\n", flow.ToMermaid());
        GeneratedDiagram.Parse(flow);
    }

    [Fact]
    public async Task ASubgraphInAVariable_IsUsedAtAnyTime() {
        FlowchartBuilder flow = MermaidDiagram.Flowchart();
        FlowchartBuilder shop = flow.InSubgraph("shop", "Shop");
        FlowchartBuilder data = shop.InSubgraph("data", direction: DiagramDirection.LeftToRight);
        foreach (string name in new[] { "web", "orders db", "mail" }) {
            await Task.Yield();
            if (name.EndsWith("db", StringComparison.Ordinal))
                data.Database(name);
            else if (name == "mail")
                flow.Node(name);
            else
                shop.Node(name);
        }
        Assert.Same(shop, flow.InSubgraph("shop"));
        Assert.Equal(flow.ToMermaid(), shop.ToMermaid());
        Assert.Contains("subgraph data [\"data\"]\n    direction LR\n    orders_db[(\"orders db\")]\n  end\n  web\nend\nmail\n", flow.ToMermaid(), StringComparison.Ordinal);
        GeneratedDiagram.Parse(flow);
    }

    [Fact]
    public void EdgesAndStyles_BelongToTheFlowchartFromAnywhere() {
        FlowchartBuilder flow = MermaidDiagram.Flowchart().Subgraph("g", g => g.Nodes("a", "b").Edge("a", "b").Edge("b", "a", arrow: new() { Style = new() { Stroke = 1 } })).Edge("g", "c").Node("c");
        Assert.EndsWith("end\nc\na --> b\nb --> a\ng --> c\nlinkStyle 1 stroke:#000001\n", flow.ToMermaid(), StringComparison.Ordinal);
    }

    [Fact]
    public void Clear_EndsThePartsOfADiagram() {
        FlowchartBuilder flow = MermaidDiagram.Flowchart();
        FlowchartBuilder part = flow.InSubgraph("g").InSubgraph("h");
        Assert.Throws<InvalidOperationException>(part.Clear);
        flow.Clear();
        Assert.Throws<InvalidOperationException>(() => part.Node("a"));
        Assert.Throws<InvalidOperationException>(() => part.InSubgraph("a"));
        Assert.Equal("flowchart TB\na\n", flow.Node("a").ToMermaid());
    }

    [Fact]
    public void SequenceBoxes_TakeParticipantsByVariable() {
        SequenceBuilder sequence = MermaidDiagram.Sequence();
        sequence.Box("Shop", shop => {
            shop.Actor("a");
            sequence.Participant("outside");
            shop.Queue("q").Call("a", "q", "first");
        });
        sequence.Box("Shop", shop => shop.Participant("late")).Box("", _ => { }).Box("", _ => { });
        Assert.Equal("""
            sequenceDiagram
            box transparent Shop
              actor a
              participant q@{"type":"queue"}
              participant late
            end
            participant outside
            box transparent
            end
            box transparent
            end
            a->>q: first

            """, sequence.ToMermaid(), ignoreLineEndingDifferences: true);
        string before = sequence.ToMermaid();
        Assert.Throws<ArgumentException>(() => sequence.InBox("Shop").Participant("late"));
        Assert.Throws<ArgumentException>(() => sequence.InBox("Shop", new RgbaColor(1)));
        Assert.Equal(before, sequence.ToMermaid());
        Assert.Same(sequence.InBox("New", new RgbaColor(1)), sequence.InBox("New", new RgbaColor(1)));
        GeneratedDiagram.Parse(sequence);
    }

    [Fact]
    public void SequenceSteps_StandWhereTheScriptIs() {
        SequenceBuilder sequence = MermaidDiagram.Sequence().Participant("a");
        sequence.Loop("l", loop => {
            loop.NoteOver("a", "1");
            sequence.NoteOver("a", "2");
            loop.Opt("o", _ => {
                sequence.NoteOver("a", "3");
                loop.NoteOver("a", "4");
            });
        });
        Assert.EndsWith("loop l\nNote over a: 1\nNote over a: 2\nopt o\nNote over a: 3\nNote over a: 4\nend\nend\n", sequence.ToMermaid(), StringComparison.Ordinal);
    }
}
