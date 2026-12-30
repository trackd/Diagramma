using System.Globalization;
using System.Xml.Linq;
using Diagramma.Imaging;
using Diagramma.Layout.Pixels;

namespace Diagramma.Tests.Layout.Pixels.Layered;

/// <summary>
/// The room of an arrowhead beside the outer track of a gap, as Mermaid 13.0.0 takes it (core/src/layout/layered/layered.ts
/// <c>markOuterHeads</c> and <c>trackAt</c>): the drawings' heights are 13.0.0's.
/// </summary>
public sealed class HeadRoomTests {
    [Theory]
    [InlineData("flowchart TD\na & b --> c & d", 150)]
    [InlineData("flowchart TD\na & b --- c & d", 147)]
    [InlineData("flowchart TD\na & b <--> c & d", 157)]
    [InlineData("classDiagram\nA --> C\nA --> D\nB --> C\nB --> D", 222)]
    [InlineData("classDiagram\nA <|-- C\nA <|-- D\nB <|-- C\nB <|-- D", 222)]
    [InlineData("classDiagram\nA -- C\nA -- D\nB -- C\nB -- D", 219)]
    [InlineData("stateDiagram-v2\nA --> C\nA --> D\nB --> C\nB --> D", 134)]
    [InlineData("erDiagram\nA ||--|| C : x\nA ||--|| D : y\nB ||--|| C : z\nB ||--|| D : w", 250)]
    // 250 in 13.0.0, whose circles hang beside the bends: a deliberate difference, the lines turn past them.
    [InlineData("erDiagram\nA ||--o{ C : x\nA ||--o{ D : y\nB ||--o{ C : z\nB ||--o{ D : w", 264)]
    public void AGapGrows_WhereAHeadStandsBesideItsOuterTrack(string source, int height) {
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
        string viewBox = (string)XDocument.Parse(SvgEncoder.EncodeToString(scene, new RasterOptions())).Root!.Attribute("viewBox")!;
        Assert.Equal(height, float.Parse(viewBox.Split(' ')[3], CultureInfo.InvariantCulture), 1f);
    }

    [Theory]
    [InlineData(0, 46, 18)]
    [InlineData(1, 53, 25)]
    [InlineData(2, 53, 18)]
    [InlineData(3, 60, 25)]
    public void ATightGap_KeepsItsTracksOffTheMarkedEnds(int marked, float room, float first) {
        Assert.Equal(room, OrthogonalRoutes.TrackRoom(2, marked, OrthogonalRoutes.HeadRoom), 3);
        Assert.Equal(first, OrthogonalRoutes.TrackAt(0, room, 2, 0, marked, OrthogonalRoutes.HeadRoom), 3);
        Assert.Equal(first + 10, OrthogonalRoutes.TrackAt(0, room, 2, 1, marked, OrthogonalRoutes.HeadRoom), 3);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void ATallGap_HasItsTracksAboutTheMiddle(int marked) {
        Assert.Equal(93, OrthogonalRoutes.TrackAt(0, 200, 2, 0, marked, OrthogonalRoutes.HeadRoom), 3);
        Assert.Equal(107, OrthogonalRoutes.TrackAt(0, 200, 2, 1, marked, OrthogonalRoutes.HeadRoom), 3);
    }
}
