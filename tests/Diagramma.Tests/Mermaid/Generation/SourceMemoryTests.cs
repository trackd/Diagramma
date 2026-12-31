using System.Buffers;
using System.Globalization;

namespace Diagramma.Tests.Mermaid.Generation;

/// <summary>A finished builder lends its memory to the next one. No diagram may ever see the text of another.</summary>
public sealed class SourceMemoryTests {
    [Fact]
    public void BuilderThatNothingWasAddedTo_WritesItsKeyword() {
        Assert.Equal("sequenceDiagram\n", MermaidDiagram.Sequence().ToMermaid());
        Assert.Equal("pie\n", MermaidDiagram.PieChart().ToMermaid());
        Assert.Equal("erDiagram\n", MermaidDiagram.EntityDiagram().ToMermaid());
        Assert.Equal("gantt\ndateFormat YYYY-MM-DD HH:mm:ss\n", MermaidDiagram.Gantt().ToMermaid());
        Assert.Equal("flowchart TB\n", MermaidDiagram.Flowchart().ToMermaid());
    }

    private static FlowchartBuilder Fill(FlowchartBuilder flow, string prefix, int count = 40) {
        for (int index = 0; index < count; index++) {
            string name = prefix + index.ToString(CultureInfo.InvariantCulture);
            flow.Node(name, name + " label");
            if (index > 0)
                flow.Edge(name, prefix + "0", "to first");
        }
        return flow;
    }

    private static string Expected(string prefix, int count = 40) {
        FlowchartBuilder flow = MermaidDiagram.Flowchart();
        flow.Clear(); // keeps its own memory, so nothing is lent
        return Fill(flow, prefix, count).ToMermaid();
    }

    [Theory]
    [InlineData("a")]
    [InlineData("\u00E9 ")] // not ASCII, and needs ids
    public void AFinishedBuilder_StaysWholeWhileOthersUseItsMemory(string prefix) {
        string expected = Expected(prefix);
        var buffer = new ArrayBufferWriter<char>();
        FlowchartBuilder first = Fill(MermaidDiagram.Flowchart(), prefix);
        first.WriteTo(buffer);
        Fill(MermaidDiagram.Flowchart(), "other ").ToMermaid();
        first.WriteTo(buffer);
        Assert.Equal(expected + expected, new string(buffer.WrittenSpan));
        Assert.Equal(expected, first.ToMermaid());
        Assert.Same(first.ToMermaid(), first.ToMermaid());
        Assert.NotEmpty(first.Arrange().Parts);
    }

    [Fact]
    public void AFinishedBuilder_CanGrowAgain() {
        FlowchartBuilder first = MermaidDiagram.Flowchart();
        FlowchartBuilder whole = MermaidDiagram.Flowchart();
        for (int index = 0; index < 20; index++) {
            string prefix = "n " + index.ToString(CultureInfo.InvariantCulture) + " ";
            var style = new MermaidStyle { Fill = index };
            Fill(first, prefix).Title(prefix).Raw("%% r").Style(style, prefix + "1").Edge(prefix + "1", prefix + "2", arrow: new() { Style = new() { Stroke = index } });
            Fill(whole, prefix).Title(prefix).Raw("%% r").Style(style, prefix + "1").Edge(prefix + "1", prefix + "2", arrow: new() { Style = new() { Stroke = index } });
            if (index % 2 == 0)
                first.ToMermaid();
            else
                first.WriteTo(new ArrayBufferWriter<char>());
            Assert.Throws<ArgumentException>(() => first.Node(prefix + "1"));
            Fill(MermaidDiagram.Flowchart(), "other").ToMermaid();
        }
        Assert.Equal(whole.ToMermaid(), first.ToMermaid());
        Assert.Throws<InvalidOperationException>(() => first.Edge("n 0 1", "nobody").ToMermaid());
    }

    [Fact]
    public void ASequence_KeepsItsOpenBranchAndParticipantsAcrossOutputs() {
        SequenceBuilder sequence = MermaidDiagram.Sequence().Participants("a", "b").Activate("b");
        SequenceAltBuilder alt = sequence.Alt("x", x => x.Call("a", "b", "1"));
        string before = sequence.ToMermaid();
        Fill(MermaidDiagram.Flowchart(), "other").ToMermaid();
        alt.Else("y", y => y.Call("a", "b", "2"));
        sequence.Deactivate("b").DestroySelf("b", "a", "bye");
        Assert.EndsWith("1\nend\n", before, StringComparison.Ordinal);
        Assert.EndsWith("alt x\na->>b: 1\nelse y\na->>b: 2\nend\ndeactivate b\ndestroy b\nb->>a: bye\n", sequence.ToMermaid(), StringComparison.Ordinal);
        Assert.Throws<InvalidOperationException>(() => sequence.Call("a", "b", "late"));
    }

