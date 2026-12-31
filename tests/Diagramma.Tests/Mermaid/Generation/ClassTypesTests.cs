using System.Collections.Immutable;

namespace Diagramma.Tests.Mermaid.Generation;

/// <summary>Class diagrams from C# types, and paths.</summary>
public sealed class ClassTypesTests {
#pragma warning disable CA1822, CA1024, CA1051, CA1819, IDE0060 // The types are examples: only how they look counts.
    public interface IStored { int Id { get; } }
    public interface IOrder : IStored { void Cancel(string? reason = null); }
    public enum State { Draft, Sent }
    public abstract class Entity : IStored {
        public static int Count { get; set; }
        public int Id { get; init; }
        protected string Secret => "";
        public abstract void Save();
        public override string ToString() => "";
    }
    public class Order : Entity, IOrder {
        public string? Note;
        public required State State { get; set; }
        public DateTime? Paid { get; set; }
        public List<Line> Lines { get; } = [];
        public Dictionary<string, Line?[]>? ByName { get; }
        public Order? Previous { get; set; }
        public (int Row, string Text)[] Rows => [];
        public int this[int index] => index;
        public Task<Order?> CopyAsync<T>(T[,] cells, ref int count) => null!;
        public void Cancel(string? reason) { }
        public override void Save() { }
    }
    public record Line(string Text, decimal Price);
    public readonly struct Page<T> { public ImmutableArray<T> Items { get; } }
    public delegate bool Rule(Order order);
    public static class Rules { public static Rule? First { get; } }
#pragma warning restore CA1822, CA1024, CA1051, CA1819, IDE0060

    [Fact]
    public void Types_BecomeClasses() {
        ClassDiagramBuilder diagram = MermaidDiagram.ClassDiagram().Type<Order>().Type<Line>().Type<IStored>().Type<IOrder>().Type<Entity>().Type<State>().Type(typeof(Page<>)).Type<Rule>().Type(typeof(Rules));
        Assert.Equal("""
            classDiagram
            direction TB
            class Order {
              +Note : string?
              +State : State
              +Paid : DateTime?
              +Lines : List<Line>
              +ByName : Dictionary<string, Line?[]>?
              +Previous : Order?
              +Rows : (int, string)[]
              +this[int index] : int
              +CopyAsync<T>(T[,] cells, ref int count) Task<Order?>
              +Cancel(string? reason)
              +Save()
            }
            class Line {
              <<record>>
              +Text : string
              +Price : decimal
            }
            class IStored {
              <<interface>>
              +Id : int
            }
            class IOrder {
              <<interface>>
              +Cancel(string? reason)
            }
            class Entity {
              <<abstract>>
              +Count : int$
              +Id : int
              +Save()*
            }
            class State {
              <<enumeration>>
              Draft
              Sent
            }
            class Page_T["Page<T>"] {
              <<struct>>
              +Items : ImmutableArray<T>
            }
            class Rule {
              <<delegate>>
              +Invoke(Order order) bool
            }
            class Rules {
              <<static>>
              +First : Rule?$
            }
            Order --> Order
            Order --> "*" Line
            IStored <|-- IOrder
            IOrder <|.. Order
            IStored <|.. Entity
            Entity <|-- Order
            Order --> State
            Rules --> Rule

            """.ReplaceLineEndings("\n"), Plain(diagram.ToMermaid()));
        Assert.Contains("CopyAsync", diagram.ToText(), StringComparison.Ordinal);
    }

    [Fact]
    public void Members_AreThoseThatWereChosen() {
        // The line to Line goes with the properties that hold it.
        Assert.Equal("""
            classDiagram
            direction TB
            class Order {
              +State : State
              +Paid : DateTime?
            }
            class Line {
              <<record>>
              +Text : string
              +Price : decimal
            }

            """, MermaidDiagram.ClassDiagram().Type<Order>(member => member.Name is "State" or "Paid").Type<Line>().ToMermaid(), ignoreLineEndingDifferences: true);
        Assert.Equal(MermaidDiagram.ClassDiagram().Type<Order>(member => member.Name == "Paid").ToMermaid(), MermaidDiagram.ClassDiagram().Types([typeof(Order)], member => member.Name == "Paid").ToMermaid());
    }

    [Fact]
    public void NonPublicMembers_HaveTheirMarks() {
        string entity = MermaidDiagram.ClassDiagram().Type<Entity>(nonPublic: true).ToMermaid();
        Assert.Contains("  #Secret : string", entity, StringComparison.Ordinal);
        Assert.Contains("  +Id : int", entity, StringComparison.Ordinal);
        Assert.DoesNotContain("BackingField", entity, StringComparison.Ordinal);
        Assert.DoesNotContain("Secret", MermaidDiagram.ClassDiagram().Type<Entity>().ToMermaid(), StringComparison.Ordinal);
    }

    [Fact]
    public void Types_ReadTheSameInAnyOrderAndAfterClear() {
        ClassDiagramBuilder diagram = MermaidDiagram.ClassDiagram().Types(typeof(Line), typeof(Order));
        Assert.EndsWith("Order --> \"*\" Line\nOrder --> Order\n", Plain(diagram.ToMermaid()), StringComparison.Ordinal);
        diagram.Clear();
        Assert.EndsWith("Order --> Order\n", diagram.Type<Order>().ToMermaid(), StringComparison.Ordinal);
        Assert.Throws<ArgumentException>(() => diagram.Type<Order>());
        diagram.InNamespace("Shop").Type<Line>();
        Assert.Contains("Order --> \"*\" Line", Plain(diagram.ToMermaid()), StringComparison.Ordinal);
    }

    [Fact]
    public void TwoTypesOfOneName_AreTold() {
        string source = Plain(MermaidDiagram.ClassDiagram().Type<Timer>().Type<System.Timers.Timer>().ToMermaid());
        Assert.Contains("class Timer {", source, StringComparison.Ordinal);
        Assert.Contains("[\"System.Timers.Timer\"]", source, StringComparison.Ordinal);
    }

    [Fact]
    public void Path_AddsWhatIsNotThere() {
        FlowchartBuilder flow = MermaidDiagram.Flowchart().Decision("Paid?", "Has it been paid?").Path("Cart", "Paid?", "Ship").Path("Paid?", "Remind", "Paid?").Path("Alone").Path();
        Assert.Equal("flowchart TB\nPaid{\"Has it been paid?\"}\nCart\nShip\nRemind\nAlone\nCart --> Paid\nPaid --> Ship\nPaid --> Remind\nRemind --> Paid\n", flow.ToMermaid());
        flow.InSubgraph("Later").Path("Ship", "Rate");
        Assert.Contains("subgraph Later [\"Later\"]\n  Rate\n", flow.ToMermaid(), StringComparison.Ordinal);
        Assert.Equal("stateDiagram-v2\ndirection TB\n[*] --> Draft\nDraft\nSent\nDraft --> Sent\n", MermaidDiagram.StateDiagram().Start("Draft").Path("Draft", "Sent").ToMermaid());
        Assert.Throws<ArgumentNullException>(() => MermaidDiagram.Flowchart().Path("a", null!));
    }

    /// <summary>The source with the characters that it writes as codes.</summary>
    private static string Plain(string source) => MermaidText.Decode(source);
}
