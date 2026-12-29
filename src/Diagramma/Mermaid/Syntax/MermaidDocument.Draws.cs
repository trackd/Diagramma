namespace Diagramma.Mermaid.Syntax;

/// <summary>
/// The draws of a parsed document. Several threads may each be at one: a draw reads the tables that the parse filled and reports into a
/// list of its own, which <see cref="Diagnostics"/> shows when the draw has ended. All it adds to the document are a table for a type that
/// had none and what it reads of the source's configuration (<see cref="CacheConfiguration"/>): each is added under a lock, read without
/// one once it is whole, and not changed after.
/// </summary>
public sealed partial class MermaidDocument {
    /// <summary>What the parse reported. No draw changes it.</summary>
    private readonly DiagnosticList _parse = new();

    /// <summary>
    /// What <see cref="Diagnostics"/> and <see cref="HasErrors"/> show of the draw that ended last: an array of its own, replaced as a
    /// whole and never written to again; null when that draw said nothing that the parse had not.
    /// </summary>
    private Diagnostic[]? _shown;

    private readonly Lock _additions = new();

    /// <summary>The draw this thread is at.</summary>
    [ThreadStatic] private static Draw? t_draw;
    /// <summary>One that ended, for this thread's next.</summary>
    [ThreadStatic] private static Draw? t_spare;

    private sealed class Draw {
        /// <summary>The outermost document drawn; null once a parse has replaced it.</summary>
        internal MermaidDocument? Root;
        /// <summary>The draw this one runs in: a host's resolver may draw another document.</summary>
        internal Draw? Outer;
        // The documents asked for their diagnostics so far, embedded ones too, and the list of each; past Count, lists to use again.
        internal readonly List<(MermaidDocument? Document, DiagnosticList List)> Lists = [];
        internal int Count;

        internal DiagnosticList Of(MermaidDocument document) {
            for (int i = 0; i < Count; i++) {
                if (Lists[i].Document == document)
                    return Lists[i].List;
            }
            if (Count == Lists.Count)
                Lists.Add((null, new()));
            DiagnosticList list = Lists[Count].List;
            list.Copy(document._parse);
            Lists[Count++] = (document, list);
            return list;
        }
    }

    private MermaidDocument Outermost {
        get {
            MermaidDocument document = this;
            while (document.Host is { } host)
                document = host;
            return document;
        }
    }

    /// <summary>This thread's draw of this document, or of the one it is embedded in.</summary>
    private Draw? Drawing {
        get {
            if (t_draw is null)
                return null;
            MermaidDocument root = Outermost;
            for (Draw? draw = t_draw; draw is not null; draw = draw.Outer) {
                if (draw.Root == root)
                    return draw;
            }
            return null;
        }
    }

    /// <summary>The list this thread reports into: that of its draw, or else the parse's.</summary>
    private DiagnosticList Said => Drawing?.Of(this) ?? _parse;

    /// <summary>Starts a draw of this document, whose list begins with what the parse found. False inside another draw of it on this thread.</summary>
    internal bool StartDraw() {
        if (Drawing is not null)
            return false;
        Draw draw = t_spare ?? new();
        t_spare = null;
        (draw.Root, draw.Outer) = (Outermost, t_draw);
        t_draw = draw;
        _ = draw.Of(this);
        return true;
    }

    /// <summary>Ends the draw that <see cref="StartDraw"/> started, when <paramref name="started"/>, and shows what it reported.</summary>
    internal static void EndDraw(bool started) {
        if (!started)
            return;
        Draw draw = t_draw!;
        t_draw = draw.Outer;
        for (int i = 0; i < draw.Count; i++) {
            (MermaidDocument? document, DiagnosticList list) = draw.Lists[i];
            document?.Show(list.Items.Span);
            list.Clear();
            draw.Lists[i] = (null, list);
        }
        (draw.Root, draw.Outer, draw.Count) = (null, null, 0);
        t_spare = draw;
    }

    private void Show(ReadOnlySpan<Diagnostic> said) {
        if (Volatile.Read(ref _ofConfiguration) is { Length: > 0 } kept)
            said = ConfigurationFirst(said, kept);
        // Drawn again with the same result, the array stays the one that is shown.
        if (said.SequenceEqual(_parse.Items.Span))
            Volatile.Write(ref _shown, null);
        else if (Volatile.Read(ref _shown) is not { } shown || !said.SequenceEqual(shown))
            Volatile.Write(ref _shown, said.ToArray());
    }

