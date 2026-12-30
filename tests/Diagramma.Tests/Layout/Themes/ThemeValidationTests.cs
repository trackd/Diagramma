namespace Diagramma.Tests.Layout.Themes;

public sealed class ThemeValidationTests {
    [Theory]
    [InlineData("pie")]
    [InlineData("git")]
    [InlineData("scale")]
    [InlineData("series")]
    [InlineData("venn")]
    [InlineData("kanban")]
    [InlineData("quadrant-fill")]
    [InlineData("quadrant-text")]
    public void InvalidFinalPaletteColor_IsRejectedByThePublicLayoutEntryPoint(string palette) {
        int[] invalid = [0, 0x123456, 0xffffff, -1];
        var theme = palette switch {
            "pie" => DiagramTheme.Default with { Pie = invalid },
            "git" => DiagramTheme.Default with { Git = invalid },
            "scale" => DiagramTheme.Default with { Scale = invalid },
            "series" => DiagramTheme.Default with { Series = invalid },
            "venn" => DiagramTheme.Default with { Venn = invalid },
            "kanban" => DiagramTheme.Default with { KanbanColumns = invalid },
            "quadrant-fill" => DiagramTheme.Default with { QuadrantFills = invalid },
            _ => DiagramTheme.Default with { QuadrantTexts = [null, 0, 0xffffff, -1] }
        };
        var error = Assert.Throws<ArgumentOutOfRangeException>(() => MermaidDiagram.Arrange("flowchart LR\nA-->B", new PixelLayoutOptions { DefaultTheme = theme }));
        Assert.Equal("DiagramTheme", error.ParamName);
        Assert.Equal(uint.MaxValue, error.ActualValue);
    }

    [Fact]
    public void NullableQuadrantInk_AndRgbEndpointsRemainValid() {
        var theme = DiagramTheme.Default with { Pie = [0, 0xffffff], QuadrantTexts = [null, 0, 0xffffff, null] };
        Assert.NotNull(MermaidDiagram.Arrange("quadrantChart\nA:[0.5,0.5]", new PixelLayoutOptions { DefaultTheme = theme }));
        theme.Validate();
    }

    [Fact]
    public void PaletteValidation_KeepsTheOriginalFailureOrder() {
        var theme = DiagramTheme.Default with { QuadrantTexts = [null, 0, 0xffffff, -1], PacketLabel = 0x1000000 };
        var error = Assert.Throws<ArgumentOutOfRangeException>(() => theme.Validate());
        Assert.Equal(uint.MaxValue, error.ActualValue);
    }

    [Fact]
    public void WarmedThemeValidation_DoesNotAllocateTemporaryPaletteArrays() {
        var theme = DiagramTheme.Default with { Pie = [0, 0xffffff], QuadrantTexts = [null, 0, 0xffffff, null] };
        for (int i = 0; i < 10; i++)
            theme.Validate();
        Assert.Equal(0, Allocations.Measure(theme.Validate));
    }
}
