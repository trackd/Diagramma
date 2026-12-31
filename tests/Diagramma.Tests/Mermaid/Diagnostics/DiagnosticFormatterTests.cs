using System.Buffers;
using System.Text.Json;

namespace Diagramma.Tests.Mermaid.Diagnostics;

/// <summary>
/// The code frame, the exception and the code names against Mermaid 13: <c>mermaid13-code-frames.json</c> holds the frames
/// Mermaid's <c>formatDiagnostic</c> writes and the <c>MermaidError</c>s it throws (re-record with
/// <c>node tools/mermaid-comparison/code-frames.mjs</c>); <c>mermaid13-diagnostic-codes.json</c> every code it raises
/// (<c>node tools/mermaid-comparison/diagnostic-codes.mjs --source-root &lt;mermaid checkout&gt;</c>).
/// </summary>
public sealed partial class DiagnosticFormatterTests {
    private static readonly string Directory = Path.Combine(AppContext.BaseDirectory, "Fixtures", "Conformance");
    private static readonly Lazy<JsonDocument> Frames = new(() => JsonDocument.Parse(File.ReadAllText(Path.Combine(Directory, "mermaid13-code-frames.json"))));
    private static readonly Lazy<JsonDocument> Codes = new(() => JsonDocument.Parse(File.ReadAllText(Path.Combine(Directory, "mermaid13-diagnostic-codes.json"))));

    public static TheoryData<string> SyntheticIds() => new(Frames.Value.RootElement.GetProperty("synthetic").EnumerateArray().Select(c => c.GetProperty("id").GetString()!));

    public static TheoryData<string> RealIds() => new(Frames.Value.RootElement.GetProperty("real").EnumerateArray().Select(c => c.GetProperty("id").GetString()!));

    private static JsonElement Case(string list, string id) => Frames.Value.RootElement.GetProperty(list).EnumerateArray().First(c => c.GetProperty("id").GetString() == id);

    private static HashSet<string> Names(string property) => Codes.Value.RootElement.GetProperty(property).EnumerateArray().Select(c => c.GetString()!).ToHashSet(StringComparer.Ordinal);

    /// <summary>A Mermaid diagnostic as a Diagramma one, with the member whose Mermaid code it has, else <c>UnexpectedToken</c>.</summary>
    private static Diagnostic Ours(JsonElement d) {
        string code = d.GetProperty("code").GetString()!;
        DiagnosticCode ours = Enum.GetValues<DiagnosticCode>().FirstOrDefault(c => c.ToMermaidCode() == code, DiagnosticCode.UnexpectedToken);
        DiagnosticSeverity severity = d.GetProperty("severity").GetString() switch {
            "error" => DiagnosticSeverity.Error,
            "warning" => DiagnosticSeverity.Warning,
            _ => DiagnosticSeverity.Info,
        };
        DiagnosticRelatedInformation[] related = d.TryGetProperty("related", out JsonElement list)
            ? [.. list.EnumerateArray().Select(r => new DiagnosticRelatedInformation(Span(r.GetProperty("range")), r.GetProperty("message").GetString()!))]
            : [];
        return new Diagnostic(severity, Span(d.GetProperty("range")), ours) { SpecificMessage = d.GetProperty("message").GetString(), Related = related };
    }

    private static SourceSpan Span(JsonElement range) => SourceSpan.FromBounds(range.GetProperty("start").GetInt32(), range.GetProperty("end").GetInt32());

    private static string[] Expected(JsonElement d) => d.TryGetProperty("expected", out JsonElement list) ? [.. list.EnumerateArray().Select(e => e.GetString()!)] : [];

    [Theory]
    [MemberData(nameof(SyntheticIds))]
    public void Frame_IsMermaid13sByteForByte(string id) {
        JsonElement c = Case("synthetic", id);
        string source = c.GetProperty("source").GetString()!;
        JsonElement d = c.GetProperty("diagnostic");
        Diagnostic diagnostic = Ours(d);
        string expected = c.GetProperty("frame").GetString()!;
        string[] names = Expected(d);
        Assert.Equal(expected, DiagnosticFormatter.Format(source, diagnostic, names));
        if (names.Length > 0)
            return;

        Assert.Equal(expected, DiagnosticFormatter.Format(source, diagnostic));
        var writer = new ArrayBufferWriter<char>(1);
        DiagnosticFormatter.Format(source, diagnostic, writer);
        Assert.Equal(expected, new string(writer.WrittenSpan));
        char[] exact = new char[expected.Length];
        Assert.True(DiagnosticFormatter.TryFormat(source, diagnostic, exact, out int written));
        Assert.Equal(expected.Length, written);
        Assert.Equal(expected, new string(exact));
        Assert.False(DiagnosticFormatter.TryFormat(source, diagnostic, new char[expected.Length - 1], out written));
        Assert.Equal(0, written);
    }

