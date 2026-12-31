using Diagramma.Mermaid.Diagrams.Json;

namespace Diagramma.Tests.Mermaid.Diagrams.Json;

[Collection(SerialImaging.Name)]
public sealed class YamlReferenceTests {
    private static List<JsonDatum> Values(MermaidDocument document) {
        List<JsonDatum> values = [];
        foreach (JsonDatum value in document.Descendants<JsonDatum>())
            values.Add(value);
        return values;
    }
    private static JsonDatum Root(MermaidDocument document) {
        foreach (JsonDiagram diagram in document.Descendants<JsonDiagram>()) {
            Assert.True(diagram.TryGetRoot(out JsonDatum root));
            return root;
        }
        throw new InvalidOperationException("Missing YAML root");
    }

    private static JsonDatum At(JsonDatum root, string path) {
        Assert.True(JsonPath.Resolve(root, path, out JsonDatum value));
        return value;
    }

    [Fact]
    public void Anchors_PreserveIdentityAndSerializationOrderWithoutExpandingCycles() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("yaml\nfirst: &node {name: first, self: *node}\nbefore: *node\nsecond: &node {name: second, previous: *node}\nafter: *node");
        Assert.Empty(document.Diagnostics.ToArray());
        JsonDatum root = Root(document);
        JsonDatum first = At(root, "first");
        JsonDatum second = At(root, "second");
        Assert.Equal("node", first.ReferenceName.ToString());
        Assert.True(At(first, "self").TryGetAliasTarget(out JsonDatum self));
        Assert.Equal(first.Node, self.Node);
        Assert.True(At(root, "before").TryGetAliasTarget(out JsonDatum before));
        Assert.Equal(first.Node, before.Node);
        Assert.True(At(root, "after").TryGetAliasTarget(out JsonDatum after));
        Assert.Equal(second.Node, after.Node);
        Assert.True(At(second, "previous").TryGetAliasTarget(out JsonDatum previous));
        Assert.Equal(second.Node, previous.Node);
        Assert.Equal("*node", At(root, "after").RawText.ToString());
        foreach (JsonDatum _ in At(root, "after").Items)
            Assert.Fail("Aliases must not contain expanded children.");
        Assert.Equal(9, Values(document).Count);
    }

    [Theory]
    [InlineData("&root\nself: *root")]
    [InlineData("&root {self: *root}")]
    [InlineData("&root\n- *root")]
    public void RootAnchors_BindBeforeTheirCollectionChildren(string body) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("yaml\n" + body);
        Assert.Empty(document.Diagnostics.ToArray());
        JsonDatum root = Root(document);
        JsonDatum alias = Assert.Single(Values(document).Where(v => v.Kind == JsonDatumKind.Alias));
        Assert.True(alias.TryGetAliasTarget(out JsonDatum target));
        Assert.Equal(root.Node, target.Node);
    }

    [Fact]
    public void AnchorLookup_RehashesAndRetainsLatestPrecedingBindings() {
        string source = "yaml\n" + string.Join('\n', Enumerable.Range(0, 200).Select(i => "value" + i + ": &a" + i + " " + i + "\ncopy" + i + ": *a" + i)) + "\nreplacement: &a0 999\nlast: *a0";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.Empty(document.Diagnostics.ToArray());
        JsonDatum root = Root(document);
        for (int i = 0; i < 200; i++) {
            JsonDatum value = At(root, "value" + i);
            JsonDatum alias = At(root, "copy" + i);
            Assert.True(alias.TryGetAliasTarget(out JsonDatum target));
            Assert.Equal(value.Node, target.Node);
            Assert.Equal("a" + i, document.Text(alias.ReferenceNameSpan).ToString());
        }
        Assert.True(At(root, "last").TryGetAliasTarget(out JsonDatum last));
        Assert.Equal(At(root, "replacement").Node, last.Node);
    }

    [Fact]
    public void AnchoredQuotedValues_KeepHashCharactersInsideTheirQuotes() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("yaml\na: &名 \"text # literal\" # comment\nb: *名\nc: &empty\nd: *empty");
        Assert.Empty(document.Diagnostics.ToArray());
        JsonDatum root = Root(document);
        Assert.Equal("text # literal", At(root, "a").GetString());
        Assert.True(At(root, "b").TryGetAliasTarget(out JsonDatum target));
        Assert.Equal(At(root, "a").Node, target.Node);
        Assert.True(At(root, "d").TryGetAliasTarget(out JsonDatum empty));
        Assert.Equal(JsonDatumKind.Null, empty.Kind);
    }

    [Theory]
    [InlineData("|2-\n  text", "text")]
    [InlineData("list:\n  - |2-\n    text", "text")]
    [InlineData("list:\n  - text: |2-\n      text", "text")]
    public void BlockIndentation_IsRelativeToTheContainingBlock(string body, string expected) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("yaml\n" + body);
        Assert.Empty(document.Diagnostics.ToArray());
        JsonDatum value = Assert.Single(Values(document).Where(v => v.Kind == JsonDatumKind.String));
        Assert.Equal(expected, value.GetString());
    }

    [Fact]
    public void LessIndentedComments_EndBlockContentWithoutBecomingText() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("yaml\ntext: |2-\n  # literal\n  text\n # trailing comment\n   # another trailing comment\nnext: done");
        Assert.Empty(document.Diagnostics.ToArray());
        Assert.Equal("# literal\ntext", At(Root(document), "text").GetString());
        Assert.Equal("done", At(Root(document), "next").GetString());
    }

    [Theory]
    [InlineData("a: *unknown")]
    [InlineData("a: *later\nb: &later value")]
    [InlineData("a: &one &two value")]
    [InlineData("a: &one value\nb: &two *one")]
    [InlineData("a: & value")]
    [InlineData("a: &name{}")]
    [InlineData("a: &a value\nb: *a trailing")]
    public void InvalidReferences_FailWithBoundedDiagnostics(string body) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("yaml\n" + body);
        Diagnostic error = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal(DiagnosticSeverity.Error, error.Severity);
        Assert.InRange(error.Span.Start, 0, document.SourceText.Length);
        Assert.InRange(error.Span.End, error.Span.Start, document.SourceText.Length);
        Assert.Null(OrNull.Arrange(document));
    }

    [Theory]
    [InlineData("|", "one\ntwo\n")]
    [InlineData("|-", "one\ntwo")]
    [InlineData("|+", "one\ntwo\n\n")]
    [InlineData(">", "one two\n")]
    [InlineData(">-", "one two")]
    [InlineData(">+", "one two\n\n")]
    [InlineData("|2-", "one\ntwo")]
    [InlineData("|-2", "one\ntwo")]
    public void BlockStrings_ApplyFoldingIndentationAndChomping(string header, string expected) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("yaml\ntext: " + header + " # header comment\n  one\n  two\n\nnext: done");
        Assert.Empty(document.Diagnostics.ToArray());
        JsonDatum value = At(Root(document), "text");
        Assert.Equal(JsonDatumKind.String, value.Kind);
        Assert.Equal(expected, value.GetString());
        Assert.StartsWith(header, value.RawText.ToString());
        Assert.Equal("done", At(Root(document), "next").GetString());
    }

    [Theory]
    [InlineData("\n")]
    [InlineData("\r\n")]
    [InlineData("\r")]
    public void FoldedParagraphs_PreserveBlankMoreIndentedAndLiteralContent(string newline) {
        using var context = new MermaidParserContext();
        string body = string.Join(newline, "yaml", "text: >-", "", "  first", "  second", "", "  third", "    code", "    block", "  # literal comment", "  %%{literal}%%", "next: yes");
        MermaidDocument document = context.ParseReused(body);
        Assert.Empty(document.Diagnostics.ToArray());
        Assert.Equal("\nfirst second\nthird\n  code\n  block\n# literal comment %%{literal}%%", At(Root(document), "text").GetString());
    }

    [Theory]
    [InlineData("|", "", "")]
    [InlineData("|", "\n", "")]
    [InlineData("|+", "\n\n", "\n\n")]
    [InlineData("|+", "  one\n", "one\n")]
    [InlineData("|", "  no final break", "no final break\n")]
    [InlineData("|+", "  no final break", "no final break\n")]
    [InlineData("|-", "  no final break", "no final break")]
    [InlineData("|2+", "  \n    \n", "\n\n")]
    [InlineData("|2-", "  \n    \n", "")]
    public void EmptyAndUnterminatedBlocks_ApplyChompingAtEndOfInput(string header, string content, string expected) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("yaml\ntext: " + header + "\n" + content);
        Assert.Empty(document.Diagnostics.ToArray());
        Assert.Equal(expected, At(Root(document), "text").GetString());
    }

    [Theory]
    [InlineData("|0\n  text")]
    [InlineData("|++\n  text")]
    [InlineData("|22\n  text")]
    [InlineData("| junk\n  text")]
    [InlineData("|2\n text")]
    [InlineData("|\n    \n  text")]
    [InlineData("|2\n \ttext")]
    public void InvalidBlockHeadersAndIndentation_AreRejected(string body) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("yaml\ntext: " + body);
        Assert.True(document.HasErrors);
        Assert.Null(OrNull.Arrange(document));
    }

    [Fact]
    public void WarmedReferencesAndBlocks_ParseWithoutAllocatingDecodedStrings() {
        const string source = "yaml\nroot: &r\n  text: &s |-\n    first\n    second\n  self: *r\ncopy: *r\nscalar: *s";
        using var context = new MermaidParserContext();
        for (int i = 0; i < 50; i++)
            context.ParseReused(source);
        Assert.False(context.ParseReused(source).HasErrors);
        int aliases = 0;
        long allocated = Allocations.Measure(() => {
            aliases = 0;
            MermaidDocument document = context.ParseReused(source);
            foreach (JsonDatum value in document.Descendants<JsonDatum>())
                aliases += value.Kind == JsonDatumKind.Alias ? 1 : 0;
        }, iterations: 100);
        Assert.Equal(3, aliases);
        Assert.Equal(0, allocated);
        MermaidDocument json = context.ParseReused("json\n\"plain\"");
        Assert.Equal("plain", Root(json).GetString());
        Assert.True(Root(json).ReferenceName.IsEmpty);
    }
}
