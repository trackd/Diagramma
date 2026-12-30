using System.Xml.Linq;
using Diagramma.Imaging;
using Diagramma.Layout;
using Diagramma.Mermaid;
using Diagramma.Rendering;

namespace Diagramma.Tests.Layout.Pixels.Drawing;

/// <summary>
/// Group frames cast the theme's shadow as Mermaid 13.0.0's do (gitneo frames probe): a flowchart subgraph, a state composite,
/// a class namespace, an ER subgraph and a block composite carry <c>var(--_ds)</c> at every depth in every theme that has a
/// shadow, beside their nodes'. Use case, C4, architecture and swimlane frames cast none, nor does any frame in the classic
/// family or under <c>dropShadow: none</c>. The counts are 13.0.0's shadowed elements, frames and nodes together.
/// </summary>
public sealed class FrameShadowTests {
    private const string Flowchart = "flowchart TD\n  subgraph outer [Outer]\n    subgraph inner [Inner]\n      A --> B\n    end\n    C\n  end\n  B --> D\n";
    private const string State = "stateDiagram-v2\n  state Outer {\n    state Inner {\n      a --> b\n    }\n    c\n  }\n  [*] --> Outer\n";
    private const string Class = "classDiagram\n  namespace Shapes {\n    class Circle\n    class Square\n  }\n  Circle <|-- Dot\n";
    private const string Entity = "erDiagram\n  subgraph Outer\n    subgraph Inner\n      CUSTOMER ||--o{ ORDER : places\n    end\n    ITEM\n  end\n";
    private const string Block = "block-beta\n  columns 2\n  block:outer\n    block:inner\n      a b\n    end\n    c\n  end\n  d\n";
    private const string Agentflow = "agentflow-beta TB\n  flow Outer[\"Outer\"]\n    flow Inner[\"Inner\"]\n      a --> b\n    end\n    c\n  end\n  b --> d\n";
    private const string UseCase = "usecase\nactor User\nsystemBoundary Shop\n  Login\nend\nUser --> Login\n";

    [Theory]
    [InlineData(Flowchart, 2, 4)]
    [InlineData(State, 2, 4)]
    [InlineData(Class, 1, 3)]
    [InlineData(Entity, 2, 3)]
    [InlineData(UseCase, 0, 0)]
    public void Mermaid13_GroupFramesCastTheThemesShadow(string source, int frames, int nodes) {
        Assert.Equal(frames + nodes, Shadowed("default", source));
        Assert.Equal(0, Shadowed("forest", source));
        Assert.Equal(0, Shadowed("default", source, "\n  themeVariables:\n    dropShadow: none"));
    }

    /// <summary>13.0.0 draws a block composite's frame twice, as ours does; each is shadowed, as each block is.</summary>
    [Fact]
    public void Mermaid13_BlockCompositesCastTheThemesShadow() {
        Assert.Equal(6, Shadowed("default", Block));
        Assert.Equal(6, Shadowed("neo", Block));
        Assert.Equal(0, Shadowed("forest", Block));
    }

    /// <summary>
    /// Every shadow follows the theme's dropShadow token: class and ER boxes, their frames, a class note and a mindmap's nodes cast it
    /// in redux and neo too (they did only in the redux-color slots), and agentflow's frames, drawn without a fill, cast their
    /// stroke's shadow in every theme with one (13.0.0's fill none with the filter). Counts are 13.0.0's.
    /// </summary>
    [Theory]
    [InlineData("redux", Class, 4)]
    [InlineData("neo", Class, 4)]
    [InlineData("redux", Entity, 5)]
    [InlineData("neo-dark", Entity, 5)]
    [InlineData("neo", "classDiagram\n  class Circle\n  note for Circle \"a note\"\n", 2)]
    [InlineData("dark", "mindmap\n  root((Root))\n    A\n      A1\n    B\n", 4)]
    [InlineData("dark", Agentflow, 6)]
    [InlineData("redux", Agentflow, 6)]
    [InlineData("neo", Agentflow, 6)]
    public void Mermaid13_EveryShadowFollowsTheThemesToken(string theme, string source, int shadowed) =>
        Assert.Equal(shadowed, Shadowed(theme, source));

    /// <summary>The frames' shadows are the theme's: neo's filter on a nested flowchart subgraph.</summary>
    [Fact]
    public void Mermaid13_NestedSubgraphsCastNeosShadow() {
        XElement[] frames = [.. Svg("neo", Flowchart).Descendants().Where(static e => e.Attribute("filter") is not null && (string?)e.Attribute("width") is not "152")];
        Assert.Equal(2, frames.Length);
        Assert.All(frames, static frame => Assert.Equal("drop-shadow(0 1px 2px rgb(0 0 0 / 0.25))", (string?)frame.Attribute("filter")));
    }

    private static int Shadowed(string theme, string source, string extra = "") =>
        Svg(theme, source, extra).Descendants().Count(static e => e.Attribute("filter") is not null);

    private static XElement Svg(string theme, string source, string extra = "") {
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange("---\nconfig:\n  theme: " + theme + extra + "\n---\n" + source,
            new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
        return XDocument.Parse(SvgEncoder.EncodeToString(scene, new RasterOptions())).Root!;
    }
}
