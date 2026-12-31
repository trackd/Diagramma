using System.Xml.Linq;
using Diagramma.Imaging;
using Diagramma.Mermaid;

namespace Diagramma.Tests.Mermaid.Diagrams.Entity;

public sealed class EntityCardinalityAliasTests {
    private static List<T> All<T>(MermaidDocument document) where T : struct, ISyntaxNode<T> {
        var result = new List<T>();
        foreach (T node in document.Descendants<T>())
            result.Add(node);
        return result;
    }

    [Theory]
    [InlineData("|o", EntityCardinality.ZeroOrOne)]
    [InlineData("o|", EntityCardinality.ZeroOrOne)]
    [InlineData("}o", EntityCardinality.ZeroOrMore)]
    [InlineData("o{", EntityCardinality.ZeroOrMore)]
    [InlineData("}|", EntityCardinality.OneOrMore)]
    [InlineData("|{", EntityCardinality.OneOrMore)]
    public void EitherTokenOrientation_PreservesEndpointMeaningAndSource(string token, EntityCardinality cardinality) {
        foreach (bool left in new[] { true, false }) {
            string operation = left ? token + "--||" : "||.." + token;
            string source = "erDiagram\nA[People]:::people " + operation + " B[Homes]:::homes : owns\n" +
                "classDef people fill:#123456\nclassDef homes fill:#abcdef";
            using var context = new MermaidParserContext();
            MermaidDocument document = context.ParseReused(source);
            Assert.False(document.HasErrors);
            EntityRelationship relationship = Assert.Single(All<EntityRelationship>(document));
            Assert.Equal(left ? cardinality : EntityCardinality.ExactlyOne, relationship.FromCardinality);
            Assert.Equal(left ? EntityCardinality.ExactlyOne : cardinality, relationship.ToCardinality);
            Assert.Equal(operation, document.Text(relationship.OperatorSpan).ToString());
            Assert.Equal("A", relationship.From.ToString());
            Assert.Equal("B", relationship.To.ToString());
            Assert.Equal("owns", relationship.Label.ToString());
            List<StyleClassReference> classes = All<StyleClassReference>(document);
            Assert.Equal(new[] { "people", "homes" }, classes.Select(reference => reference.Name.ToString()));
            Assert.Equal(new[] { "A", "B" }, classes.Select(reference => reference.Owner.As<EntityNode>().Name.ToString()));
            foreach (StyleClassReference reference in classes)
                Assert.Equal(reference.Name.ToString(), document.Text(reference.Node.Span).ToString());
            foreach (DiagramTheme theme in new[] { DiagramTheme.Classic, DiagramTheme.Default }) {
                var scene = OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = theme, Width = 600 });
                Assert.NotNull(scene);
                string svg = SvgEncoder.EncodeToString(scene, new RasterOptions());
                Assert.Contains("#123456", svg);
                Assert.Contains("#abcdef", svg);
                XNamespace ns = "http://www.w3.org/2000/svg";
                string text = string.Join(' ', XDocument.Parse(svg).Descendants(ns + "text").Select(element => element.Value));
                Assert.Contains("People", text);
                Assert.Contains("Homes", text);
                Assert.Contains("owns", text);
            }
        }
    }

    [Theory]
    [InlineData("o{--||")]
    [InlineData("||--}o")]
    [InlineData("o|..|o")]
    [InlineData("|{--}|")]
    public void ReusedContext_DoesNotAllocate(string operation) {
        string source = "erDiagram\nA:::people " + operation + " B:::homes : owns\nclassDef people fill:#123456\nclassDef homes fill:#abcdef";
        using var context = new MermaidParserContext();
        for (int i = 0; i < 5; i++)
            Assert.False(context.ParseReused(source).HasErrors);
        long allocated = Allocations.Measure(() => context.ParseReused(source));
        MermaidDocument document = context.ParseReused(source);
        Assert.False(document.HasErrors);
        Assert.Equal(0, allocated);
    }

    [Theory]
    [InlineData("oo--||")]
    [InlineData("||--oo")]
    [InlineData("o{--??")]
    public void InvalidTokens_KeepTheNextRelationship(string operation) {
        string source = "erDiagram\nA " + operation + " B : broken\nC ||--|| D : intact";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.True(document.HasErrors);
        Assert.Single(document.Diagnostics.ToArray());
        EntityRelationship relationship = Assert.Single(All<EntityRelationship>(document));
        Assert.Equal("intact", relationship.Label.ToString());
        Assert.Equal(2, document.GetLineColumn(document.Diagnostics[0].Span.Start).Line);
    }
}