    [Theory]
    [MemberData(nameof(RealIds))]
    public void Exception_IsMermaid13sError(string id) {
        JsonElement c = Case("real", id);
        string source = c.GetProperty("source").GetString()!;
        Diagnostic[] diagnostics = [.. c.GetProperty("diagnostics").EnumerateArray().Select(Ours)];
        if (diagnostics.Length == 0) {
            Assert.Equal("UNSUPPORTED_DIAGRAM", c.GetProperty("code").GetString());
            Assert.Equal("UNSUPPORTED_DIAGRAM", DiagnosticCode.ExpectedHeader.ToMermaidErrorCode());
            return;
        }

        MermaidException error = MermaidException.From(source, diagnostics);
        Assert.Equal(c.GetProperty("messageWithoutExpected").GetString(), error.Message);
        Assert.Equal(c.GetProperty("shortMessage").GetString(), error.ShortMessage);
        Assert.Equal(c.GetProperty("code").GetString(), error.Code);
        Assert.Equal(c.GetProperty("line").GetInt32(), error.Line);
        Assert.Equal(c.GetProperty("column").GetInt32(), error.Column);
        Assert.Equal(diagnostics.Length, error.Diagnostics.Count);

        // With the primary diagnostic's `expected` list, the frame is Mermaid's whole message.
        string more = diagnostics.Length switch { 1 => "", 2 => "\n(1 more error)", _ => $"\n({diagnostics.Length - 1} more errors)" };
        string frame = DiagnosticFormatter.Format(source, diagnostics[0], Expected(c.GetProperty("diagnostics")[0]));
        Assert.Equal(c.GetProperty("message").GetString(), frame + more);
    }

    [Fact]
    public void Exception_PutsABreachedLimitFirst_AndGivesASourceLimitNoFrame() {
        const string Source = "flowchart TD\nA --> B\nC -->";
        Diagnostic syntax = new(DiagnosticSeverity.Error, new SourceSpan(22, 3), DiagnosticCode.UnexpectedToken);
        Diagnostic limit = new(DiagnosticSeverity.Error, new SourceSpan(15, 3), DiagnosticCode.TooManyEdges);
        MermaidException error = MermaidException.From(Source, [syntax, new(DiagnosticSeverity.Warning, default, DiagnosticCode.LookRemoved), limit]);
        Assert.Equal("LIMIT", error.Code);
        Assert.Equal([limit, syntax], error.Diagnostics.ToArray());
        Assert.Equal((2, 3), (error.Line, error.Column));
        Assert.EndsWith("\n(1 more error)", error.Message, StringComparison.Ordinal);

        string large = "flowchart TD\nA --> B\n%% " + new string('x', Diagramma.Mermaid.Parsing.SceneParser.MaxCellSourceLength);
        MermaidException source = Assert.Throws<MermaidException>(() => MermaidDiagram.ArrangeText(large));
        Assert.Equal("LIMIT", source.Code);
        Assert.Equal("SOURCE_LIMIT", source.Diagnostics[0].MermaidCode);
        Assert.Equal((MermaidErrorKind.Limit, false), (source.Kind, source.HasPosition));
        Assert.Equal(source.ShortMessage, source.Message);
    }

    [Fact]
    public void Parse_ThrowsTheCodeFrame() {
        const string Invalid = "pie\n\"A\": x";
        using var context = new MermaidParserContext();
        Diagnostic first = context.ParseReused(Invalid).Diagnostics.ToArray().First(d => d.Severity == DiagnosticSeverity.Error);
        MermaidException error = Assert.Throws<MermaidException>(() => MermaidDiagram.ArrangeText(Invalid));
        Assert.Equal("SYNTAX", error.Code);
        Assert.Equal(first.Message, error.ShortMessage);
        Assert.StartsWith($"Error at line 2, column {first.Span.Start - 3}: {first.Message}\n2 | \"A\": x\n  | ", error.Message, StringComparison.Ordinal);
        Assert.Equal(2, error.Line);
    }

