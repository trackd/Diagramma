using Diagramma.Layout;
using Diagramma.Mermaid;

namespace Diagramma.Tests.Mermaid;

/// <summary>What a width in pixels that is not allowed is told.</summary>
public sealed class PictureWidthTests {
    private const string Source = "flowchart LR\nA --> B";

    public static TheoryData<string> Calls => ["ToSvg", "ToPng", "ToTerminal", "Builder", "Comparison"];

    [Theory]
    [MemberData(nameof(Calls))]
    public void AWidthThatIsNotAllowed_IsNamed(string call) {
        foreach (float width in (float[])[0, -1, float.NaN, float.PositiveInfinity]) {
            ArgumentOutOfRangeException error = Assert.Throws<ArgumentOutOfRangeException>(() => {
                _ = call switch {
                    "ToSvg" => MermaidDiagram.ToSvg(Source, width: width),
                    "ToPng" => MermaidDiagram.ToPng(Source, width: width),
                    "ToTerminal" => MermaidDiagram.ToTerminal(Source, width: width),
                    "Builder" => MermaidDiagram.Flowchart().Node("A").ToSvg(width: width),
                    _ => (object)MermaidDiagram.Compare(Source, Source + "\nB --> C").ToSvg(width: width),
                };
            });
            Assert.Equal("width", error.ParamName);
            Assert.StartsWith("The width is a positive number of pixels.", error.Message, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void AWidthOfTheOptions_IsNamedAsTheirs() {
        ArgumentOutOfRangeException error = Assert.Throws<ArgumentOutOfRangeException>(static () => MermaidDiagram.Arrange(Source, new PixelLayoutOptions { Width = 0 }));
        Assert.Equal("Width", error.ParamName);
        Assert.StartsWith("The width is a positive number of pixels.", error.Message, StringComparison.Ordinal);
    }
}
