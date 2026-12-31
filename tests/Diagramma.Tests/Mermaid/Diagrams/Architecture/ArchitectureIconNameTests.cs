
namespace Diagramma.Tests.Mermaid.Diagrams.Architecture;

[Collection(SerialAllocations.Name)]
public sealed class ArchitectureIconNameTests {
    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData(" server")]
    [InlineData("server ")]
    [InlineData("ser ver")]
    [InlineData("ser\tver")]
    [InlineData("ser<ver")]
    [InlineData("cloud[")]
    [InlineData("da{tabase")]
    [InlineData("database\\")]
    [InlineData("server.icon")]
    [InlineData("server/icon")]
    // Mermaid's icon name is ASCII `[\w:-]+`.
    [InlineData("custom:räksmörgås")]
    public void MalformedUnquotedName_ReportsItsStatementAndRecovers(string name) {
        string source = "architecture-beta\nservice broken(" + name + ")[Broken]\nservice recovered(server)[Recovered]";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Diagnostic diagnostic = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal(DiagnosticCode.InvalidIdentifier, diagnostic.Code);
        // At the icon that does not fit, as Mermaid reports it.
        Assert.StartsWith("(" + name + ")", document.Text(diagnostic.Span).ToString(), StringComparison.Ordinal);
        ArchitectureService service = SingleService(document);
        Assert.Equal("recovered", service.Id.ToString());
        Assert.True(document.HasErrors);
        Assert.Null(OrNull.Arrange(document));
    }

    [Theory]
    [InlineData("server")]
    [InlineData("logos:aws-s3")]
    [InlineData("custom:My_icon-2")]
    public void NamedIcons_KeepOriginalSpansWithoutAllocating(string name) {
        string source = "architecture-beta\ngroup g(" + name + ")[Group]\nservice a(" + name + ")[API] in g";
        using var context = new MermaidParserContext();
        for (int i = 0; i < 16; i++)
            Assert.False(context.ParseReused(source).HasErrors);
        Assert.Equal(0, Allocations.Measure(() => context.ParseReused(source), warmup: 256));
        MermaidDocument document = context.ParseReused(source);
        ArchitectureService service = SingleService(document);
        Assert.Equal(name, document.Text(service.IconSpan).ToString());
    }

    [Fact]
    public void ParenthesizedQuotedText_IsNotAnIcon() {
        // Mermaid 13 has no `("text")` icon: a text icon is a bare string, such as `service a "text"`.
        const string source = "architecture-beta\nservice a(\"literal < icon [text]\")[API]";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.Equal(DiagnosticCode.InvalidIdentifier, Assert.Single(document.Diagnostics.ToArray()).Code);
    }

    private static ArchitectureService SingleService(MermaidDocument document) {
        SyntaxDescendants<ArchitectureService>.Enumerator services = document.Descendants<ArchitectureService>().GetEnumerator();
        Assert.True(services.MoveNext());
        ArchitectureService service = services.Current;
        Assert.False(services.MoveNext());
        return service;
    }
}
