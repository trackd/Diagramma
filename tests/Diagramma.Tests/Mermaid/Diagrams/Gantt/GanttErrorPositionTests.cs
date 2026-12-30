using static Diagramma.Tests.Mermaid.Diagnostics.MarkedErrorPosition;

namespace Diagramma.Tests.Mermaid.Diagrams.Gantt;

/// <summary>
/// The first error of a rejected gantt sits where Mermaid 13 reports it (diagram-gantt parser). <c>^</c> marks the expected
/// start and is removed from the source.
/// </summary>
public sealed class GanttErrorPositionTests {
    // A click with no action, an `href` with no quote among them, is reported at its `click`; an unclosed link at its `href`.
    [Theory]
    [InlineData("gantt\ndateFormat YYYY-MM-DD\n^click me :1d")]
    [InlineData("gantt\ndateFormat YYYY-MM-DD\na :a1, 1d\n^click a1 href u")]
    [InlineData("gantt\ndateFormat YYYY-MM-DD\na :a1, 1d\n^click a1 href")]
    [InlineData("gantt\ndateFormat YYYY-MM-DD\na :a1, 1d\n^click a1 hreff \"u\"")]
    [InlineData("gantt\ndateFormat YYYY-MM-DD\na :a1, 1d\nclick a1 ^href \"u")]
    public void Click_WithoutAnAction_IsReportedAtClick(string marked) => AssertFirstError(marked, DiagnosticCode.InvalidClick);
}