    [Fact]
    public void BuildersWithinBuilders_HaveTheirOwnMemory() {
        string inner = "";
        FlowchartBuilder outer = Fill(MermaidDiagram.Flowchart(), "o").Subgraph("g", g => {
            inner = Fill(MermaidDiagram.Flowchart(), "i").ToMermaid();
            Fill(g, "p");
            inner += Fill(MermaidDiagram.Flowchart(), "i").ToMermaid();
        });
        Assert.Equal(Expected("i") + Expected("i"), inner);
        Assert.DoesNotContain("i1", outer.ToMermaid(), StringComparison.Ordinal);
        GeneratedDiagram.Parse(outer);
    }

    [Fact]
    public void AnOutputThatFails_GivesNothingBack() {
        FlowchartBuilder flow = Fill(MermaidDiagram.Flowchart(), "a");
        Assert.Throws<InvalidOperationException>(() => flow.Subgraph("g", g => g.Edge("a1", "missing").ToMermaid()));
        Assert.Throws<InvalidCastException>(() => flow.Subgraph("h", _ => throw new InvalidCastException()));
        Fill(MermaidDiagram.Flowchart(), "other").ToMermaid();
        string text = flow.Node("missing").ToMermaid();
        Assert.Equal(Fill(MermaidDiagram.Flowchart(), "a").Subgraph("g", _ => { }).Subgraph("h", _ => { }).Edge("a1", "missing").Node("missing").ToMermaid(), text);
        SequenceBuilder sequence = MermaidDiagram.Sequence();
        Assert.Throws<InvalidOperationException>(() => sequence.Loop("x", loop => loop.ToMermaid()));
        Assert.Equal("sequenceDiagram\nloop x\nend\n", sequence.ToMermaid());
    }

    [Fact]
    public async Task ABuilderThatMovesToAnotherThread_IsNeverShared() {
        FlowchartBuilder flow = Fill(MermaidDiagram.Flowchart(), "a");
        await Task.Factory.StartNew(() => flow.Node("there"), CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);
        string text = flow.ToMermaid();
        Fill(MermaidDiagram.Flowchart(), "other").ToMermaid();
        Assert.Equal(text, flow.ToMermaid());
        Assert.Contains("\nthere\n", text, StringComparison.Ordinal);
    }

    [Fact]
    public void ManyThreadsAskingForOutput_AllGetTheWholeDiagram() {
        for (int round = 0; round < 50; round++) {
            string prefix = "r" + round.ToString(CultureInfo.InvariantCulture) + "_";
            string expected = Expected(prefix);
            FlowchartBuilder flow = Fill(MermaidDiagram.Flowchart(), prefix);
            Parallel.For(0, 16, index => {
                var buffer = new ArrayBufferWriter<char>();
                flow.WriteTo(buffer);
                Fill(MermaidDiagram.Flowchart(), "other").ToMermaid();
                Assert.Equal(expected, index % 2 == 0 ? flow.ToMermaid() : new string(buffer.WrittenSpan));
            });
        }
    }

    [Fact]
    public void ABuilderMisusedByTwoThreads_SpoilsNoOther() {
        string expected = Expected("good");
        for (int round = 0; round < 50; round++) {
            FlowchartBuilder bad = MermaidDiagram.Flowchart();
            Parallel.Invoke([.. Enumerable.Range(0, 4).Select(thread => (Action)(() => {
                for (int index = 0; index < 200; index++) {
                    try {
                        bad.Node($"bad {thread} {index}");
                        if (index % 20 == 0)
                            bad.ToMermaid();
                    }
                    catch (Exception error) when (error is InvalidOperationException or ArgumentException or IndexOutOfRangeException or NullReferenceException) {
                        // its own diagram may be spoiled
                    }
                    if (index % 10 == 0)
                        Assert.Equal(expected, Fill(MermaidDiagram.Flowchart(), "good").ToMermaid());
                }
            }))]);
        }
    }
}
