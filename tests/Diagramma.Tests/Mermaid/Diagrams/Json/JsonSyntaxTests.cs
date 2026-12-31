using Diagramma.Mermaid.Diagrams.Json;

namespace Diagramma.Tests.Mermaid.Diagrams.Json;

[Collection(SerialImaging.Name)]
public sealed class JsonSyntaxTests {
    private static JsonDiagram Diagram(MermaidDocument document) {
        foreach (JsonDiagram diagram in document.Descendants<JsonDiagram>())
            return diagram;
        throw new InvalidOperationException("Missing JSON diagram");
    }
    private static JsonDatum Root(MermaidDocument document) {
        Assert.True(Diagram(document).TryGetRoot(out JsonDatum value));
        return value;
    }
    private static List<T> All<T>(MermaidDocument document) where T : struct, ISyntaxNode<T> {
        var result = new List<T>();
        foreach (T node in document.Descendants<T>())
            result.Add(node);
        return result;
    }

    [Theory]
    [InlineData("json")]
    [InlineData("json-beta")]
    public void Headers_RegisterAnOrderedTypedDataTree(string header) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(header + "\n{\"name\":\"Diagramma\",\"items\":[1,true,null,{}],\"empty\":[]}");
        Assert.False(document.HasErrors);
        Assert.Equal(JsonDatumKind.Object, Root(document).Kind);
        List<JsonMember> members = All<JsonMember>(document);
        Assert.Equal(new[] { "name", "items", "empty" }, members.Select(member => member.GetKeyText()));
        Assert.True(members[0].TryGetValue(out JsonDatum name));
        Assert.Equal("Diagramma", name.GetString());
        Assert.True(members[1].TryGetValue(out JsonDatum items));
        Assert.Equal(JsonDatumKind.Array, items.Kind);
        Assert.Equal(new[] { JsonDatumKind.Object, JsonDatumKind.String, JsonDatumKind.Array, JsonDatumKind.Number,
            JsonDatumKind.Boolean, JsonDatumKind.Null, JsonDatumKind.Object, JsonDatumKind.Array }, All<JsonDatum>(document).Select(value => value.Kind));
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-0")]
    [InlineData("123.456")]
    [InlineData("-12.5e+03")]
    [InlineData("1E-9999")]
    [InlineData("1e9999")]
    public void NumericSpelling_IsRetainedWithoutFloatingPointCoercion(string number) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("json\n" + number);
        Assert.Empty(document.Diagnostics.ToArray());
        Assert.Equal(JsonDatumKind.Number, Root(document).Kind);
        Assert.Equal(number, Root(document).RawText.ToString());
    }

    [Theory]
    [InlineData("true", true)]
    [InlineData("false", false)]
    public void Booleans_HaveTypedAccessors(string text, bool expected) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("json\n" + text);
        Assert.Equal(JsonDatumKind.Boolean, Root(document).Kind);
        Assert.Equal(expected, Root(document).GetBoolean());
        Assert.Throws<InvalidOperationException>(() => Root(document).GetString());
    }

    [Theory]
    [InlineData("\"accTitle: inside %% still data @{ view: collapsed }\"", "accTitle: inside %% still data @{ view: collapsed }")]
    [InlineData("\"\\\"\\\\\\/\\b\\f\\n\\r\\t\"", "\"\\/\b\f\n\r\t")]
    [InlineData("\"\\u00e9\\ud83d\\ude00\"", "é😀")]
    public void Strings_DecodeOnlyWhenRequestedAndKeepLiteralStatementText(string raw, string expected) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("json\n" + raw);
        Assert.Empty(document.Diagnostics.ToArray());
        JsonDatum root = Root(document);
        Assert.Equal(JsonDatumKind.String, root.Kind);
        Assert.Equal(raw, root.RawText.ToString());
        Assert.Equal(expected, root.GetString());
        Assert.Throws<InvalidOperationException>(() => root.GetBoolean());
    }

    [Fact]
    public void EscapedUnpairedSurrogate_PreservesTheUtf16CodeUnit() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("json\n\"\\ud800\"");
        Assert.Empty(document.Diagnostics.ToArray());
        string value = Root(document).GetString();
        Assert.Single(value);
        Assert.Equal((char)0xd800, value[0]);
    }

    [Theory]
    [InlineData("\n")]
    [InlineData("\r\n")]
    public void UnicodeAndEscapedKeys_KeepExactUtf16RangesAndAllDuplicateMembers(string newline) {
        using var context = new MermaidParserContext();
        string source = "json\n{\"é😀\":1,\"name\":2,\"na\\u006de\":3,\"name\":4,\"nested\":{\"name\":5}}".Replace("\n", newline, StringComparison.Ordinal);
        MermaidDocument document = context.ParseReused(source);
        Assert.False(document.HasErrors);
        List<JsonMember> members = All<JsonMember>(document);
        Assert.Equal(new[] { "é😀", "name", "name", "name", "nested", "name" }, members.Select(member => member.GetKeyText()));
        Diagnostic[] warnings = document.Diagnostics.ToArray();
        Assert.Equal(2, warnings.Length);
        Assert.All(warnings, warning => {
            Assert.Equal(DiagnosticCode.DuplicateDataKey, warning.Code);
            Assert.Equal(DiagnosticSeverity.Warning, warning.Severity);
        });
        Assert.Equal(new[] { "\"na\\u006de\"", "\"name\"" }, warnings.Select(warning => document.Text(warning.Span).ToString()));
        Assert.Equal(source.IndexOf("\"na\\u006de\"", StringComparison.Ordinal), warnings[0].Span.Start);
        Assert.Equal("é😀", document.Text(members[0].KeySpan).ToString());
        Assert.Equal("na\\u006de", members[2].Key.ToString());
        Assert.NotEqual(members[1].Node, members[2].Node);
        Assert.Equal(source, document.Source);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void ExternalPreambleAndDirection_DoNotConsumeDataContent(int variant) {
        using var context = new MermaidParserContext();
        string source = "---\ntitle: Data title\n---\njson\naccTitle: Accessible\ndirection TB\n{\"message\":\"accDescr: inside\"}\ndirection RL\naccDescr: Description";
        if (variant == 1)
            source = source.Replace("\n", "\r\n", StringComparison.Ordinal);
        if (variant == 2)
            source += "\n";
        if (variant == 3)
            source = "%% comment\n" + source["---\ntitle: Data title\n---\n".Length..];
        MermaidDocument document = context.ParseReused(source);
        Assert.Empty(document.Diagnostics.ToArray());
        Assert.Equal(DiagramDirection.RightToLeft, Diagram(document).Direction);
        Assert.Single(All<JsonMember>(document));
        Assert.Equal(2, All<JsonStatement>(document).Count);
        Assert.Equal(source, document.Source);
    }

    [Theory]
    [InlineData("")]
    [InlineData("{unquoted:1}")]
    [InlineData("{'key':1}")]
    [InlineData("{\"key\":1,}")]
    [InlineData("[1,]")]
    [InlineData("[1 2]")]
    [InlineData("{\"key\" 1}")]
    [InlineData("{\"key\":}")]
    [InlineData("[true false]")]
    [InlineData("{\"key\":/* no */1}")]
    [InlineData("+1")]
    [InlineData("01")]
    [InlineData("-01")]
    [InlineData("1.")]
    [InlineData(".1")]
    [InlineData("1e")]
    [InlineData("1e+")]
    [InlineData("NaN")]
    [InlineData("Infinity")]
    [InlineData("undefined")]
    [InlineData("truefalse")]
    [InlineData("{} []")]
    [InlineData("{}\n[]")]
    [InlineData("\"unclosed")]
    [InlineData("\"bad\\x20\"")]
    [InlineData("\"bad\\u12G4\"")]
    [InlineData("\"bad\nline\"")]
    [InlineData("[1,%% inside\n2]")]
    public void MalformedDocuments_ReportOneBoundedErrorAndCannotRender(string body) {
        using var context = new MermaidParserContext();
        string source = "json\n" + body;
        MermaidDocument document = context.ParseReused(source);
        Assert.True(document.HasErrors);
        Diagnostic error = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal(DiagnosticCode.InvalidJson, error.Code);
        Assert.InRange(error.Span.Start, 0, source.Length);
        Assert.InRange(error.Span.End, error.Span.Start, source.Length);
        Assert.Null(OrNull.Arrange(document));
    }

    [Theory]
    [InlineData("[1 2]", "2")]
    [InlineData("{\"key\" 1}", "1")]
    [InlineData("\"bad\\u12G4\"", "G")]
    public void FirstProblem_PointsAtTheOffendingUtf16Unit(string body, string bad) {
        using var context = new MermaidParserContext();
        string source = "json\n" + body;
        MermaidDocument document = context.ParseReused(source);
        Diagnostic error = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal(source.LastIndexOf(bad, StringComparison.Ordinal), error.Span.Start);
    }

    [Fact]
    public void DepthGuard_AcceptsItsBoundaryAndRejectsOneMoreCollection() {
        using var context = new MermaidParserContext();
        string accepted = "json\n" + new string('[', 256) + "0" + new string(']', 256);
        Assert.False(context.ParseReused(accepted).HasErrors);
        MermaidDocument rejected = context.ParseReused("json\n[" + accepted[5..] + "]");
        Assert.Equal(DiagnosticCode.InvalidJson, Assert.Single(rejected.Diagnostics.ToArray()).Code);
        Assert.Equal(5 + 256, rejected.Diagnostics[0].Span.Start);
    }

    [Fact]
    public void ReusedContext_DoesNotRetainRootMembersBucketsOrDirections() {
        using var context = new MermaidParserContext();
        Assert.False(context.ParseReused("json\ndirection TB\n{\"same\":1,\"same\":2}").HasErrors);
        MermaidDocument document = context.ParseReused("json\n{\"same\":3}");
        Assert.Empty(document.Diagnostics.ToArray());
        Assert.Equal(DiagramDirection.LeftToRight, Diagram(document).Direction);
        Assert.Single(All<JsonMember>(document));
        document = context.ParseReused("json\n");
        Assert.False(Diagram(document).TryGetRoot(out _));
        Assert.True(document.HasErrors);
    }

    [Theory]
    [InlineData("jsonx")]
    [InlineData("json-beta-extra")]
    public void OtherHeaders_AreNotSilentlyClaimed(string header) {
        using var context = new MermaidParserContext(new MermaidPipeline([JsonParser.Instance]));
        MermaidDocument document = context.ParseReused(header + "\n{}");
        Assert.Equal(DiagnosticCode.ExpectedHeader, Assert.Single(document.Diagnostics.ToArray()).Code);
    }

    [Fact]
    public void WarmedParsingAndEnumeration_AllocateNoManagedMemory() {
        string source = "json\n{" + string.Join(',', Enumerable.Range(0, 300).Select(i => $"\"key{i}\":{{\"text\":\"value\\u0020{i}\",\"array\":[1,true,null]}}")) + "}";
        using var context = new MermaidParserContext();
        for (int i = 0; i < 5; i++)
            Assert.False(context.ParseReused(source).HasErrors);
        int members = 0, values = 0;
        Assert.Equal(0, Allocations.Measure(() => {
            (members, values) = (0, 0);
            MermaidDocument parsed = context.ParseReused(source);
            foreach (JsonMember member in parsed.Descendants<JsonMember>())
                members += member.Key.Length > 0 ? 1 : 0;
            foreach (JsonDatum value in parsed.Descendants<JsonDatum>())
                values += value.Node.Span.Length > 0 ? 1 : 0;
        }));
        MermaidDocument document = context.ParseReused(source);
        Assert.Equal(900, members);
        Assert.Equal(1801, values);
        Assert.Empty(document.Diagnostics.ToArray());
    }
}
