using System.Buffers;
using System.Net;
using System.Text;
using static Diagramma.Rendering.Scenes.SceneComposer;
using static Diagramma.Layout.Cells.GraphLayout;
using static Diagramma.Rendering.Palette;
using static Diagramma.Mermaid.Parsing.Styles.StyleDirectives;
using static Diagramma.Mermaid.Parsing.Tokens.SyntaxReader;
using Canvas = Diagramma.Rendering.Cells.CellCanvas;

namespace Diagramma.Rendering;

internal static class Palette {
    // Not a constant span: unoptimized code allocates a field handle each time it makes one of integers.
    private static readonly int[] s_chartColors = [0x4c78a8, 0xf58518, 0xe45756, 0x72b7b2, 0x54a24b, 0xeeca3b, 0xb279a2, 0xff9da6, 0x9d755d, 0x79706e];
    internal static ReadOnlySpan<int> ChartColors => s_chartColors;
}
