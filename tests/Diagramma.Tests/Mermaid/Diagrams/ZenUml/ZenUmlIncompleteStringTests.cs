using System.Numerics;
using Diagramma.Mermaid.Diagrams.ZenUml;

namespace Diagramma.Tests.Mermaid.Diagrams.ZenUml;

public sealed class ZenUmlIncompleteStringTests {
    [Fact]
    public void IncompleteAlias_DoesNotReuseTheDifferentlyDecodedIdentityLabel() {
        const string source = "zenuml\n\"\\p\" as \"\\p";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source, ZenUmlParser.Instance);
        Assert.True(document.HasErrors);
        Assert.True(ZenUmlPixelLayout.Arrange(document, new PixelLayoutOptions { MaxLabelLength = 2 }, null, out PixelSceneBuilder? drawing, out Vector2 size));
        PixelScene scene = drawing.Build(size.X, size.Y);
        ScenePart node = Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Node);
        Assert.Equal("p", node.Id);
        Assert.Equal("\\p", node.Text);
        document = context.ParseReused(source, ZenUmlParser.Instance);
        Assert.False(ZenUmlPixelLayout.Arrange(document, new PixelLayoutOptions { MaxLabelLength = 1 }, null, out _, out _));
        Diagnostic diagnostic = Assert.Single(document.Diagnostics.ToArray(), diagnostic => diagnostic.Code == DiagnosticCode.TextTooLong);
        Assert.Equal(new SourceSpan(source.LastIndexOf('"') + 1, 2), diagnostic.Span);
    }

    [Theory]
    [InlineData("\\p")]
    [InlineData("A\"\"B")]
    [InlineData("\\n")]
    [InlineData("  日\\t  ")]
    [InlineData("A\\")]
    public void IncompleteName_PreservesLiteralValueAndOriginalDiagnostic(string raw) {
        string source = "zenuml\n\"" + raw + "\nEnd.x()";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source, ZenUmlParser.Instance);
        Diagnostic diagnostic = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal(DiagnosticCode.UnterminatedString, diagnostic.Code);
        Assert.Equal(new SourceSpan(7, raw.Length + 1), diagnostic.Span);
        bool found = false;
        foreach (ZenUmlParticipant participant in document.Descendants<ZenUmlParticipant>()) {
            if (participant.NameSpan.Start == 8) {
                found = true;
                Assert.Equal(new SourceSpan(8, raw.Length), participant.NameSpan);
                Assert.Equal(raw, participant.GetNameText());
                Assert.Equal(raw, participant.GetLabelText());
            }
        }

        Assert.True(found);
        document = context.ParseReused("zenuml\n\"\\p\"", ZenUmlParser.Instance);
        Assert.False(document.HasErrors);
        foreach (ZenUmlParticipant participant in document.Descendants<ZenUmlParticipant>())
            Assert.Equal("p", participant.GetNameText());
    }

    [Theory]
    [InlineData("\"\\p\"\n\"\\p", "p", "\\p", 2)]
    [InlineData("\"\\p\n\"\\p\"", "\\p", "p", 2)]
    [InlineData("\"\\\\p\"\n\"\\p", "\\p", "\\p", 1)]
    [InlineData("\"\\p\n\"\\\\p\"", "\\p", "\\p", 1)]
    public void CompletionState_PreservesDistinctAndEquivalentCanonicalIdentities(string body, string first, string last, int count) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("zenuml\n" + body, ZenUmlParser.Instance);
        Assert.True(document.HasErrors);
        int canonical = 0;
        int mentions = 0;
        var authoredNames = new HashSet<SourceSpan>();
        foreach (ZenUmlParticipant participant in document.Descendants<ZenUmlParticipant>()) {
            authoredNames.Add(participant.NameSpan);
            Assert.Equal(mentions++ == 0 ? first : last, participant.GetNameText());
            Assert.Equal(participant.GetNameText(), participant.Canonical.GetNameText());
            if (participant.IsCanonical)
                canonical++;
        }
        Assert.Equal(2, authoredNames.Count);
        Assert.Equal(count, canonical);
    }
}

[Collection(SerialAllocations.Name)]
public sealed class ZenUmlIncompleteStringAllocationTests {
    [Theory]
    [InlineData("\"\\p", "\\p")]
    [InlineData("\"A\"\"B", "A\"\"B")]
    [InlineData("\"\\p\"", "p")]
    public void ValueCounting_AllocatesNothingAndNormalizationOwnsOnlyItsResult(string body, string expected) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("zenuml\n" + body, ZenUmlParser.Instance);
        SourceSpan span = default;
        foreach (ZenUmlParticipant participant in document.Descendants<ZenUmlParticipant>())
            span = participant.NameSpan;
        int length = -1;
        Assert.Equal(0, Allocations.Measure(() => length = ZenUmlText.ValueLength(document, span), warmup: 256));
        Assert.Equal(expected.Length, length);
        string value = string.Empty;
        long baseline = Allocations.Measure(() => value = new string('x', expected.Length), warmup: 256);
        Assert.Equal(baseline, Allocations.Measure(() => value = ZenUmlText.Decode(document, span), warmup: 256));
        Assert.Equal(expected, value);
    }

    [Fact]
    public void IncompleteMethodFormatting_CountsLiteralTextAndOwnsOnlyTheRetainedInvocation() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("zenuml\nApi.\"\\Read", ZenUmlParser.Instance);
        SourceSpan method = default;
        foreach (ZenUmlStatement statement in document.Descendants<ZenUmlStatement>())
            method = statement.MethodSpan;
        long length = -1;
        Assert.Equal(0, Allocations.Measure(() => length = ZenUmlText.InvocationLength(document, method, default,
            ZenUmlStatementKind.Sync, ZenUmlText.ShouldDecodeValue(document, method)), warmup: 256));
        Assert.Equal(5, length);
        string value = string.Empty;
        long baseline = Allocations.Measure(() => value = new string('x', (int)length), warmup: 256);
        Assert.Equal(baseline, Allocations.Measure(() => value = ZenUmlText.Invocation(document, method, default, false, (int)length), warmup: 256));
        Assert.Equal("\\Read", value);
    }

    [Theory]
    [InlineData(10)]
    [InlineData(300)]
    public void MixedCompletionIdentityIndex_PreservesMeaningAcrossGrowthWithoutParserAllocations(int count) {
        var builder = new System.Text.StringBuilder("zenuml\n");
        for (int index = 0; index < count; index++) {
            builder.Append('"').Append('\\').Append("Item").Append(index).AppendLine("\"");
            builder.Append('"').Append('\\').Append("Item").Append(index).AppendLine();
            builder.Append('"').Append("\\\\Item").Append(index).AppendLine("\"");
        }
        string source = builder.ToString();
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source, ZenUmlParser.Instance);
        Assert.True(document.HasErrors);
        var names = new HashSet<string>(StringComparer.Ordinal);
        foreach (ZenUmlParticipant participant in document.Descendants<ZenUmlParticipant>()) {
            if (participant.IsCanonical)
                Assert.True(names.Add(participant.GetNameText()));
        }

        Assert.Equal(count * 2, names.Count);
        for (int index = 0; index < count; index++) {
            Assert.Contains("Item" + index, names);
            Assert.Contains("\\Item" + index, names);
        }
        Assert.Equal(0, Allocations.Measure(() => document = context.ParseReused(source, ZenUmlParser.Instance), warmup: 256));
    }
}
