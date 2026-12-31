using Diagramma.Mermaid;
using Diagramma.Mermaid.Diagrams.Json;
using Key = Diagramma.Mermaid.Parsing.Configuration.ConfigurationNumbers.Key;
using Kind = Diagramma.Mermaid.Parsing.Configuration.ConfigurationNumbers.Kind;
using Setting = Diagramma.Mermaid.Parsing.Configuration.ConfigurationNumbers.Setting;

namespace Diagramma.Tests.Mermaid.Parsing.Configuration;

/// <summary>
/// The shared reader of fixed diagram options: how one configuration value is classified before any diagram reads it.
/// Per-type tests keep one or two invalid rows each to prove the type reads its option through this path; the value
/// classes live here once.
/// </summary>
public sealed class ConfigurationNumbersTests {
    private static Setting Take(string key, string value, bool isString) {
        Span<Setting> settings = new Setting[(int)Key.Count];
        ConfigurationNumbers.Take(settings, Enum.Parse<Key>(key), value, isString, new SourceSpan(7, value.Length));
        return settings[(int)Enum.Parse<Key>(key)];
    }

    [Theory]
    [InlineData("json", "maxValueWidth", "JsonMaxValueWidth")]
    [InlineData("journey", "diagramMarginX", "MarginX")]
    [InlineData("c4", "diagramMarginX", "C4MarginX")]
    [InlineData("c4", "personFontWeight", "C4PersonFontWeight")]
    [InlineData("quadrantChart", "xAxisPosition", "XAxisPosition")]
    [InlineData("zenuml", "actorMargin", "ZenUmlActorMargin")]
    [InlineData("journey", "unknown", "None")]
    [InlineData("unknown", "width", "None")]
    public void Option_MapsADiagramAndSettingToItsKey(string diagram, string setting, string key) =>
        Assert.Equal(Enum.Parse<Key>(key), ConfigurationNumbers.Option([diagram, setting]));

    [Fact]
    public void Option_ReadsNestedAxesOnlyForXyChart() {
        Assert.Equal(Key.CartesianXLabelRotation, ConfigurationNumbers.Option(["xyChart", "xAxis", "labelRotation"]));
        Assert.Equal(Key.CartesianYTickWidth, ConfigurationNumbers.Option(["xyChart", "yAxis", "tickWidth"]));
        Assert.Equal(Key.None, ConfigurationNumbers.Option(["journey", "xAxis", "labelRotation"]));
        Assert.Equal(Key.None, ConfigurationNumbers.Option(["json"]));
    }

    /// <summary>Plain numbers: any finite JSON number; quoted text only from <see cref="Key.ChartWidth"/> on. Ranges are the reader's.</summary>
    [Theory]
    [InlineData("JourneyWidth", "120", false, "Number", 120f)]
    [InlineData("JourneyWidth", "-1", false, "Number", -1f)]
    [InlineData("JourneyWidth", "10001", false, "Number", 10001f)]
    [InlineData("JourneyWidth", "1.5e2", false, "Number", 150f)]
    [InlineData("JourneyWidth", "120", true, "Invalid", 0f)]
    [InlineData("JourneyWidth", "1e999", false, "Invalid", 0f)]
    [InlineData("JourneyWidth", "true", false, "Invalid", 0f)]
    [InlineData("JourneyWidth", "[]", false, "Invalid", 0f)]
    [InlineData("JourneyWidth", "{}", false, "Invalid", 0f)]
    [InlineData("ChartWidth", "120", true, "Number", 120f)]
    [InlineData("C4MarginX", "24", true, "Number", 24f)]
    [InlineData("C4MarginX", "wide", true, "Invalid", 0f)]
    [InlineData("C4MarginX", "12px", true, "Invalid", 0f)]
    [InlineData("C4MarginX", "NaN", true, "Invalid", 0f)]
    [InlineData("C4MarginX", "Infinity", true, "Invalid", 0f)]
    [InlineData("C4MarginX", "null", true, "Invalid", 0f)]
    [InlineData("XAxisPosition", "top", true, "Top", 0f)]
    [InlineData("YAxisPosition", "right", true, "Right", 0f)]
    [InlineData("XAxisPosition", "top", false, "Invalid", 0f)]
    [InlineData("XAxisPosition", "middle", true, "Invalid", 0f)]
    public void Numbers(string key, string value, bool isString, string kind, float number) {
        Setting setting = Take(key, value, isString);
        Assert.Equal(Enum.Parse<Kind>(kind), setting.Kind);
        if (setting.Kind == Kind.Number)
            Assert.Equal(number, setting.Value);
        Assert.Equal(new SourceSpan(7, value.Length), setting.Span);
    }

