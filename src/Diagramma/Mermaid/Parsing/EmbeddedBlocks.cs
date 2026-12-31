namespace Diagramma.Mermaid.Parsing;

/// <summary>
/// Embedded diagram blocks, <c>mermaid id["Title"] {</c> … <c>}</c>: Mermaid 13's line rules, which its flowchart and state lexers
/// share, and the parse of the bodies. A host parser adds one <see cref="EmbeddedDiagramData"/> for each block and skips its body;
/// <see cref="Parse(MermaidDocument, MermaidPipeline, TypeList?)"/> reads the bodies when the host's own parse is done, so that the two never hold pooled arrays together.
/// </summary>
internal static class EmbeddedBlocks {
    /// <summary>Mermaid's <c>MAX_BLOCK_DEPTH</c>: a block in the outermost diagram is at level 1.</summary>
    internal const int MaxDepth = 4;
    /// <summary>Blocks in one source, at all levels. Each needs a document with tables of its own. Mermaid has no such limit.</summary>
    internal const int MaxBlocks = 1000;
    /// <summary>
    /// Characters of host configuration that the blocks read together. Each block takes its host's configuration, so the work is their
    /// product. Mermaid has no such limit.
    /// </summary>
    internal const int MaxSharedConfiguration = 4_000_000;

    internal const string Hint = "Write it as `mermaid <id>[\"Title\"] {`, then the diagram, then `}` on its own line.";
    private static readonly SearchValues<char> s_breaks = SearchValues.Create("\r\n");
    /// <summary>What ends the word that Mermaid's message names.</summary>
    private static readonly SearchValues<char> s_wordEnds = SearchValues.Create("{[(;:");

    private static bool IsBlank(char c) => c is ' ' or '\t';

    internal static int Indent(ReadOnlySpan<char> line) {
        int indent = 0;
        while (indent < line.Length && IsBlank(line[indent]))
            indent++;
        return indent;
    }

    /// <summary>The start of the line after the one at <paramref name="at"/>, or the end of the text.</summary>
    internal static int NextLine(ReadOnlySpan<char> text, int at) {
        int end = LineEnd(text, at);
        return end >= text.Length ? text.Length : text[end] == '\r' && end + 1 < text.Length && text[end + 1] == '\n' ? end + 2 : end + 1;
    }

    internal static int LineEnd(ReadOnlySpan<char> text, int at) => text[at..].IndexOfAny(s_breaks) is var found and >= 0 ? at + found : text.Length;

    /// <summary>The indentation that all lines that are not blank share.</summary>
    internal static int CommonIndent(ReadOnlySpan<char> text) {
        int common = int.MaxValue;
        for (int line = 0; line < text.Length && common > 0; line = NextLine(text, line)) {
            ReadOnlySpan<char> content = text[line..LineEnd(text, line)];
            if (!content.IsWhiteSpace())
                common = Math.Min(common, Indent(content));
        }
        return common == int.MaxValue ? 0 : common;
    }

    /// <summary>
    /// The <c>{</c> that ends the block opener <paramref name="line"/> starts with, or -1 when it is none: <c>mermaid</c>, a blank, then
    /// something before the line's last <c>{</c>. Anything else (<c>mermaid["T"]</c>, <c>mermaid --&gt; B</c>) is the host's own syntax.
    /// </summary>
    internal static int Opener(ReadOnlySpan<char> line) {
        if (!line.StartsWith("mermaid") || line.Length < 8 || !IsBlank(line[7]))
            return -1;
        int last = line.Length - 1;
        while (last > 7 && IsBlank(line[last]))
            last--;
        return line[last] == '{' && 7 + Indent(line[7..last]) < last ? last : -1;
    }

    /// <summary>
    /// The start of the line whose <c>}</c> closes the block whose body starts at <paramref name="start"/>, or -1. A line that ends in
    /// <c>{</c> opens a level and one that starts with <c>}</c> closes one; braces in <c>"…"</c> do not count.
    /// </summary>
    /// <param name="text">The host's view, without comment lines and directives.</param>
    /// <param name="start">Where the body starts.</param>
    /// <param name="anySpace">Whether any JavaScript white space may follow the <c>{</c>, as in a state diagram, or only blanks.</param>
    internal static int ClosingLine(ReadOnlySpan<char> text, int start, bool anySpace) {
        int depth = 1;
        for (int line = start; line < text.Length; line = NextLine(text, line)) {
            ReadOnlySpan<char> content = text[line..LineEnd(text, line)];
            content = content[Indent(content)..];
            if (content is ['}', ..] && --depth == 0)
                return line;
            int last = content.Length - 1;
            while (last >= 0 && (anySpace ? JavaScriptWhitespace.IsSpace(content[last]) : IsBlank(content[last])))
                last--;
            if (last >= 0 && content[last] == '{' && content[..last].Count('"') % 2 == 0)
                depth++;
        }
        return -1;
    }

