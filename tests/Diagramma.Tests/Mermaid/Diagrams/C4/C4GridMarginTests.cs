using System.Numerics;
using Diagramma.Imaging;

namespace Diagramma.Tests.Mermaid.Diagrams.C4;

public sealed class C4GridMarginTests {
    private const string Body = "C4Container\nPerson(customer,\"Customer\")\nSystem_Ext(email,\"Email\")\nSystem_Boundary(bank,\"Bank\") {\nContainer(web,\"Web\",\"Browser\")\nContainer(api,\"API\",\".NET\")\nContainer_Boundary(data,\"Data\") {\nContainerDb(db,\"Database\",\"SQL\")\nContainerQueue(queue,\"Queue\",\"AMQP\")\n}\n}\nSystem_Boundary(other,\"Partner\") {\nContainer(service,\"Service\",\"HTTP\")\n}\nRel(customer,web,\"Uses\")\nRel(web,api,\"Calls\")\nRel(api,db,\"Reads\")\nRel(api,service,\"Requests\")";

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DefaultOuterMargins_StayMermaidsWhateverTheHint(bool modern) {
        (PixelSceneBuilder Drawing, Vector2 Size) actual = Render("'diagramMarginY':10", Body, modern, 300);
        (PixelSceneBuilder Drawing, Vector2 Size) authored = Render("'diagramMarginY':10,'diagramMarginX':50", Body, modern, 300);
        (PixelSceneBuilder Drawing, Vector2 Size) baseline = Render("'diagramMarginY':10", Body, modern, null);
        Assert.Equal(Svg(authored), Svg(actual));
        Assert.Equal(Svg(baseline), Svg(actual));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AlreadyFittingGrid_KeepsNaturalDefaultMargins(bool modern) {
        const string body = "C4Context\nSystem(a,\"Alpha\")";
        (PixelSceneBuilder Drawing, Vector2 Size) baseline = Render("'diagramMarginY':10", body, modern, null);
        (PixelSceneBuilder Drawing, Vector2 Size) hinted = Render("'diagramMarginY':10", body, modern, 600);
        Assert.Equal(Svg(baseline), Svg(hinted));
    }

    [Theory]
    [InlineData(false, "direction")]
    [InlineData(true, "direction")]
    [InlineData(false, "ports")]
    [InlineData(true, "ports")]
    public void AuthoredHorizontalDirectionsAndPorts_KeepTheirNaturalLayout(bool modern, string form) {
        string body = form == "direction" ? "C4Context\ndirection LR\nSystem(a,\"Alpha\")\nSystem(b,\"Beta\")\nRel(a,b,\"Calls\")"
            : "C4Context\nSystem(a,\"Alpha\")\nSystem(b,\"Beta\")\nRel_D(a,b,\"Calls\")";
        (PixelSceneBuilder Drawing, Vector2 Size) baseline = Render("'diagramMarginY':10", body, modern, null);
        (PixelSceneBuilder Drawing, Vector2 Size) hinted = Render("'diagramMarginY':10", body, modern, 100);
        Assert.Equal(Svg(baseline), Svg(hinted));
    }

    // Mermaid 13 holds the title in a 60 px row between the margins, in plain weight, and centres the drawing under a wider one
    // (diagram-c4 layout.ts `assemble`).
    [Theory]
    [InlineData("Short")]
    [InlineData("A title that is a good deal wider than the one element it stands over, going on and on")]
    public void Title_StandsInMermaid13sRowBetweenTheMargins(string title) {
        const string body = "System(a,\"Alpha\")";
        (PixelSceneBuilder Drawing, Vector2 Size) plain = Render("", "C4Context\n" + body, true, null);
        (PixelSceneBuilder Drawing, Vector2 Size) titled = Render("", "C4Context\ntitle " + title + "\n" + body, true, null);
        Assert.Equal(plain.Size.Y + 60, titled.Size.Y, 2);
        float width = titled.Drawing.Labels.First(label => label.Value == title).Width;
        Assert.Equal(MathF.Max(plain.Size.X, width + 100), titled.Size.X, 1);
        Assert.DoesNotContain("bold", Svg(titled).Split('\n').First(line => line.EndsWith(">" + title + "</text>", StringComparison.Ordinal)), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("", 50)]
    [InlineData("'diagramMarginX':20", 20)]
    public void RelationLabelPastTheElements_KeepsTheOuterMargin(string settings, float margin) {
        const string label = "a very long label that sticks out of both elements on each of its sides, surely, and beyond";
        (PixelSceneBuilder Drawing, Vector2 Size) drawn = Render(settings + (settings.Length > 0 ? "," : "") + "'c4ShapeInRow':1", "C4Context\nSystem(a,\"A\")\nSystem(b,\"B\")\nRel(a,b,\"" + label + "\")", true, null);
        float width = drawn.Drawing.Labels.First(text => text.Value == label).Width;
        Assert.True(width > 216);
        // The label keeps 8 px on each side inside the margins.
        Assert.Equal(width + 16 + (margin * 2), drawn.Size.X, 1);
    }

    private static string Svg((PixelSceneBuilder Drawing, Vector2 Size) result) => SvgEncoder.EncodeToString(result.Drawing.Build(result.Size.X, result.Size.Y), new RasterOptions());

    private static (PixelSceneBuilder Drawing, Vector2 Size) Render(string settings, string body, bool modern, float? width) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("%%{init:{'c4':{" + settings + "}}}%%\n" + body);
        Assert.True(C4Layout.Arrange(document, new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic, Width = width }, null, out PixelSceneBuilder? drawing, out Vector2 size));
        Assert.Empty(document.Diagnostics.ToArray());
        return (drawing, size);
    }
}
