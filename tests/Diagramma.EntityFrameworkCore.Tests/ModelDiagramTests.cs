using System.ComponentModel.DataAnnotations.Schema;
using Diagramma.EntityFrameworkCore;
using Diagramma.Mermaid;
using Microsoft.EntityFrameworkCore;

namespace Diagramma.Tests.EntityFrameworkCore;

/// <summary>What <c>ToEntityDiagram()</c> writes for each part of a model. No test opens a database.</summary>
public sealed class ModelDiagramTests {
    private static readonly ModelDiagramOptions s_tables = new() { Names = ModelNames.Tables };

    [Fact]
    public void KeysAndForeignKeys_AreFieldsAndLines() => Says(static model => {
        model.Entity<Customer>().HasIndex(static customer => customer.Email).IsUnique();
        model.Entity<Order>();
    }, null, """
        erDiagram
        "Customer" {
          int Id PK
          string Name
          `string?` Email UK
        }
        "Order" {
          int Id PK
          int CustomerId FK
          `int?` ParentId FK
          decimal Total
        }
        "Customer" ||..o{ "Order" : "Orders"
        "Order" |o..o{ "Order" : "Parent"
        """);

    [Fact]
    public void Tables_HaveColumnsAndStoreTypes() => Says(static model => {
        model.Entity<Customer>().ToTable("customers").Property(static customer => customer.Email).HasColumnName("e_mail");
        model.Entity<Order>().ToTable("orders").Property(static order => order.Total).HasColumnType("decimal(18,2)");
    }, s_tables, """
        erDiagram
        "customers" {
          INTEGER Id PK
          TEXT Name
          TEXT e_mail
        }
        "orders" {
          INTEGER Id PK
          INTEGER CustomerId FK
          INTEGER ParentId FK
          `decimal(18,2)` Total
        }
        "customers" ||..o{ "orders" : "CustomerId"
        "orders" |o..o{ "orders" : "ParentId"
        """);

    [Theory]
    [InlineData(ModelFields.Keys, "erDiagram\n\"Customer\" {\n  int Id PK\n}\n\"Order\" {\n  int Id PK\n  int CustomerId FK\n  `int?` ParentId FK\n}\n")]
    [InlineData(ModelFields.None, "erDiagram\n\"Customer\"\n\"Order\"\n")]
    public void Fields_CanBeFewer(ModelFields fields, string start) =>
        Assert.StartsWith(start, Text(static model => model.Entity<Order>(), new() { Fields = fields }));

    [Fact]
    public void AFilter_KeepsLinesWithBothEnds() => Says(static model => model.Entity<Order>(),
        new() { Fields = ModelFields.None, Filter = static entity => entity.ClrType == typeof(Order) }, """
        erDiagram
        "Order"
        "Order" |o..o{ "Order" : "Parent"
        """);

    private sealed class Person {
        public int Id { get; set; }
        public Passport? Passport { get; set; }
    }

    private sealed class Passport {
        public int Id { get; set; }
        public int PersonId { get; set; }
        public Person Person { get; set; } = null!;
    }

    [Fact]
    public void OneToOne_EndsInOne() => Says(static model => model.Entity<Person>(), null, """
        erDiagram
        "Passport" {
          int Id PK
          int PersonId FK,UK
        }
        "Person" {
          int Id PK
        }
        "Person" ||..o| "Passport" : "Passport"
        """);

    private sealed class Post {
        public int Id { get; set; }
        public List<Tag> Tags { get; } = [];
    }

    private sealed class Tag {
        public int Id { get; set; }
        public List<Post> Posts { get; } = [];
    }

    [Fact]
    public void ManyToMany_IsOneLine() => Says(static model => model.Entity<Post>(), new() { Fields = ModelFields.None }, """
        erDiagram
        "Post"
        "Tag"
        "Post" }o--o{ "Tag" : "Tags"
        """);

    private sealed class Article {
        public int Id { get; set; }
    }

    private sealed class Zine {
        public int Id { get; set; }
        public List<Article> Articles { get; } = [];
    }

    [Fact]
    public void ManyToMany_IsNamedAfterThePropertyThatIsThere() => Says(static model => model.Entity<Zine>().HasMany(static zine => zine.Articles).WithMany(), new() { Fields = ModelFields.None }, """
        erDiagram
        "Article"
        "Zine"
        "Zine" }o--o{ "Article" : "Articles"
        """);

