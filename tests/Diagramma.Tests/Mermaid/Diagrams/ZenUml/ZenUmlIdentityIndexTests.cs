using System.Text;
using Diagramma.Mermaid.Diagrams.ZenUml;

namespace Diagramma.Tests.Mermaid.Diagrams.ZenUml;

public sealed class ZenUmlIdentityIndexTests {
    [Theory]
    [InlineData("", "")]
    [InlineData("Alpha", "\\Alpha")]
    [InlineData("A\"B", "A\"\"B")]
    [InlineData("Line\nBreak", "Line\\nBreak")]
    [InlineData("Line\rBreak", "Line\\rBreak")]
    [InlineData("A\tB", "A\\tB")]
    [InlineData("\\", "\\\\")]
    public void EquivalentEscapeSpellings_HaveEqualOrdinalHashes(string first, string second) {
        Assert.True(ZenUmlText.Equal(first, second));
        Assert.Equal(ZenUmlText.IdentityHash(first), ZenUmlText.IdentityHash(second));
    }

    [Theory]
    [InlineData(false, 32)]
    [InlineData(true, 32)]
    [InlineData(false, 512)]
    [InlineData(true, 512)]
    [InlineData(false, 1024)]
    [InlineData(true, 1024)]
    public void DecodedIdentityGrowth_PreservesCanonicalRowsAndReopenedSourceOwnership(bool escapedDeclarations, int count) {
        string source = Source(count, escapedDeclarations) + "\n@Database P0 as Updated #red 140\n\"\\P0\"->P" + (count - 1) + ": Again";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source, ZenUmlParser.Instance);
        Assert.False(document.HasErrors);
        int canonicalCount = 0, first = -1;
        foreach (ZenUmlParticipant participant in document.Descendants<ZenUmlParticipant>()) {
            if (!participant.IsCanonical)
                continue;
            canonicalCount++;
            if (participant.GetNameText() != "P0")
                continue;
            first = participant.Node.Index;
            Assert.Equal("Updated", participant.GetLabelText());
            Assert.Equal(ZenUmlParticipantKind.Database, participant.Kind);
            Assert.Equal(140, participant.Width);
            string original = escapedDeclarations ? "\\P0" : "P0";
            Assert.Equal(original, participant.Name.ToString());
            Assert.Equal(source.IndexOf(original, StringComparison.Ordinal), participant.NameSpan.Start);
            Assert.Equal(source.IndexOf("Updated", StringComparison.Ordinal), participant.LabelSpan.Start);
        }
        Assert.Equal(count + 1, canonicalCount);
        Assert.True(first > 0);
        int calls = 0;
        foreach (ZenUmlStatement statement in document.Descendants<ZenUmlStatement>()) {
            calls++;
            Assert.Equal(first, statement.From.Canonical.Node.Index);
            Assert.Equal("P" + (count - 1), statement.To.GetNameText());
            Assert.InRange(statement.Node.Span.Start, 0, source.Length);
            Assert.InRange(statement.Node.Span.End, statement.Node.Span.Start, source.Length);
        }
        Assert.Equal(2, calls);
        document = context.ParseReused("zenuml\nP0->Next: Read", ZenUmlParser.Instance);
        Assert.False(document.HasErrors);
        foreach (ZenUmlParticipant participant in document.Descendants<ZenUmlParticipant>()) {
            Assert.Equal(ZenUmlParticipantKind.Participant, participant.Kind);
            Assert.Null(participant.Width);
            Assert.True(participant.Name.SequenceEqual("P0") || participant.Name.SequenceEqual("Next"));
        }
    }

    [Fact]
    public void DecodedHashCollisions_DoNotMergeDistinctOriginalIdentities() {
        var names = new List<string>();
        for (int index = 0; names.Count < 48 && index < 200000; index++) {
            string name = "Id" + index;
            if ((ZenUmlText.IdentityHash(name) & 255) == 0)
                names.Add(name);
        }
        Assert.Equal(48, names.Count);
        var source = new StringBuilder("zenuml\n\"\\Z\"\n");
        foreach (string name in names)
            source.AppendLine(name);
        for (int index = names.Count - 1; index > 0; index--)
            source.Append(names[index]).Append("->").Append(names[0]).AppendLine(": Read");
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source.ToString(), ZenUmlParser.Instance);
        Assert.False(document.HasErrors);
        var actual = new HashSet<string>(StringComparer.Ordinal);
        foreach (ZenUmlParticipant participant in document.Descendants<ZenUmlParticipant>()) {
            if (participant.IsCanonical)
                Assert.True(actual.Add(participant.GetNameText()));
        }

        Assert.Equal(49, actual.Count);
        Assert.Contains("Z", actual);
        Assert.All(names, name => Assert.Contains(name, actual));
        int calls = 0;
        foreach (ZenUmlStatement statement in document.Descendants<ZenUmlStatement>()) {
            calls++;
            Assert.Equal(names[names.Count - calls], statement.From.GetNameText());
            Assert.Equal(names[0], statement.To.GetNameText());
        }
        Assert.Equal(names.Count - 1, calls);
    }

    [Fact]
    public void DecodedLookup_RemainsOrdinalWithoutUnicodeNormalization() {
        const string source = "zenuml\n\"\\Case\"\ncase\n\"\\é\"\n\"é\"\nCase->case: Compare\n\"é\"->\"é\": Compare";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source, ZenUmlParser.Instance);
        Assert.False(document.HasErrors);
        var names = new HashSet<string>(StringComparer.Ordinal);
        foreach (ZenUmlParticipant participant in document.Descendants<ZenUmlParticipant>()) {
            if (participant.IsCanonical)
                names.Add(participant.GetNameText());
        }

        Assert.Equal(4, names.Count);
        Assert.Equal(new[] { "Case", "case", "é", "é" }, names.Order(StringComparer.Ordinal));
    }

    [Fact]
    public void ParticipantLimit_WithDecodedIdentitiesRecoversForContextReuse() {
        string source = Source(4095, true) + "\nOverflow as Overflow\n";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source, ZenUmlParser.Instance);
        Assert.True(document.HasErrors);
        Diagnostic diagnostic = Assert.Single(document.Diagnostics.ToArray(), item => item.Code == DiagnosticCode.ZenUmlParticipantLimit);
        Assert.Equal("Overflow", document.Text(diagnostic.Span).ToString());
        Assert.False(context.ParseReused("zenuml\n\"\\A\"->B: Read", ZenUmlParser.Instance).HasErrors);
    }

    internal static string Source(int count, bool escaped) {
        var source = new StringBuilder("zenuml\nZ\n");
        for (int index = 0; index < count; index++) {
            if (escaped)
                source.Append('"').Append('\\');
            source.Append('P').Append(index);
            if (escaped)
                source.Append('"');
            source.Append('\n');
        }
        source.Append("\"\\P0\"->P").Append(count - 1).Append(": Read");
        return source.ToString();
    }
}

