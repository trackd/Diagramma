
namespace Diagramma.Tests.Mermaid.Generation;

public sealed class ClassDiagramBuilderTests {
    [Fact]
    public void ClassesNamespacesAndRelations_WriteReadableSource() {
        ClassDiagramBuilder model = MermaidDiagram.ClassDiagram(DiagramDirection.LeftToRight)
            .Interface("IRepository", repository => repository.Method("Find", "Order", "int id"))
            .Namespace("Shop.Orders", shop => shop
                .Class("Order", order => order
                    .Attribute("Id", "int")
                    .Attribute("_lines", "List<Line>", ClassMemberVisibility.Private)
                    .Method("Create", "Order", visibility: ClassMemberVisibility.Protected, classifier: ClassMemberClassifier.Static))
                .Class("Line", "Order line"))
            .Enumeration("Status", "Open", "Paid")
            .Class("OrderRepository")
            .Implements("OrderRepository", "IRepository")
            .Relation("Order", "Line", "has", ClassRelationKind.Composition, "1", "1..*")
            .Note("Order", "The root");
        Assert.Equal("""
            classDiagram
            direction LR
            class IRepository {
              <<interface>>
              +Find(int id) Order
            }
            namespace namespace_Shop_Orders["Shop.Orders"] {
              class Order {
                +Id : int
                -_lines : List#lt;Line#gt;
                #Create() Order$
              }
              class Line["Order line"]
            }
            class Status {
              <<enumeration>>
              Open
              Paid
            }
            class OrderRepository
            IRepository <|.. OrderRepository
            Order "1" *-- "1..*" Line : has
            note for Order "The root"

            """, model.ToMermaid(), ignoreLineEndingDifferences: true);
        GeneratedDiagram.Parse(model);
        Assert.Equal(2, model.Arrange().Parts.Count(part => part.Kind == ScenePartKind.Edge));
    }

    [Theory]
    [InlineData(ClassRelationKind.Association, "a --> b", ClassLineStyle.Solid)]
    [InlineData(ClassRelationKind.Dependency, "a ..> b", ClassLineStyle.Dashed)]
    [InlineData(ClassRelationKind.Inheritance, "b <|-- a", ClassLineStyle.Solid)]
    [InlineData(ClassRelationKind.Implementation, "b <|.. a", ClassLineStyle.Dashed)]
    [InlineData(ClassRelationKind.Composition, "a *-- b", ClassLineStyle.Solid)]
    [InlineData(ClassRelationKind.Aggregation, "a o-- b", ClassLineStyle.Solid)]
    [InlineData(ClassRelationKind.Link, "a -- b", ClassLineStyle.Solid)]
    public void Relations_RoundTrip(ClassRelationKind kind, string line, ClassLineStyle style) {
        ClassDiagramBuilder model = MermaidDiagram.ClassDiagram().Class("a").Class("b").Relation("a", "b", kind: kind);
        Assert.EndsWith(line + "\n", model.ToMermaid(), StringComparison.Ordinal);
        Assert.Equal(style, Assert.Single(GeneratedDiagram.All<ClassRelation>(model)).Line);
    }

    [Fact]
    public void Counts_StayWithTheirClassWhenTheLineIsTurned() {
        ClassDiagramBuilder model = MermaidDiagram.ClassDiagram().Class("child").Class("parent").Relation("child", "parent", kind: ClassRelationKind.Inheritance, fromCount: "many", toCount: "1");
        ClassRelation relation = Assert.Single(GeneratedDiagram.All<ClassRelation>(model));
        Assert.Equal(("parent", "1", "child", "many"), (relation.From.Id.ToString(), relation.FromCardinality.ToString(), relation.To.Id.ToString(), relation.ToCardinality.ToString()));
    }

    [Fact]
    public void Members_RoundTripInEveryCombination() {
        foreach (ClassMemberVisibility visibility in Enum.GetValues<ClassMemberVisibility>()) {
            foreach (ClassMemberClassifier classifier in Enum.GetValues<ClassMemberClassifier>()) {
                List<ClassMember> members = GeneratedDiagram.All<ClassMember>(MermaidDiagram.ClassDiagram().Class("a", a => a
                    .Attribute("x", "int", visibility, classifier).Method("f", "bool", "int y", visibility, classifier)));
                Assert.Equal([(visibility, classifier, ClassMemberKind.Attribute), (visibility, classifier, ClassMemberKind.Method)],
                    members.Select(member => (member.Visibility, member.Classifier, member.Kind)));
                Assert.Equal(("f", "int y", "bool"), (members[1].Name.ToString(), members[1].Parameters.ToString(), members[1].ReturnType.ToString()));
            }
        }
    }

