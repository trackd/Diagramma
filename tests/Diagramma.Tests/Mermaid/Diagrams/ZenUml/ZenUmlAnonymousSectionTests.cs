using Diagramma.Imaging;
using Diagramma.Mermaid;
using Diagramma.Mermaid.Diagrams.ZenUml;

namespace Diagramma.Tests.Mermaid.Diagrams.ZenUml;

[Collection(SerialAllocations.Name)]
public sealed class ZenUmlAnonymousSectionTests {
    [Theory]
    [InlineData("{Api.read()}", "section {Api.read()}", 1)]
    [InlineData("{}", "section {}", 1)]
    [InlineData("{{Api.read()}}", "section {section {Api.read()}}", 2)]
    [InlineData("Owner.run(){{Store.load()}Api.read()}\nEnd.read()", "Owner.run(){section {Store.load()}Api.read()}\nEnd.read()", 1)]
    [InlineData("if(ready){{Api.read()}}", "if(ready){section {Api.read()}}", 1)]
    [InlineData("// Retained\n{Api.read()}", "// Retained\nsection {Api.read()}", 1)]
    public void AnonymousSections_PreserveMeaningSourceAndReadableFrames(string body, string controlBody, int sections) {
        foreach (string newline in new[] { "\n", "\r\n", "\r" }) {
            string source = "zenuml" + newline + body.Replace("\n", newline, StringComparison.Ordinal);
            using var parser = new MermaidParserContext();
            using var controlParser = new MermaidParserContext();
            var document = parser.ParseReused(source, ZenUmlParser.Instance);
            var control = controlParser.ParseReused("zenuml" + newline + controlBody.Replace("\n", newline, StringComparison.Ordinal), ZenUmlParser.Instance);
            Assert.False(document.HasErrors);
            Assert.Empty(document.Diagnostics.ToArray());
            Assert.Equal(ZenUmlConformanceTests.Model(control).ToJsonString(), ZenUmlConformanceTests.Model(document).ToJsonString());
            int found = 0;
            foreach (var statement in document.Descendants<ZenUmlStatement>()) {
                if (statement.Kind != ZenUmlStatementKind.Fragment || statement.Fragment != ZenUmlFragmentKind.Section)
                    continue;
                found++;
                Assert.StartsWith("{", statement.Node.Text.ToString());
                Assert.EndsWith("}", statement.Node.Text.ToString());
                if (body.StartsWith("// Retained", StringComparison.Ordinal)) {
                    Assert.Equal("Retained", statement.GetCommentText());
                    Assert.Equal("// Retained", document.Text(statement.CommentSpan).ToString());
                }
                foreach (var section in statement.Sections) {
                    Assert.Equal(ZenUmlSectionKind.Section, section.Kind);
                    Assert.True(section.KeywordSpan.IsEmpty);
                    Assert.True(section.LabelSpan.IsEmpty);
                    Assert.Equal(statement.Node.Span, section.Node.Span);
                }
            }
            Assert.Equal(sections, found);
            foreach (var theme in new[] { DiagramTheme.Classic, DiagramTheme.Default }) {
                var options = new PixelLayoutOptions { DefaultTheme = theme, Width = 300 };
                var expected = Assert.IsType<PixelScene>(OrNull.Arrange(control, options));
                var actual = Assert.IsType<PixelScene>(OrNull.Arrange(document, options));
                Assert.Equal(SvgEncoder.EncodeToString(expected, new RasterOptions()), SvgEncoder.EncodeToString(actual, new RasterOptions()));
                var frames = actual.Parts.Where(part => part.Kind == ScenePartKind.Group && part.Text == "section").ToArray();
                Assert.Equal(sections, frames.Length);
                foreach (var frame in frames) {
                    var span = Assert.IsType<SourceSpan>(frame.SourceSpan);
                    Assert.StartsWith("{", document.Text(span).ToString());
                    Assert.EndsWith("}", document.Text(span).ToString());
                }
            }
            Assert.True(document.SourceText.SequenceEqual(source));
        }
    }

    [Fact]
    public void AnonymousSections_KeepNestedCallerAndFollowingRootCall() {
        const string source = "zenuml\nOwner.run(){{Store.load()}Api.read()}\nEnd.read()";
        using var parser = new MermaidParserContext();
        var document = parser.ParseReused(source, ZenUmlParser.Instance);
        Assert.False(document.HasErrors);
        int calls = 0;
        foreach (var statement in document.Descendants<ZenUmlStatement>()) {
            if (statement.Kind != ZenUmlStatementKind.Sync)
                continue;
            calls++;
            if (statement.To.GetNameText() is "Store" or "Api")
                Assert.Equal("Owner", statement.From.GetNameText());
            else
                Assert.True(statement.From.Node.IsDefault);
        }
        Assert.Equal(4, calls);
    }

    [Theory]
    [InlineData("group Data{{Store}}")]
    public void MalformedAnonymousSections_KeepErrorsAndOriginalRanges(string body) {
        string source = "zenuml\n" + body;
        using var parser = new MermaidParserContext();
        var document = parser.ParseReused(source, ZenUmlParser.Instance);
        Assert.True(document.HasErrors);
        Assert.Null(OrNull.Arrange(document));
        foreach (var diagnostic in document.Diagnostics) {
            Assert.InRange(diagnostic.Span.Start, 7, source.Length);
            Assert.InRange(diagnostic.Span.End, diagnostic.Span.Start, source.Length);
        }
        Assert.True(document.SourceText.SequenceEqual(source));
    }

    [Fact]
    public void AnonymousSections_ReparseWithoutAllocating() {
        const string source = "zenuml\nOwner.run(){{Store.load()}Api.read()}\nEnd.read()";
        using var parser = new MermaidParserContext();
        void Parse() {
            var document = parser.ParseReused(source, ZenUmlParser.Instance);
            if (document.HasErrors)
                throw new InvalidOperationException("Anonymous section parsing changed its diagnostic result.");
        }
        Parse();
        Assert.Equal(0, Allocations.Measure(Parse, warmup: 256));
    }
}