[Collection(SerialAllocations.Name)]
public sealed class ZenUmlIdentityIndexAllocationTests {
    [Theory]
    [InlineData(false, 256)]
    [InlineData(true, 256)]
    [InlineData(false, 1024)]
    [InlineData(true, 1024)]
    public void WarmedDecodedIdentityIndexReuse_AllocatesNoTokensOrDecodedStrings(bool escapedDeclarations, int count) {
        string source = ZenUmlIdentityIndexTests.Source(count, escapedDeclarations);
        using var context = new MermaidParserContext();
        int identities = 0;
        void Parse() {
            MermaidDocument document = context.ParseReused(source, ZenUmlParser.Instance);
            if (document.HasErrors)
                throw new InvalidOperationException("The identity source must parse.");
            foreach (ZenUmlParticipant participant in document.Descendants<ZenUmlParticipant>()) {
                if (participant.IsCanonical)
                    identities++;
            }
        }
        Assert.Equal(0, Allocations.Measure(Parse, warmup: 256));
        Assert.True(identities > 0);
    }

    [Fact]
    public void WarmedDecodedIdentityIndex_AfterFullCollectionRetainsReusableStorage() {
        string source = ZenUmlIdentityIndexTests.Source(1024, true);
        using var context = new MermaidParserContext();
        void Parse() {
            if (context.ParseReused(source, ZenUmlParser.Instance).HasErrors)
                throw new InvalidOperationException("The identity source must parse.");
        }
        Assert.Equal(0, Allocations.Measure(Parse, warmup: 256));
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
        Assert.Equal(0, Allocations.Measure(Parse, warmup: 0));
    }
}
