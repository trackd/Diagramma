using System.Numerics;
using System.Xml.Linq;
using Diagramma.Imaging;

namespace Diagramma.Tests.Mermaid.Diagrams.Architecture;

public sealed class ArchitectureQuotedTextTests {
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void MultilineServiceText_StaysInsideItsMeasuredBody(bool modern) {
        const string source = "architecture-beta\nservice a \"one\ntwo\"[\"three\nfour\"]";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.True(ArchitectureLayout.Arrange(document, new PixelLayoutOptions {
            DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic,
        }, null, out PixelSceneBuilder? builder, out Vector2 size));
        PixelScene scene = builder.Build(size.X, size.Y);
        int index = Assert.Single(scene.Parts.Select((part, index) => (Part: part, Index: index)), item => item.Part.Id == "a").Index;
        (Vector2 Min, Vector2 Max) bounds = scene.PartBounds(index);
        string[] lines = ["one", "two", "three", "four"];
        GeometryLabel[] painted = builder.Labels.Where(label => lines.Contains(label.Value)).ToArray();
        Assert.Equal(4, painted.Length);
        foreach (GeometryLabel label in painted) {
            Assert.InRange(label.Y - (label.LineHeight / 2), bounds.Min.Y, bounds.Max.Y);
            Assert.InRange(label.Y + (label.LineHeight / 2), bounds.Min.Y, bounds.Max.Y + 0.001f);
        }
        Assert.Empty(document.Diagnostics.ToArray().Where(static diagnostic => diagnostic.Code != DiagnosticCode.MultilineString));
    }

