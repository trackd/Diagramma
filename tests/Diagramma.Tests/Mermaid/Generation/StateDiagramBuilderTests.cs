
namespace Diagramma.Tests.Mermaid.Generation;

public sealed class StateDiagramBuilderTests {
    [Fact]
    public void StatesAndTransitions_WriteReadableSource() {
        StateDiagramBuilder order = MermaidDiagram.StateDiagram(DiagramDirection.LeftToRight)
            .Start("Open")
            .State("Open")
            .Choice("paid")
            .Composite("Shipping", "On its way", shipping => shipping
                .Start("Packing")
                .States("Packing", "In transit")
                .Transition("Packing", "In transit", "picked up")
                .End("In transit"), DiagramDirection.TopToBottom)
            .Transition("Open", "paid", "pay")
            .Transition("paid", "Shipping")
            .End("Shipping", "delivered")
            .NoteRight("Open", "Waits for the customer");
        Assert.Equal("""
            stateDiagram-v2
            direction LR
            [*] --> Open
            Open
            state paid <<choice>>
            state "On its way" as Shipping {
              direction TB
              [*] --> Packing
              Packing
              state "In transit" as In_transit
              In_transit --> [*]
            }
            Shipping --> [*] : delivered
            Packing --> In_transit : picked up
            Open --> paid : pay
            paid --> Shipping
            note right of Open : Waits for the customer

            """, order.ToMermaid(), ignoreLineEndingDifferences: true);
        GeneratedDiagram.Parse(order);
        Assert.NotEmpty(order.Arrange().Parts);
    }

    [Fact]
    public void Points_RoundTrip() {
        List<StateDeclaration> states = GeneratedDiagram.All<StateDeclaration>(MermaidDiagram.StateDiagram().Choice("a b").Fork("f").Join("j"));
        Assert.Equal([("a_b", StateNodeKind.Choice), ("f", StateNodeKind.Fork), ("j", StateNodeKind.Join)], states.Select(state => (state.Id.ToString(), state.Stereotype)));
    }

    [Fact]
    public void AnyBuilder_AddsToItsOwnState() {
        StateDiagramBuilder diagram = MermaidDiagram.StateDiagram();
        diagram.Composite("one", one => one.Composite("two", two => two.Composite("three", three => {
            three.State("c");
            two.State("b");
            one.State("a");
            diagram.State("top");
            three.State("c2");
        })));
        _ = diagram.ToMermaid();
        diagram.InComposite("one").InComposite("two").State("late");
        Assert.Equal("""
            stateDiagram-v2
            direction TB
            state "one" as one {
              state "two" as two {
                state "three" as three {
                  c
                  c2
                }
                b
                late
              }
              a
            }
            top

            """, diagram.ToMermaid(), ignoreLineEndingDifferences: true);
        GeneratedDiagram.Parse(diagram);
        Assert.Throws<ArgumentException>(() => diagram.InComposite("two"));
        Assert.Throws<ArgumentException>(() => diagram.InComposite("one", "Other"));
        Assert.Throws<ArgumentException>(() => diagram.InComposite("top"));
        Assert.Throws<ArgumentException>(() => diagram.State("one"));
    }

    [Fact]
    public void Regions_RunBesideEachOther() {
        StateDiagramBuilder diagram = MermaidDiagram.StateDiagram().Composite("both", both => both.Start("a").State("a").Region().Start("b").State("b"));
        Assert.Equal(2, GeneratedDiagram.All<StateRegion>(diagram).Count);
        Assert.Throws<InvalidOperationException>(diagram.Region);
    }

    [Fact]
    public void Collections_DescribeATransitionTable() {
        (string From, string To, string? On)[] table = [("a", "b", "go"), ("b", "a", null)];
        StateDiagramBuilder diagram = MermaidDiagram.StateDiagram().States("a", "b").Transitions(table, row => row.From, row => row.To, row => row.On);
        Assert.EndsWith("a --> b : go\nb --> a\n", diagram.ToMermaid(), StringComparison.Ordinal);
        GeneratedDiagram.Parse(diagram);
    }

    [Theory]
    [InlineData("state", "state_")]
    [InlineData("End", "End_")]
    [InlineData("note", "note_")]
    [InlineData("Active", "Active")]
    [InlineData("[*]", "n")]
    public void Ids_AreNeverKeywordsOrSyntax(string name, string id) {
        StateTransition transition = Assert.Single(GeneratedDiagram.All<StateTransition>(MermaidDiagram.StateDiagram().Transition(name, name).State(name)));
        Assert.Equal(id, transition.From.Id.ToString());
    }

    [Fact]
    public void Misuse_IsReported() {
        StateDiagramBuilder diagram = MermaidDiagram.StateDiagram().State("a");
        Assert.Throws<ArgumentException>(() => diagram.Choice("a"));
        Assert.Throws<ArgumentNullException>(() => diagram.NoteLeft("a", null!));
        Assert.Equal("'b' is used but never added. Add it with State, Path, Choice, Fork, Join or Composite.",
            Assert.Throws<InvalidOperationException>(() => diagram.Start("b").ToMermaid()).Message);
        StateDiagramBuilder part = diagram.InComposite("c");
        diagram.Clear();
        Assert.Throws<InvalidOperationException>(() => part.Start("a"));
        Assert.Equal("stateDiagram-v2\ndirection TB\n", diagram.ToMermaid());
    }
}
