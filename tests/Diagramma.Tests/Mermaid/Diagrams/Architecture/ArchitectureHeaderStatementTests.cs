using Diagramma.Imaging;

namespace Diagramma.Tests.Mermaid.Diagrams.Architecture;

public sealed class ArchitectureHeaderStatementTests {
    [Theory]
    [InlineData("%% comment")]
    [InlineData(" %% comment")]
    public void HeaderComment_DoesNotBecomePartOfTheKeyword(string comment) {
        string source = "architecture-beta" + comment + "\nservice a(server)[Alpha]";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.Empty(document.Diagnostics.ToArray());
        foreach (ArchitectureDiagram diagram in document.Descendants<ArchitectureDiagram>())
            Assert.Equal("architecture-beta", diagram.Keyword.ToString());
        Assert.IsType<PixelScene>(OrNull.Arrange(document));
    }

    [Fact]
    public void InlineDirective_RetainsItsOriginalSourceRange() {
        const string directive = "%%{init: {\"theme\": \"dark\"}}%%";
        const string source = "architecture-beta " + directive + "\nservice a(server)[Alpha]";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.Empty(document.Diagnostics.ToArray());
        int count = 0;
        foreach (SyntaxNode node in document.Root.Descendants<SyntaxNode>()) {
            if (node.Kind != SyntaxKind.Directive)
                continue;
            Assert.Equal(directive, node.Text.ToString());
            Assert.Equal("architecture-beta ".Length, node.Span.Start);
            count++;
        }
        Assert.Equal(1, count);
    }

    /// <summary>Mermaid 13 cuts directives before it lexes: the keyword reads whole, and the directive follows it in the source view.</summary>
    [Theory]
    [InlineData("archi%%{init: {}}%%tecture-beta", "architecture-beta")]
    [InlineData("archi%%{init:\n {}}%%tecture", "architecture")]
    public void DirectiveInsideTheKeyword_IsCut(string header, string keyword) {
        string source = header + "\nservice a(server)[Alpha]";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.Empty(document.Diagnostics.ToArray());
        Assert.Equal(source, document.Source);
        foreach (ArchitectureDiagram diagram in document.Descendants<ArchitectureDiagram>())
            Assert.Equal(keyword, diagram.Keyword.ToString());
        int directives = 0;
        foreach (Directive directive in document.Descendants<Directive>())
            directives += directive.Kind == DirectiveKind.Init ? 1 : 100;
        Assert.Equal(1, directives);
    }

    /// <summary>A quoted string may run over a line break, as in Mermaid 13; it warns at its opening quote.</summary>
    [Theory]
    [InlineData("architecture-beta\nservice a(server)[\"multi\nline\"]", 36)]
    [InlineData("architecture-beta\ngroup g(cloud)[\"x\ny\"]", 33)]
    [InlineData("cynefin-beta\nclear\n  \"a\nb\"", 21)]
    public void MultilineString_WarnsAtTheOpeningQuote(string source, int quote) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Diagnostic warning = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal((DiagnosticSeverity.Warning, DiagnosticCode.MultilineString, new SourceSpan(quote, 1)), (warning.Severity, warning.Code, warning.Span));
        Assert.Equal('"', source[quote]);
    }

    [Theory]
    [InlineData("architecture", " ")]
    [InlineData("architecture-beta", "\t")]
    public void InlineService_UsesTheOriginalKeywordAndDeclarationRanges(string keyword, string separator) {
        string declaration = "service a(server)[Alpha]";
        string source = keyword + separator + declaration + "\nservice b(database)[Beta]\na:R --> L:b";
        string control = source.Replace(keyword + separator, keyword + "\n", StringComparison.Ordinal);
        Verify(source, control, keyword, declaration);
    }

    [Theory]
    [InlineData("group g(cloud)[Root]\nservice a(server)[Alpha] in g\nservice b(database)[Beta] in g\na:R --> L:b", "group g(cloud)[Root]")]
    [InlineData("junction j\nservice a(server)[Alpha]\na:R --> L:j", "junction j")]
    [InlineData("service a[\"Alpha\n%% literal\naccTitle: literal\"]\nservice b(database)[Beta]\na:R --> L:b", "service a[\"Alpha\n%% literal\naccTitle: literal\"]")]
    [InlineData("title Overview\nservice a(server)[Alpha]", "title Overview")]
    public void InlineStatements_UseTheSameCursorAndPresentationAsFollowingLines(string body, string first) => Verify("architecture-beta " + body, "architecture-beta\n" + body, "architecture-beta", first);

    [Theory]
    [InlineData("accTitle: Visible", "Visible", null)]
    [InlineData("accDescr {\nDescription\n}", null, "Description")]
    public void InlineSharedMetadata_IsOwnedByTheDiagramAndConsumesItsCompleteBlock(string metadata, string? title, string? description) {
        string source = "architecture-beta " + metadata + "\nservice a(server)[Alpha]";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.Empty(document.Diagnostics.ToArray());
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document));
        Assert.Equal(title, scene.AccessibleTitle);
        Assert.Equal(description, scene.AccessibleDescription?.Trim());
        Assert.Single(scene.Parts, part => part.Id == "a");
    }

    [Fact]
    public void MalformedInlineDeclaration_RecoversAtTheNextPhysicalLine() {
        const string source = "architecture-beta service broken[\"unterminated\nservice recovered(server)[Recovered]";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Diagnostic diagnostic = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal(DiagnosticCode.UnterminatedShape, diagnostic.Code);
        int recovered = 0;
        foreach (ArchitectureService service in document.Descendants<ArchitectureService>()) {
            Assert.Equal("recovered", service.Id.ToString());
            recovered++;
        }
        Assert.Equal(1, recovered);
    }

    private static void Verify(string source, string control, string keyword, string declaration) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.Empty(document.Diagnostics.ToArray().Where(static diagnostic => diagnostic.Code != DiagnosticCode.MultilineString));
        foreach (ArchitectureDiagram diagram in document.Descendants<ArchitectureDiagram>()) {
            Assert.Equal(keyword, diagram.Keyword.ToString());
            Assert.Equal(new SourceSpan(0, keyword.Length), diagram.KeywordSpan);
        }
        bool found = false;
        foreach (SyntaxNode child in document.Root.Descendants<SyntaxNode>()) {
            if (child.Span.Start == keyword.Length + 1 && child.Text.StartsWith(declaration)) {
                Assert.Equal(keyword.Length + 1, child.Span.Start);
                found = true;
            }
        }
        Assert.True(found);
        foreach (DiagramTheme? theme in new[] { DiagramTheme.Classic, DiagramTheme.Default }) {
            var options = new PixelLayoutOptions { DefaultTheme = theme };
            PixelScene actual = Assert.IsType<PixelScene>(OrNull.Arrange(document, options));
            PixelScene expected = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(control, options));
            Assert.Equal(SvgEncoder.EncodeToString(expected, new RasterOptions()), SvgEncoder.EncodeToString(actual, new RasterOptions()));
        }
        for (int i = 0; i < 4; i++)
            Assert.False(context.ParseReused(source).HasErrors);
        long allocated = Allocations.Measure(() => context.ParseReused(source));
        document = context.ParseReused(source);
        Assert.False(document.HasErrors);
        Assert.Equal(0, allocated);
    }
}