    [Theory]
    [InlineData("service a(server)[\"Use \\\"[API]\\\" now\"]", "Use \\\"[API]\\\" now", "Use \"[API]\" now")]
    [InlineData("service a(server)['Owner\\'s [API]']", "Owner\\'s [API]", "Owner's [API]")]
    public void QuotedTitles_KeepRawSpansAndDecodeEscapedQuotesOnce(string body, string raw, string visible) {
        string source = "architecture-beta\n" + body;
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.Empty(document.Diagnostics.ToArray());
        int count = 0;
        foreach (ArchitectureService service in document.Descendants<ArchitectureService>()) {
            Assert.Equal(raw, service.Title.ToString());
            Assert.Equal(raw, document.Text(service.TitleSpan).ToString());
            Assert.Equal(body, service.Node.Text.ToString());
            count++;
        }
        Assert.Equal(1, count);
        foreach (DiagramTheme? theme in new[] { DiagramTheme.Classic, DiagramTheme.Default }) {
            PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = theme }));
            Assert.Equal(visible, Assert.Single(scene.Parts, part => part.Id == "a").Text);
            Assert.Empty(document.Diagnostics.ToArray());
        }
        for (int i = 0; i < 4; i++)
            Assert.False(context.ParseReused(source).HasErrors);
        long allocated = Allocations.Measure(() => context.ParseReused(source));
        document = context.ParseReused(source);
        Assert.False(document.HasErrors);
        Assert.Equal(0, allocated);
    }

    [Theory]
    [InlineData("\"say \\\"go\\\"\"", "say \"go\"")]
    [InlineData("'Data\\nstore'", "Data\nstore")]
    public void TextIcons_UseTheirStringEscapesAndRetainTheOriginalToken(string icon, string visible) {
        string source = "architecture-beta\nservice a " + icon + "[API]";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.Empty(document.Diagnostics.ToArray());
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document));
        string[] painted = XDocument.Parse(SvgEncoder.EncodeToString(scene, new RasterOptions())).Descendants()
            .Where(element => element.Name.LocalName == "text").Select(element => element.Value).ToArray();
        foreach (string line in visible.Split('\n'))
            Assert.Contains(line, painted);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData("\n")]
    [InlineData("\r\n")]
    public void MultilineQuotedTokens_KeepParentsEndpointsAndAuthoredRanges(string newline) {
        string source = "architecture-beta\ngroup g(cloud)[\"Group\nname\"]\nservice a \"API\nicon\"[\"Receive\nrequests\"] in g\nservice b(database)[Store] in g\na:R -[\"Read\nrecord\"]-> L:b".Replace("\n", newline, StringComparison.Ordinal);
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.Empty(document.Diagnostics.ToArray().Where(static diagnostic => diagnostic.Code != DiagnosticCode.MultilineString));
        int services = 0;
        foreach (ArchitectureService service in document.Descendants<ArchitectureService>()) {
            Assert.Equal("g", document.Text(service.ParentSpan).ToString());
            if (service.Id.SequenceEqual("a")) {
                Assert.Equal("Receive" + newline + "requests", service.Title.ToString());
                Assert.Equal("API" + newline + "icon", service.Icon.ToString());
                Assert.EndsWith("in g", service.Node.Text.ToString(), StringComparison.Ordinal);
            }
            services++;
        }
        Assert.Equal(2, services);
        int edges = 0;
        foreach (ArchitectureEdge edge in document.Descendants<ArchitectureEdge>()) {
            Assert.Equal("a", edge.From.ToString());
            Assert.Equal("b", edge.To.ToString());
            Assert.Equal("Read" + newline + "record", edge.Title.ToString());
            Assert.Equal("-[\"Read" + newline + "record\"]->", document.Text(edge.OperatorSpan).ToString());
            edges++;
        }
        Assert.Equal(1, edges);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document));
        Assert.Equal("API\nicon\nReceive\nrequests", Assert.Single(scene.Parts, part => part.Id == "a").Text);
        Assert.Equal("Read\nrecord", Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Edge).Text);
        Assert.Empty(document.Diagnostics.ToArray().Where(static diagnostic => diagnostic.Code != DiagnosticCode.MultilineString));
    }

    [Fact]
    public void EdgeTitle_WithAnEmbeddedTerminatorDoesNotChangeTheEndpoints() {
        const string source = "architecture-beta\nservice a\nservice b\na:R -[\"literal ]- caption\"]-> L:b";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.Empty(document.Diagnostics.ToArray());
        foreach (ArchitectureEdge edge in document.Descendants<ArchitectureEdge>()) {
            Assert.Equal("literal ]- caption", edge.Title.ToString());
            Assert.Equal("a", edge.From.ToString());
            Assert.Equal("b", edge.To.ToString());
            Assert.Equal("-[\"literal ]- caption\"]->", document.Text(edge.OperatorSpan).ToString());
        }
    }

    [Theory]
    // Mermaid's strings span lines, so an unclosed one can swallow the next line, as it does there.
    // The error is at the token that does not fit: the opener, or after a string that ran on, the word behind it.
    [InlineData("service bad[\"not closed", DiagnosticCode.UnterminatedShape, "[\"not closed")]
    [InlineData("service bad \"not closed", DiagnosticCode.UnexpectedToken, "Good")]
    [InlineData("service bad(\"not closed", DiagnosticCode.UnterminatedShape, "(\"not closed")]
    [InlineData("group bad[\"not closed", DiagnosticCode.UnterminatedShape, "[\"not closed")]
    public void UnclosedToken_ReportsOnce(string invalid, DiagnosticCode code, string at) {
        string source = "architecture-beta\n" + invalid + "\nservice next(server)[\"Good\"]";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Diagnostic diagnostic = Assert.Single(document.Diagnostics.ToArray().Where(static diagnostic => diagnostic.Code != DiagnosticCode.MultilineString));
        Assert.Equal(code, diagnostic.Code);
        Assert.StartsWith(at, document.Text(diagnostic.Span).ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void CompletedMultilineToken_ConsumesItsTrailingCommentAndProtectsInnerStatements() {
        const string source = "architecture-beta\nservice a[\"first\naccTitle: still text\nlast\"] %% trailing comment\nservice b(server)[B]";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.Empty(document.Diagnostics.ToArray().Where(static diagnostic => diagnostic.Code != DiagnosticCode.MultilineString));
        int count = 0;
        foreach (ArchitectureService service in document.Descendants<ArchitectureService>()) {
            if (service.Id.SequenceEqual("a")) {
                Assert.Equal("first\naccTitle: still text\nlast", service.Title.ToString());
                Assert.DoesNotContain("%%", service.Node.Text.ToString(), StringComparison.Ordinal);
            }
            count++;
        }
        Assert.Equal(2, count);
        foreach (AccessibleTitle statement in document.Descendants<AccessibleTitle>())
            Assert.Fail("Quoted label content must not become accessibility metadata.");
    }

    [Theory]
    [InlineData("\n")]
    [InlineData("\r\n")]
    public void WarmedContinuationParsing_AllocatesNoCopiedTokens(string newline) {
        string source = "architecture-beta\nservice a \"Icon\ntext\"[\"Line\ntext\"]\nservice b(server)[B]\na:R -[\"Literal ]- caption\"]-> L:b".Replace("\n", newline, StringComparison.Ordinal);
        using var context = new MermaidParserContext();
        for (int i = 0; i < 8; i++)
            Assert.False(context.ParseReused(source).HasErrors);
        long allocated = Allocations.Measure(() => context.ParseReused(source));
        MermaidDocument document = context.ParseReused(source);
        Assert.False(document.HasErrors);
        Assert.Equal(0, allocated);
    }

    [Fact]
    public void QuotedTokenPrefixes_KeepRangesValidAcrossFreshAndReusedContexts() {
        string[] sources = [
            "architecture-beta\ngroup g(cloud)[\"Group\nname\"]\nservice a \"Icon \\\"text\\\"\"['Title [A]'] in g\nservice b(server)[B]\na:R -[\"Read ]- record\"]-> L:b",
            "architecture-beta\nservice a 'Data\\nstore'[\"One\r\ntwo\"]\nservice b(server)['Owner\\'s [API]']\na:R -['Read\\'s ]- records']-> L:b",
        ];
        using var reused = new MermaidParserContext();
        foreach (string source in sources) {
            for (int length = 0; length <= source.Length; length++) {
                string prefix = source[..length];
                MermaidDocument document = reused.ParseReused(prefix);
                bool errors = document.HasErrors;
                foreach (Diagnostic diagnostic in document.Diagnostics) {
                    Assert.InRange(diagnostic.Span.Start, 0, prefix.Length);
                    Assert.InRange(diagnostic.Span.End, diagnostic.Span.Start, prefix.Length);
                }
                foreach (SyntaxNode node in document.Descendants<SyntaxNode>()) {
                    Assert.InRange(node.Span.Start, 0, prefix.Length);
                    Assert.InRange(node.Span.End, node.Span.Start, prefix.Length);
                }
                foreach (ArchitectureService service in document.Descendants<ArchitectureService>()) {
                    _ = document.Text(service.TitleSpan);
                    _ = document.Text(service.IconSpan);
                    _ = document.Text(service.ParentSpan);
                }
                foreach (ArchitectureEdge edge in document.Descendants<ArchitectureEdge>()) {
                    _ = document.Text(edge.TitleSpan);
                    _ = document.Text(edge.OperatorSpan);
                    _ = document.Text(edge.FromSpan);
                    _ = document.Text(edge.ToSpan);
                }
                using var fresh = new MermaidParserContext();
                Assert.Equal(errors, fresh.ParseReused(prefix).HasErrors);
            }
        }
    }
}
