using Diagramma.Layout.Pixels;
using static Diagramma.Mermaid.Parsing.Configuration.ConfigurationNumbers;

namespace Diagramma.Mermaid.Parsing.Configuration;

/// <summary>Tree view icon mappings, which the configuration scan collects; the readers are in <c>TreeViewConfiguration</c>.</summary>
internal static partial class ThemeReader {
    internal enum TreeViewIcon : byte { Missing, None, File, Folder, Unsupported, Invalid }
    internal readonly record struct TreeViewIconMapping(bool Extension, string? Name, TreeViewIcon Icon, SourceSpan Span, string? DecodedReference = null);
}
