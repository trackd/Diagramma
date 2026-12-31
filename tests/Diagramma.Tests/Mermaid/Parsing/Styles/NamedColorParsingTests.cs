using System.Drawing;
using static Diagramma.Mermaid.Parsing.Styles.StyleDirectives;

namespace Diagramma.Tests.Mermaid.Parsing.Styles;

public sealed class NamedColorParsingTests {
    [Fact]
    public void NamedColors_PreserveKnownColorCaseAliasesAndRejections() {
        foreach (string name in Enum.GetNames<KnownColor>()) {
            Check(name);
            Check(name.ToLowerInvariant());
            Check(name.ToUpperInvariant());
            if (name.Contains("Gray", StringComparison.Ordinal)) {
                string alias = name.Replace("Gray", "Grey", StringComparison.Ordinal);
                Check(alias);
                Check(alias.ToLowerInvariant());
                Check(alias.ToUpperInvariant());
            }
        }
        foreach (string value in new[] { "", "0", "1", "167", "Red,Blue", "Red, Blue", " Red", "Red ", "Red\0", "NoSuchColor", "Default", "grey", "rebeccapurple", new string('a', 1000), "System.Drawing.Color.Red", "LightGrey", "\u017fnow", "Blac\u212a", "L\u0130ME" })
            Check(value);
    }

    [Fact]
    public void WarmedNamedColorLookups_DoNotAllocateTemporaryStrings() {
        string[] values = ["red", "BLUE", "DarkSlateGrey", "LightGoldenrodYellow", "notacolor", "WindowText"];
        int colors = 0;
        void Read() {
            colors = 0;
            foreach (string value in values) {
                if (StyleRegistry.Color(value, out TextColor color))
                    colors += color.Rgb;
            }
        }
        for (int i = 0; i < 10; i++)
            Read();
        Assert.Equal(0, Allocations.Measure(Read));
        Assert.Equal(0xff0000 + 0x0000ff + 0x2f4f4f + 0xfafad2, colors);
    }

    private static void Check(string value) {
        bool expected = Legacy(value, out TextColor old);
        bool actual = StyleRegistry.Color(value, out TextColor current);
        Assert.True(expected == actual, "Acceptance changed for: " + value);
        Assert.Equal(old, current);
    }

    private static bool Legacy(ReadOnlySpan<char> value, out TextColor color) {
        if (TextColor.TryParse(value, out color))
            return true;
        // CSS trims the value, and `transparent` is a color without paint (Mermaid 13's checkCssColor).
        value = value.Trim();
        if (value.Equals("transparent", StringComparison.OrdinalIgnoreCase)) {
            color = TextColor.FromInk(new(0, 0));
            return true;
        }
        var known = Color.FromName(value.ToString().Replace("grey", "gray", StringComparison.OrdinalIgnoreCase));
        if (!known.IsKnownColor || known.IsSystemColor || known.A != 255)
            return false;
        color = TextColor.FromRgb(known.R, known.G, known.B);
        return true;
    }
}