    [Fact]
    public void MermaidCodes_AreCodesMermaid13Raises() {
        HashSet<string> codes = Names("codes");
        foreach (DiagnosticCode code in Enum.GetValues<DiagnosticCode>()) {
            if (code.ToMermaidCode() is { } name)
                Assert.True(codes.Contains(name), $"{code} -> {name}");
            Assert.Contains(code.ToMermaidErrorCode(), Names("errorCodes"));
        }
    }

    [Fact]
    public void MermaidCodes_NameEveryMemberWhoseNameIsAMermaidCode() {
        HashSet<string> codes = Names("codes");
        foreach (DiagnosticCode code in Enum.GetValues<DiagnosticCode>()) {
            string snake = string.Concat(code.ToString().Select((c, i) => i > 0 && char.IsUpper(c) ? "_" + c : c.ToString())).ToUpperInvariant();
            if (codes.Contains(snake))
                Assert.Equal(snake, code.ToMermaidCode());
        }
    }

    [Theory]
    [InlineData("UNSUPPORTED_DIAGRAM")]
    [InlineData("UNEXPECTED")]
    [InlineData("UNCLOSED_STRING")]
    [InlineData("SOURCE_LIMIT")]
    [InlineData("EDGE_LIMIT")]
    [InlineData("NODE_LIMIT")]
    [InlineData("DEPTH_LIMIT")]
    [InlineData("OUTPUT_LIMIT")]
    [InlineData("GRID_INVALID_COORDINATE")]
    [InlineData("GRID_CELL_ALIGNMENT_CONFLICT")]
    [InlineData("GRID_ROUTE_NOT_FOUND")]
    [InlineData("GRID_ROUTE_BUDGET_EXHAUSTED")]
    [InlineData("GRID_ROUTE_THROUGH_LABEL")]
    [InlineData("GRID_PLACEMENT_UNKNOWN_ID")]
    [InlineData("GRID_PLACEMENT_EXTRA")]
    [InlineData("ASCII_TOO_WIDE")]
    [InlineData("ASCII_ROUTE")]
    [InlineData("ASCII_DROPPED")]
    [InlineData("CONFIG_UNKNOWN_KEY")]
    [InlineData("CONFIG_REMOVED_KEY")]
    [InlineData("CONFIG_SECURE_KEY")]
    [InlineData("HTML_NOT_RENDERED")]
    [InlineData("MARKDOWN_NOT_READ")]
    [InlineData("LOOK_REMOVED")]
    [InlineData("CALLBACK_IGNORED")]
    public void MermaidCodes_WeEmitAnEquivalentFor_AreMapped(string mermaid) {
        Assert.Contains(mermaid, Names("codes"));
        Assert.Contains(Enum.GetValues<DiagnosticCode>(), code => code.ToMermaidCode() == mermaid);
    }

    [Fact]
    public void Limits_HaveTheMermaidErrorCodeLimit() {
        foreach (DiagnosticCode code in Enum.GetValues<DiagnosticCode>()) {
            if (code.IsLimit())
                Assert.Equal("LIMIT", code.ToMermaidErrorCode());
            if (code.ToMermaidCode() is { } name && name.EndsWith("_LIMIT", StringComparison.Ordinal))
                Assert.True(code.IsLimit(), $"{code} -> {name}");
        }
    }

    // Codes with a limit's name that are none: warnings about a diagram that is drawn all the same, and Mermaid 13's EMBED_DEPTH, a
    // syntax error there.
    private static readonly DiagnosticCode[] s_noLimits = [
        DiagnosticCode.EmbeddedDiagramTooDeep, DiagnosticCode.GridRouteBudgetExhausted, DiagnosticCode.RasterTooLarge, DiagnosticCode.TooManyDiagnostics,
        DiagnosticCode.BlockTruncated, DiagnosticCode.CellsTooWide,
    ];

