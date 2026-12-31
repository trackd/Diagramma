using Diagramma.Mermaid.Diagrams.Json;

namespace Diagramma.Tests.Mermaid.Diagrams.Json;

[Collection(SerialImaging.Name)]
public sealed class YamlGrammarTests {
    [Theory]
    [InlineData("{[a,b]: first, 'a,b': second}", "a,b")]
    [InlineData("{'a,b': first, [a,b]: second}", "a,b")]
    [InlineData("{[]: first, '': second}", "")]
    public void StructuredAndStringKeys_ShareDuplicateIdentityWithoutMergingRows(string body, string key) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("yaml\n" + body);
        Assert.Equal(DiagnosticCode.DuplicateDataKey, Assert.Single(document.Diagnostics.ToArray()).Code);
        Assert.Equal("first", At(Root(document), "[\"" + key + "\"]").GetString());
        int rows = 0;
        foreach (JsonMember member in Root(document).Members) {
            rows++;
            Assert.Equal(key, member.GetKeyText());
        }
        Assert.Equal(2, rows);
    }

    [Theory]
    [InlineData(255, false)]
    [InlineData(256, true)]
    public void StructuredKeys_RespectTheSyntaxDepthBoundary(int depth, bool invalid) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("yaml\n{" + new string('[', depth) + "x" + new string(']', depth) + ": value}");
        Assert.Equal(invalid, document.HasErrors);
        if (!invalid)
            Assert.Equal("value", At(Root(document), "x").GetString());
        else
            Assert.Null(OrNull.Arrange(document));
    }

    [Fact]
    public void StructuredKeys_RespectLabelBudgetsWithoutCreatingExtraTables() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("yaml\n{[a,b]: v}");
        Assert.True(JsonLayout.Arrange(document, new PixelLayoutOptions { MaxNodes = 2 }, null, out PixelSceneBuilder? builder, out _));
        Assert.Single(builder.Commands.Where(c => c.Kind == PixelCommandKind.StrokeRectangle));
        Assert.False(JsonLayout.Arrange(document, new PixelLayoutOptions { MaxLabelLength = 2 }, null, out _, out _));
        Diagnostic error = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal(DiagnosticCode.TextTooLong, error.Code);
        Assert.Equal("[a,b]", document.Text(error.Span).ToString());
    }
    [Theory]
    [InlineData("{[a, b]: value}", "a,b")]
    [InlineData("{{name: A}: value}", "[object Object]")]
    [InlineData("{&loop [*loop]: value}", "")]
    [InlineData("{[null, true, 0x10]: value}", "null,true,16")]
    public void StructuredKeys_KeepTheirValueTreeAndCoerceWithoutExpandingCycles(string body, string expected) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("yaml\n" + body);
        Assert.Empty(document.Diagnostics.ToArray());
        int members = 0;
        foreach (JsonMember member in Root(document).Members) {
            members++;
            Assert.Equal(expected, member.GetKeyText());
            Assert.True(member.TryGetKeyValue(out JsonDatum key));
            Assert.Equal(SyntaxKind.JsonKey, key.Node.Parent.Kind);
            Assert.Equal(member.Node, key.Node.Parent.Parent);
            Assert.EndsWith(key.RawText.ToString(), document.Text(member.RawKeySpan).ToString());
            Assert.Equal(member.RawKeySpan, key.Node.Parent.Span);
            Assert.True(member.TryGetValue(out JsonDatum value));
            Assert.Equal("value", value.GetString());
        }
        Assert.Equal(1, members);
        Assert.IsType<PixelScene>(OrNull.Arrange(document));
    }

    [Fact]
    public void AliasKeys_PreserveDuplicateOrderAndSuppressRepeatedArrayBranches() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("yaml\n{&a [x, y]: first, *a : second, [*a, *a]: third}");
        Assert.Equal(DiagnosticCode.DuplicateDataKey, Assert.Single(document.Diagnostics.ToArray()).Code);
        var keys = new List<string>();
        foreach (JsonMember member in Root(document).Members)
            keys.Add(member.GetKeyText());
        Assert.Equal(new[] { "x,y", "x,y", "x,y," }, keys);
        Assert.Equal("first", At(Root(document), "[\"x,y\"]").GetString());
        Assert.Equal("third", At(Root(document), "[\"x,y,\"]").GetString());
    }

    [Fact]
    public void BlockStringAliasKeys_UseTheirDecodedValueWithoutMaterializingItDuringLookup() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("yaml\nscalar: &s |-\n  value\nmap: {*s : yes}");
        Assert.Empty(document.Diagnostics.ToArray());
        Assert.Equal("yes", At(Root(document), "map.value").GetString());
    }

    [Theory]
    [InlineData("{&a key: first, copy: *a}", "copy")]
    [InlineData("{&a key : first, copy: *a}", "copy")]
    [InlineData("[&a key: first, *a]", "[1]")]
    public void AnchoredImplicitKeys_BindTheKeyRatherThanTheContainingMapping(string body, string aliasPath) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("yaml\n" + body);
        Assert.Empty(document.Diagnostics.ToArray());
        Assert.True(At(Root(document), aliasPath).TryGetAliasTarget(out JsonDatum key));
        Assert.Equal(JsonDatumKind.String, key.Kind);
        Assert.Equal("key", key.GetString());
    }

    [Fact]
    public void ImplicitFlowPairs_BecomeOrderedSingleMemberObjects() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("yaml\n[a: first, &k b: second, {[x, y]: third}]");
        Assert.Empty(document.Diagnostics.ToArray());
        Assert.Equal("first", At(Root(document), "[0].a").GetString());
        Assert.Equal("second", At(Root(document), "[1].b").GetString());
        Assert.Equal("third", At(Root(document), "[2][\"x,y\"]").GetString());
    }

    /// <summary>The expectations are Mermaid 13.0.0's: only `{ }` takes a collection, an alias or an anchored value as a key.</summary>
    [Theory]
    [InlineData("[a, b]: x", "[")]
    [InlineData("{a: b}: x", "{")]
    [InlineData("[]: x", "[")]
    [InlineData("{} : x", "{")]
    [InlineData("- [a]: x", "[")]
    [InlineData("k:\n  [a]: x", "[")]
    [InlineData("k: 1\n{a: b}: x", "{")]
    [InlineData("&x [a]: 1", "&")]
    [InlineData("&x a: 1", "&")]
    [InlineData("&x : 1", "&")]
    [InlineData("a: &x 1\n*x : 2", "*")]
    [InlineData(": x", ":")]
    [InlineData("[[a]: x]", "[")]
    [InlineData("k: [b, {a: 1}: x]", "{")]
    [InlineData("[&x [a]: 1]", "[")]
    [InlineData("[&x 1, *x : 2]", "*")]
    [InlineData("[\"a\": 1]", "\"")]
    [InlineData("{k: ['a': 1]}", "'")]
    public void OtherThanScalarKeys_AreRejectedOutsideFlowMappings(string body, string at) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("yaml\n" + body);
        Diagnostic error = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal((DiagnosticSeverity.Error, DiagnosticCode.InvalidYaml), (error.Severity, error.Code));
        Assert.Equal(at, document.Text(error.Span).ToString());
        Assert.Null(OrNull.Arrange(document));
    }

    [Theory]
    [InlineData("? a\n: x")]
    [InlineData("? [a, b]\n: x")]
    [InlineData("- ? a\n  : x")]
    [InlineData("{? a: x}")]
    [InlineData("{? [a]: x}")]
    [InlineData("[? a: x]")]
    public void ExplicitKeys_AreRejected(string body) {
        using var context = new MermaidParserContext();
        Assert.True(context.ParseReused("yaml\n" + body).HasErrors);
    }

    [Theory]
    [InlineData("{[a]: {{b: 1}: x}}")]
    [InlineData("k: [{[a]: x}]")]
    [InlineData("{&x [a]: 1, *x : 2}")]
    [InlineData("{&x : 1}")]
    [InlineData("[&x : 1]")]
    [InlineData("{[a], b: 1}")]
    public void FlowMappingKeys_StayAccepted(string body) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("yaml\n" + body);
        Assert.False(document.HasErrors);
        Assert.NotNull(MermaidDiagram.Arrange(document));
    }

    private static JsonDatum Root(MermaidDocument document) {
        foreach (JsonDiagram diagram in document.Descendants<JsonDiagram>()) {
            Assert.True(diagram.TryGetRoot(out JsonDatum root));
            return root;
        }
        throw new InvalidOperationException("Missing YAML root");
    }

    private static JsonDatum At(JsonDatum value, string path) {
        Assert.True(JsonPath.Resolve(value, path, out JsonDatum result));
        return result;
    }

    [Theory]
    [InlineData("one\n  two", "one two")]
    [InlineData("one\n\n  two", "one\ntwo")]
    [InlineData("'one\n  two'", "one two")]
    [InlineData("\"one\n\n  two\"", "one\ntwo")]
    [InlineData("\"one\\\n  two\"", "onetwo")]
    [InlineData("\"one\\\n\n  two\"", "one two")]
    [InlineData("\"one\\\n\n\n  two\"", "one\ntwo")]
    [InlineData("'can''t\n  stop'", "can't stop")]
    public void MultilineScalars_FoldPhysicalLinesWithoutLosingTheirSource(string body, string expected) {
        foreach (string newline in new[] { "\n", "\r\n", "\r" }) {
            using var context = new MermaidParserContext();
            string raw = body.Replace("\n", newline, StringComparison.Ordinal);
            MermaidDocument document = context.ParseReused("yaml" + newline + "text: " + raw + newline + "next: done");
            Assert.Empty(document.Diagnostics.ToArray());
            JsonDatum value = At(Root(document), "text");
            Assert.Equal(expected, value.GetString());
            Assert.Equal(raw, value.RawText.ToString());
            Assert.Equal("done", At(Root(document), "next").GetString());
        }
    }

    [Theory]
    [InlineData("\\0\\a\\b\\t\\n\\v\\f\\r\\e", "\0\a\b\t\n\v\f\r\u001b")]
    [InlineData("\\ \\/\\\\\\\"", " /\\\"")]
    [InlineData("\\N\\_\\L\\P", "\u0085\u00a0\u2028\u2029")]
    [InlineData("\\x41\\u03a9\\U0001f600", "AΩ😀")]
    public void YamlQuotedEscapes_DecodeLazilyIncludingAstralScalars(string escaped, string expected) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("yaml\ntext: \"" + escaped + "\"");
        Assert.Empty(document.Diagnostics.ToArray());
        Assert.Equal(expected, At(Root(document), "text").GetString());
    }

    [Fact]
    public void MultilineFlowCollections_KeepOrderedValuesCommentsAndAliasIdentity() {
        const string source = "yaml\nitems: [\n  &a {\n    name: 'first', # comment\n    text: one\n      two,\n  },\n  *a, # shared\n]\nnext: done";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.Empty(document.Diagnostics.ToArray());
        JsonDatum root = Root(document);
        JsonDatum first = At(root, "items[0]");
        Assert.Equal("one two", At(first, "text").GetString());
        Assert.True(At(root, "items[1]").TryGetAliasTarget(out JsonDatum target));
        Assert.Equal(first.Node, target.Node);
        Assert.StartsWith("[\n", At(root, "items").RawText.ToString());
        Assert.EndsWith("]", At(root, "items").RawText.ToString());
        Assert.Equal("done", At(root, "next").GetString());
        Assert.IsType<PixelScene>(OrNull.Arrange(document));
    }

    [Theory]
    [InlineData("list:\n- A\n- B\nnext: done", "list[1]", "B")]
    [InlineData("list: &a\n- A\n- *a\nnext: done", "list[0]", "A")]
    [InlineData("- - A\n  - B\n- - C", "[0][1]", "B")]
    public void IndentlessAndCompactSequences_KeepTheirContainerBoundaries(string body, string path, string expected) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("yaml\n" + body);
        Assert.Empty(document.Diagnostics.ToArray());
        Assert.Equal(expected, At(Root(document), path).GetString());
        Assert.IsType<PixelScene>(OrNull.Arrange(document));
    }

    [Theory]
    [InlineData("true", "true")]
    [InlineData("False", "false")]
    [InlineData("~", "null")]
    [InlineData("0x10", "16")]
    [InlineData("0o17", "15")]
    [InlineData("0b11", "3")]
    [InlineData("-0", "0")]
    [InlineData("1.0", "1")]
    [InlineData("1e-6", "0.000001")]
    [InlineData("1e20", "100000000000000000000")]
    [InlineData("1e21", "1e+21")]
    [InlineData("1e-7", "1e-7")]
    [InlineData(".nan", "NaN")]
    [InlineData("-.Inf", "-Infinity")]
    public void ScalarMappingKeys_UseCanonicalNamesButRetainRawSpans(string key, string canonical) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("yaml\n" + key + ": first\n\"" + canonical + "\": second");
        Assert.Equal(DiagnosticCode.DuplicateDataKey, Assert.Single(document.Diagnostics.ToArray()).Code);
        JsonDatum root = Root(document);
        var keys = new List<string>();
        foreach (JsonMember member in root.Members) {
            keys.Add(member.GetKeyText());
            Assert.True(member.KeySpan.Start >= member.RawKeySpan.Start);
        }
        Assert.Equal(new[] { canonical, canonical }, keys);
        Assert.Equal("first", At(root, "[\"" + canonical + "\"]").GetString());
        foreach (JsonMember member in root.Members) {
            Assert.Equal(key, document.Text(member.RawKeySpan).ToString());
            break;
        }
    }

    [Fact]
    public void EmptyAndImplicitFlowKeys_PreserveNullValuesAndLiteralColons() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("yaml\n{a:b, empty, : value, quoted: \"hash # literal\", hash: a#b}");
        Assert.Empty(document.Diagnostics.ToArray());
        JsonDatum root = Root(document);
        Assert.Equal(JsonDatumKind.Null, At(root, "[\"a:b\"]").Kind);
        Assert.Equal(JsonDatumKind.Null, At(root, "empty").Kind);
        Assert.Equal("value", At(root, "null").GetString());
        Assert.Equal("hash # literal", At(root, "quoted").GetString());
        Assert.Equal("a#b", At(root, "hash").GetString());
    }

    [Fact]
    public void UnicodeSpaces_RemainScalarContentRatherThanCommentSeparators() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("yaml\ntext: one\u00a0#literal\u00a0\nreference: &a\u00a0b value\ncopy: *a\u00a0b");
        Assert.Empty(document.Diagnostics.ToArray());
        Assert.Equal("one\u00a0#literal\u00a0", At(Root(document), "text").GetString());
        Assert.True(At(Root(document), "copy").TryGetAliasTarget(out JsonDatum target));
        Assert.Equal("value", target.GetString());
    }

    [Theory]
    [InlineData("a: \"\\U00110000\"")]
    [InlineData("a: \"\\xG0\"")]
    [InlineData("a: \"\\q\"")]
    [InlineData("a: \"one\ntwo\"")]
    [InlineData("a: [\nvalue\n]")]
    [InlineData("a: [one # comment\n  two]")]
    [InlineData("a: \"one\n  two\" trailing")]
    [InlineData("a: [one, {x: 2]")]
    [InlineData("a: [\"x\"#comment\n]")]
    [InlineData("a: [x,#comment\n y]")]
    [InlineData("a: [#comment\n x]")]
    [InlineData("a: [x,\n\ty]")]
    [InlineData("a: \"x\n\ty\"")]
    [InlineData("--- inline document")]
    [InlineData("a: one # comment\n  two")]
    public void InvalidMultilineDocuments_FailWithBoundedSourceDiagnostics(string body) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("yaml\n" + body);
        Diagnostic error = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal(DiagnosticSeverity.Error, error.Severity);
        Assert.InRange(error.Span.Start, 0, document.SourceText.Length);
        Assert.InRange(error.Span.End, error.Span.Start, document.SourceText.Length);
        Assert.Null(OrNull.Arrange(document));
    }

    [Theory]
    [InlineData(0x7f)]
    [InlineData(0x9f)]
    [InlineData(0xd800)]
    [InlineData(0xdc00)]
    [InlineData(0xffff)]
    public void NonPrintableYamlCharacters_AreRejectedBeforeRendering(int scalar) {
        using var context = new MermaidParserContext();
        foreach (string body in new[] { "text: " + (char)scalar, "text: '" + (char)scalar + "'", "text: |-\n  " + (char)scalar }) {
            MermaidDocument document = context.ParseReused("yaml\n" + body);
            Assert.True(document.HasErrors);
            Assert.Null(OrNull.Arrange(document));
        }
    }

    [Fact]
    public void WarmedGrammarParsingAndKeyLookup_DoNotAllocateDecodedStrings() {
        const string source = "yaml\n0x10: \"one\\x20\n  two\"\nlist:\n- [first,\n   second]\nplain: one\n  two\nmap: {&a [x, *a]: value}";
        using var context = new MermaidParserContext();
        for (int i = 0; i < 50; i++)
            context.ParseReused(source);
        Assert.False(context.ParseReused(source).HasErrors);
        int found = 0;
        long allocated = Allocations.Measure(() => {
            found = 0;
            MermaidDocument document = context.ParseReused(source);
            foreach (JsonDiagram diagram in document.Descendants<JsonDiagram>()) {
                if (diagram.TryGetRoot(out JsonDatum root) && JsonPath.Resolve(root, "[\"16\"]", out JsonDatum value))
                    found += value.Kind == JsonDatumKind.String && JsonPath.Resolve(root, "map[\"x,\"]", out _) ? 1 : 0;
            }
        }, iterations: 100);
        Assert.Equal(1, found);
        Assert.Equal(0, allocated);
        MermaidDocument json = context.ParseReused("json\n{\"fresh\":\"value\"}");
        Assert.Empty(json.Diagnostics.ToArray());
        foreach (JsonMember member in Root(json).Members) {
            Assert.False(member.TryGetKeyValue(out _));
            Assert.Equal("fresh", member.GetKeyText());
        }
    }
}