    [Theory]
    [InlineData("JourneyWidth")]
    [InlineData("ClassHideEmpty")]
    [InlineData("C4PersonFontWeight")]
    [InlineData("GanttDisplayMode")]
    public void UnquotedNull_LeavesTheSettingUnset(string key) => Assert.Equal(default, Take(key, "null", false));

    [Fact]
    public void NoStorage_IsIgnored() => ConfigurationNumbers.Take([], Key.JourneyWidth, "1", false, default);

    /// <summary>Flags read only the JSON booleans; the <c>useMaxWidth</c>/<c>showStereotypes</c> family is true unless <c>false</c>.</summary>
    [Theory]
    [InlineData("ClassHideEmpty", "true", false, "True")]
    [InlineData("ClassHideEmpty", "false", false, "False")]
    [InlineData("ClassHideEmpty", "true", true, "Invalid")]
    [InlineData("ClassHideEmpty", "1", false, "Invalid")]
    [InlineData("C4Wrap", "false", false, "False")]
    [InlineData("CartesianShowLegend", "yes", true, "Invalid")]
    [InlineData("C4UseMaxWidth", "false", false, "False")]
    [InlineData("C4UseMaxWidth", "false", true, "True")]
    [InlineData("C4UseMaxWidth", "no", true, "True")]
    [InlineData("GanttDisplayMode", "compact", true, "True")]
    [InlineData("GanttDisplayMode", "", true, "False")]
    [InlineData("GanttDisplayMode", "compact", false, "Invalid")]
    [InlineData("UsecaseColorScheme", "role", true, "Role")]
    [InlineData("UsecaseColorScheme", "rotate", true, "Rotate")]
    [InlineData("UsecaseColorScheme", "rotate", false, "Invalid")]
    [InlineData("UsecaseColorScheme", "other", true, "Invalid")]
    public void Choices(string key, string value, bool isString, string kind) =>
        Assert.Equal(Enum.Parse<Kind>(kind), Take(key, value, isString).Kind);

    /// <summary>JavaScript <c>Number()</c> for non-negative lengths: trimmed, with 0x/0b/0o prefixes; strings are read too.</summary>
    [Theory]
    [InlineData("12", true, 12f)]
    [InlineData(" 12\u00a0", true, 12f)]
    [InlineData("0x10", true, 16f)]
    [InlineData("0B101", true, 5f)]
    [InlineData("0o17", true, 15f)]
    [InlineData("0", true, 0f)]
    [InlineData("0x", false, 0f)]
    [InlineData("0xg", false, 0f)]
    [InlineData("0b102", false, 0f)]
    [InlineData("+0x28", false, 0f)]
    [InlineData("-1", false, 0f)]
    [InlineData("-1e-100", false, 0f)]
    [InlineData("1e999", false, 0f)]
    [InlineData("Infinity", false, 0f)]
    [InlineData("", false, 0f)]
    [InlineData("12px", false, 0f)]
    public void NonNegativeNumbers(string value, bool valid, float expected) {
        Assert.Equal(valid, ConfigurationNumbers.TryNonNegativeNumber(value, out float number));
        if (valid)
            Assert.Equal(expected, number);
        Assert.Equal(valid ? Kind.Number : Kind.Invalid, Take("C4BetaPadding", value, true).Kind);
    }

    [Theory]
    [InlineData("true")]
    [InlineData("[]")]
    [InlineData("{}")]
    public void NonNegativeNumbers_RejectOtherJsonValues(string value) =>
        Assert.Equal(Kind.Invalid, Take("C4BetaPadding", value, false).Kind);

