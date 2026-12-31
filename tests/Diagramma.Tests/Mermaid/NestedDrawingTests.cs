using System.Numerics;
using Diagramma.Layout;
using Diagramma.Mermaid;
using Diagramma.Rendering.Geometry;
using Diagramma.Text;

namespace Diagramma.Tests.Mermaid;

/// <summary>A font, an icon or an image of the host may draw a diagram while another one is laid out on the same thread.</summary>
public sealed class NestedDrawingTests {
    private const string Outer = "flowchart LR\nA[Start] --> B{Done?}\nB -->|yes| C[End]\nB -->|no| A";

    public static TheoryData<string> Inner => ["pie", "flowchart", "text", "builder", "builder text", "comparison"];

    [Theory]
    [MemberData(nameof(Inner))]
    public void DrawingWithinADrawing_LeavesTheOuterOneAsItIs(string inner) {
        Action nest = inner switch {
            "pie" => static () => MermaidDiagram.ToSvg("pie\n\"a\": 1\n\"b\": 2"),
            "flowchart" => static () => MermaidDiagram.ToSvg("flowchart TD\nX --> Y\nY --> Z"),
            "text" => static () => MermaidDiagram.ToText("flowchart TD\nX --> Y\nY --> Z"),
            "builder" => static () => MermaidDiagram.Flowchart().Raw("X --> Y\nY --> Z").ToSvg(),
            "builder text" => static () => MermaidDiagram.Sequence().Raw("A->>B: x").ToText(),
            _ => static () => MermaidDiagram.Compare("flowchart LR\nX --> Y", "flowchart LR\nX --> Z").ToSvg(),
        };
        PixelLayoutOptions quiet = new() { FontResolver = new Fonts(static () => { }) };
        int calls = 0;
        PixelLayoutOptions nested = new() { FontResolver = new Fonts(() => { calls++; nest(); }) };
        const string styled = "---\nconfig:\n  fontFamily: Mine\n---\n" + Outer;
        Assert.Equal(MermaidDiagram.ToSvg(styled, layout: quiet), MermaidDiagram.ToSvg(styled, layout: nested));
        Assert.True(calls > 0);
        calls = 0;
        Assert.Equal(Built().ToSvg(layout: quiet), Built().ToSvg(layout: nested));
        Assert.True(calls > 0);

        static MermaidBuilder Built() => MermaidDiagram.Flowchart(settings: new MermaidSettings { FontFamily = "Mine" }).Raw(Outer["flowchart LR\n".Length..]);
    }

    private sealed class Fonts(Action nest) : ILabelFontResolver {
        public ILabelFontFace? Resolve(string family, LabelFontKind kind) => new Face(nest);
    }

    private sealed class Face(Action nest) : ILabelFontFace {
        public string Family => "Mine";

        public float Measure(ReadOnlySpan<char> text, float size, LabelDecoration decoration) {
            nest();
            return text.Length * size * 0.6f;
        }

        public LabelInkBounds GetInkBounds(in GeometryLabel label) => new(Vector2.Zero, new Vector2(10, label.FontSize));

        public void Rasterize(in GeometryLabel label, Span<byte> coverage, int width, int height) { }
    }
}