    /// <summary>Adds the block's row under its owner and returns its one-based index.</summary>
    internal static int Add(MermaidDocument document, SourceSpan block, in EmbeddedDiagramData data) {
        int payload = document.Table<EmbeddedDiagramData>().Items.Add(data);
        document.AddRow(SyntaxKind.EmbeddedDiagram, block, data.Owner, payload);
        return payload + 1;
    }

    /// <summary>
    /// Whether <paramref name="data"/>, an <c>@{ … }</c> as written, holds exactly <c>view: collapsed</c>, the key and the value
    /// plain or quoted: the YAML mappings of that one entry that Mermaid reads.
    /// </summary>
    internal static bool IsCollapsedView(ReadOnlySpan<char> data) {
        if (data is not ['@', '{', .. var inner, '}'])
            return false;
        inner = inner.Trim();
        if (!Quoted(ref inner, "view", out bool quoted))
            return false;
        inner = inner.TrimStart();
        // A plain key needs a blank after its colon; a quoted one does not.
        if (inner is not [':', .. var value] || (!quoted && (value.IsEmpty || !char.IsWhiteSpace(value[0]))))
            return false;
        value = value.Trim();
        return Quoted(ref value, "collapsed", out _) && value.IsEmpty;

        static bool Quoted(ref ReadOnlySpan<char> text, string word, out bool quoted) {
            quoted = text is ['"' or '\'', ..];
            int length = word.Length + (quoted ? 2 : 0);
            if (text.Length < length || !text[(quoted ? 1 : 0)..].StartsWith(word) || (quoted && text[length - 1] != text[0]))
                return false;
            text = text[length..];
            return true;
        }
    }

    internal static void Unclosed(MermaidDocument document, SourceSpan opener, ReadOnlySpan<char> id) =>
        document.Report(DiagnosticSeverity.Error, opener, DiagnosticCode.UnclosedEmbeddedDiagram,
            $"The `mermaid {id}` block has no closing `}}`. Add `}}` on its own line to close it.", default);

    internal static void Duplicate(MermaidDocument document, SourceSpan span, ReadOnlySpan<char> id, string other) =>
        document.Report(DiagnosticSeverity.Error, span, DiagnosticCode.DuplicateEmbeddedDiagram,
            $"`{id}` is the id of a `mermaid {id}` block, so {other}.", default);

    /// <summary>
    /// The type a folded block shows, read from its type line alone as Mermaid's detection names it (<c>sequence</c>, <c>c4</c>), or the
    /// first word of that line when no type has it. The rest of the body is never read.
    /// </summary>
    internal static string FoldedType(MermaidDocument host, in EmbeddedDiagramData data) {
        ReadOnlySpan<char> body = data.Body.Of(host.AuthoredText);
        int line = TypeLine(body);
        ReadOnlySpan<char> text = body[line..LineEnd(body, line)].Trim();
        if (text is ['\uFEFF', .. var rest])
            text = rest.TrimStart();
        int end = 0;
        while (end < text.Length && !s_wordEnds.Contains(text[end]) && !char.IsWhiteSpace(text[end]))
            end++;
        ReadOnlySpan<char> word = text[..end];
        if (MermaidPipeline.Miscased(text, out _) is { } header)
            word = header;
        else if (MermaidPipeline.Default.Find(text) is null)
            return word.ToString();
        return word switch {
            "graph" or "flowchart-elk" or "swimlane" or "swimlane-beta" => "flowchart",
            "sequenceDiagram" => "sequence",
            "classDiagram" or "classDiagram-v2" => "class",
            "stateDiagram" or "stateDiagram-v2" => "state",
            "erDiagram" => "er",
            "requirementDiagram" => "requirement",
            "yaml" => "json",
            "treeView-beta" => "treeView",
            _ when word.StartsWith("C4") || word is "c4-beta" => "c4",
            _ when word.EndsWith("-beta") => word[..^5].ToString(),
            _ => word.ToString(),
        };
    }

