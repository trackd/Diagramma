using Diagramma.Layout;
using Diagramma.Mermaid;
using Diagramma.Rendering;

namespace Diagramma.Tests.Mermaid.Diagrams.Radar;

/// <summary>
/// The cell drawing is Mermaid 13's table (diagram-radar's ascii.ts): a row per axis, a column per curve, each value as written with a bar of its share of the range, ten cells at the maximum and a dot for a share too small for a cell.
/// </summary>
public sealed class RadarTableTests {
    private const string Source = "radar-beta\ntitle Grades\naxis m[\"Math\"], s[\"Science\"], e[\"English\"]\ncurve a[\"Alice\"]{85, 90, 0.5}\ncurve b[\"Bob\"]{70, 0, 100}\nmax 100";

    [Theory]
    [InlineData(CellCharset.Unicode, "Grades\nAxis     Alice           Bob\nMath     85  █████████   70  ███████\nScience  90  █████████   0\nEnglish  0.5 .           100 ██████████")]
    [InlineData(CellCharset.Ascii, "Grades\nAxis     Alice           Bob\nMath     85  #########   70  #######\nScience  90  #########   0\nEnglish  0.5 .           100 ##########")]
    public void Drawing_IsPinned(CellCharset charset, string expected) =>
        Assert.Equal(expected, MermaidDiagram.ArrangeText(Source, new TextLayoutOptions { Width = 160 }).ToText(charset));
}