    /// <summary>Axis label rotation: any finite angle; outside [-90, 90] it is read as 0, not rejected.</summary>
    [Theory]
    [InlineData("45", "Number", 45f)]
    [InlineData("-45", "Number", -45f)]
    [InlineData("0x5a", "Number", 90f)]
    [InlineData("120", "Number", 0f)]
    [InlineData("-120", "Number", 0f)]
    [InlineData("tilted", "Invalid", 0f)]
    public void Rotations(string value, string kind, float angle) {
        Setting setting = Take("CartesianXLabelRotation", value, false);
        Assert.Equal((Enum.Parse<Kind>(kind), angle), (setting.Kind, setting.Value));
    }

    /// <summary>C4 rows per line: whole numbers from 1, quoted or not.</summary>
    [Theory]
    [InlineData("3", false, "Number", 3f)]
    [InlineData("2", true, "Number", 2f)]
    [InlineData("1e20", false, "Number", int.MaxValue)]
    [InlineData("0", false, "Invalid", 0f)]
    [InlineData("-1", false, "Invalid", 0f)]
    [InlineData("1.5", false, "Invalid", 0f)]
    [InlineData("1.00000001", false, "Invalid", 0f)]
    [InlineData("1.99999999", false, "Invalid", 0f)]
    [InlineData("2.00000001", true, "Invalid", 0f)]
    [InlineData("wide", true, "Invalid", 0f)]
    [InlineData("true", false, "Invalid", 0f)]
    [InlineData("[]", false, "Invalid", 0f)]
    [InlineData("{}", false, "Invalid", 0f)]
    public void RowCounts(string value, bool isString, string kind, float rows) {
        Setting setting = Take("C4ShapesPerRow", value, isString);
        Assert.Equal((Enum.Parse<Kind>(kind), rows), (setting.Kind, setting.Value));
    }

    /// <summary>JSON collapse depth: a whole number from 0, capped at the deepest JSON the parser reads.</summary>
    [Theory]
    [InlineData("2", "Number", 2f)]
    [InlineData("0", "Number", 0f)]
    [InlineData("1000000", "Number", JsonSyntaxParser.MaxDepth)]
    [InlineData("-1", "Invalid", 0f)]
    [InlineData("0.5", "Number", 0f)]
    [InlineData("1.00000001", "Number", 1f)]
    [InlineData("true", "Invalid", 0f)]
    [InlineData("[]", "Invalid", 0f)]
    [InlineData("{}", "Invalid", 0f)]
    public void CollapseDepths(string value, string kind, float depth) {
        Setting setting = Take("JsonCollapseDepth", value, false);
        Assert.Equal((Enum.Parse<Kind>(kind), depth), (setting.Kind, setting.Value));
    }

    /// <summary>CSS font weights: 1 to 1000, or a keyword string (bold and bolder are 700, the rest 400).</summary>
    [Theory]
    [InlineData("bold", true, "Number", 700f)]
    [InlineData("bolder", true, "Number", 700f)]
    [InlineData("lighter", true, "Number", 400f)]
    [InlineData("normal", true, "Number", 400f)]
    [InlineData("600", false, "Number", 600f)]
    [InlineData("1", false, "Number", 1f)]
    [InlineData("1000", false, "Number", 1000f)]
    [InlineData("0", false, "Invalid", 0f)]
    [InlineData("-1", false, "Invalid", 0f)]
    [InlineData("1001", false, "Invalid", 0f)]
    [InlineData("bold", false, "Invalid", 0f)]
    [InlineData("unknown", true, "Invalid", 0f)]
    [InlineData("Infinity", true, "Invalid", 0f)]
    [InlineData("true", false, "Invalid", 0f)]
    [InlineData("{}", false, "Invalid", 0f)]
    [InlineData("[]", false, "Invalid", 0f)]
    public void FontWeights(string value, bool isString, string kind, float weight) {
        foreach (string key in (string[])["C4PersonFontWeight", "C4MessageFontWeight", "UsecaseFontWeight"]) {
            Setting setting = Take(key, value, isString);
            Assert.Equal(Enum.Parse<Kind>(kind), setting.Kind);
            if (setting.Kind == Kind.Number)
                Assert.Equal(weight, setting.Value);
        }
    }

