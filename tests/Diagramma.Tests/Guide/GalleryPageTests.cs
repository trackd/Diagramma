using System.Text;
using System.Text.RegularExpressions;
using Diagramma.Charts;

namespace Diagramma.Tests.Guide;

/// <summary>docs/guide/gallery*.md and options.md: everything is there, and every picture is what its source draws.</summary>
[Collection(PicturesWithSource.Name)]
public sealed partial class GalleryPageTests {
    [GeneratedRegex(@"^\| (?<type>[^|`]+?) \| `", RegexOptions.Multiline)]
    private static partial Regex Type();

    [GeneratedRegex(@"^### (?<name>.+)$", RegexOptions.Multiline)]
    private static partial Regex Heading();

    [GeneratedRegex(@"\]\((?<page>gallery-[a-z]+\.md)#(?<anchor>[\w-]+)\)")]
    private static partial Regex GalleryLink();

    private static string Gallery => string.Concat(Directory.GetFiles(GuidePageTests.Folder, "gallery-*.md").Select(GuidePageTests.Read));

    private static string Anchor(string heading) => string.Concat(heading.ToLowerInvariant().Where(static c => char.IsLetterOrDigit(c) || c is ' ' or '-')).Replace(' ', '-');

    /// <summary>To renew the files: <c>dotnet run --file tools/readme/DrawGuide.cs</c>.</summary>
    [Fact]
    public void EveryPicture_IsWhatItsSourceDraws() {
        SortedDictionary<string, byte[]> pictures = GuidePictures.Draw(GuidePageTests.Folder);
        Assert.Equal(pictures.Keys, GuidePictures.Files(GuidePageTests.Folder).Order(StringComparer.Ordinal));
        foreach ((string name, byte[] drawn) in pictures) {
            byte[] file = File.ReadAllBytes(Path.Combine(GuidePageTests.Folder, name));
            if (name.EndsWith(".png", StringComparison.Ordinal)) {
                // How well a PNG is packed depends on the runtime, so only its size in pixels counts: the 8 bytes after the header's name.
                Assert.True(drawn.AsSpan(16, 8).SequenceEqual(file.AsSpan(16, 8)), $"{name} has another size: run tools/readme/DrawGuide.cs");
                continue;
            }
            // The picture of the type `info` is the version, which a release changes.
            bool version = name.StartsWith("images/gallery/info-", StringComparison.Ordinal);
            Assert.True(version ? drawn.AsSpan().StartsWith("<svg"u8) : Text(drawn) == Text(file), $"{name} is not what its source draws: run tools/readme/DrawGuide.cs");
        }

        static string Text(byte[] svg) => Encoding.UTF8.GetString(svg).ReplaceLineEndings("\n");
    }

    [Fact]
    public void EveryType_IsInTheGallery() {
        HashSet<string> shown = [.. Heading().Matches(Gallery).Select(static heading => heading.Groups["name"].Value)];
        string[] types = [.. Type().Matches(GuidePageTests.Page("diagram-types.md")).Select(static type => type.Groups["type"].Value)];
        Assert.True(types.Length >= 35);
        Assert.DoesNotContain(types, type => !shown.Contains(type));
    }

    [Fact]
    public void EveryKindOfChart_IsInTheGallery() {
        string page = GuidePageTests.Page("gallery-charts.md");
        foreach (ChartKind kind in Enum.GetValues<ChartKind>())
            Assert.Contains($"ChartKind.{kind},", page, StringComparison.Ordinal);
        foreach (string chart in GalleryCharts.All.Keys)
            Assert.Contains($"images/gallery/{chart}-light.svg", page, StringComparison.Ordinal);
    }

    [Fact]
    public void TheIndex_LeadsToEveryPicture() {
        HashSet<string> places = [.. Directory.GetFiles(GuidePageTests.Folder, "gallery-*.md")
            .SelectMany(static path => Heading().Matches(GuidePageTests.Read(path)).Select(heading => $"{Path.GetFileName(path)}#{Anchor(heading.Groups["name"].Value)}"))];
        HashSet<string> links = [.. GalleryLink().Matches(GuidePageTests.Page("gallery.md")).Select(static link => $"{link.Groups["page"].Value}#{link.Groups["anchor"].Value}")];
        Assert.Equal(places.Order(), links.Order());
    }

    /// <summary>The code of the charts is on the page as it is in <see cref="GalleryCharts"/>.</summary>
    [Theory]
    [InlineData("GalleryLine")]
    [InlineData("GalleryArea")]
    [InlineData("GalleryBars")]
    [InlineData("GalleryStacked")]
    [InlineData("GalleryHorizontal")]
    [InlineData("GalleryStep")]
    [InlineData("GalleryScatter")]
    [InlineData("GalleryHistogram")]
    [InlineData("GalleryDataPie")]
    [InlineData("GalleryMixed")]
    [InlineData("GallerySparkline")]
    public void EveryChartsCode_IsOnThePage(string example) => GuidePageTests.Matches("gallery-charts.md", example, "");
}
