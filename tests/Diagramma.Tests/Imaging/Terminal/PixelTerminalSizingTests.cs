namespace Diagramma.Tests.Imaging.Terminal;

[Collection(SerialImaging.Name)]
public sealed class PixelTerminalSizingTests {
    public static TheoryData<string, bool> IntrinsicSources => new() {
        { "C4Container\nPerson(user, \"Customer\")\nContainer(api, \"API\", \"C#\", \"Serves requests\")\nContainerDb(db, \"Database\", \"SQL\", \"Stores orders\")\nRel_R(user, api, \"Uses\")\nRel_R(api, db, \"Reads\")", false },
        { "C4Container\nPerson(user, \"Customer\")\nContainer(api, \"API\", \"C#\", \"Serves requests\")\nContainerDb(db, \"Database\", \"SQL\", \"Stores orders\")\nRel_R(user, api, \"Uses\")\nRel_R(api, db, \"Reads\")", true },
        { "mindmap\n  root((Project))\n    Design\n      Data model\n      Interfaces\n    Build\n      Backend\n      Frontend\n    Test\n      Unit tests\n      Integration tests", false },
        { "mindmap\n  root((Project))\n    Design\n      Data model\n      Interfaces\n    Build\n      Backend\n      Frontend\n    Test\n      Unit tests\n      Integration tests", true },
        { "swimlane-beta LR\nsubgraph Client\nA[Request] --> B[Validate] --> C[Confirm]\nend\nsubgraph Server\nD[Process] --> E[Complete]\nend\nC --> D", false },
        { "swimlane-beta LR\nsubgraph Client\nA[Request] --> B[Validate] --> C[Confirm]\nend\nsubgraph Server\nD[Process] --> E[Complete]\nend\nC --> D", true },
    };

    [Theory]
    [MemberData(nameof(IntrinsicSources))]
    public void NaturalTerminalFrames_KeepIntrinsicPixelsAndColumnsDespiteTheLayoutHint(string source, bool modern) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions {
            DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic,
            Width = 300,
        }));
        Assert.Empty(document.Diagnostics.ToArray());
        var raster = new RasterOptions { CellWidth = 10, CellHeight = 20 };
        (int Width, int Height) size = scene.GetSize(raster);
        Assert.True(size.Width > 300);
        int columns = (size.Width + 9) / 10;
        var renderer = new ImageRenderer();
        string kitty = renderer.RenderTerminal(scene, new ImageOptions { Protocol = ImageProtocol.Kitty, Raster = raster });
        string kittyHeader = kitty[..kitty.IndexOf(';')];
        Assert.Contains($",s={size.Width},v={size.Height},", kittyHeader);
        Assert.Contains($",c={columns},", kittyHeader);
        string iterm = renderer.RenderTerminal(scene, new ImageOptions { Protocol = ImageProtocol.ITerm2, Raster = raster });
        string itermHeader = iterm[..iterm.IndexOf(':')];
        Assert.Contains($";width={columns};height=auto;preserveAspectRatio=1", itermHeader);
        string sixel = renderer.RenderTerminal(scene, new ImageOptions { Protocol = ImageProtocol.Sixel, Raster = raster });
        int attributes = sixel.IndexOf('"');
        Assert.True(attributes >= 0);
        Assert.StartsWith($"\"1;1;{size.Width};{size.Height}", sixel[attributes..]);
    }

    [Theory]
    [MemberData(nameof(IntrinsicSources))]
    public void ExplicitDisplayWidth_ChangesPlacementFieldsWithoutResizingTheRasterOrScene(string source, bool modern) {
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, new PixelLayoutOptions {
            DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic,
            Width = 300,
        }));
        var raster = new RasterOptions { CellWidth = 10, CellHeight = 20 };
        (int Width, int Height) size = scene.GetSize(raster);
        Assert.True(size.Width > 300);
        var renderer = new ImageRenderer();
        string kitty = renderer.RenderTerminal(scene, new ImageOptions { Protocol = ImageProtocol.Kitty, Raster = raster, Kitty = new KittyOptions { Columns = 30 } });
        string header = kitty[..kitty.IndexOf(';')];
        Assert.Contains($",s={size.Width},v={size.Height},c=30,", header);
        string iterm = renderer.RenderTerminal(scene, new ImageOptions { Protocol = ImageProtocol.ITerm2, Raster = raster, ITerm2 = new ITerm2Options { Width = ITerm2Size.Cells(30) } });
        Assert.Contains(";width=30;height=auto;preserveAspectRatio=1", iterm[..iterm.IndexOf(':')]);
        Assert.Equal(size, scene.GetSize(raster));
    }
}
