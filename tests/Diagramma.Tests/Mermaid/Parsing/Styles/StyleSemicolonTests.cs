namespace Diagramma.Tests.Mermaid.Parsing.Styles;

/// <summary>The line's last <c>;</c> after <c>style…:#…</c> or <c>classDef…:#…</c> is dropped before any type reads an entity.</summary>
public sealed class StyleSemicolonTests {
    [Theory]
    [InlineData("sequenceDiagram\nA->>B: style A fill:#f00;")]
    [InlineData("sequenceDiagram\nA->>B: classDef a fill:#f00;")]
    [InlineData("sequenceDiagram\nA->>B: agentflow\nA->>B: style A fill:#f00;")]
    [InlineData("sequenceDiagram\nA->>B: eventmodeling style A fill:#f00;")]
    [InlineData("timeline\nagentflow\n2002 : style A fill:#f00;")]
    [InlineData("kanban\n  a[style A fill:#f00;]")]
    public void DroppedSemicolon_LeavesNoEntity(string source) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.DoesNotContain("#f00;", document.SourceText.ToString());
        Assert.Equal(source, document.Source);
        Assert.Equal(source.Length, document.SourceText.Length);
    }

    /// <summary>Agentflow and event modeling make their own view of the source.</summary>
    [Theory]
    [InlineData("agentflow\nstyle A fill:#f00;")]
    [InlineData("%% note\n---\ntitle: x\n---\n  eventmodeling\nstyle A fill:#f00;")]
    public void TypesWithTheirOwnView_KeepTheSemicolon(string source) {
        using var context = new MermaidParserContext();
        Assert.Contains("#f00;", context.ParseReused(source).SourceText.ToString());
    }
}