    [Fact]
    public void ManyToMany_IsATableOfItsOwn_AlsoWithAFilter() => Says(static model => model.Entity<Post>(),
        new() { Names = ModelNames.Tables, Filter = static entity => entity.ClrType == typeof(Post) || entity.ClrType == typeof(Tag) }, """
        erDiagram
        "Post" {
          INTEGER Id PK
        }
        "PostTag" {
          INTEGER PostsId PK,FK
          INTEGER TagsId PK,FK
        }
        "Tag" {
          INTEGER Id PK
        }
        "Post" ||--o{ "PostTag" : "PostsId"
        "Tag" ||--o{ "PostTag" : "TagsId"
        """);

    private sealed class Tagging {
        public int PostId { get; set; }
        public int TagId { get; set; }
        public DateTime Since { get; set; }
    }

    [Fact]
    public void AJoinWithFields_IsAnEntity() => Says(static model => model.Entity<Post>().HasMany(static post => post.Tags).WithMany(static tag => tag.Posts).UsingEntity<Tagging>(),
        new() { Fields = ModelFields.None }, """
        erDiagram
        "Post"
        "Tag"
        "Tagging"
        "Post" ||--o{ "Tagging" : "PostId"
        "Tag" ||--o{ "Tagging" : "TagId"
        """);

    private sealed class Address {
        public string City { get; set; } = "";
        public string? Street { get; set; }
    }

    private sealed class Company {
        public int Id { get; set; }
        public Address Home { get; set; } = new();
        public Address? Billing { get; set; }
    }

    [Fact]
    public void OwnedTypes_AreBoxesNamedByTheirOwner() => Says(static model => {
        model.Entity<Company>().OwnsOne(static company => company.Home);
        model.Entity<Company>().OwnsOne(static company => company.Billing);
    }, null, """
        erDiagram
        "Company" {
          int Id PK
        }
        "Company.Billing" {
          string City
          `string?` Street
        }
        "Company.Home" {
          string City
          `string?` Street
        }
        "Company" ||--o| "Company.Billing" : "Billing"
        "Company" ||--|| "Company.Home" : "Home"
        """);

    [Fact]
    public void OwnedTypes_AreColumnsOfTheirOwnersTable() => Says(static model => {
        model.Entity<Company>().OwnsOne(static company => company.Home);
        model.Entity<Company>().OwnsOne(static company => company.Billing, static billing => billing.ToJson());
    }, s_tables, """
        erDiagram
        "Company" {
          INTEGER Id PK
          TEXT Home_City
          TEXT Home_Street
          TEXT Billing
        }
        """);

    [Fact]
    public void ComplexTypes_AreFields() => Says(static model => {
        model.Entity<Company>().Ignore(static company => company.Billing);
        model.Entity<Company>().ComplexProperty(static company => company.Home);
    }, null, """
        erDiagram
        "Company" {
          int Id PK
          string `Home.City`
          `string?` `Home.Street`
        }
        """);

    private abstract class Animal {
        public int Id { get; set; }
        public string Name { get; set; } = "";
    }

    private sealed class Cat : Animal {
        public int Lives { get; set; }
    }

