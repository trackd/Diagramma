
namespace Diagramma.Mermaid.Parsing;

internal static partial class SceneParser {
    /// <summary>
    /// Parses flowchart source into a new syntax tree. Problems are reported in <see cref="MermaidDocument.Diagnostics"/>
    /// rather than thrown. Dispose the document to return its pooled tables; use <see cref="MermaidParserContext"/> to
    /// parse repeatedly without allocating.
    /// </summary>
    public static MermaidDocument ParseFlowchart(string source) {
        ArgumentNullException.ThrowIfNull(source);
        return ParseFlowchart(source.AsSpan(), source.AsMemory());
    }

    /// <summary>Parses flowchart source into a new syntax tree.</summary>
    public static MermaidDocument ParseFlowchart(ReadOnlySpan<char> source) => ParseFlowchart(source, default);

    private static MermaidDocument ParseFlowchart(ReadOnlySpan<char> source, ReadOnlyMemory<char> owner) {
        var document = new MermaidDocument();
        document.Reset(source, owner);
        Preamble.Parse(document);
        MermaidParserContext.Run(FlowchartParser.Instance, document);
        EmbeddedBlocks.Parse(document, MermaidPipeline.Default);
        return document;
    }

    /// <summary>Parses with <see cref="MermaidPipeline.Default"/> into a new document.</summary>
    public static MermaidDocument Parse(string source, MermaidPipeline? pipeline = null) {
        ArgumentNullException.ThrowIfNull(source);
        return Parse(source.AsSpan(), source.AsMemory(), pipeline);
    }

    /// <summary>Parses with <see cref="MermaidPipeline.Default"/> into a new document.</summary>
    public static MermaidDocument Parse(ReadOnlySpan<char> source, MermaidPipeline? pipeline = null) => Parse(source, default, pipeline);

    private static MermaidDocument Parse(ReadOnlySpan<char> source, ReadOnlyMemory<char> owner, MermaidPipeline? pipeline) {
        var document = new MermaidDocument();
        document.Reset(source, owner);
        Preamble.Parse(document);
        IDiagramParser? parser = (pipeline ?? MermaidPipeline.Default).Find(document);
        if (parser is null) {
            MermaidPipeline.ReportUnknownHeader(document, source);
        }
        else {
            MermaidParserContext.Run(parser, document);
            EmbeddedBlocks.Parse(document, pipeline ?? MermaidPipeline.Default);
        }
        return document;
    }
}
