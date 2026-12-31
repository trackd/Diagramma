using Diagramma.Mermaid;
using System.Globalization;
using Diagramma.Rendering;

namespace Diagramma.Tests.Guide;

/// <summary>The numbers in the tables of docs/guide/limits-and-security.md are the library's own.</summary>
public sealed class LimitsPageTests {
    private static readonly SecurityProfile[] s_profiles = [SecurityProfile.Standard, SecurityProfile.Strict, SecurityProfile.Stricter];

    private static string Number(long value) => value == 0 ? "no limit" : value.ToString("N0", CultureInfo.InvariantCulture);

    /// <summary>The cells of the row that begins with this setting, but for its name and its explanation.</summary>
    private static string[] Row(string setting) {
        string row = Assert.Single(GuidePageTests.Page("limits-and-security.md").Split('\n'), line => line.StartsWith($"| `{setting}` |", StringComparison.Ordinal));
        return [.. row.Trim('|').Split('|').Skip(2).Select(static cell => cell.Trim())];
    }

    [Fact]
    public void Profiles_AreAsTheTableSays() {
        var said = new Dictionary<string, Func<SecurityProfile, string>> {
            ["MaxSourceLength"] = static p => Number(p.MaxSourceLength),
            ["MaxOutputLength"] = static p => Number(p.MaxOutputLength),
            ["MaxRasterPixels"] = static p => Number(p.MaxRasterPixels),
            ["Deadline"] = static p => p.Deadline is { } deadline ? deadline.TotalSeconds.ToString(CultureInfo.InvariantCulture) : "no limit",
            ["Links"] = static p => $"`{p.Links}`",
            ["AllowedTypes"] = static p => p.AllowedTypes is { } types ? string.Join(", ", types) : "all",
            ["AllowedHosts"] = static p => p.AllowedHosts is { } hosts ? string.Join(", ", hosts) : "all",
            ["KeepUncheckedLinks"] = static p => p.KeepUncheckedLinks ? "yes" : "no",
            ["KeepCallbacks"] = static p => p.KeepCallbacks ? "yes" : "no",
            ["References"] = static p => $"`{p.References}`",
            ["UseSourceConfig"] = static p => p.UseSourceConfig ? "yes" : "no",
            ["Bidi"] = static p => $"`{p.Bidi}`",
        };
        // A setting that is added needs a row.
        Assert.Equal(typeof(SecurityProfile).GetProperties().Where(static p => p.GetMethod!.IsPublic && !p.GetMethod.IsStatic).Select(static p => p.Name).Order(), said.Keys.Order());
        foreach ((string setting, Func<SecurityProfile, string> value) in said)
            Assert.Equal(s_profiles.Select(value), Row(setting));
    }

    [Fact]
    public void Sizes_AreAsThePageSays() {
        LayoutSettings options = new PixelLayoutOptions();
        Assert.StartsWith(Number(options.MaxNodes) + " or ", Assert.Single(Row("MaxNodes")));
        Assert.StartsWith(Number(options.MaxEdges) + " or ", Assert.Single(Row("MaxEdges")));
        Assert.StartsWith(Number(options.MaxDepth) + " or ", Assert.Single(Row("MaxDepth")));
        Assert.Equal(Number(options.MaxLabelLength), Assert.Single(Row("MaxLabelLength")));
        Assert.Equal(Number(options.MaxStyleEntries), Assert.Single(Row("MaxStyleEntries")));
        Assert.Contains($"A PNG has at most {Number(PixelScene.MaxRasterPixels)} pixels", GuidePageTests.Page("limits-and-security.md"), StringComparison.Ordinal);
    }

    /// <summary>The larger number is the limit of a flowchart, the smaller one of a swimlane diagram: at it the diagram is drawn, one past it is refused.</summary>
    [Theory]
    [InlineData("flowchart LR", 10_000)]
    [InlineData("swimlane-beta LR", 2_000)]
    public void Boxes_AreLimitedAsThePageSays(string header, int limit) {
        Assert.Contains(Number(limit), Assert.Single(Row("MaxNodes")), StringComparison.Ordinal);
        using var context = new MermaidParserContext();
        using MermaidDocument document = context.Parse(header + "\n" + string.Join('\n', Enumerable.Range(0, limit + 1).Select(static i => "n" + i)));
        Assert.Null(OrNull.Arrange(document));
        Assert.Contains($"At most {Number(limit)} ", Assert.Single(document.Diagnostics.ToArray()).Message, StringComparison.Ordinal);
    }
}