    private static void Animals(ModelBuilder model) {
        model.Entity<Animal>();
        model.Entity<Cat>();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ADerivedClass_IsOneOfItsBase(bool hasTables) => Says(model => {
        Animals(model);
        if (hasTables)
            model.Entity<Animal>().UseTptMappingStrategy();
    }, null, """
        erDiagram
        "Animal" {
          int Id PK
          string Name
        }
        "Cat" {
          int Lives
        }
        "Cat" |o--|| "Animal" : "is a"
        """);

    [Fact]
    public void ADerivedClass_HasTheFieldsOfABaseThatIsNotShown() => Says(Animals, new() { Filter = static entity => entity.ClrType == typeof(Cat) }, """
        erDiagram
        "Cat" {
          int Id PK
          string Name
          int Lives
        }
        """);

    [Fact]
    public void DerivedClasses_AreOneTable() => Says(Animals, s_tables, """
        erDiagram
        "Animal" {
          INTEGER Id PK
          TEXT Name
          TEXT Discriminator
          INTEGER Lives
        }
        """);

    [Fact]
    public void DerivedClasses_CanBeTablesOfTheirOwn() => Says(static model => {
        Animals(model);
        model.Entity<Animal>().UseTptMappingStrategy();
    }, s_tables, """
        erDiagram
        "Animal" {
          INTEGER Id PK
          TEXT Name
        }
        "Cat" {
          INTEGER Id PK,FK
          INTEGER Lives
        }
        "Animal" ||--o| "Cat" : "Id"
        """);

    private static class Other {
        internal sealed class Customer {
            public int Id { get; set; }
        }
    }

    [Fact]
    public void ClassesOfOneName_AreWrittenInFull() {
        string text = Text(static model => {
            model.Entity<Customer>().Ignore(static customer => customer.Orders);
            model.Entity<Other.Customer>().ToTable("Others");
        }, new() { Fields = ModelFields.None });
        Assert.Equal("erDiagram\n\"Diagramma.Tests.EntityFrameworkCore.Customer\"\n\"Diagramma.Tests.EntityFrameworkCore.ModelDiagramTests.Other.Customer\"\n", text);
    }

    [Fact]
    public void AnEmptyModel_IsAnEmptyDiagram() => Says(static _ => { }, null, "erDiagram");

    [Fact]
    public void ClassesNeedNoTables() {
        using var context = new Context(static model => model.Entity<Order>(), static options => options.UseInMemoryDatabase("none"));
        Assert.Contains("\"Customer\" ||..o{ \"Order\"", context.Model.ToEntityDiagram().ToMermaid());
        InvalidOperationException error = Assert.Throws<InvalidOperationException>(() => context.Model.ToEntityDiagram(s_tables));
        Assert.Contains("ModelNames.Classes", error.Message);
    }

    [Fact]
    public void TheDiagram_GoesOnAsAnyOther() {
        using var context = new Context(static model => model.Entity<Order>());
        string svg = context.Model.ToEntityDiagram().Title("The shop").Entity("Warehouse").OneToMany("Warehouse", "Order", "sends").ToSvg();
        Assert.Contains("The shop", svg);
        Assert.Contains("Warehouse", svg);
    }

    [Fact]
    public void WrongArguments_AreRefused() {
        using var context = new Context(static _ => { });
        Assert.Throws<ArgumentNullException>(static () => ModelDiagramExtensions.ToEntityDiagram(null!));
        Assert.Throws<ArgumentOutOfRangeException>(() => context.Model.ToEntityDiagram(new() { Names = (ModelNames)2 }));
        Assert.Throws<ArgumentOutOfRangeException>(() => context.Model.ToEntityDiagram(new() { Fields = (ModelFields)3 }));
    }

    private static void Says(Action<ModelBuilder> build, ModelDiagramOptions? options, string expected) => Assert.Equal(expected.ReplaceLineEndings("\n") + "\n", Text(build, options));

    /// <summary>The text of the diagram, which the library reads without a mistake.</summary>
    private static string Text(Action<ModelBuilder> build, ModelDiagramOptions? options) {
        using var context = new Context(build);
        EntityDiagramBuilder diagram = context.Model.ToEntityDiagram(options);
        if (context.Model.GetEntityTypes().Any())
            Assert.Contains("<svg", diagram.ToSvg());
        return diagram.ToMermaid();
    }

    private sealed class Context(Action<ModelBuilder> build, Action<DbContextOptionsBuilder>? provider = null) : DbContext {
        protected override void OnConfiguring(DbContextOptionsBuilder options) {
            // Each test has a model of its own, where EF Core keeps one for each class of context.
            options.ReplaceService<Microsoft.EntityFrameworkCore.Infrastructure.IModelCacheKeyFactory, OwnModel>();
            if (provider is null)
                options.UseSqlite("Data Source=unused.db");
            else
                provider(options);
        }

        protected override void OnModelCreating(ModelBuilder modelBuilder) => build(modelBuilder);
    }

    private sealed class OwnModel : Microsoft.EntityFrameworkCore.Infrastructure.IModelCacheKeyFactory {
        public object Create(DbContext context, bool designTime) => (context.ContextId, designTime);
    }
}

internal sealed class Customer {
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string? Email { get; set; }
    public List<Order> Orders { get; } = [];
    [NotMapped] public int Age { get; set; }
}

internal sealed class Order {
    public int Id { get; set; }
    public int CustomerId { get; set; }
    public Customer Customer { get; set; } = null!;
    public int? ParentId { get; set; }
    public Order? Parent { get; set; }
    public decimal Total { get; set; }
}
