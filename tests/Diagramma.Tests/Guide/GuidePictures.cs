using System.Runtime.CompilerServices;
using System.Text;
using System.Text.RegularExpressions;
using Diagramma.Charts;
using Diagramma.Layout;
using Diagramma.Mermaid;

namespace Diagramma.Tests.Guide;

/// <summary>
/// The pictures of the gallery and of the options page, each drawn from the source that the page shows. The tests compare them with the
/// files, and <c>dotnet run --no-cache --file tools/readme/DrawGuide.cs</c> writes the files.
/// </summary>
/// <remarks>
/// In a gallery, a picture's source is the first <c>text</c> block below it, before the next heading; without one, it is the chart of its name in
/// <see cref="GalleryCharts"/>. On the options page, a table has a setting above each picture: the picture is the last <c>text</c> block above
/// the table, with that setting.
/// </remarks>
internal static partial class GuidePictures {
    /// <summary>The width that the gallery's pictures should fit.</summary>
    internal const int Width = 760;

    private static readonly string[] s_folders = ["images/gallery", "images/options"];

    /// <summary>The settings of the options page that are C#, each under its text.</summary>
    private static readonly Dictionary<string, PixelLayoutOptions> s_options = new(StringComparer.Ordinal);

    static GuidePictures() {
        Add(new() { Background = 0xFFF8E1 });
        Add(new() { NodeSpacing = 20 });
        Add(new() { NodeSpacing = 100 });
        Add(new() { RankSpacing = 25 });
        Add(new() { RankSpacing = 100 });
        Add(new() { WrapWidth = 70 });
        Add(new() { Width = 700 });
        Add(new() { Width = 400 });

        static void Add(PixelLayoutOptions options, [CallerArgumentExpression(nameof(options))] string code = "") => s_options.Add(code["new() { ".Length..^" }".Length], options);
    }

    [GeneratedRegex(@"!\[[^\]]*\]\((?<file>images/gallery/(?<name>[\w-]+)-(?<theme>light|dark)\.svg)\)")]
    private static partial Regex GalleryPicture();

    [GeneratedRegex(@"^```text\n(?<text>.*?)\n```$", RegexOptions.Multiline | RegexOptions.Singleline)]
    private static partial Regex TextBlock();

    [GeneratedRegex(@"^\|(?<settings>.+)\|\n\|[-|]+\|\n\|(?<pictures>.*images/options/.*)\|$", RegexOptions.Multiline)]
    private static partial Regex OptionTable();

    [GeneratedRegex(@"^!\[[^\]]+\]\((?<file>images/options/[\w-]+\.(?:svg|png))\)$")]
    private static partial Regex OptionPicture();

    /// <summary>Every picture that the pages show, by its path in the folder of the guide.</summary>
    internal static SortedDictionary<string, byte[]> Draw(string guide) {
        var pictures = new SortedDictionary<string, byte[]>(StringComparer.Ordinal);
        foreach (string path in Directory.GetFiles(guide, "gallery-*.md"))
            Gallery(File.ReadAllText(path).ReplaceLineEndings("\n"), pictures);
        string options = Path.Combine(guide, "options.md");
        if (File.Exists(options)) {
            foreach ((string file, string setting, string source) in Options(File.ReadAllText(options).ReplaceLineEndings("\n")))
                pictures.Add(file, DrawOption(setting, source, new()));
        }
        return pictures;
    }

    /// <summary>The files there are, named as in <see cref="Draw"/>.</summary>
    internal static IEnumerable<string> Files(string guide) => s_folders
        .Where(folder => Directory.Exists(Path.Combine(guide, folder)))
        .SelectMany(folder => Directory.GetFiles(Path.Combine(guide, folder)).Select(file => $"{folder}/{Path.GetFileName(file)}"));

    /// <summary>The Mermaid text of a picture in a gallery, or null for a chart that has none.</summary>
    internal static string? SourceOf(string page, int picture) {
        int end = page.IndexOf("\n### ", picture, StringComparison.Ordinal);
        Match text = TextBlock().Match(page, picture, (end < 0 ? page.Length : end) - picture);
        return text.Success ? text.Groups["text"].Value : null;
    }

    private static void Gallery(string page, SortedDictionary<string, byte[]> pictures) {
        foreach (Match picture in GalleryPicture().Matches(page)) {
            DiagramTheme theme = picture.Groups["theme"].Value == "dark" ? DiagramTheme.Dark : DiagramTheme.Default;
            if (SourceOf(page, picture.Index) is { } source) {
                pictures.Add(picture.Groups["file"].Value, Encoding.UTF8.GetBytes(MermaidDiagram.ToSvg(source, theme, Width)));
            }
            else {
                (Func<ChartModel> chart, int width, int height) = GalleryCharts.All[picture.Groups["name"].Value];
                pictures.Add(picture.Groups["file"].Value, Encoding.UTF8.GetBytes(chart().ToSvg(theme, width, height)));
            }
        }
    }

    /// <summary>The pictures of the options page, each with the setting above it and the diagram it changes.</summary>
    internal static IEnumerable<(string File, string Setting, string Source)> Options(string page) {
        foreach (Match table in OptionTable().Matches(page)) {
            string source = TextBlock().Matches(page[..table.Index])[^1].Groups["text"].Value;
            string[] settings = Cells(table.Groups["settings"].Value), files = Cells(table.Groups["pictures"].Value);
            for (int i = 0; i < settings.Length; i++) {
                Match picture = OptionPicture().Match(files[i]);
                if (!picture.Success || settings[i] is not ['`', .., '`'])
                    throw new InvalidDataException($"{settings[i]} and {files[i]} are no setting and picture.");
                yield return (picture.Groups["file"].Value, settings[i].Trim('`'), source);
            }
        }

        static string[] Cells(string row) => row.Split('|', StringSplitOptions.TrimEntries);
    }

    /// <summary>The diagram with the setting; <paramref name="layout"/> is for what a setting of the diagram leaves open.</summary>
    internal static byte[] DrawOption(string setting, string source, PixelLayoutOptions layout) {
        if (setting.StartsWith("scale: ", StringComparison.Ordinal))
            return MermaidDiagram.ToPng(source, scale: int.Parse(setting.AsSpan("scale: ".Length), System.Globalization.CultureInfo.InvariantCulture));
        return Encoding.UTF8.GetBytes(setting.Contains(" = ", StringComparison.Ordinal)
            ? MermaidDiagram.ToSvg(source, layout: s_options[setting] with { IncludeSource = layout.IncludeSource })
            : MermaidDiagram.ToSvg(With(setting, source), layout: layout));
    }

    /// <summary>The source with one line more: another first line, a title, or a line of its <c>config</c>.</summary>
    internal static string With(string setting, string source) {
        if (setting.StartsWith("flowchart ", StringComparison.Ordinal))
            return setting + source[source.IndexOf('\n', StringComparison.Ordinal)..];
        return setting.StartsWith("title: ", StringComparison.Ordinal) ? $"---\n{setting}\n---\n{source}" : $"---\nconfig:\n  {setting}\n---\n{source}";
    }
}
