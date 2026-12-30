using Diagramma.EntityFrameworkCore;
using Diagramma.Layout;
using Microsoft.EntityFrameworkCore;
using Shop.Orders;

namespace Diagramma.Tests.Guide {
    /// <summary>The examples of docs/guide/entity-framework.md. Diagramma.EntityFrameworkCore.Tests compiles and runs them, for they need EF Core.</summary>
    public sealed class EntityFrameworkExamples {
        [Fact]
        public void ModelToDiagram() {
            // example: ModelToDiagram
            using var context = new ShopContext();
            string svg = context.Model.ToEntityDiagram().ToSvg();
            // end
            GuidePageTests.Matches("entity-framework.md", nameof(ModelToDiagram), context.Model.ToEntityDiagram().ToMermaid());
            Assert.StartsWith("<svg", svg);
        }

        [Fact]
        public void ModelTables() {
            using var context = new ShopContext();
            // example: ModelTables
            var tables = context.Model.ToEntityDiagram(new ModelDiagramOptions {
                Names = ModelNames.Tables,
                Fields = ModelFields.Keys,
                Filter = entity => entity.ClrType.Namespace == "Shop.Orders",
            });
            // end
            GuidePageTests.Matches("entity-framework.md", nameof(ModelTables), tables.ToMermaid());
        }

        [Fact]
        public void ModelAndMore() {
            using var context = new ShopContext();
            // example: ModelAndMore
            string svg = context.Model.ToEntityDiagram()
                .Entity("Warehouse")
                .OneToMany("Warehouse", "Order", "sends")
                .ToSvg(DiagramTheme.Mermaid13Dark);
            // end
            GuidePageTests.Matches("entity-framework.md", nameof(ModelAndMore), "");
            Assert.Contains("Warehouse", svg);
        }

        private sealed class ShopContext : DbContext {
            public DbSet<Customer> Customers => Set<Customer>();
            public DbSet<Order> Orders => Set<Order>();
            protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder) => optionsBuilder.UseSqlite("Data Source=shop.db");
        }
    }
}

namespace Shop.Orders {
    internal sealed class Customer {
        public int Id { get; set; }
        public required string Name { get; set; }
        public string? Email { get; set; }
        public List<Order> Orders { get; } = [];
    }

    internal sealed class Order {
        public int Id { get; set; }
        public DateTime Date { get; set; }
        public Customer Customer { get; set; } = null!;
        public List<Product> Products { get; } = [];
    }

    internal sealed class Product {
        public int Id { get; set; }
        public required string Name { get; set; }
        public decimal Price { get; set; }
        public List<Order> Orders { get; } = [];
    }
}
