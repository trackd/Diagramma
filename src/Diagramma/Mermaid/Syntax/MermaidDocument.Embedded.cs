namespace Diagramma.Mermaid;

/// <summary>Diagrams embedded in this one, and this one's place in the diagram it is embedded in.</summary>
public sealed partial class MermaidDocument {
    /// <summary>Documents of embedded diagrams, kept for the next parse; <see cref="_embeddedCount"/> of them are in use.</summary>
    private List<MermaidDocument>? _embedded;
    private int _embeddedCount;
    /// <summary>The last body read, kept so that parsing the same one again needs no new string.</summary>
    private string _body = string.Empty;
    /// <summary>Where each line of the body starts here and in the host's source.</summary>
    private PooledBuffer<(int Inner, int Outer)> _bodyLines;

    /// <summary>The document whose diagram this one is embedded in, or null.</summary>
    internal MermaidDocument? Host { get; private set; }

    /// <summary>How many blocks this document is inside.</summary>
    internal int EmbeddingDepth { get; private set; }

    /// <summary>Whether this parse found a <c>mermaid id { … }</c> block.</summary>
    internal bool HasEmbeddedDiagrams => Table<EmbeddedDiagramData>().Items.Count > 0;

    /// <summary>The first diagram embedded in this one, at any depth, or this one itself, whose type is not in <paramref name="types"/>; null when all are.</summary>
    internal MermaidDocument? Outside(TypeList types) {
        if (Type is { } type && !types.Has(type))
            return this;
        for (int i = 0; i < _embeddedCount; i++)
            if (_embedded![i].Outside(types) is { } outside)
                return outside;
        return null;
    }

    /// <summary>The document of an embedded diagram by its one-based index, or null for 0.</summary>
    internal MermaidDocument? Embedded(int index) => index > 0 && index <= _embeddedCount ? _embedded![index - 1] : null;

    /// <summary>A document for the next embedded diagram, reset to the body at <paramref name="body"/> of this one's source.</summary>
    internal MermaidDocument Embed(SourceSpan body, out int index) {
        _embedded ??= [];
        if (_embeddedCount == _embedded.Count)
            _embedded.Add(new MermaidDocument());
        MermaidDocument inner = _embedded[_embeddedCount];
        index = ++_embeddedCount;
        inner.ResetEmbedded(this, body);
        return inner;
    }

    private void ResetEmbedded(MermaidDocument host, SourceSpan body) {
        _bodyLines.Clear();
        ReadOnlySpan<char> written = body.Of(host.AuthoredText);
        int common = Parsing.EmbeddedBlocks.CommonIndent(written);
        char[] buffer = ArrayPool<char>.Shared.Rent(Math.Max(1, written.Length));
        int length = 0;
        for (int line = 0; line < written.Length;) {
            int end = Parsing.EmbeddedBlocks.NextLine(written, line);
            int cut = Math.Min(common, Parsing.EmbeddedBlocks.Indent(written[line..end]));
            if (common > 0 || _bodyLines.Count == 0)
                _bodyLines.Add((length, body.Start + line + cut));
            written[(line + cut)..end].CopyTo(buffer.AsSpan(length));
            length += end - line - cut;
            line = end;
        }
        if (_bodyLines.Count == 0)
            _bodyLines.Add((0, body.Start));
        if (!buffer.AsSpan(0, length).SequenceEqual(_body))
            _body = new string(buffer, 0, length);
        ArrayPool<char>.Shared.Return(buffer);
        Reset(_body, _body.AsMemory());
        Host = host;
        EmbeddingDepth = host.EmbeddingDepth + 1;
    }

    /// <summary>
    /// Where <paramref name="span"/> of this document is in the source that was parsed: for an embedded diagram, the source of the
    /// outermost diagram, else the span itself.
    /// </summary>
    public SourceSpan ToOuterSource(SourceSpan span) {
        for (MermaidDocument document = this; document.Host is { } host; document = host)
            span = document.ToHost(span);
        return span;
    }

    /// <summary><paramref name="span"/> in the host's source.</summary>
    internal SourceSpan ToHostSpan(SourceSpan span) => ToHost(span);

    private SourceSpan ToHost(SourceSpan span) {
        if (span.Start > _source.Length)
            return new(span.Start - _source.Length - 1, span.Length); // already the host's: see HostSpan
        int start = ToHost(span.Start);
        return span.IsEmpty ? new(start, 0) : SourceSpan.FromBounds(start, Math.Max(start, ToHost(span.End - 1) + 1));
    }

    private int ToHost(int offset) {
        ReadOnlySpan<(int Inner, int Outer)> lines = _bodyLines.Span;
        int low = 0, high = lines.Length - 1;
        while (low < high) {
            int middle = (low + high + 1) >> 1;
            if (lines[middle].Inner <= offset)
                low = middle;
            else
                high = middle - 1;
        }
        return lines[low].Outer + offset - lines[low].Inner;
    }

    /// <summary>
    /// A span of the host's source as one that this document's <see cref="Text"/> and diagnostics take: past the end of its own
    /// source. An embedded diagram reads its host's configuration this way.
    /// </summary>
    internal SourceSpan HostSpan(SourceSpan span) => new(_source.Length + 1 + span.Start, span.Length);

    /// <summary>The document that a span which may come from <see cref="HostSpan"/> is in, and its place there.</summary>
    internal MermaidDocument Resolve(ref SourceSpan span) {
        MermaidDocument document = this;
        for (; document.Host is { } host && span.Start > document._source.Length; document = host)
            span = new(span.Start - document._source.Length - 1, span.Length);
        return document;
    }

    /// <summary>The characters of configuration that this document's embedded diagrams read: its own and that of its hosts.</summary>
    internal int SharedConfiguration { get; set; }

    /// <summary>Takes the diagnostics of <paramref name="inner"/> that are not here yet, at their place in this source.</summary>
    internal void Adopt(MermaidDocument inner) {
        DiagnosticList from = inner.Said, list = Said;
        for (; from.Adopted < from.Items.Count; from.Adopted++) {
            Diagnostic diagnostic = from.Items[from.Adopted];
            IReadOnlyList<DiagnosticRelatedInformation> related = diagnostic.Related;
            if (related.Count > 0) {
                var mapped = new DiagnosticRelatedInformation[related.Count];
                for (int i = 0; i < mapped.Length; i++)
                    mapped[i] = related[i] with { Span = inner.ToHost(related[i].Span) };
                related = Array.AsReadOnly(mapped);
            }
            if (diagnostic.Code != DiagnosticCode.TooManyDiagnostics && Admit(list, diagnostic.Severity, diagnostic.Code))
                list.Items.Add(diagnostic with { Span = inner.ToHost(diagnostic.Span), Related = related });
        }
    }

    /// <summary>The embedded diagrams of the last parse leave; their documents stay for the next one.</summary>
    private void ResetEmbedding() {
        _embeddedCount = 0;
        SharedConfiguration = 0;
        Host = null;
        EmbeddingDepth = 0;
    }

    private void DisposeEmbedding() {
        ResetEmbedding();
        _bodyLines.Release();
        _body = string.Empty;
        if (_embedded is null)
            return;
        foreach (MermaidDocument inner in _embedded)
            inner.Dispose();
        _embedded = null;
    }
}