    /// <summary>
    /// What a draw says of the configuration, by its place in the source, before what else it says: when it said it depends on which draw,
    /// on which thread, filled the caches.
    /// </summary>
    private Diagnostic[] ConfigurationFirst(ReadOnlySpan<Diagnostic> said, Diagnostic[] kept) {
        int parsed = _parse.Items.Count, count = parsed;
        var ordered = new Diagnostic[said.Length];
        said[..parsed].CopyTo(ordered);
        foreach (Diagnostic diagnostic in said[parsed..]) {
            if (!kept.AsSpan().Contains(diagnostic))
                continue;
            int at = count++;
            for (; at > parsed && ordered[at - 1].Span.Start > diagnostic.Span.Start; at--)
                ordered[at] = ordered[at - 1];
            ordered[at] = diagnostic;
        }
        foreach (Diagnostic diagnostic in said[parsed..]) {
            if (!kept.AsSpan().Contains(diagnostic))
                ordered[count++] = diagnostic;
        }
        return ordered;
    }

    /// <summary>A new parse, or the end of the document. A draw of it on this thread, whose resolver does this, no longer reports here.</summary>
    private void ForgetDraws() {
        for (Draw? draw = t_draw; draw is not null; draw = draw.Outer) {
            if (draw.Root != this)
                continue;
            draw.Root = null;
            for (int i = 0; i < draw.Count; i++)
                draw.Lists[i] = (null, draw.Lists[i].List);
        }
        _shown = null;
        _ofConfiguration = [];
    }

    /// <summary>
    /// What reading the source's configuration reported while a draw filled a cache with it. A later draw finds the cache, so it says this
    /// again from here (<see cref="RepeatConfiguration"/>). Replaced as a whole, under the lock.
    /// </summary>
    private Diagnostic[] _ofConfiguration = [];

    /// <summary>The cache of the configuration in the table of <typeparamref name="T"/> once a draw has filled it, with what that reported; else null.</summary>
    internal SideTable<T>? Filled<T>() where T : struct {
        SideTable<T> table = Table<T>();
        if (!table.Filled)
            return null;
        RepeatConfiguration();
        return table;
    }

    /// <summary>
    /// Until disposed, no other thread fills a cache of the configuration, and what this one reports is kept with the cache it fills. Look
    /// again whether the cache is filled: another thread may have done it by now.
    /// </summary>
    internal ConfigurationCaching CacheConfiguration() => new(this);

    internal readonly ref struct ConfigurationCaching {
        private readonly MermaidDocument? _document;
        private readonly Lock? _held;

        internal ConfigurationCaching(MermaidDocument document) {
            _document = document;
            _held = document.Outermost._additions;
            _held.Enter();
            document.RepeatConfiguration();
            for (MermaidDocument? at = document; at is not null; at = at.Host)
                at.Said.Caching++;
        }

        public void Dispose() {
            if (_held is null)
                return;
            for (MermaidDocument? at = _document; at is not null; at = at.Host)
                at.Said.Caching--;
            _held.Exit();
        }
    }

    private void Add(DiagnosticList list, Diagnostic diagnostic) {
        list.Items.Add(diagnostic);
        if (list.Caching > 0 && list != _parse && !_ofConfiguration.AsSpan().Contains(diagnostic))
            Volatile.Write(ref _ofConfiguration, [.. _ofConfiguration, diagnostic]);
    }

    /// <summary>Reports what filling the caches of the configuration did, where this draw has not said it.</summary>
    internal void RepeatConfiguration() {
        for (MermaidDocument? at = this; at is not null; at = at.Host) {
            Diagnostic[] kept = Volatile.Read(ref at._ofConfiguration);
            if (kept.Length == 0)
                continue;
            DiagnosticList list = at.Said;
            foreach (Diagnostic diagnostic in kept.AsSpan(Math.Min(list.Repeated, kept.Length))) {
                if (!list.Items.Span.Contains(diagnostic) && at.Admit(list, diagnostic.Severity, diagnostic.Code))
                    list.Items.Add(diagnostic);
            }
            list.Repeated = kept.Length;
        }
    }
}