    /// <summary>The start of the first line that is not blank, a comment, a directive or front matter.</summary>
    private static int TypeLine(ReadOnlySpan<char> body) {
        int line = 0;
        while (line < body.Length) {
            ReadOnlySpan<char> text = body[line..LineEnd(body, line)].Trim();
            if (text is "---" && line == FirstContent(body)) {
                int close = NextLine(body, line);
                while (close < body.Length && body[close..LineEnd(body, close)].Trim() is not "---")
                    close = NextLine(body, close);
                line = NextLine(body, close);
                continue;
            }
            if (!text.IsEmpty && !text.StartsWith("%%"))
                return line;
            line = NextLine(body, line);
        }
        return Math.Min(line, body.Length);
    }

    private static int FirstContent(ReadOnlySpan<char> body) {
        int line = 0;
        while (line < body.Length && body[line..LineEnd(body, line)].IsWhiteSpace())
            line = NextLine(body, line);
        return line;
    }

    /// <summary>Reads the bodies of <paramref name="host"/>'s blocks, and of the blocks in them, with <paramref name="pipeline"/>.</summary>
    internal static void Parse(MermaidDocument host, MermaidPipeline pipeline, TypeList? types = null) {
        if (!host.HasEmbeddedDiagrams)
            return;
        int blocks = 0, shared = MaxSharedConfiguration;
        Parse(host, pipeline, types, ref blocks, ref shared);
    }

    private static void Parse(MermaidDocument host, MermaidPipeline pipeline, TypeList? types, ref int blocks, ref int shared) {
        SideTable<EmbeddedDiagramData> table = host.Table<EmbeddedDiagramData>();
        OutsideBodies(host);
        ThemeReader.ShareConfiguration(host);
        for (int i = 0; i < table.Items.Count; i++) {
            EmbeddedDiagramData data = table.Items[i];
            if (data.Folded)
                continue;
            if (host.EmbeddingDepth == MaxDepth) {
                host.Report(DiagnosticSeverity.Error, data.Opener, DiagnosticCode.EmbeddedDiagramTooDeep,
                    $"The `mermaid {host.Text(data.Id)}` block is nested more than {MaxDepth} deep.", default);
                continue;
            }
            if (++blocks > MaxBlocks || (shared -= host.SharedConfiguration) < 0) {
                host.Error(data.Opener, DiagnosticCode.TooManyEmbeddedDiagrams);
                return;
            }
            MermaidDocument inner = host.Embed(data.Body, out int index);
            table.Items[i].Inner = index;
            Preamble.Parse(inner);
            if (pipeline.Find(inner) is { } parser) {
                if (types is not null && !MermaidParserContext.Reads(parser, types)) {
                    inner.Parser = parser;
                    continue;
                }
                MermaidParserContext.Run(parser, inner);
                if (inner.HasEmbeddedDiagrams)
                    Parse(inner, pipeline, types, ref blocks, ref shared);
            }
            else {
                NoType(inner, host.Text(data.Id));
            }

            host.Adopt(inner);
        }
    }

    /// <summary>At the first line that could have been the type.</summary>
    private static void NoType(MermaidDocument inner, ReadOnlySpan<char> id) {
        ReadOnlySpan<char> text = inner.SourceText;
        int start = Math.Min(inner.BodyStart, text.Length);
        SourceSpan line = SourceLines.Trim(text, start, LineEnd(text, start));
        ReadOnlySpan<char> word = line.Of(text);
        int end = 0;
        while (end < word.Length && !s_wordEnds.Contains(word[end]) && !char.IsWhiteSpace(word[end]))
            end++;
        inner.Report(DiagnosticSeverity.Error, line, DiagnosticCode.EmbeddedDiagramWithoutType,
            $"The `mermaid {id}` block must start with a diagram type, such as `sequenceDiagram`, after any blank lines, comments and front matter"
            + (end > 0 ? $"; `{word[..end]}` is not a diagram type." : "."), default);
    }

    /// <summary>Unlinks the directives that the host recorded inside its blocks: they configure the blocks, which read them again.</summary>
    private static void OutsideBodies(MermaidDocument host) {
        ReadOnlySpan<EmbeddedDiagramData> blocks = host.Table<EmbeddedDiagramData>().Items.Span;
        for (int row = 1, count = host.NodeCount; row < count; row++) {
            if (host.Row(row).Kind != SyntaxKind.Directive || host.Row(row).Parent < 0)
                continue;
            int start = host.Row(row).Span.Start, low = 0, high = blocks.Length;
            while (low < high) {
                int middle = (low + high) >> 1;
                if (blocks[middle].Body.End <= start)
                    low = middle + 1;
                else
                    high = middle;
            }
            if (low < blocks.Length && blocks[low].Body.Start <= start)
                host.Detach(row);
        }
    }
}
