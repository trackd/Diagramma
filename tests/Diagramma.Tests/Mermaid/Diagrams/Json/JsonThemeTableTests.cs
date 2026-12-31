using Diagramma.Mermaid.Diagrams.Json;

namespace Diagramma.Tests.Mermaid.Diagrams.Json;

/// <summary>
/// The JSON diagram's unset paints against Mermaid 13's theme table (packages/diagram-json/src/theme/table.ts): each value
/// below is the colour Mermaid 13.0.0 resolves for the role in Edge under the matching theme.
/// </summary>
[Collection(SerialImaging.Name)]
public sealed class JsonThemeTableTests {
    public static TheoryData<string, int[]> Themes => new() {
        // key, string, number, boolean, null, summary, box, border0, border1, header1, header text, edge, separator, swatch border,
        // collapsed marker
        { "mermaid13", [0x4b48c9, 0x1f2240, 0xb4530a, 0x0b7a5c, 0x6b6880, 0x5c5a72, 0xffffff, 0xe879f9, 0x2dd4bf, 0xf0fdfa, 0x1f2240, 0x1f2240, 0xedeefb, 0x6a6fdc, 0x5c5a72] },
        { "mermaid13-dark", [0xa5b4fc, 0xe8e9f7, 0xfdba74, 0x5eead4, 0xa8a5be, 0xb4b2c6, 0x13141f, 0xe879f9, 0x2dd4bf, 0x1e1a2e, 0xe8e9f7, 0xe8e9f7, 0x212339, 0x8a8ff5, 0xbdbccc] },
        { "default", [0x4b48c9, 0x131300, 0x333333, 0x0b7a5c, 0x6b6880, 0x5c5a72, 0xececff, 0xc7c7f1, 0xc7c7f1, 0xffffde, 0x131300, 0x333333, 0xe8e8fd, 0xc7c7f1, 0x5c5a72] },
        { "forest", [0x4b48c9, 0x321b67, 0x000000, 0x000000, 0x000000, 0x5c5a72, 0xcde498, 0xabb594, 0xabb594, 0xcdffb2, 0x321b67, 0x000000, 0xc9de97, 0xabb594, 0x5c5a72] },
        { "neutral", [0x4b48c9, 0x111111, 0x000000, 0x0b7a5c, 0x6b6880, 0x5c5a72, 0xeeeeee, 0xd4d4d4, 0xd4d4d4, 0xfcfcfc, 0x111111, 0x666666, 0xebebeb, 0xd4d4d4, 0x5c5a72] },
        { "dark", [0xa5b4fc, 0xe0dfdf, 0xfdba74, 0x5eead4, 0xa8a5be, 0xb4b2c6, 0x1f2020, 0xcccccc, 0xcccccc, 0x474949, 0xe0dfdf, 0xd3d3d3, 0x343535, 0xcccccc, 0xb4b2c6] },
        { "base", [0x4b48c9, 0x333333, 0xb4530a, 0x0b7a5c, 0x6b6880, 0x5c5a72, 0xfff4dd, 0xd9cfbc, 0xd9cfbc, 0xf6f9ff, 0x333333, 0x0b0b0b, 0xfaf0d9, 0xd9cfbc, 0x5c5a72] },
    };

    private static DiagramTheme Theme(string name) => name switch {
        "mermaid13" => DiagramTheme.Default,
        "mermaid13-dark" => DiagramTheme.Dark,
        "default" => DiagramTheme.Classic,
        "forest" => DiagramTheme.Forest,
        "neutral" => DiagramTheme.Neutral,
        "dark" => DiagramTheme.ClassicDark,
        _ => DiagramTheme.Base,
    };

    [Theory]
    [MemberData(nameof(Themes))]
    public void Mermaid13_UnsetRolesFollowTheThemeTable(string theme, int[] expected) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("json\n{\"k\":\"hello\",\"n\":42,\"b\":true,\"z\":null,\"o\":{\"inner\":\"v\"},\"c\":\"#22aa44\",\"deep\":{\"a\":1}}\ndeep@{ view: collapsed }");
        Assert.True(JsonLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = Theme(theme) }, null, out PixelSceneBuilder? builder, out _));
        int Ink(string value) {
            return builder.Labels.First(label => label.Value == value).Color.Rgb;
        }

        int[] strokes = builder.Commands.Where(command => command.Kind == PixelCommandKind.StrokeRectangle && command.Radius != 3).Select(command => command.Ink.Rgb).ToArray();
        int[] fills = builder.Commands.Where(command => command.Kind == PixelCommandKind.FillRectangle && command.Radius != 3 && command.Ink.Alpha == 255).Select(command => command.Ink.Rgb).ToArray();
        var lines = builder.Commands.Where(command => command.Kind is PixelCommandKind.StrokeLine or PixelCommandKind.StrokePolyline).Select(command => command.Ink.Rgb).ToHashSet();
        int[] actual = [Ink("k"), Ink("hello"), Ink("42"), Ink("true"), Ink("null"), Ink("{1 key}"), fills[0], strokes[0], strokes[^1],
            fills[2], builder.Labels.Last(label => label.Value == "o").Color.Rgb, lines.FirstOrDefault(line => Near(line, expected[11]), -1), lines.FirstOrDefault(line => Near(line, expected[12]), -1),
            builder.Commands.Single(command => command.Kind == PixelCommandKind.StrokeRectangle && command.Radius == 3).Ink.Rgb,
            builder.Commands.First(command => command.Kind == PixelCommandKind.FillEllipse && command.B == new System.Numerics.Vector2(2)).Ink.Rgb];
        for (int i = 0; i < actual.Length; i++) {
            if (Near(actual[i], expected[i]))
                actual[i] = expected[i];
        }

        Assert.Equal(Hex(expected), Hex(actual));

        // Edge quantizes color-mix() and HSL rules a step apart from exact rounding.
        static bool Near(int a, int b) {
            return Enumerable.Range(0, 3).All(shift => Math.Abs(((a >> (shift * 8)) & 255) - ((b >> (shift * 8)) & 255)) <= 1);
        }

        static string Hex(int[] colors) {
            return string.Join(' ', colors.Select(color => color.ToString("x6", System.Globalization.CultureInfo.InvariantCulture)));
        }
    }
}
