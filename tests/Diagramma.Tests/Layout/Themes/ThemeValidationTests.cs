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
        RgbaColor[] invalid = [0, 0x123456, 0xffffff, -1];
        DiagramTheme theme = palette switch {
            "pie" => DiagramTheme.Default with { Pie = invalid },
            "git" => DiagramTheme.Default with { Git = invalid },
            "scale" => DiagramTheme.Default with { Scale = invalid },
            "series" => DiagramTheme.Default with { Series = invalid },
            "venn" => DiagramTheme.Default with { Venn = invalid },
            "kanban" => DiagramTheme.Default with { KanbanColumns = invalid },
            "quadrant-fill" => DiagramTheme.Default with { QuadrantFills = invalid },
            _ => DiagramTheme.Default with { QuadrantTexts = [null, 0, 0xffffff, -1] }
        };
        ArgumentOutOfRangeException error = Assert.Throws<ArgumentOutOfRangeException>(() => MermaidDiagram.Arrange("flowchart LR\nA-->B", new PixelLayoutOptions { DefaultTheme = theme }));
        Assert.Equal(palette switch {
            "pie" => nameof(DiagramTheme.Pie),
            "git" => nameof(DiagramTheme.Git),
            "scale" => nameof(DiagramTheme.Scale),
            "series" => nameof(DiagramTheme.Series),
            "venn" => nameof(DiagramTheme.Venn),
            "kanban" => nameof(DiagramTheme.KanbanColumns),
            "quadrant-fill" => nameof(DiagramTheme.QuadrantFills),
            _ => nameof(DiagramTheme.QuadrantTexts),
        }, error.ParamName);
    }

    [Fact]
    public void NullableQuadrantInk_AndRgbEndpointsRemainValid() {
        DiagramTheme theme = DiagramTheme.Default with { Pie = [0, 0xffffff], QuadrantTexts = [null, 0, 0xffffff, null] };
        Assert.NotNull(MermaidDiagram.Arrange("quadrantChart\nA:[0.5,0.5]", new PixelLayoutOptions { DefaultTheme = theme }));
        theme.Validate();
    }

    [Fact]
    public void Validation_NamesTheColor() {
        ArgumentOutOfRangeException number = Assert.Throws<ArgumentOutOfRangeException>((DiagramTheme.Default with { PacketLabel = 0x1000000 }).Validate);
        Assert.Equal(nameof(DiagramTheme.PacketLabel), number.ParamName);
        Assert.StartsWith("The theme's PacketLabel is 0x1000000", number.Message, StringComparison.Ordinal);

        ArgumentOutOfRangeException opacity = Assert.Throws<ArgumentOutOfRangeException>((DiagramTheme.Default with { NodeFill = new(0xE8F5E9, 128) }).Validate);
        Assert.Equal(nameof(DiagramTheme.NodeFill), opacity.ParamName);
        Assert.StartsWith("The theme's NodeFill has an opacity", opacity.Message, StringComparison.Ordinal);
    }

    /// <summary>A color added to the theme must be checked too.</summary>
    [Fact]
    public void EveryColor_IsChecked() {
        foreach (System.Reflection.PropertyInfo property in typeof(DiagramTheme).GetProperties()) {
            object? bad = property.PropertyType == typeof(RgbaColor) || property.PropertyType == typeof(RgbaColor?) ? (RgbaColor)(-1)
                : property.PropertyType == typeof(IReadOnlyList<RgbaColor>) ? (RgbaColor[])[0, 0, 0, -1]
                : property.PropertyType == typeof(IReadOnlyList<RgbaColor?>) ? (RgbaColor?[])[0, 0, 0, -1] : null;
            if (bad is null || !property.CanWrite)
                continue;
            DiagramTheme theme = DiagramTheme.Default with { };
            property.SetValue(theme, bad);
            Assert.Equal(property.Name, Assert.Throws<ArgumentOutOfRangeException>(theme.Validate).ParamName);
        }
    }

    [Fact]
    public void WarmedThemeValidation_DoesNotAllocateTemporaryPaletteArrays() {
        DiagramTheme theme = DiagramTheme.Default with { Pie = [0, 0xffffff], QuadrantTexts = [null, 0, 0xffffff, null] };
        for (int i = 0; i < 10; i++)
            theme.Validate();
        Assert.Equal(0, Allocations.Measure(theme.Validate));
    }
}
