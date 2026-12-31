using Diagramma.Tests.Mermaid.Limits;
using System.Numerics;
using Diagramma.Imaging;
using Diagramma.Mermaid;

namespace Diagramma.Tests.Mermaid.Parsing;

/// <summary>Mermaid 13's embedded diagrams (<c>mermaid id { … }</c>) in flowcharts and state diagrams.</summary>
public sealed class EmbeddedDiagramTests {
    private static List<EmbeddedDiagram> Blocks(MermaidDocument document) {
        var result = new List<EmbeddedDiagram>();
        foreach (EmbeddedDiagram block in document.Descendants<EmbeddedDiagram>())
            result.Add(block);
        return result;
    }

    private static string Text(string source, SourceSpan span) => source.Substring(span.Start, span.Length);

    [Theory]
    [InlineData("flowchart LR\n  a --> auth\n  mermaid auth[\"Auth\"] {\n    sequenceDiagram\n      A->>B: hi\n  }\n  auth --> b\n")]
    [InlineData("stateDiagram-v2\n  [*] --> auth\n  mermaid auth[\"Auth\"] {\n    sequenceDiagram\n      A->>B: hi\n  }\n  auth --> b\n")]
    public void Block_HasItsIdTitleAndInnerDocument(string source) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.False(document.HasErrors, string.Join("; ", document.Diagnostics.ToArray()));
        EmbeddedDiagram block = Assert.Single(Blocks(document));
        Assert.Equal("auth", block.Id.ToString());
        Assert.Equal("Auth", block.Title.ToString());
        Assert.False(block.IsFolded);
        Assert.StartsWith("sequenceDiagram", Text(source, block.BodySpan).TrimStart());
        MermaidDocument inner = Assert.IsType<MermaidDocument>(block.Document);
        Assert.Equal("A->>B: hi", Text(source, inner.ToOuterSource(new SourceSpan(inner.SourceText.IndexOf("A->>", StringComparison.Ordinal), 9))));
    }

    [Theory]
    [InlineData("flowchart LR\n  mermaid x {\n    sequenceDiagram\n      A->>B hi\n  }\n")]
    [InlineData("stateDiagram-v2\n  mermaid x {\n    sequenceDiagram\n      A->>B hi\n  }\n")]
    public void InnerError_IsReportedAtItsPlaceInTheOuterSource(string source) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Diagnostic error = Assert.Single(document.Diagnostics.ToArray(), static d => d.Severity == DiagnosticSeverity.Error);
        int line = source.IndexOf("A->>B hi", StringComparison.Ordinal);
        Assert.InRange(error.Span.Start, line, line + 8);
    }

    [Theory]
    [InlineData("flowchart LR\n  mermaid x {\n    flowchart\n      a --> b\n", DiagnosticCode.UnclosedEmbeddedDiagram)]
    [InlineData("stateDiagram-v2\n  mermaid x {\n    flowchart\n      a --> b\n", DiagnosticCode.UnclosedEmbeddedDiagram)]
    [InlineData("flowchart LR\n  mermaid x {\n    nonsense\n  }\n", DiagnosticCode.EmbeddedDiagramWithoutType)]
    [InlineData("flowchart LR\n  mermaid x {\n    flowchart\n  }\n  mermaid x {\n    flowchart\n  }\n", DiagnosticCode.DuplicateEmbeddedDiagram)]
    [InlineData("stateDiagram-v2\n  mermaid x {\n    flowchart\n  }\n  x : described\n", DiagnosticCode.DuplicateEmbeddedDiagram)]
    public void BadBlock_IsOneDiagnostic(string source, DiagnosticCode code) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Diagnostic error = Assert.Single(document.Diagnostics.ToArray(), static d => d.Severity == DiagnosticSeverity.Error);
        Assert.Equal(code, error.Code);
    }

    [Theory]
    [InlineData(4, false)]
    [InlineData(5, true)]
    public void Nesting_StopsAtMermaidsLimit(int depth, bool rejected) {
        string source = "flowchart LR\n";
        for (int i = 0; i < depth; i++)
            source += $"mermaid b{i} {{\nflowchart LR\n";
        source += "a\n" + string.Concat(Enumerable.Repeat("}\n", depth));
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.Equal(rejected, document.Diagnostics.ToArray().Any(static d => d.Code == DiagnosticCode.EmbeddedDiagramTooDeep));
    }

    [Theory]
    [InlineData("flowchart LR\n  s --> x\n  mermaid x[\"Title\"] {\n    flowchart LR\n      inner1 --> inner2\n  }\n")]
    [InlineData("stateDiagram-v2\n  [*] --> x\n  mermaid x[\"Title\"] {\n    flowchart LR\n      inner1 --> inner2\n  }\n")]
    public void InnerParts_AreHitAndPointIntoTheOuterSource(string source) {
        PixelScene scene = MermaidDiagram.Arrange(source);
        Assert.NotNull(scene);
        int part = Enumerable.Range(0, scene.Parts.Count).Single(i => scene.Parts[i].Id == "inner1");
        Assert.Equal("inner1", Text(source, scene.Parts[part].SourceSpan!.Value)[..6]);
        (Vector2 min, Vector2 max) = scene.PartBounds(part);
        Assert.Equal(part, scene.HitTest((min + max) / 2));
        int frame = Enumerable.Range(0, scene.Parts.Count).Single(i => scene.Parts[i].Id == "x");
        (Vector2 frameMin, Vector2 frameMax) = scene.PartBounds(frame);
        Assert.True(frameMin.X < min.X && frameMin.Y < min.Y && frameMax.X > max.X && frameMax.Y > max.Y);
    }

    [Theory]
    [InlineData("flowchart LR\n  mermaid x[\"Title\"] {\n    flowchart LR\n      inner1 --> inner2\n  }\n")]
    [InlineData("stateDiagram-v2\n  mermaid x[\"Title\"] {\n    flowchart LR\n      inner1 --> inner2\n  }\n")]
    public void Text_DrawsTheTitleOverTheInnerDiagram(string source) {
        string text = MermaidDiagram.ArrangeText(source).ToText();
        Assert.Contains("Title", text, StringComparison.Ordinal);
        Assert.True(text.IndexOf("Title", StringComparison.Ordinal) < text.IndexOf("inner1", StringComparison.Ordinal));
        Assert.Contains("inner2", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Text_DrawsEveryTypeInItsBlock() {
        // Every type has a text drawing now, venn the last of them: its table is drawn in the block, not its type's name.
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("flowchart LR\n  mermaid x[\"T\"] {\n    venn-beta\n      set A\n  }\n");
        TextScene scene = MermaidDiagram.ArrangeText(document);
        Assert.Contains("Region", scene.ToText(), StringComparison.Ordinal);
        Assert.DoesNotContain("[venn]", scene.ToText(), StringComparison.Ordinal);
        Assert.DoesNotContain(document.Diagnostics.ToArray(), static d => d.Code == DiagnosticCode.NotRendered);
    }

    [Fact]
    public void Folded_DrawsItsTitleAndType() {
        string text = MermaidDiagram.ArrangeText("flowchart LR\n  x@{ view: collapsed }\n  mermaid x[\"Cart\"] {\n    sequenceDiagram\n      A->>B: hi\n  }\n").ToText();
        Assert.Contains("Cart", text, StringComparison.Ordinal);
        Assert.Contains("sequence", text, StringComparison.Ordinal);
        Assert.DoesNotContain("A", text.Replace("Cart", "", StringComparison.Ordinal), StringComparison.Ordinal);
    }

    /// <summary>
    /// An embedded diagram's own <c>init</c> directive or front matter sets its diagram sections, before its header or after it, and
    /// nothing that belongs to its host: theme, look, font and security stay the host's, with one warning (mermaid-base block-pass.ts).
    /// </summary>
    [Theory]
    [InlineData("flowchart TB\nA --> B", "%%{init: {0}}%%\nflowchart LR\nx --> y\nx --> z")]
    [InlineData("flowchart TB\nA --> B", "flowchart LR\n%%{init: {0}}%%\nx --> y\nx --> z")]
    [InlineData("flowchart TB\nA --> B", "---\nconfig: {0}\n---\nflowchart LR\nx --> y\nx --> z")]
    [InlineData("stateDiagram-v2\nA --> B", "%%{init: {0}}%%\nflowchart LR\nx --> y\nx --> z")]
    public void OwnConfiguration_SetsDiagramSectionsOnly(string host, string inner) {
        const string sections = "\"flowchart\": {\"nodeSpacing\": 150}",
            hosts = "\"theme\": \"dark\", \"look\": \"handDrawn\", \"fontSize\": 40, \"securityLevel\": \"loose\", \"themeVariables\": {\"primaryColor\": \"#ff0000\"}";
        (string plain, _) = Draw("{}");
        (string own, bool ownWarns) = Draw("{" + sections + "}");
        (string more, bool moreWarns) = Draw("{" + sections + ", " + hosts + "}");
        Assert.NotEqual(plain, own);
        Assert.Equal(own, more);
        Assert.Equal((false, true), (ownWarns, moreWarns));

        (string Svg, bool Warns) Draw(string configuration) {
            using var context = new MermaidParserContext();
            MermaidDocument document = context.ParseReused(host + "\nmermaid B[\"In\"] {\n" + inner.Replace("{0}", configuration, StringComparison.Ordinal) + "\n}\n");
            PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
            bool warns = Blocks(document).Any(static block => block.Document!.Diagnostics.ToArray().Any(static diagnostic => diagnostic.Code == DiagnosticCode.EmbeddedConfigurationIgnored))
                || document.Diagnostics.ToArray().Any(static diagnostic => diagnostic.Code == DiagnosticCode.EmbeddedConfigurationIgnored);
            return (SvgEncoder.EncodeToString(scene, new RasterOptions()), warns);
        }
    }
}

/// <summary>Hostile sources with embedded diagrams: each parses and arranges before the deadline.</summary>
[Collection(HostileInput.Name)]
public sealed class EmbeddedDiagramHostileTests {
    private static string Repeat(string text, int length) => string.Concat(Enumerable.Repeat(text, (length / text.Length) + 1))[..length];

    public static TheoryData<string> Sources() => [
        // Blocks opened and never closed, each inside the one before.
        "flowchart LR\n" + Repeat("mermaid a {\nflowchart LR\n", 1_000_000),
        "stateDiagram-v2\n" + Repeat("mermaid a {\nstateDiagram-v2\n", 1_000_000),
        // Many small blocks, each with its own diagram to arrange.
        "flowchart LR\n" + string.Concat(Enumerable.Range(0, 3_000).Select(static i => $"mermaid b{i} {{\nflowchart LR\na --> b\n}}\n")),
        "stateDiagram-v2\n" + string.Concat(Enumerable.Range(0, 3_000).Select(static i => $"mermaid b{i} {{\nstateDiagram-v2\na --> b\n}}\n")),
        // Four levels deep at every block, the deepest one with many nodes.
        "flowchart LR\nmermaid a {\nflowchart LR\nmermaid b {\nflowchart LR\nmermaid c {\nflowchart LR\nmermaid d {\nflowchart LR\n" + Repeat("a-->b\n", 600_000) + "\n}\n}\n}\n}\n",
        // Lines that open blocks in the body, which only the body's own parse can tell apart.
        "flowchart LR\nmermaid a {\nflowchart LR\n" + Repeat("x {\n", 1_000_000),
        "flowchart LR\nmermaid a {\nflowchart LR\n" + Repeat("\"{\n", 1_000_000),
        // Configuration repeated in every block.
        "flowchart LR\n" + string.Concat(Enumerable.Range(0, 2_000).Select(static i => $"mermaid b{i} {{\n---\nconfig:\n  theme: dark\n  flowchart:\n    curve: linear\n---\nflowchart LR\na\n}}\n")),
        "---\nconfig:\n" + string.Concat(Enumerable.Range(0, 30_000).Select(static i => $"  k{i}: 1\n")) + "---\nflowchart LR\n" + string.Concat(Enumerable.Range(0, 200).Select(static i => $"mermaid b{i} {{\nflowchart LR\na\n}}\n")),
    ];

    [Theory]
    [MemberData(nameof(Sources))]
    public void ParsesAndArrangesBeforeTheDeadline(string source) {
        HostileInputTests.Within(() => {
            using var context = new MermaidParserContext();
            MermaidDocument document = context.ParseReused(source);
            OrNull.Arrange(document);
            OrNull.ArrangeText(document);
        });
    }
}
