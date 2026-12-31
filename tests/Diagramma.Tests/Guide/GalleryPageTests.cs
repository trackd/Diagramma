using System.Text;
using System.Text.RegularExpressions;
using Diagramma.Charts;
using Diagramma.Mermaid;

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

    /// <summary>To renew the files: <c>dotnet run --no-cache --file tools/readme/DrawGuide.cs</c>.</summary>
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

    /// <summary>Mermaid's themes and layouts; <c>auto</c> is one of two others, and is named below the pictures' heading.</summary>
    [Fact]
    public void EveryThemeLayoutAndCurve_IsOnTheOptionsPage() {
        string page = GuidePageTests.Page("options.md");
        string[] settings = [.. GuidePictures.Options(page).Select(static option => option.Setting)];
        foreach (MermaidTheme theme in Enum.GetValues<MermaidTheme>().Where(static theme => theme != MermaidTheme.Auto))
            Assert.Contains($"theme: {SourceSettings.NameOf(theme)}", settings);
        Assert.Contains("`auto`", page, StringComparison.Ordinal);
        foreach (string layout in new[] { "layered", "swimlane", "compass", "tidy-tree", "grid" })
            Assert.Contains($"layout: {layout}", settings);
        foreach (MermaidCurve curve in Enum.GetValues<MermaidCurve>())
            Assert.Contains($"flowchart: {{ curve: {curve.ToString().ToLowerInvariant()} }}", settings);
    }

    /// <summary>Each setting does something, and is one that Diagramma knows. What the picture shows by default may be there once.</summary>
    [Fact]
    public void EveryOption_ChangesThePicture() {
        var plain = new PixelLayoutOptions { IncludeSource = false };
        foreach (IGrouping<string, (string File, string Setting, string Source)> group in GuidePictures.Options(GuidePageTests.Page("options.md")).GroupBy(static option => option.Source)) {
            string[] pictures = [.. group.Select(option => Convert.ToHexString(GuidePictures.DrawOption(option.Setting, option.Source, plain)))];
            // Two sections of a flowchart each show the default: round corners, and from top to bottom.
            int defaults = group.Count(static option => option.Setting is "flowchart: { curve: rounded }" or "flowchart TB");
            Assert.Equal(pictures.Length - Math.Max(0, defaults - 1), pictures.Distinct().Count());
            foreach ((_, string setting, string source) in group.Where(static option => option.Setting.Contains(": ", StringComparison.Ordinal) && !option.Setting.StartsWith("scale: ", StringComparison.Ordinal))) {
                using var context = new MermaidParserContext();
                MermaidDocument document = context.Parse(GuidePictures.With(setting, source));
                Assert.NotNull(MermaidDiagram.Arrange(document));
                Assert.True(document.Diagnostics.IsEmpty, $"{setting}: {(document.Diagnostics.IsEmpty ? "" : document.Diagnostics[0].Message)}");
            }
        }
    }

    /// <summary>The site takes its menu from these lines, and fails for a page that has none.</summary>
    [Theory]
    [MemberData(nameof(GuidePageTests.Pages), MemberType = typeof(GuidePageTests))]
    public void TheGuidesIndex_ListsEveryPage(string page) =>
        Assert.True(page == "index.md" || Regex.IsMatch(GuidePageTests.Page("index.md"), $@"^- \[[^\]]+\]\({Regex.Escape(page)}\): .+$", RegexOptions.Multiline), $"index.md does not list {page}");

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
