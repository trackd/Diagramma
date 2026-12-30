using System.Reflection;
using System.Text.RegularExpressions;
using Diagramma.Imaging;
using Diagramma.Layout;
using Diagramma.Rendering;

namespace Diagramma.Tests.Imaging.Security;

/// <summary>
/// One member of a <see cref="SecurityProfile"/> set alone, to every value or to its loosest, never lets through what no profile
/// refuses, in text, SVG and PNG. The members come from the type, so a new one is covered.
/// </summary>
public sealed partial class ProfileMemberTests {
    private static readonly string[] s_sources = [
        "flowchart LR\nA[\"x \u202Ey\"] --> B[\"\u2067z\"]\nclick A href \"https://example.com/a\"\nclick B call cb(1)",
        "flowchart LR\nA[a] --> B[b]\nclick A href \"javascript:alert(1)\"\nclick B href \"/relative\"",
        "%%{init: {\"securityLevel\": \"loose\", \"maxTextSize\": 9000000}}%%\nsequenceDiagram\nAl->>Bo: \u202Ehi\nlink Al: Page @ https://example.com",
        // Over the longest source, and over the largest raster.
        "flowchart LR\nA --> B\n%% " + new string('x', 60_000),
        "---\nconfig:\n  gantt:\n    barHeight: 1e7\n    leftPadding: 1e7\n---\ngantt\ndateFormat YYYY-MM-DD\nsection s\nt :a1, 2024-01-01, 3d",
    ];

    public static TheoryData<string, string> Members() {
        var data = new TheoryData<string, string>();
        foreach (PropertyInfo member in typeof(SecurityProfile).GetProperties(BindingFlags.Public | BindingFlags.Instance))
            foreach (object? value in Values(member))
                data.Add(member.Name, value?.ToString() ?? "null");
        return data;
    }

    private static IEnumerable<object?> Values(PropertyInfo member) {
        Type type = Nullable.GetUnderlyingType(member.PropertyType) ?? member.PropertyType;
        if (type.IsEnum)
            return Enum.GetValues(type).Cast<object?>();
        if (type == typeof(bool))
            return [false, true];
        if (type == typeof(int))
            return [0, 1_000, int.MaxValue];
        if (type == typeof(long))
            return member.Name == nameof(SecurityProfile.MaxRasterPixels) ? [1L, 1_000L, long.MaxValue] : [0L, 1_000L, long.MaxValue];
        if (type == typeof(TimeSpan))
            return [null, TimeSpan.FromTicks(1), TimeSpan.FromHours(1)];
        if (type == typeof(IReadOnlyList<string>))
            return [null, HostList.Of([]), HostList.Of(["example.com", "mailto:"])];
        if (type == typeof(IReadOnlyList<DiagramType>))
            return [null, TypeList.Of([]), TypeList.Of([DiagramType.Flowchart, DiagramType.Gantt])];
        throw new InvalidOperationException($"{member.Name} is a {type.Name}: say here which values to try.");
    }

    [Theory]
    [MemberData(nameof(Members))]
    public void OneMemberSet_LoosensNothing(string name, string value) {
        PropertyInfo member = typeof(SecurityProfile).GetProperty(name)!;
        var profile = new SecurityProfile();
        // An init accessor is a setter to reflection.
        member.SetValue(profile, Values(member).Single(v => (v?.ToString() ?? "null") == value));
        // The one member that says in so many words that it lets controls through.
        bool keeps = profile.Bidi == BidiPolicy.Keep;
        var renderer = new ImageRenderer();
        foreach (string source in s_sources) {
            // Without the source's configuration, what it is measured against is the source without it: a refusal the configuration
            // brought about is not a limit.
            string yardstick = profile.UseSourceConfig ? source : Configuration().Replace(source, string.Empty);
            string? text = MermaidDiagram.TryArrangeText(yardstick, out TextScene? plain) ? plain.ToText() : null;
            string? textUnder = MermaidDiagram.TryArrangeText(source, out TextScene? scene, new TextLayoutOptions { Security = profile }) ? scene.ToText() : null;
            Within(text, textUnder);
            if (!keeps && textUnder is not null)
                Assert.All(textUnder.Split('\n'), static row => Assert.Equal(0, Open(row)));

            _ = MermaidDiagram.TryArrange(yardstick, out PixelScene? drawn);
            _ = MermaidDiagram.TryArrange(source, out PixelScene? under, new PixelLayoutOptions { Security = profile });
            Assert.False(drawn is null && under is not null);
            if (drawn is null || under is null)
                continue;
            Assert.True(under.Parts.ToArray().Count(static p => p.Link is not null) <= drawn.Parts.ToArray().Count(static p => p.Link is not null));
            Assert.True(under.Parts.ToArray().Sum(static p => p.Callbacks.Count) <= drawn.Parts.ToArray().Sum(static p => p.Callbacks.Count));
            foreach ((PixelScene of, ImageOptions options) in ((PixelScene, ImageOptions)[])[(under, new()), (drawn, new() { Security = profile }), (under, new() { Security = profile })]) {
                Within(renderer.TryRenderSvg(drawn, out string? svg) ? svg : null, renderer.TryRenderSvg(of, out string? svgUnder, options) ? svgUnder : null);
                bool png = renderer.TryRenderPng(drawn, out _);
                Assert.False(renderer.TryRenderPng(of, out _, options) && !png);
            }
        }
    }

    /// <summary>What a profile lets through: nothing where there was nothing, and no link or control that was not there.</summary>
    private static void Within(string? without, string? with) {
        if (with is null)
            return;
        Assert.NotNull(without);
        Assert.True(Url().Count(with) <= Url().Count(without));
        Assert.True(with.Count(static c => c is '\u202E' or '\u2067') <= without.Count(static c => c is '\u202E' or '\u2067'));
        Assert.DoesNotContain("javascript:", with, StringComparison.Ordinal);
    }

    /// <summary>How many embeddings and isolates a row leaves open.</summary>
    internal static int Open(string row) {
        var open = new Stack<char>();
        foreach (char c in row) {
            if (c is '\u202A' or '\u202B' or '\u202D' or '\u202E')
                open.Push('\u202C');
            else if (c is '\u2066' or '\u2067' or '\u2068')
                open.Push('\u2069');
            else if (c == '\u202C' && open.TryPeek(out char top) && top == c)
                open.Pop();
            else if (c == '\u2069' && open.Contains(c))
                while (open.Pop() != c) { }
        }
        return open.Count;
    }

    [GeneratedRegex(@"\A(---\n[\s\S]*?\n---\n|%%\{init[^\n]*\n)")]
    private static partial Regex Configuration();

    [GeneratedRegex("href=\"")]
    private static partial Regex Url();
}
