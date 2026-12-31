namespace Diagramma.Tests.Mermaid.Generation;

public sealed class EntityDiagramBuilderTests {
    [Fact]
    public void Schema_IsWrittenWithFieldsAndRelationships() {
        EntityDiagramBuilder model = MermaidDiagram.EntityDiagram()
            .Entity("Customer", customer => customer.PrimaryKey("id", "int").Field("email", "varchar(200)", EntityKeys.Unique, "lower case"))
            .Entity("Order", order => order.PrimaryKey("id", "int").ForeignKey("customer_id", "int").Field("total price", "decimal(10, 2)"))
            .Entity("Product")
            .OneToMany("Customer", "Order", "places")
            .Relation("Order", EntityCardinality.ZeroOrMore, "Product", EntityCardinality.OneOrMore, "contains", identifying: false);
        Assert.Equal("""
            erDiagram
            "Customer" {
              int id PK
              varchar(200) email UK "lower case"
            }
            "Order" {
              int id PK
              int customer_id FK
              `decimal(10, 2)` `total price`
            }
            "Product"
            "Customer" ||--o{ "Order" : "places"
            "Order" }o..|{ "Product" : "contains"

            """, model.ToMermaid(), ignoreLineEndingDifferences: true);
        GeneratedDiagram.Parse(model);
        Assert.Equal(2, model.Arrange().Parts.Count(part => part.Kind == ScenePartKind.Edge));
    }

    [Fact]
    public void Cardinalities_RoundTripInEveryCombination() {
        EntityCardinality[] cardinalities = Enum.GetValues<EntityCardinality>().Where(value => value != EntityCardinality.Parent).ToArray();
        foreach (EntityCardinality from in cardinalities) {
            foreach (EntityCardinality to in cardinalities) {
                EntityRelationship parsed = Assert.Single(GeneratedDiagram.All<EntityRelationship>(MermaidDiagram.EntityDiagram().Entity("a").Entity("b").Relation("a", from, "b", to, "x")));
                Assert.Equal((from, to), (parsed.FromCardinality, parsed.ToCardinality));
            }
        }

        Assert.Equal(["||--||", "||--o{", "}o--||", "}o--o{"], MermaidDiagram.EntityDiagram().Entity("a").OneToOne("a", "a", "").OneToMany("a", "a", "").ManyToOne("a", "a", "").ManyToMany("a", "a", "")
            .ToMermaid().Split('\n')[2..^1].Select(line => line.Split(' ')[1]));
    }

    [Fact]
    public void Misuse_IsReported() {
        EntityDiagramBuilder model = MermaidDiagram.EntityDiagram().Entity("a", a => a.Field("x", "int", EntityKeys.Primary | EntityKeys.Foreign)).Entity("b");
        Assert.Equal("erDiagram\n\"a\" {\n  int x PK,FK\n}\n\"b\"\n", model.ToMermaid());
        Assert.Throws<ArgumentException>(() => model.Entity("a"));
        Assert.Throws<ArgumentException>(() => model.Entity(" "));
        Assert.Throws<ArgumentException>(() => model.Entity("c", c => c.Field("", "int")));
        model.Entity("d", d => {
            model.Entity("e");
            d.Field("x", "int");
        });
        Assert.EndsWith("\"d\" {\n  int x\n}\n\"e\"\n", model.ToMermaid(), StringComparison.Ordinal);
        EntityBuilder late = default;
        Assert.Throws<InvalidOperationException>(() => late.Field("x", "int"));
        model.Entity("f", f => late = f);
        late.Field("later", "int");
        Assert.EndsWith("\"f\" {\n  int later\n}\n", model.ToMermaid(), StringComparison.Ordinal);
        Assert.Throws<ArgumentOutOfRangeException>(() => model.Relation("a", EntityCardinality.Parent, "b", EntityCardinality.ExactlyOne, "x"));
        GeneratedDiagram.Parse(model);
        Assert.Throws<InvalidOperationException>(() => model.OneToOne("a", "nobody", "x").ToMermaid());
    }

    [Fact]
    public void Collections_DescribeASchema() {
        (string Name, (string Name, string Type, bool Key)[] Columns)[] tables = [
            ("orders", [("id", "int", true), ("customer", "int", false)]),
            ("customers", [("id", "int", true)]),
        ];
        (string Table, string Column, string Target)[] keys = [("orders", "customer", "customers")];
        EntityDiagramBuilder model = MermaidDiagram.EntityDiagram()
            .Entities(tables, table => table.Name, static (entity, table) => entity.Fields(
                table.Columns, column => column.Name, column => column.Type, column => column.Key ? EntityKeys.Primary : EntityKeys.None))
            .OneToMany(keys, key => key.Target, key => key.Table, key => key.Column);
        Assert.Equal("erDiagram\n\"orders\" {\n  int id PK\n  int customer\n}\n\"customers\" {\n  int id PK\n}\n\"customers\" ||--o{ \"orders\" : \"customer\"\n", model.ToMermaid());
        GeneratedDiagram.Parse(model);
    }
}
