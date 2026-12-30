using System.Text;
using Diagramma.Layout;
using Diagramma.Mermaid;
using Diagramma.Rendering;

namespace Diagramma.Cli.Commands;

/// <summary>Draws a file: <c>diagramma flow.mmd -o flow.svg</c>. The options are mmdc's, and a few more.</summary>
internal static class DrawCommand {
    internal static readonly Option
        Input = new("input", 'i'), Output = new("output", 'o'), Theme = new("theme", 't'), Background = new("backgroundColor", 'b'), Config = new("configFile", 'c'),
        Scale = new("scale", 's'), OutputFormat = new("outputFormat", 'e'), Artefacts = new("artefacts", 'a'), SvgId = new("svgId", 'I'), Jobs = new("jobs", 'j'),
        Size = new("size"), Width = new("width", 'w'), Height = new("height", 'H'), Charset = new("charset"), Version = new("version", 'V', IsFlag: true),
        Puppeteer = new("puppeteerConfigFile", 'p'), NoFonts = new("no-font-embed", IsFlag: true), NoSource = new("no-source", IsFlag: true);

    /// <summary>The options of every command that draws one picture.</summary>
    internal static readonly Option[] Drawing = [Output, Theme, Background, Config, Scale, OutputFormat, SvgId, Size, Width, Charset, NoSource, Option.Quiet, Option.Security];

    private static readonly Option[] s_options = [
        Input, .. Drawing, Artefacts, Jobs, Height, Version, Puppeteer, NoFonts, Option.Help,
        new("cssFile", 'C', Refusal: "Diagramma has no style sheets. Change colours with themeVariables in the file of --configFile."),
        new("pdfPaperFormat", Refusal: NoPdf),
        new("pdfFit", 'f', IsFlag: true, Refusal: NoPdf),
        new("iconPacks", Refusal: NoIcons),
        new("iconPacksNamesAndUrls", Refusal: NoIcons),
    ];

    private const string NoPdf = "Diagramma does not write PDF. Write an SVG, which other programs turn into a PDF.",
        NoIcons = "the command line has no icon packs. A C# program can give icons with PixelLayoutOptions.IconResolver.",
        StandardInput = "stdin";

    internal static int Run(ReadOnlySpan<string> words, Shell shell) {
        Arguments given = Arguments.Read(words, s_options);
        if (given.Has(Option.Help)) {
            shell.Write(HelpText.Draw);
            return Tool.Good;
        }
        if (given.Has(Version)) {
            shell.WriteLine(Tool.Version);
            return Tool.Good;
        }
        if (given.Has(Input) ? given.Operands.Count > 0 : given.Operands.Count > 1)
            throw new ToolException($"One file at a time: '{Names.Clean(given.Operands[^1])}' is one too many. 'diagramma docs' takes several.");
        // A file behind -i is handled as mmdc does: what is left out names a file.
        bool isMmdc = given.Has(Input);
        string? input = given[Input] ?? given.Operands.FirstOrDefault();
        // A run without a word would wait for ever where nothing is piped in and nothing says so.
        if (input is null && (words.IsEmpty || !shell.HasInput)) {
            shell.Error.Write(HelpText.Draw);
            return Tool.Unusable;
        }
        input ??= "-";
        if (given.Has(Puppeteer))
            shell.Warn($"{Puppeteer} changes nothing: Diagramma draws without a browser.");
        if (given.Has(Height))
            shell.Warn($"{Height} changes nothing: a drawing is as high as it needs.");
        _ = given.Number(Jobs, 1, int.MaxValue);
        bool isMarkdown = input != "-" && Markdown.IsMarkdown(input);
        string name = input == "-" ? StandardInput : input;
        string? text = isMarkdown ? SourceFile.Read(input) : null;
        SourceText[] sources = text is not null ? [.. Markdown.Diagrams(text).Select(block => new SourceText(name, block.Source, block))]
            : [input == "-" ? SourceFile.ReadDiagram(shell.Input, name) : SourceFile.ReadDiagram(input)];
        return Write(sources, given, shell, isMmdc ? input == "-" ? "out" : input : null, text);
    }

