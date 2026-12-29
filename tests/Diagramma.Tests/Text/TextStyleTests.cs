using System.Numerics;
using System.Runtime.CompilerServices;
using Diagramma.Imaging;

namespace Diagramma.Tests.Text;

public sealed class TextStyleTests {
    [Fact]
    public void Default_IsTheTerminalsOwnColors() {
        TextStyle style = default;
        Assert.Equal(TextStyle.Plain, style);
        Assert.Equal(new TextStyle(), style);
        Assert.True(style.Foreground.IsDefault && style.Background.IsDefault);
        Assert.Equal(TextColor.Black, style.WithForeground(TextColor.Black).Foreground);
        Assert.NotEqual(style, new TextStyle(TextColor.Black, TextColor.Black));
    }

    [Fact]
    public void Colors_HaveNoOpacityInACell() {
        TextColor half = TextColor.FromInk(new RgbaColor(0x123456, 128));
        Assert.Equal(new TextStyle(TextColor.FromRgb(0x123456), TextColor.FromRgb(0x123456)), new TextStyle(half, half));
    }

    /// <summary>A row of a drawing holds one style a cell.</summary>
    [Fact]
    public void Size_IsThreeWords() => Assert.Equal(16 + IntPtr.Size, Unsafe.SizeOf<TextStyle>());

    [Fact]
    public void HostFace_IsAskedForItsItalics() {
        const string source = "flowchart LR\nA[\"`plain *slanted*`\"]";
        var face = new WideItalics();
        Assert.NotEmpty(new ImageRenderer().RenderPng(MermaidDiagram.Arrange(source, new PixelLayoutOptions { Font = new LabelFont { Face = face } })));
        Assert.Equal(7 * 14 * 2, face.Widths["slanted"]);
    }

    private sealed class WideItalics : ILabelFontFace {
        public string Family => "Test";
        public float Measure(ReadOnlySpan<char> text, float size, LabelDecoration decoration) =>
            text.Length * size * ((decoration & LabelDecoration.Italic) != 0 ? 2 : 1);
        public Dictionary<string, float> Widths { get; } = [];
        public LabelInkBounds GetInkBounds(in GeometryLabel label) {
            Widths[label.Value] = label.Width;
            return new(new Vector2(label.Left, label.Y), new Vector2(label.Left, label.Y));
        }
        public void Rasterize(in GeometryLabel label, Span<byte> coverage, int width, int height) { }
    }
}
