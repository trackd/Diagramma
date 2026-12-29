using Diagramma.Mermaid;

namespace Diagramma.Tests.Mermaid.Diagrams.ZenUml;

/// <summary>Mermaid 13.0.0's sizes of ZenUML text (diagram-zenuml/src/theme/table.ts): names in the theme's size, messages one more, numbers 12.</summary>
internal static class ZenUmlFonts {
    /// <summary>Names, titles, comments, conditions, references and dividers.</summary>
    public static float Name(bool modern, float host = 16) => modern ? host * 14 / 16 : host;
    public static float Message(bool modern, float host = 16) => Name(modern, host) + (host / 16);
    public static float Number(float host = 16) => host * 12 / 16;

    /// <summary>Checks that every label has one of the sizes of its diagram, so none was shrunk to fit.</summary>
    public static void AreWhole(IEnumerable<GeometryLabel> labels, bool modern, float host = 16) =>
        Assert.All(labels, label => Assert.Contains(label.FontSize, new[] { Name(modern, host), Message(modern, host), Number(host) }));
}