    /// <summary>Draws and writes to where the options say.</summary>
    /// <param name="sources">The diagrams: one, or those of a Markdown file.</param>
    /// <param name="given">What the user asked for.</param>
    /// <param name="shell">Where it goes without a file.</param>
    /// <param name="otherwise">Without --output: the start of the name of the file; null for the terminal.</param>
    /// <param name="markdown">The Markdown that the diagrams are from.</param>
    internal static int Write(SourceText[] sources, Arguments given, Shell shell, string? otherwise = null, string? markdown = null) {
        shell.IsQuiet = given.Has(Option.Quiet);
        DrawSettings settings = Settings(given);
        bool isMarkdown = markdown is not null;
        string? target = given[Output];
        Format? format = given.OneOf(OutputFormat, "svg", "png", "txt", "text", "sixel", "kitty", "iterm2", "pdf", "mmd") switch {
            null => null,
            "svg" => Format.Svg,
            "png" => Format.Png,
            "sixel" => Format.Sixel,
            "kitty" => Format.Kitty,
            "iterm2" => Format.ITerm2,
            "mmd" => Format.Mermaid,
            "pdf" => throw new ToolException(NoPdf),
            _ => Format.Text,
        };
        // The text of a diagram that Diagramma made, or that a picture holds; any other is there already.
        bool isGenerated = sources is [{ IsGenerated: true } or { IsFromPicture: true }];
        if (format == Format.Mermaid && !isGenerated)
            throw new ToolException($"{OutputFormat}: mmd is for diagrams that Diagramma makes, as 'diagramma projects' does, and for pictures that hold their source.");
        if (target is null && otherwise is not null)
            target = $"{otherwise}.{Ending(format ?? Format.Svg)}";
        if (given.Has(Artefacts) && !(isMarkdown && target is not (null or "-")))
            throw new ToolException($"{Artefacts} is for a Markdown file with an --output.");

        if (target is null or "-")
            return Print(sources, format ?? (target is null || otherwise is null ? null : Format.Svg), settings, shell, isPiped: target == "-" || !shell.IsTerminal);

        bool intoMarkdown = Markdown.IsMarkdown(target);
        if (intoMarkdown && !isMarkdown)
            throw new ToolException("Only a Markdown file can be written as Markdown.");
        format ??= intoMarkdown ? Format.Svg : Path.GetExtension(target).ToUpperInvariant() switch {
            ".SVG" => Format.Svg,
            ".PNG" => Format.Png,
            ".TXT" => Format.Text,
            ".MMD" when isGenerated => Format.Mermaid,
            ".PDF" => throw new ToolException(NoPdf),
            _ => throw new ToolException($"The ending of '{Names.Clean(target)}' names no format: use .svg, .png, .txt or, for Markdown, .md, or say it with --outputFormat."),
        };
        if (format is Format.Sixel or Format.Kitty or Format.ITerm2 || intoMarkdown && format == Format.Text)
            throw new ToolException($"{OutputFormat}: '{given[OutputFormat]}' cannot be written to '{Names.Clean(target)}'.");
        string folder = Path.GetDirectoryName(Path.GetFullPath(target))!;
        if (!Directory.Exists(folder))
            throw new ToolException($"There is no folder '{Names.Clean(folder)}'.");
        return markdown is not null ? WriteMarkdown(markdown, sources, target, given[Artefacts], format.Value, intoMarkdown, settings, shell)
            : WriteOne(sources[0], target, format.Value, settings, shell);
    }

    private static int WriteOne(SourceText source, string target, Format format, DrawSettings settings, Shell shell) {
        using var drawer = new Drawer(settings, shell.Error);
        if (drawer.Draw(source, format) is not { } drawing)
            return Tool.Mistake;
        File.WriteAllBytes(target, drawing.Bytes);
        shell.Say(target);
        return Tool.Good;
    }

