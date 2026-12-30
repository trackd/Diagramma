using Diagramma.Mermaid.Parsing;

namespace Diagramma.Mermaid.Diagrams.Json;

/// <summary>Pipeline entry for JSON and YAML data diagrams.</summary>
internal sealed class JsonParser : IDiagramParser, IConfiguredDiagram, ISceneLowering, IPixelLowering {
    internal static JsonParser Instance { get; } = new();
    private JsonParser() { }

    private static readonly DiagramProfile ConfigurationProfile = new() {
        Family = DiagramFamily.Json,
        SvgSection = "json",
        UseMaxWidth = static document => ThemeReader.HasConfiguration(document) ? ThemeReader.JsonGeometry(document).UseMaxWidth : null,
        ThemeOption = JsonAppearance.IsOption,
    };

    DiagramProfile IConfiguredDiagram.Profile(MermaidDocument document) => ConfigurationProfile;

    /// <inheritdoc/>
    public DiagramType Type => DiagramType.Json;

    string[] IDiagramParser.Headers => ["json", "json-beta", "yaml", "yaml-beta"];

    /// <summary>
    /// Mermaid 13's <c>/^\s*json(?:-beta)?(?![\w-])/</c> and its YAML twin (diagram-json parser/detect.ts): the keyword
    /// may run into other text, as in <c>json:</c>, which the parser then rejects after the keyword.
    /// </summary>
    public bool CanParse(ReadOnlySpan<char> header) => Keyword(header, "json") > 0 || Keyword(header, "yaml") > 0;

    /// <summary>
    /// The length of <paramref name="word"/> or <paramref name="word"/><c>-beta</c> at the start of
    /// <paramref name="line"/> when no word character or <c>-</c> follows it, else 0.
    /// </summary>
    internal static int Keyword(ReadOnlySpan<char> line, string word) {
        if (!line.StartsWith(word, StringComparison.Ordinal))
            return 0;
        int beta = line[word.Length..].StartsWith("-beta", StringComparison.Ordinal) ? word.Length + 5 : 0;
        return beta > 0 && Ends(line, beta) ? beta : Ends(line, word.Length) ? word.Length : 0;

        static bool Ends(ReadOnlySpan<char> line, int at) => at == line.Length || !(char.IsAsciiLetterOrDigit(line[at]) || line[at] is '_' or '-');
    }

    /// <summary>
    /// Where the text after the header keyword starts, when anything but blanks and a <c>%%</c> comment follows it on its
    /// line (Mermaid 13 reports "the header stands alone on its line" there), else -1.
    /// </summary>
    internal static int Trailing(ReadOnlySpan<char> line, int keyword) {
        ReadOnlySpan<char> rest = SyntaxReader.WithoutComment(line[keyword..]);
        int blank = 0;
        while (blank < rest.Length && rest[blank] is ' ' or '\t')
            blank++;
        return blank == rest.Length ? -1 : keyword + blank;
    }
    void IDiagramParser.Parse(MermaidDocument document) {
        if (document.SourceText[document.BodyStart..].StartsWith("yaml"))
            YamlSyntaxParser.Parse(document);
        else
            JsonSyntaxParser.Parse(document);
    }

    bool ISceneLowering.Lower(MermaidDocument document, int width, CultureInfo? culture, DateTime? now, out TextScene? scene) => JsonLowering.Lower(document, width, out scene);

    bool IPixelLowering.Lower(MermaidDocument document, in LayoutSettings options, string? caption, out PixelSceneBuilder scene, out System.Numerics.Vector2 size) =>
        JsonLowering.Lower(document, options, caption, out scene, out size);
}
