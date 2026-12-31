using System.Globalization;
using Diagramma.Mermaid.Diagrams.Json;

namespace Diagramma.Tests.Mermaid.Diagrams.Json;

[Collection(SerialImaging.Name)]
public sealed class YamlSyntaxTests {
    private static JsonDatum Root(MermaidDocument document) {
        foreach (JsonDiagram diagram in document.Descendants<JsonDiagram>()) {
            Assert.True(diagram.TryGetRoot(out JsonDatum root));
            return root;
        }
        throw new InvalidOperationException("Missing data diagram");
    }

    [Theory]
    [InlineData("yaml", "\n")]
    [InlineData("yaml-beta", "\r\n")]
    [InlineData("yaml", "\r")]
    public void BlockMappingsAndCompactSequenceObjects_KeepOrderedSourceSpannedValues(string header, string newline) {
        string source = header + newline + "name: Diagramma" + newline + "tasks:" + newline + "  - name: Build" + newline + "    ready: true" + newline + "  - name: Test" + newline + "empty:" + newline;
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.Empty(document.Diagnostics.ToArray());
        JsonDatum root = Root(document);
        Assert.Equal(JsonDatumKind.Object, root.Kind);
        var keys = new List<string>();
        foreach (JsonMember member in root.Members)
            keys.Add(member.GetKeyText());
        Assert.Equal(new[] { "name", "tasks", "empty" }, keys);
        Assert.True(JsonPath.Resolve(root, "tasks[0].ready", out JsonDatum ready));
        Assert.True(ready.GetBoolean());
        Assert.Equal("true", ready.RawText.ToString());
        Assert.True(JsonPath.Resolve(root, "tasks[1].name", out JsonDatum name));
        Assert.Equal("Test", name.GetString());
        Assert.True(JsonPath.Resolve(root, "empty", out JsonDatum empty));
        Assert.Equal(JsonDatumKind.Null, empty.Kind);
        Assert.Equal(0, empty.Node.Span.Length);
        Assert.Equal(source, document.SourceText.ToString());
        foreach (JsonDatum value in document.Descendants<JsonDatum>()) {
            Assert.InRange(value.Node.Span.Start, header.Length, source.Length);
            Assert.InRange(value.Node.Span.End, value.Node.Span.Start, source.Length);
        }
    }