    /// <summary>Draws to the terminal, or to whoever reads from the run.</summary>
    private static int Print(SourceText[] sources, Format? asked, DrawSettings settings, Shell shell, bool isPiped) {
        // Nobody who reads from a pipe expects a terminal's pictures.
        TerminalPicture? picture = asked is null && !isPiped && sources.Length > 0 ? shell.Pictures() : null;
        Format format = asked ?? picture?.Protocol switch {
            Imaging.ImageProtocol.Sixel => Format.Sixel,
            Imaging.ImageProtocol.Kitty => Format.Kitty,
            Imaging.ImageProtocol.ITerm2 => Format.ITerm2,
            _ => Format.Text,
        };
        if (format == Format.Png && !isPiped)
            throw new ToolException("A terminal does not show PNG. Name a file with --output.");
        if (sources.Length > 1 && format is Format.Svg or Format.Png)
            throw new ToolException($"'{Names.Clean(sources[0].Name)}' has {sources.Length} diagrams, which do not fit into one picture. Name a file with --output.");
        if (sources.Length == 0)
            shell.Warn("The Markdown has no Mermaid diagram.");
        if (settings.Columns is null && !isPiped)
            settings = settings with { Columns = shell.Columns };
        if (picture is { CellHeight: > 0 } known)
            settings = settings with { Terminal = known, Layout = settings.Layout with { Width = settings.Layout.Width ?? shell.Columns * known.Cell.Width } };
        using var drawer = new Drawer(settings, shell.Error);
        int code = Tool.Good;
        using TerminalConsole.Restore restore = isPiped || format is not (Format.Sixel or Format.Kitty or Format.ITerm2) ? default : TerminalConsole.TakeSequences();
        for (int i = 0; i < sources.Length; i++) {
            if (drawer.Draw(sources[i], format) is not { } drawing) {
                code = Tool.Mistake;
                continue;
            }
            if (i > 0)
                shell.WriteLine("");
            shell.Write(drawing.Bytes);
        }
        return code;
    }

    /// <summary>Draws each diagram of a Markdown file to a picture with a number, and writes the Markdown with the pictures in their places.</summary>
    private static int WriteMarkdown(string text, SourceText[] sources, string target, string? artefacts, Format format, bool intoMarkdown, DrawSettings settings, Shell shell) {
        string folder = artefacts ?? Path.GetDirectoryName(target) ?? "", stem = Path.GetFileNameWithoutExtension(target);
        var pictures = new List<(string Path, Drawing Drawing)>();
        using var drawer = new Drawer(settings, shell.Error);
        foreach (SourceText source in sources) {
            if (drawer.Draw(source, format) is { } drawing)
                pictures.Add((Path.Combine(folder, $"{stem}-{pictures.Count + 1}.{Ending(format)}"), drawing));
        }
        // All or nothing: a Markdown with some of its pictures is of no use.
        if (pictures.Count < sources.Length)
            return Tool.Mistake;
        if (pictures.Count > 0 && artefacts is not null)
            Directory.CreateDirectory(artefacts);
        foreach ((string path, Drawing drawing) in pictures) {
            File.WriteAllBytes(path, drawing.Bytes);
            shell.Say(path);
        }
        if (sources.Length == 0)
            shell.Say("The Markdown has no Mermaid diagram.");
        if (intoMarkdown) {
            string home = Path.GetDirectoryName(Path.GetFullPath(target))!;
            File.WriteAllText(target, Replace(text, sources, [.. pictures.Select(picture => Image(picture.Drawing, Path.GetRelativePath(home, Path.GetFullPath(picture.Path))))]), Shell.Utf8);
            shell.Say(target);
        }
        return Tool.Good;
    }

