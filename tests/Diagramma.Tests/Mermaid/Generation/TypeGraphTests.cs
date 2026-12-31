using System.Collections.Concurrent;
using System.ComponentModel;

namespace Diagramma.Tests.Mermaid.Generation;

/// <summary>What a type leads to, and class and entity diagrams of it.</summary>
public sealed class TypeGraphTests {
#pragma warning disable CA1822, CA1024, CA1034, CA1051, CA1711, CA1819, IDE0060 // The types are examples: only how they look counts.
    [AttributeUsage(AttributeTargets.Property)]
    public sealed class KeyAttribute : Attribute;
    public interface INamed { string Name { get; } }
    public enum Mood { Calm, Wild }
    public class Being { public int Id { get; set; } }
    public class Owner : Being, INamed {
        public string Name { get; set; } = "";
        public Pet[] Pets { get; set; } = [];
        public ConcurrentDictionary<string, Toy> Toys { get; } = new();
        public Address? Home { get; set; }
    }
    public class Pet {
        [Key]
        public string Chip { get; set; } = "";
        public Mood? Mood { get; set; }
        public int OwnerId { get; set; }
        public Owner Owner { get; set; } = null!;
        public List<Vet> Vets { get; } = [];
    }
    public class Vet { public int VetId { get; set; } public List<Pet> Patients { get; } = []; }
    public record Toy(string Name);
    public readonly record struct Address(string Street, FileInfo Plan);
    public class Herd : List<Pet> { public Task<Page<Vet>>? Vets { get; } }
    public class Page<T> {
        public T[] Items { get; } = [];
        public Page<Page<T>>? Outer { get; }
    }
    public class Node { public Node? Next { get; set; } public List<Node> Others { get; } = []; }
    public static class Rules { public static Owner? First { get; } }
    public delegate bool Rule(Vet vet);
    public class Holder { internal Toy? Hidden { get; set; } public Rule? Rule { get; } public INamed? Named { get; } }
#pragma warning restore CA1822, CA1024, CA1034, CA1051, CA1711, CA1819, IDE0060

    [Fact]
    public void Types_LeadToWhatTheyHold() {
        Assert.Equal([typeof(Owner), typeof(Pet), typeof(Toy), typeof(Address), typeof(Being), typeof(INamed), typeof(Mood), typeof(Vet)], TypeGraph.From(typeof(Owner)));
        Assert.Equal([typeof(Herd), typeof(Page<>), typeof(Vet), typeof(Pet), typeof(Mood), typeof(Owner), typeof(Toy), typeof(Address), typeof(Being), typeof(INamed)], TypeGraph.From(typeof(Herd)));
        Assert.Equal([typeof(Holder), typeof(Rule), typeof(INamed)], TypeGraph.From(typeof(Holder)));
        Assert.Equal([typeof(Node)], TypeGraph.From(typeof(Node)));
        Assert.Equal([typeof(Page<Toy>), typeof(Page<>)], TypeGraph.From(typeof(Page<Toy>)).Where(static type => type != typeof(Toy)));
    }

    [Fact]
    public void Depth_CountsTheStepsAndTakesTheTypesOfDotNet() {
        Assert.Equal([typeof(Owner)], TypeGraph.From([typeof(Owner), typeof(Owner)], depth: 0));
        Assert.Equal([typeof(Owner), typeof(Pet), typeof(Toy), typeof(Address), typeof(Being), typeof(INamed)], TypeGraph.From([typeof(Owner)], depth: 1));
        Assert.Contains(typeof(FileInfo), TypeGraph.From([typeof(Owner)], depth: 2));
        Assert.Equal([typeof(FileInfo)], TypeGraph.From(typeof(FileInfo)));
        Assert.Equal([typeof(FileInfo), typeof(DirectoryInfo), typeof(FileSystemInfo)], TypeGraph.From([typeof(FileInfo)], depth: 1));
        Assert.Throws<ArgumentOutOfRangeException>(static () => TypeGraph.From([typeof(Owner)], depth: -1));
        Assert.Throws<ArgumentNullException>(static () => TypeGraph.From((IEnumerable<Type>)null!));
    }

