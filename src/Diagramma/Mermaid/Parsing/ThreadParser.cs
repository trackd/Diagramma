namespace Diagramma.Mermaid.Parsing;

/// <summary>
/// This thread's spare <see cref="MermaidParserContext"/>, taken for one drawing. A font, icon or image of the host may draw a diagram itself
/// while the first is laid out: that one finds none here and reads with a context of its own, so neither document is parsed over.
/// </summary>
internal readonly ref struct ThreadParser {
    [ThreadStatic] private static MermaidParserContext? t_spare;

    private readonly MermaidParserContext _context;

    private ThreadParser(MermaidParserContext context) {
        _context = context;
    }

    /// <summary>Takes the context; <see cref="Dispose"/> puts it back once the drawing no longer reads the document.</summary>
    internal static ThreadParser Take() {
        MermaidParserContext context = t_spare ?? new MermaidParserContext();
        t_spare = null;
        return new(context);
    }

    internal MermaidDocument Parse(string source, SecurityProfile? security = null) =>
        security?.Types is { } types ? _context.ParseReused(source, types) : _context.ParseReused(source);

    internal MermaidDocument Parse(ReadOnlySpan<char> source) => _context.ParseReused(source);

    public void Dispose() => t_spare = _context;
}
