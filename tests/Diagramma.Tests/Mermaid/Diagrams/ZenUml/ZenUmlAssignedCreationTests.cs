using System.Text;
using Diagramma.Mermaid.Diagrams.ZenUml;

namespace Diagramma.Tests.Mermaid.Diagrams.ZenUml;

[Collection(SerialAllocations.Name)]
public sealed class ZenUmlAssignedCreationTests {
    [Fact]
    public void AliasMatchingTheType_DoesNotReuseTheQualifiedIdentityAsItsLabel() {
        using var parser = new MermaidParserContext();
        MermaidDocument document = parser.ParseReused("zenuml\nfirst = new Api()\n\"first:Api\" as Api", ZenUmlParser.Instance);
        Assert.False(document.HasErrors);
        PixelScene? scene = OrNull.Arrange(document);
        Assert.NotNull(scene);
        Assert.Contains(scene!.Parts, part => part.Text == "Api");
        Assert.DoesNotContain(scene.Parts, part => part.Text == "first:Api");
    }

    [Fact]
    public void ConstrainedStack_ReportsNestingAndRecoversFollowingCalls() {
        string source = "zenuml\n" + string.Concat(Enumerable.Repeat("Api.run(){", 258))
            + "Store.read()" + new string('}', 258) + "\nEnd.read()";
        Exception? failure = null;
        bool nesting = false, recovered = false;
        var thread = new Thread(() => {
            try {
                using var parser = new MermaidParserContext();
                MermaidDocument document = parser.ParseReused(source, ZenUmlParser.Instance);
                foreach (Diagnostic diagnostic in document.Diagnostics)
                    nesting |= diagnostic.Code == DiagnosticCode.ZenUmlNestingLimit;
                foreach (ZenUmlStatement statement in document.Descendants<ZenUmlStatement>())
                    recovered |= statement.To.GetNameText() == "End";
            }
            catch (Exception exception) {
                failure = exception;
            }
        }, 512 * 1024);
        thread.Start();
        Assert.True(thread.Join(TimeSpan.FromSeconds(10)));
        Assert.Null(failure);
        Assert.True(nesting);
        Assert.True(recovered);
    }

    [Fact]
    public void AssignedCreations_KeepDistinctInstancesAndOriginalSourceComponents() {
        const string source = "zenuml\nfirst = new Api(){read()}\nsecond = new Api(){write()}\n\"first:Api\".done()";
        using var parser = new MermaidParserContext();
        MermaidDocument document = parser.ParseReused(source, ZenUmlParser.Instance);
        Assert.False(document.HasErrors);
        var identities = new List<string>();
        foreach (ZenUmlParticipant participant in document.Descendants<ZenUmlParticipant>()) {
            if (!participant.IsCanonical)
                continue;
            identities.Add(participant.GetNameText());
            Assert.Equal("Api", document.Text(participant.NameSpan).ToString());
            Assert.Equal(participant.GetNameText().Split(':')[0], document.Text(participant.InstanceSpan).ToString());
            Assert.Contains("= new Api", participant.Node.Text.ToString(), StringComparison.Ordinal);
        }
        Assert.Equal(new[] { "first:Api", "second:Api" }, identities);
        foreach (ZenUmlStatement statement in document.Descendants<ZenUmlStatement>()) {
            if (statement.GetMethodText() is "read" or "write")
                Assert.Equal(statement.From.GetNameText(), statement.To.GetNameText());
            if (statement.GetMethodText() == "done")
                Assert.Equal("first:Api", statement.To.GetNameText());
        }
        Assert.NotNull(MermaidDiagram.Arrange(document));
        Assert.True(document.SourceText.SequenceEqual(source));
    }

    [Theory]
    [InlineData("first = new Api()", 9)]
    [InlineData("first = new [r] Api()", 13)]
    public void HeaderBudget_CountsTheInstanceAndPrefix(string body, int length) {
        using var parser = new MermaidParserContext();
        string source = "zenuml\n" + body;
        MermaidDocument document = parser.ParseReused(source, ZenUmlParser.Instance);
        Assert.False(document.HasErrors);
        // The constructor caption also contains the qualified identity.
        Assert.NotNull(MermaidDiagram.Arrange(document, new PixelLayoutOptions { MaxLabelLength = length + 6 }));
        document = parser.ParseReused(source, ZenUmlParser.Instance);
        Assert.Null(OrNull.Arrange(document, new PixelLayoutOptions { MaxLabelLength = length - 1 }));
        Diagnostic diagnostic = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal(DiagnosticCode.TextTooLong, diagnostic.Code);
        Assert.Equal("Api", document.Text(diagnostic.Span).ToString());
    }

    [Fact]
    public void CompositeIdentityGrowth_ParsesWithoutAllocationsAfterWarmup() {
        var source = new StringBuilder("zenuml\n");
        for (int index = 0; index < 64; index++)
            source.Append('P').Append(index).Append(" = new Api()\n");
        for (int index = 0; index < 64; index++)
            source.Append('"').Append('P').Append(index).Append(":Api\".read()\n");
        string text = source.ToString();
        using var parser = new MermaidParserContext();
        void Parse() {
            if (parser.ParseReused(text, ZenUmlParser.Instance).HasErrors)
                throw new InvalidOperationException("Instance identity parsing failed.");
        }
        Parse();
        int count = 0;
        foreach (ZenUmlParticipant participant in parser.ParseReused(text, ZenUmlParser.Instance).Descendants<ZenUmlParticipant>()) {
            if (participant.IsCanonical)
                count++;
        }

        Assert.Equal(64, count);
        Assert.Equal(0, Allocations.Measure(Parse, warmup: 256));
    }

    [Fact]
    public void IdentityNormalization_AllocatesOnlyItsResult() {
        using var parser = new MermaidParserContext();
        MermaidDocument document = parser.ParseReused("zenuml\n\"fi\\rst\" = new \"A\\pi\"()", ZenUmlParser.Instance);
        Assert.False(document.HasErrors);
        foreach (ZenUmlParticipant participant in document.Descendants<ZenUmlParticipant>()) {
            string value = string.Empty;
            long baseline = Allocations.Measure(() => value = new string('x', 9), warmup: 256);
            long actual = Allocations.Measure(() => value = participant.GetNameText(), warmup: 256);
            Assert.Equal(baseline, actual);
            Assert.Equal("fi\rst:Api", value);
        }
    }
}