    [Fact]
    public void AnyBuilder_AddsToItsOwnNamespace() {
        ClassDiagramBuilder model = MermaidDiagram.ClassDiagram();
        model.Namespace("One", one => {
            one.Class("a", a => {
                a.Attribute("x");
                model.Class("outside", outside => outside.Attribute("y"));
                one.Class("b");
                a.Attribute("z");
            });
            Assert.Throws<InvalidOperationException>(() => one.InNamespace("Two"));
        });
        _ = model.ToMermaid();
        model.Namespace("One", one => one.Class("One"));
        Assert.Equal("""
            classDiagram
            direction TB
            namespace namespace_One["One"] {
              class a {
                +x
                +z
              }
              class b
              class One
            }
            class outside {
              +y
            }

            """, model.ToMermaid(), ignoreLineEndingDifferences: true);
        GeneratedDiagram.Parse(model);
    }

    [Fact]
    public void Collections_DescribeAModel() {
        (string Name, string? Base, string[] Fields)[] types = [("Animal", null, ["Name"]), ("Dog", "Animal", [])];
        ClassDiagramBuilder model = MermaidDiagram.ClassDiagram().Classes(types, type => type.Name, static (added, type) => {
            foreach (string field in type.Fields)
                added.Attribute(field);
        });
        foreach ((string Name, string? Base, string[] Fields) type in types) {
            if (type.Base is not null)
                model.Inherits(type.Name, type.Base);
        }
        Assert.Equal("classDiagram\ndirection TB\nclass Animal {\n  +Name\n}\nclass Dog {\n}\nAnimal <|-- Dog\n", model.ToMermaid());
        GeneratedDiagram.Parse(model);
    }

    [Theory]
    [InlineData("o", "o_")]
    [InlineData("namespace", "namespace_")]
    [InlineData("List<T>", "List_T")]
    [InlineData("Order", "Order")]
    public void Ids_AreNeverKeywordsOrSyntax(string name, string id) {
        List<ClassRelation> relations = GeneratedDiagram.All<ClassRelation>(MermaidDiagram.ClassDiagram().Class(name).Class("a").Relation(name, "a").Relation("a", name, kind: ClassRelationKind.Link));
        Assert.Equal([id, "a"], relations.Select(relation => relation.From.Id.ToString()));
        Assert.Equal(["a", id], relations.Select(relation => relation.To.Id.ToString()));
    }

    [Fact]
    public void Misuse_IsReported() {
        ClassDiagramBuilder model = MermaidDiagram.ClassDiagram().Class("a");
        Assert.Throws<ArgumentException>(() => model.Interface("a"));
        Assert.Throws<ArgumentException>(() => model.Class("b", b => b.Attribute(" ")));
        Assert.Throws<ArgumentOutOfRangeException>(() => model.Relation("a", "b", kind: (ClassRelationKind)99));
        Assert.Throws<ArgumentOutOfRangeException>(() => model.Class("c", c => c.Attribute("x", visibility: (ClassMemberVisibility)99)));
        Assert.Throws<ArgumentOutOfRangeException>(() => model.Class("d", d => d.Method("x", classifier: (ClassMemberClassifier)99)));
        Assert.Throws<InvalidOperationException>(() => default(ClassBuilder).Attribute("x"));
        GeneratedDiagram.Parse(model);
        ClassDiagramBuilder part = model.InNamespace("Empty");
        Assert.Contains("'Empty' is empty", Assert.Throws<InvalidOperationException>(model.ToMermaid).Message, StringComparison.Ordinal);
        part.Class("e");
        GeneratedDiagram.Parse(model);
        Assert.Contains("did you mean 'a'", Assert.Throws<InvalidOperationException>(() => model.Inherits("a", "A").ToMermaid()).Message, StringComparison.Ordinal);
        model.Clear();
        GeneratedDiagram.Parse(model);
    }
}
