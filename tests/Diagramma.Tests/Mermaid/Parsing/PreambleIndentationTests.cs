namespace Diagramma.Tests.Mermaid.Parsing;

public sealed class PreambleIndentationTests {
    [Theory]
    [InlineData(0, "\n")]
    [InlineData(2, "\n")]
    [InlineData(4, "\n")]
    [InlineData(2, "\r\n")]
    [InlineData(2, "\r")]
    public void IndentedRoot_PreservesEntriesAndOriginalSpans(int columns, string newline) {
        string indent = new(' ', columns);
        string source = "---" + newline + "# leading comment" + newline +
            indent + "title: Duck model" + newline +
            indent + "config:" + newline +
            indent + "  class:" + newline +
            indent + "    hideEmptyMembersBox: true" + newline +
            "# unindented comment" + newline +
            indent + "custom: 'kept # literal'" + newline +
            "---" + newline + "classDiagram\nclass Duck";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.False(document.HasErrors);
        Assert.True(document.TryGetFrontMatter(out FrontMatter matter));
        Assert.Equal("Duck model", matter.Title.ToString());
        Assert.True(matter.TryGetEntry("config", out FrontMatterEntry config));
        Assert.True(config.IsBlock);
        Assert.Equal(source.IndexOf("config:", StringComparison.Ordinal), config.KeySpan.Start);
        Assert.Contains(indent + "  class:", config.Value.ToString());
        Assert.Contains(indent + "    hideEmptyMembersBox: true", config.Value.ToString());
        Assert.True(matter.TryGetEntry("custom", out FrontMatterEntry custom));
        Assert.Equal("kept # literal", custom.Value.ToString());
        Assert.Equal("'kept # literal'", document.Text(custom.RawValueSpan).ToString());
        Assert.Equal(source.IndexOf("custom:", StringComparison.Ordinal), custom.KeySpan.Start);
        if (newline != "\r")
            Assert.True(ThemeReader.GraphMetrics(document).HideEmpty);
        for (int i = 0; i < 4; i++)
            Assert.False(context.ParseReused(source).HasErrors);
        long allocated = Allocations.Measure(() => context.ParseReused(source));
        MermaidDocument reused = context.ParseReused(source);
        Assert.False(reused.HasErrors);
        Assert.Equal(0, allocated);
    }

    /// <summary>Mermaid 13 closes front matter on a `---` at the indent of the opening one only.</summary>
    [Theory]
    [InlineData("---\ntitle: x\n---\n", "x")]
    [InlineData("--- \t\ntitle: x\n---\t \n", "x")]
    [InlineData("---\r\ntitle: x\r\n--- \r\n", "x")]
    [InlineData("  ---\n  title: x\n  ---\n", "x")]
    [InlineData("\t---\n\ttitle: x\n\t---\n", "x")]
    [InlineData("\ufeff---\ntitle: x\n---\n", "x")]
    [InlineData("---\n---\ntitle: x\n---\n", "x")]
    [InlineData("%% note\n%%{wrap}%%\n\n---\ntitle: x\n---\n", "x")]
    [InlineData("---\nconfig: |\n  a\n  ---\n  b\ntitle: x\n---\n", "x")]
    public void Fences_CloseAtTheOpeningIndent(string front, string title) {
        using var context = new MermaidParserContext();
        foreach (string body in (string[])["flowchart TD\nA", "sequenceDiagram\nA->>B: hi", "pie\n\"A\": 1", "er%%{wrap}%%Diagram\nA"]) {
            MermaidDocument document = context.ParseReused(front + body);
            Assert.Empty(document.Diagnostics.ToArray());
            Assert.True(document.TryGetFrontMatter(out FrontMatter matter));
            Assert.Equal(title, matter.Title.ToString());
        }
    }

    [Theory]
    [InlineData("---\ntitle: x\n  ---\n")]
    [InlineData("---\ntitle: x\n\t---\n")]
    [InlineData("---\r\ntitle: x\r\n  ---\r\n")]
    [InlineData("  ---\n  title: x\n\t---\n")]
    [InlineData("  ---\n  title: x\n    ---\n")]
    public void FenceAtAnotherIndent_LeavesTheFrontMatterOpen(string front) {
        using var context = new MermaidParserContext();
        foreach (string body in (string[])["flowchart TD\nA", "journey\nt: 3: Me", "json\n{\"a\":1}"])
            Assert.Contains(context.ParseReused(front + body).Diagnostics.ToArray(), static d => d.Code == DiagnosticCode.UnclosedFrontMatter && d.Severity == DiagnosticSeverity.Error);
    }

    [Theory]
    [InlineData("  ---\n  title: x\n---\n")]
    [InlineData("\t---\r\n\ttitle: x\r\n--- \r\n")]
    [InlineData("  ---\n  config: [\n---\n")]
    public void UnindentedFenceAfterAnIndentedOne_SkipsTheFrontMatterWithAWarning(string front) {
        using var context = new MermaidParserContext();
        foreach (string body in (string[])["flowchart TD\nA", "mindmap\n  a", "stateDiagram-v2\nA"]) {
            MermaidDocument document = context.ParseReused(front + body);
            Diagnostic warning = Assert.Single(document.Diagnostics.ToArray());
            Assert.Equal((DiagnosticSeverity.Warning, DiagnosticCode.InvalidFrontMatter, "---"), (warning.Severity, warning.Code, document.Text(warning.Span).ToString()));
            Assert.False(document.TryGetFrontMatter(out _));
        }
    }

    [Theory]
    [InlineData(" root: bad", "root: bad")]
    [InlineData("  title: repeated", "title: repeated")]
    public void InvalidSibling_DiagnosesItsOwnRangeAndKeepsFollowingRoot(string invalid, string expected) {
        string source = "---\n  title: Duck model\n" + invalid + "\n  custom: kept\n---\nclassDiagram\nclass Duck";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Diagnostic diagnostic = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal(DiagnosticCode.InvalidFrontMatter, diagnostic.Code);
        Assert.Equal(expected, document.Text(diagnostic.Span).ToString());
        Assert.True(document.TryGetFrontMatter(out FrontMatter matter));
        Assert.True(matter.TryGetEntry("custom", out FrontMatterEntry custom));
        Assert.Equal("kept", custom.Value.ToString());
    }

    [Theory]
    [InlineData("\t")]
    [InlineData("\u00a0")]
    public void NonSpaceRootIndent_IsDiagnosedAtItsOriginalRange(string indent) {
        string source = "---\n" + indent + "title: Invalid indent\n---\nclassDiagram\nclass Duck";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Diagnostic diagnostic = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal(DiagnosticCode.InvalidFrontMatter, diagnostic.Code);
        Assert.Equal(indent, document.Text(diagnostic.Span).ToString());
    }
}
