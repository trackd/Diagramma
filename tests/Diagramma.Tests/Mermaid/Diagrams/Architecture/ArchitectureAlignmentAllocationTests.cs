using System.Text;

namespace Diagramma.Tests.Mermaid.Diagrams.Architecture;

public sealed class ArchitectureAlignmentAllocationTests {
    [Theory]
    [InlineData("align row a b", 0, "")]
    [InlineData("align row a b\nalign column a b", 0, "")]
    [InlineData("align row a a", 1, "a")]
    [InlineData("align row a missing", 1, "missing")]
    [InlineData("align row a g", 1, "g")]
    public void WarmedValidation_ReusesStorageAndPreservesDiagnosticRanges(string alignment, int errors, string member) {
        string source = "architecture-beta\ngroup g\nservice a in g\nservice b in g\n" + alignment + "\nservice recovered";
        using var context = new MermaidParserContext();
        for (int i = 0; i < 5; i++)
            context.ParseReused(source);
        long allocated = Allocations.Measure(() => context.ParseReused(source));
        MermaidDocument document = context.ParseReused(source);
        Assert.Equal(0, allocated);
        Diagnostic[] diagnostics = document.Diagnostics.ToArray();
        Assert.Equal(errors, diagnostics.Length);
        foreach (Diagnostic diagnostic in diagnostics) {
            Assert.Equal(DiagnosticCode.InvalidIdentifier, diagnostic.Code);
            // Mermaid reports the member that is not a service or junction, or that repeats.
            Assert.Equal(member, document.Text(diagnostic.Span).ToString());
            Assert.Equal(source.LastIndexOf(alignment, StringComparison.Ordinal) + alignment.LastIndexOf(member, StringComparison.Ordinal), diagnostic.Span.Start);
        }
        int recovered = 0;
        foreach (ArchitectureService service in document.Descendants<ArchitectureService>()) {
            if (service.Id.SequenceEqual("recovered"))
                recovered++;
        }
        Assert.Equal(1, recovered);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void LargeAlignment_UsesPooledMembershipStorageWithoutRetainingDuplicateBits(bool duplicate) {
        var source = new StringBuilder("architecture-beta\n");
        for (int i = 0; i < 1100; i++)
            source.Append("service n").Append(i).Append('\n');
        source.Append("align row");
        for (int i = 0; i < 1100; i++)
            source.Append(" n").Append(i);
        if (duplicate)
            source.Append(" n1099");
        source.Append("\nalign column n0 n1099");
        string text = source.ToString();
        using var context = new MermaidParserContext();
        for (int i = 0; i < 5; i++)
            context.ParseReused(text);
        long allocated = Allocations.Measure(() => context.ParseReused(text));
        MermaidDocument document = context.ParseReused(text);
        Assert.Equal(0, allocated);
        Assert.Equal(duplicate ? 1 : 0, document.Diagnostics.Length);
        foreach (Diagnostic diagnostic in document.Diagnostics) {
            Assert.Equal(DiagnosticCode.InvalidIdentifier, diagnostic.Code);
            Assert.Equal("n1099", document.Text(diagnostic.Span).ToString());
            Assert.Equal(text.IndexOf("\nalign column", StringComparison.Ordinal) - 5, diagnostic.Span.Start); // the repeat
        }
    }
}
