using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace Diagramma.Tests.Mermaid.Generation;

/// <summary>Reads what a builder wrote: the parsed document and every text of the drawing.</summary>
internal static partial class GeneratedDiagram {
    /// <summary>Reused, so that these many documents do not empty the array pools that allocation tests rely on.</summary>
    [ThreadStatic] private static MermaidParserContext? t_context;

    /// <summary>Parses the builder's source, which must have no diagnostic at all. The document is valid until the next call.</summary>
    internal static MermaidDocument Parse(MermaidBuilder builder) {
        MermaidDocument document = (t_context ??= new MermaidParserContext()).ParseReused(builder.ToMermaid());
        Assert.Empty(document.Diagnostics.ToArray());
        return document;
    }

    /// <summary>Parses as <see cref="Parse"/> does, except that a sequence diagram may note that the menus of its participants are not drawn.</summary>
    internal static MermaidDocument ParseLinks(MermaidBuilder builder) {
        MermaidDocument document = (t_context ??= new MermaidParserContext()).ParseReused(builder.ToMermaid());
        bool menus = builder is SequenceBuilder;
        Assert.All(document.Diagnostics.ToArray(), diagnostic => Assert.True(menus && diagnostic is { Severity: DiagnosticSeverity.Info, Code: DiagnosticCode.NotRendered }, diagnostic.ToString()));
        return document;
    }

    internal static List<T> All<T>(MermaidBuilder builder) where T : struct, ISyntaxNode<T> {
        var result = new List<T>();
        foreach (T node in Parse(builder).Descendants<T>())
            result.Add(node);
        return result;
    }

    /// <summary>The texts of the drawing in order as one, without white space, because long texts are drawn line by line.</summary>
    internal static string DrawnText(MermaidBuilder builder) {
        Parse(builder);
        var text = new StringBuilder();
        foreach (Match match in TextElement().Matches(builder.ToSvg()))
            text.Append(WithoutSpace(WebUtility.HtmlDecode(Tag().Replace(match.Value, ""))));
        return text.ToString();
    }

    internal static string WithoutSpace(string text) => string.Concat(text.Where(value => !char.IsWhiteSpace(value) && value != '\u200B'));

    [GeneratedRegex("<text.*?</text>", RegexOptions.Singleline)]
    private static partial Regex TextElement();

    [GeneratedRegex("<[^>]*>")]
    private static partial Regex Tag();
}