    [Fact]
    public void FlowCollections_AllowNestedValuesAndTrailingCommas() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("yaml\n{name: 'Diagramma', items: [1, {ready: true}, null,], empty: {},}");
        Assert.Empty(document.Diagnostics.ToArray());
        Assert.True(JsonPath.Resolve(Root(document), "items[1].ready", out JsonDatum flag));
        Assert.True(flag.GetBoolean());
        Assert.True(JsonPath.Resolve(Root(document), "empty", out JsonDatum empty));
        Assert.Equal("{}", empty.RawText.ToString());
    }

    [Theory]
    [InlineData("plain text", "plain text")]
    [InlineData("'it''s # literal'", "it's # literal")]
    [InlineData("\"a\\nb\\t\\u263a\"", "a\nb\t☺")]
    [InlineData("''", "")]
    [InlineData("can't # comment", "can't")]
    [InlineData("Hello, ' # comment", "Hello, '")]
    [InlineData("foo- ' # comment", "foo- '")]
    [InlineData("https://example.test/a#fragment # comment", "https://example.test/a#fragment")]
    [InlineData("yes", "yes")]
    [InlineData("-.nan", "-.nan")]
    public void Strings_DecodeTheirAuthoredStyleWithoutConsumingComments(string token, string expected) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("yaml\ntext: " + token);
        Assert.Empty(document.Diagnostics.ToArray());
        Assert.True(JsonPath.Resolve(Root(document), "text", out JsonDatum text));
        Assert.Equal(JsonDatumKind.String, text.Kind);
        Assert.Equal(expected, text.GetString());
    }

    [Theory]
    [InlineData("true", JsonDatumKind.Boolean)]
    [InlineData("FALSE", JsonDatumKind.Boolean)]
    [InlineData("Null", JsonDatumKind.Null)]
    [InlineData("~", JsonDatumKind.Null)]
    [InlineData("+12", JsonDatumKind.Number)]
    [InlineData("0xFF", JsonDatumKind.Number)]
    [InlineData("0o17", JsonDatumKind.Number)]
    [InlineData("0b101", JsonDatumKind.Number)]
    [InlineData(".5", JsonDatumKind.Number)]
    [InlineData("1.", JsonDatumKind.Number)]
    [InlineData("1e9999", JsonDatumKind.Number)]
    [InlineData("-.Inf", JsonDatumKind.Number)]
    [InlineData(".NAN", JsonDatumKind.Number)]
    public void ScalarKinds_RetainTheirOriginalNumericSpelling(string token, JsonDatumKind kind) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("yaml\nvalue: " + token);
        Assert.Empty(document.Diagnostics.ToArray());
        Assert.True(JsonPath.Resolve(Root(document), "value", out JsonDatum value));
        Assert.Equal(kind, value.Kind);
        Assert.Equal(token, value.RawText.ToString());
    }

    [Fact]
    public void EquivalentQuotedKeys_PreserveEveryDuplicateAndResolveTheFirst() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("yaml\na: first\n'a': second\n\"\\u0061\": third\n'can''t': yes\ncan't: no");
        Assert.Equal(3, document.Diagnostics.ToArray().Count(d => d.Code == DiagnosticCode.DuplicateDataKey));
        Assert.True(JsonPath.Resolve(Root(document), "a", out JsonDatum a));
        Assert.Equal("first", a.GetString());
        Assert.True(JsonPath.Resolve(Root(document), "[\"can't\"]", out JsonDatum apostrophe));
        Assert.Equal("yes", apostrophe.GetString());
        var values = new List<string>();
        var keys = new List<string>();
        var rawKeys = new List<string>();
        foreach (JsonMember member in Root(document).Members) {
            keys.Add(member.GetKeyText());
            rawKeys.Add(document.Text(member.RawKeySpan).ToString());
            Assert.True(member.TryGetValue(out JsonDatum value));
            values.Add(value.GetString());
        }
        Assert.Equal(new[] { "a", "a", "a", "can't", "can't" }, keys);
        Assert.Equal(new[] { "a", "'a'", "\"\\u0061\"", "'can''t'", "can't" }, rawKeys);
        Assert.Equal(new[] { "first", "second", "third", "yes", "no" }, values);
    }

    [Fact]
    public void ReusingAContextAcrossFormats_DoesNotLeakStringEncodings() {
        using var context = new MermaidParserContext();
        MermaidDocument yaml = context.ParseReused("yaml\n'a': 'can''t'");
        Assert.True(JsonPath.Resolve(Root(yaml), "a", out JsonDatum first));
        Assert.Equal("can't", first.GetString());
        MermaidDocument json = context.ParseReused("json\n{\"a\":\"quoted\"}");
        Assert.Empty(json.Diagnostics.ToArray());
        Assert.True(JsonPath.Resolve(Root(json), "a", out JsonDatum second));
        Assert.Equal("quoted", second.GetString());
        MermaidDocument plain = context.ParseReused("yaml\na: plain");
        Assert.Empty(plain.Diagnostics.ToArray());
        Assert.True(JsonPath.Resolve(Root(plain), "a", out JsonDatum third));
        Assert.Equal("plain", third.GetString());
    }

    [Fact]
    public void DocumentMarkersAndSharedStatements_DoNotBecomeDataMembers() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("yaml\ndirection BT\naccTitle: YAML sample\nclassDef hot fill:#abcdef\nclass a hot\n---\na: {b: 1}\n...");
        Assert.False(document.HasErrors);
        int members = 0;
        foreach (JsonMember _ in Root(document).Members)
            members++;
        Assert.Equal(1, members);
        foreach (JsonDiagram diagram in document.Descendants<JsonDiagram>())
            Assert.Equal(DiagramDirection.BottomToTop, diagram.Direction);
    }

    [Theory]
    [InlineData("a: !tag value")]
    [InlineData("? complex\n: value")]
    public void UnimplementedYamlFeatures_FailExplicitlyInsteadOfFlattening(string body) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("yaml\n" + body);
        Assert.Equal(DiagnosticCode.UnsupportedYaml, Assert.Single(document.Diagnostics.ToArray()).Code);
        Assert.Null(OrNull.Arrange(document));
    }

    [Theory]
    [InlineData("a: 1\n  b: 2")]
    [InlineData("a:\n\tb: 2")]
    [InlineData("[1,,2]")]
    [InlineData("{a: 1 b: 2}")]
    [InlineData("a: 1\n---\nb: 2")]
    [InlineData("...")]
    [InlineData("a: 1\nstray")]
    [InlineData("a: [1, 2")]
    [InlineData("accTitle: no data document")]
    [InlineData("a: 1\nstyle a fill:red")]
    [InlineData("a: 1\n...\nclassDef hot fill:red")]
    public void InvalidDocuments_ReportBoundedErrorsAndCannotRender(string body) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("yaml\n" + body);
        Diagnostic error = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal(DiagnosticSeverity.Error, error.Severity);
        Assert.InRange(error.Span.Start, 0, document.SourceText.Length);
        Assert.InRange(error.Span.End, error.Span.Start, document.SourceText.Length);
        Assert.Null(OrNull.Arrange(document));
    }

    [Fact]
    public void NonPrintablePlainScalars_AreRejected() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("yaml\na: " + (char)0);
        Assert.Equal(DiagnosticCode.InvalidYaml, Assert.Single(document.Diagnostics.ToArray()).Code);
        Assert.Null(OrNull.Arrange(document));
    }

    [Theory]
    [InlineData(256, false)]
    [InlineData(257, true)]
    public void FlowNesting_UsesTheSameExplicitSyntaxDepthBoundary(int depth, bool invalid) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("yaml\n" + new string('[', depth) + "null" + new string(']', depth));
        Assert.Equal(invalid, document.HasErrors);
        if (invalid)
            Assert.Equal(DiagnosticCode.InvalidYaml, Assert.Single(document.Diagnostics.ToArray()).Code);
        else
            Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void WarmedYamlParsingAndEnumeration_AllocateNoDecodedStrings() {
        string source = "yaml\n" + string.Join('\n', Enumerable.Range(0, 300).Select(i => "key" + i.ToString(CultureInfo.InvariantCulture) + ": {name: 'it''s text', number: 42, ready: true}"));
        using var context = new MermaidParserContext();
        for (int i = 0; i < 50; i++)
            context.ParseReused(source);
        Assert.False(context.ParseReused(source).HasErrors);
        int count = 0;
        bool invalid = false;
        long bytes = Allocations.Measure(() => {
            count = 0;
            MermaidDocument document = context.ParseReused(source);
            invalid |= document.HasErrors;
            foreach (JsonDatum value in document.Descendants<JsonDatum>())
                count += value.Kind == JsonDatumKind.String ? 1 : 0;
        }, iterations: 100);
        Assert.Equal(300, count);
        Assert.False(invalid);
        Assert.Equal(0, bytes);
    }
}