    [Fact]
    public void Members_AreFollowedAsAsked() {
        Assert.DoesNotContain(typeof(Pet), TypeGraph.From([typeof(Owner)], members: static member => member.Name != "Pets"));
        Assert.Contains(typeof(Toy), TypeGraph.From([typeof(Holder)], nonPublic: true));
    }

    [Fact]
    public void Walk_ReadsNoFurtherThanItIsAsked() {
        int asked = 0;
        Assert.Equal(2, TypeGraph.From([typeof(Owner)], members: _ => ++asked > 0).Take(2).Count());
        // Owner's own four properties and not those of Pet.
        Assert.Equal(4, asked);
    }

    [Fact]
    public void ClassDiagram_HasTheTypesItLeadsTo() {
        ClassDiagramBuilder diagram = MermaidDiagram.ClassDiagram().TypesFrom(typeof(Owner));
        Assert.Equal(MermaidDiagram.ClassDiagram().Type<Owner>().Type<Pet>().Type<Toy>().Type<Address>().Type<Being>().Type<INamed>().Type<Mood>().Type<Vet>().ToMermaid(), diagram.ToMermaid());
        // A class that is a list has a line to what is in it.
        Assert.Contains("Herd --> \"#42;\" Pet", MermaidDiagram.ClassDiagram().TypesFrom(typeof(Herd)).ToMermaid(), StringComparison.Ordinal);
    }

    [Fact]
    public void EntityDiagram_HasTablesKeysAndLines() {
        string text = MermaidDiagram.EntityDiagram().TypesFrom(typeof(Owner)).ToMermaid();
        Assert.Equal("""
            erDiagram
            "Owner" {
              string Name
            }
            "Pet" {
              string Chip PK
              `Mood?` Mood
              int OwnerId FK
            }
            "Toy" {
              string Name
            }
            "Address" {
              string Street
              FileInfo Plan
            }
            "Being" {
              int Id PK
            }
            "Vet" {
              int VetId PK
            }
            "Owner" |o--|| "Being" : "is a"
            "Owner" ||--o{ "Pet" : "Pets"
            "Owner" ||--o{ "Toy" : "Toys"
            "Owner" }o--o| "Address" : "Home"
            "Pet" }o--o{ "Vet" : "Vets"

            """.ReplaceLineEndings("\n"), text);
        using var context = new MermaidParserContext();
        Assert.Empty(context.ParseReused(text).Diagnostics.ToArray());
    }

    [Fact]
    public void EntityTypes_AreOnlyThoseGiven() {
        string text = MermaidDiagram.EntityDiagram().Types([typeof(Pet), typeof(Owner), typeof(Mood), typeof(Rules), typeof(Rule), typeof(INamed)], static member => member.Name != "Name").ToMermaid();
        // The base class is not there, so what it has is the entity's own.
        Assert.Contains("\"Owner\" {\n  int Id PK\n", text, StringComparison.Ordinal);
        // From the one to the many, although Pet comes first.
        Assert.Contains("\"Owner\" ||--o{ \"Pet\" : \"Pets\"", text, StringComparison.Ordinal);
        Assert.DoesNotContain("Owner\" :", text, StringComparison.Ordinal);
        Assert.DoesNotContain("INamed", text, StringComparison.Ordinal);
        Assert.DoesNotContain("Rule", text, StringComparison.Ordinal);
        Assert.Contains("INamed", MermaidDiagram.EntityDiagram().TypesFrom(typeof(Holder)).ToMermaid(), StringComparison.Ordinal);
        string node = MermaidDiagram.EntityDiagram().TypesFrom(typeof(Node)).ToMermaid();
        Assert.Contains("\"Node\" }o--o| \"Node\" : \"Next\"\n\"Node\" ||--o{ \"Node\" : \"Others\"", node, StringComparison.Ordinal);
    }

    [Fact]
    public void LargeAndEndlessTypes_End() {
        Assert.InRange(TypeGraph.From([typeof(Component)], depth: 3).Count(), 5, 20_000);
        Assert.InRange(MermaidDiagram.EntityDiagram().Types(TypeGraph.From([typeof(Uri), typeof(Thread)], depth: 2).Take(60)).ToMermaid().Length, 100, 1_000_000);
    }
}