    private static string Image(Drawing drawing, string path) {
        string alt = string.IsNullOrEmpty(drawing.Description) ? "diagram" : OneLine(drawing.Description);
        string url = "./" + path.Replace('\\', '/').Replace(" ", "%20", StringComparison.Ordinal).Replace("(", "%28", StringComparison.Ordinal).Replace(")", "%29", StringComparison.Ordinal);
        string title = string.IsNullOrEmpty(drawing.Title) ? "" : $" \"{Escaped(OneLine(drawing.Title), "\"\\")}\"";
        return $"![{Escaped(alt, "[]\\")}]({url}{title})";

        static string OneLine(string text) => string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

        static string Escaped(string text, string marks) => string.Concat(text.Select(c => marks.Contains(c, StringComparison.Ordinal) ? $"\\{c}" : $"{c}"));
    }

    /// <summary>The Markdown with an image in the place of each block. The rest of it stays as it is, the ends of its lines too.</summary>
    private static string Replace(string text, SourceText[] sources, string[] images) {
        var written = new StringBuilder();
        int next = 0;
        for (int line = 0, at = 0; at < text.Length; line++) {
            int end = at + text.AsSpan(at).IndexOfAny('\r', '\n');
            if (end < at)
                end = text.Length;
            int after = Math.Min(text.Length, end + (text.AsSpan(end).StartsWith("\r\n") ? 2 : 1));
            MarkdownBlock? block = next < sources.Length ? sources[next].Block : null;
            if (block is null || line < block.Line)
                written.Append(text, at, after - at);
            else if (line == block.EndLine)
                written.Append(block.Prefix).Append(images[next++]).Append(text, end, after - end);
            at = after;
        }
        return written.ToString();
    }

    private static string Ending(Format format) => format switch { Format.Svg => "svg", Format.Png => "png", Format.Mermaid => "mmd", _ => "txt" };

    internal static DrawSettings Settings(Arguments given) {
        SecurityProfile? security = given.OneOf(Option.Security, nameof(SecurityProfile.Standard), nameof(SecurityProfile.Strict), nameof(SecurityProfile.Stricter)) switch {
            null => null,
            nameof(SecurityProfile.Strict) => SecurityProfile.Strict,
            nameof(SecurityProfile.Stricter) => SecurityProfile.Stricter,
            _ => SecurityProfile.Standard,
        };
        int? size = given.Number(Size, 1, 16384), width = given.Number(Width, 1, 100_000);
        var layout = new PixelLayoutOptions { Security = security, Width = width ?? size, Background = Page(given[Background]), IncludeSource = !given.Has(NoSource) };
        if (given[Theme] is { } theme)
            layout = layout with { DefaultTheme = ThemeNamed(theme) };
        var settings = new DrawSettings {
            Layout = layout,
            Scale = given.Has(Scale) ? ScaleOf(given[Scale]!) : null,
            Size = size,
            Columns = width,
            SvgId = given[SvgId],
            Charset = given.OneOf(Charset, "unicode", "ascii") switch { null => null, "ascii" => CellCharset.Ascii, _ => CellCharset.Unicode },
        };
        if (given[Config] is not { } file)
            return settings;
        if (security is { UseSourceConfig: false })
            throw new ToolException($"{Config} changes nothing with --security {given[Option.Security]}, which takes no settings.");
        string json = SourceFile.Read(file);
        using var editor = new Editor.DiagramEditor();
        return editor.Apply("flowchart LR", Editor.DiagramEdit.AddConfig(json)).Error is { } error ? throw new ToolException($"{Names.Clean(file)}: {Names.Clean(error)}")
            : settings with { Config = json, ConfigFile = Names.Clean(file) };
    }

    private static int ScaleOf(string text) =>
        double.TryParse(text, System.Globalization.NumberStyles.AllowDecimalPoint, System.Globalization.CultureInfo.InvariantCulture, out double scale) && scale is >= 1 and <= 8 && scale == Math.Floor(scale) ? (int)scale
            : throw new ToolException($"{Scale} is a whole number from 1 to 8, not '{Names.Clean(text)}'.");

    private static RgbaColor? Page(string? text) => text is null ? null
        : text.Equals("transparent", StringComparison.OrdinalIgnoreCase) ? RgbaColor.Transparent
        : Colors.TryRead(text, out int rgb) ? new(rgb)
        : throw new ToolException($"{Background}: '{Names.Clean(text)}' is not a colour. Write it as '#ff8800', '#f80', transparent or a CSS name such as orange.");

    internal static DiagramTheme ThemeNamed(string name) {
        string[] known = [.. Enum.GetNames<MermaidTheme>().Where(static name => name != nameof(MermaidTheme.Auto)).Select(MermaidName)];
        return DiagramTheme.FromMermaid(known.FirstOrDefault(theme => theme.Equals(name, StringComparison.OrdinalIgnoreCase)) ?? throw new ToolException(
            $"There is no theme '{Names.Clean(name)}'. {(Names.Nearest(name, known) is { } near ? $"Did you mean '{near}'? " : "")}There are: {string.Join(", ", known)}."))!;

        // As Mermaid 13 names it: ReduxDarkColor is redux-dark-color.
        static string MermaidName(string name) =>
            string.Concat(name.Select(static (letter, i) => i > 0 && char.IsAsciiLetterUpper(letter) ? $"-{char.ToLowerInvariant(letter)}" : $"{char.ToLowerInvariant(letter)}"));
    }
}