    /// <summary>Every code named for a limit is one, or is listed above: a new one has to be decided.</summary>
    [Fact]
    public void CodesNamedForALimit_AreLimits() {
        DiagnosticCode[] named = [.. Enum.GetValues<DiagnosticCode>().Where(static code => LimitName().IsMatch(code.ToString()))];
        Assert.All(s_noLimits, code => Assert.Contains(code, named));
        Assert.All(named, static code => Assert.True(code.IsLimit() != s_noLimits.Contains(code), $"{code}: IsLimit() is {code.IsLimit()}"));
        Assert.Contains(DiagnosticCode.SourceOverSecurityLimit, named);
        Assert.Contains(DiagnosticCode.DeadlineExceeded, named);
        // And none is a limit without the name.
        Assert.All(Enum.GetValues<DiagnosticCode>().Where(static code => code.IsLimit()), code => Assert.Contains(code, named));
    }

    /// <summary>A code's number is what a user searches for: no two codes share one, which an enum would let pass.</summary>
    [Fact]
    public void Numbers_AreEachUsedOnce() {
        string[] names = Enum.GetNames<DiagnosticCode>();
        Assert.All(names.GroupBy(static name => Enum.Parse<DiagnosticCode>(name)), static same => Assert.True(same.Count() == 1, $"DGM{(int)same.Key}: {string.Join(", ", same)}"));
    }

    [System.Text.RegularExpressions.GeneratedRegex("Too(Many|Long|Large|Deep|Wide|Big|Small)|Limit|Exceed|Budget|Exhaust|Truncat|Deadline|NotAllowed")]
    private static partial System.Text.RegularExpressions.Regex LimitName();

    public static TheoryData<int> Fixtures() => new(Enumerable.Range(0, Diagramma.Tests.Imaging.ImagingSamples.FixtureBlocks().Count()));

    /// <summary>
    /// Every fixture under tight limits: when a limit stops a diagram the default options draw, the first new error is a limit,
    /// whose Mermaid error code is <c>LIMIT</c>.
    /// </summary>
    [Theory]
    [MemberData(nameof(Fixtures))]
    public void Limits_AnArrangeStoppedByALimitReportsALimit(int index) {
        string source = Diagramma.Tests.Imaging.ImagingSamples.FixtureBlocks().ElementAt(index);
        using var context = new MermaidParserContext();
        if (OrNull.Arrange(context.ParseReused(source)) is null)
            return;
        PixelLayoutOptions[] tight = [
            new() { MaxNodes = 1 }, new() { MaxEdges = 0 }, new() { MaxDepth = 1 }, new() { MaxLabelLength = 1 }, new() { MaxStyleEntries = 1 },
            new() { MaxVertices = 1 }, new() { MaxVertices = 6 },
        ];
        foreach (PixelLayoutOptions options in tight) {
            MermaidDocument document = context.ParseReused(source);
            if (OrNull.Arrange(document, options) is not null)
                continue;
            Diagnostic error = document.Diagnostics.ToArray().First(d => d.Severity == DiagnosticSeverity.Error);
            Assert.True(error.Code.IsLimit(), $"{error} under {options.MaxNodes}/{options.MaxEdges}/{options.MaxDepth}/{options.MaxLabelLength}/{options.MaxStyleEntries}/{options.MaxVertices}");
        }
    }

    [Fact]
    public void Exception_SaysItsKindAndWhetherItHasAPlace() {
        MermaidException syntax = Assert.Throws<MermaidException>(() => MermaidDiagram.ToSvg("flowchart LR\nA[Start --> B"));
        Assert.Equal((MermaidErrorKind.Syntax, true, 2), (syntax.Kind, syntax.HasPosition, syntax.Line));
        var small = new PixelLayoutOptions { Security = SecurityProfile.Strict with { MaxOutputLength = 100 } };
        MermaidException large = Assert.Throws<MermaidException>(() => MermaidDiagram.ToSvg("flowchart LR\nA --> B", layout: small));
        Assert.Equal((MermaidErrorKind.Limit, false, DiagnosticCode.DrawingTooLarge), (large.Kind, large.HasPosition, Assert.Single(large.Diagnostics).Code));
        Assert.Equal(large.Message, large.Diagnostics[0].Message);
        MermaidException none = Assert.Throws<MermaidException>(() => MermaidDiagram.ToSvg("nothing here"));
        Assert.Equal(MermaidErrorKind.UnsupportedDiagram, none.Kind);
        Assert.Equal((MermaidErrorKind.Internal, false), (new MermaidException().Kind, new MermaidException().HasPosition));
    }
}