    /// <summary>Font sizes: a JSON number is pixels; text is a CSS length or keyword.</summary>
    [Theory]
    [InlineData("18", false, 18f, "Pixels")]
    [InlineData("18", true, 18f, "Pixels")]
    [InlineData("18px", true, 18f, "Pixels")]
    [InlineData("1.5em", true, 1.5f, "Em")]
    [InlineData("150%", true, 150f, "Percent")]
    [InlineData("large", true, 18f, "Pixels")]
    [InlineData("bad", true, 0f, null)]
    [InlineData("1vw", true, 0f, null)]
    [InlineData("100zz", true, 0f, null)]
    [InlineData("true", false, 0f, null)]
    [InlineData("{}", false, 0f, null)]
    [InlineData("[]", false, 0f, null)]
    public void FontSizes(string value, bool isString, float size, string? unit) {
        foreach (string key in (string[])["JourneyTitleFontSize", "JourneyTaskFontSize", "C4PersonFontSize", "C4MessageFontSize"]) {
            Setting setting = Take(key, value, isString);
            Assert.Equal(unit is null ? Kind.Invalid : Kind.FontSize, setting.Kind);
            if (unit is not null)
                Assert.Equal(new ConfigurationFontSize(size, Enum.Parse<ConfigurationFontSize.Unit>(unit)), setting.Font);
        }
    }

    /// <summary>Font families: any string but a list or map; never a bare JSON value.</summary>
    [Theory]
    [InlineData("Arial", true, true)]
    [InlineData("\"Trebuchet MS\", sans-serif", true, true)]
    [InlineData("", true, true)]
    [InlineData("[a]", true, false)]
    [InlineData("{a}", true, false)]
    [InlineData("12", false, false)]
    [InlineData("true", false, false)]
    [InlineData("false", false, false)]
    [InlineData("[]", false, false)]
    [InlineData("{}", false, false)]
    public void FontFamilies(string value, bool isString, bool valid) {
        foreach (string key in (string[])["JourneyTaskFontFamily", "JourneyTitleFontFamily", "C4PersonFontFamily", "C4MessageFontFamily"])
            Assert.Equal(valid ? Kind.Family : Kind.Invalid, Take(key, value, isString).Kind);
    }

    /// <summary>Colors: a CSS color string; blank text unsets the setting rather than rejecting it.</summary>
    [Theory]
    [InlineData("red", true, "Color", 0xff0000)]
    [InlineData("#00ff0080", true, "Color", 0x00ff00)]
    [InlineData("", true, "Missing", 0)]
    [InlineData("   ", true, "Missing", 0)]
    [InlineData("12", false, "Invalid", 0)]
    [InlineData("true", false, "Invalid", 0)]
    [InlineData("{}", false, "Invalid", 0)]
    [InlineData("[]", false, "Invalid", 0)]
    [InlineData("url(secret)", true, "Invalid", 0)]
    public void Colors(string value, bool isString, string kind, int rgb) {
        foreach (string key in (string[])["JourneyTitleColor", "C4PersonBackground", "C4ExternalComponentQueueBorder"]) {
            Setting setting = Take(key, value, isString);
            Assert.Equal(Enum.Parse<Kind>(kind), setting.Kind);
            Assert.Equal(rgb, setting.Color.Rgb);
        }
    }

    /// <summary>Journey palettes: a list written in full where it was set; anything else is invalid.</summary>
    [Theory]
    [InlineData("[\"red\", \"blue\"]", "Palette")]
    [InlineData("  [\"red\"]", "Palette")]
    [InlineData("red", "Invalid")]
    [InlineData("{}", "Invalid")]
    public void Palettes(string value, string kind) =>
        Assert.Equal(Enum.Parse<Kind>(kind), Take("JourneyActorColours", value, false).Kind);

    [Theory]
    [InlineData("width")]
    [InlineData("personFontWeight")]
    [InlineData("xAxisPosition")]
    [InlineData("somethingElse")]
    public void CanonicalKey_KeepsTheKeyText(string key) => Assert.Equal(key, ConfigurationNumbers.CanonicalKey(key));
}
