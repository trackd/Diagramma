using Diagramma.Mermaid.Diagrams.Flowchart;
using System.Text.Json;

namespace Diagramma.Mermaid.Diagrams.Usecase;

/// <summary>
/// Mermaid 13's use case model builder (v12's <c>UsecaseModelBuilder</c>), replayed over the parsed rows in its order:
/// declarations, relations, metadata, element checks, notes, then <c>class</c> and <c>style</c> targets. Each check that
/// fails is one error and the build goes on. Ids are compared by value: an unquoted name as written, a quoted one with every
/// non-word character as <c>_</c>, kept in a pooled arena so lookups create no strings.
/// The document keeps the builder, with its buffers, for the next parse.
/// </summary>
internal sealed class UsecaseBuilder : SideTable {
    private static readonly SearchValues<char> s_word = SearchValues.Create("0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZ_abcdefghijklmnopqrstuvwxyz");

    private enum Kind : byte { Actor, Usecase, Boundary, Json, Edge }

    private enum Shape : byte { None, Ellipse, Rectangle }

    private enum Geometry : byte { None, Normal, Hollow, Awesome }

    private struct Symbol {
        public SourceSpan Range;
        public Kind Kind;
        public bool Generated;
        /// <summary>The element state of an actor or use case, else -1.</summary>
        public int State;
    }

    /// <summary>An actor, use case or boundary as declared so far. Spans index the source, but <see cref="Parent"/> the arena.</summary>
    private struct State {
        public SourceSpan Range, Label, Stereotype, Icon, Parent;
        public Kind Kind;
        public Shape Shape;
        public Geometry Geometry;
        public sbyte Business;
        public bool Markdown, HasStereotype, HasIcon, HasParent;
    }

    private MermaidDocument _document = null!;
    private char[] _arena = [];
    private int _length;
    private PooledBuffer<SourceSpan> _symbolKeys, _boundaryKeys;
    private PooledBuffer<Symbol> _symbols;
    private PooledBuffer<State> _states, _boundaries;
    private SpanIdTable _symbolTable, _boundaryTable;

    /// <summary>Checks the statements under <paramref name="diagram"/> as Mermaid's builder does, reporting each failure.</summary>
    internal static void Check(MermaidDocument document, int diagram) {
        UsecaseBuilder builder = document.Scratch<UsecaseBuilder>();
        builder.Clear();
        builder._document = document;
        builder.Run(diagram);
    }

    internal override void Clear() {
        _length = 0;
        _symbolKeys.Clear();
        _boundaryKeys.Clear();
        _symbols.Clear();
        _states.Clear();
        _boundaries.Clear();
        _symbolTable.Clear();
        _boundaryTable.Clear();
    }

    internal override void Release() {
        if (_arena.Length > 0)
            ArrayPool<char>.Shared.Return(_arena);
        _arena = [];
        _length = 0;
        _symbolKeys.Release();
        _boundaryKeys.Release();
        _symbols.Release();
        _states.Release();
        _boundaries.Release();
        _symbolTable.Release();
        _boundaryTable.Release();
    }

    private ReadOnlySpan<char> Source => _document.SourceText;

    private ref SyntaxRow Row(int row) => ref _document.Row(row);

    private ref T Data<T>(int row) where T : struct => ref _document.Table<T>().Items[_document.Row(row).Payload];

    private void Fail(SourceSpan span, DiagnosticCode code) => _document.Error(span, code);

    private void Run(int diagram) {
        for (int row = Row(diagram).FirstChild; row >= 0; row = Row(row).NextSibling) {
            switch (Row(row).Kind) {
                case SyntaxKind.UsecaseElement:
                    if (Data<UsecaseElementData>(row).Kind == UsecaseElementKind.Actor || !IsSource(row) || IsExplicit(row))
                        Declare(row, -1);
                    break;
                case SyntaxKind.UsecaseBoundary:
                    Boundary(row);
                    for (int child = Row(row).FirstChild; child >= 0; child = Row(child).NextSibling) {
                        if (Row(child).Kind == SyntaxKind.UsecaseElement)
                            Declare(child, row);
                    }
                    break;
                case SyntaxKind.UsecaseJson:
                    CheckJson(Data<UsecaseJsonData>(row).Body);
                    Unique(Data<UsecaseJsonData>(row).Id, Kind.Json);
                    break;
                case SyntaxKind.UsecaseRelation:
                    if (!Data<UsecaseRelationData>(row).Id.IsEmpty)
                        Unique(Data<UsecaseRelationData>(row).Id, Kind.Edge);
                    if (Target(row) is var target and >= 0 && IsExplicit(target))
                        Declare(target, -1);
                    break;
            }
        }
        int previous = -1;
        for (int row = Row(diagram).FirstChild; row >= 0; previous = row, row = Row(row).NextSibling) {
            if (Row(row).Kind == SyntaxKind.UsecaseRelation)
                Relation(row, previous);
        }
        for (int row = Row(diagram).FirstChild; row >= 0; row = Row(row).NextSibling) {
            if (Row(row).Kind == SyntaxKind.UsecaseAssignment) {
                ref UsecaseAssignmentData data = ref Data<UsecaseAssignmentData>(row);
                Assign(data.Target, data.Quoted, row);
            }
            else if (Row(row).Kind == SyntaxKind.UsecaseBoundary) {
                ref UsecaseBoundaryData data = ref Data<UsecaseBoundaryData>(row);
                Assign(data.Id, data.Quoted, row);
            }
        }
        foreach (ref readonly State state in _states.Span)
            CheckElement(state);
        for (int row = Row(diagram).FirstChild; row >= 0; row = Row(row).NextSibling) {
            switch (Row(row).Kind) {
                case SyntaxKind.UsecaseNote: {
                    SourceSpan target = Data<UsecaseNoteData>(row).Target;
                    int symbol = Find(target, false);
                    if (symbol < 0)
                        Fail(target, DiagnosticCode.InvalidNote);
                    else if (_symbols[symbol].Kind is not (Kind.Actor or Kind.Usecase))
                        Fail(target, DiagnosticCode.InvalidNote);
                    break;
                }
                case SyntaxKind.StyleClassAssignment or SyntaxKind.StyleStatement:
                    Targets(row);
                    break;
            }
        }
    }

    /// <summary>Whether <paramref name="row"/> is read again as the first end of the relation after it.</summary>
    private bool IsSource(int row) {
        int next = Row(row).NextSibling;
        return next >= 0 && Row(next).Kind == SyntaxKind.UsecaseRelation && Row(next).FirstChild >= 0 && Row(Row(next).FirstChild).Span == Row(row).Span;
    }

    private int Target(int relation) {
        int first = Row(relation).FirstChild;
        return first < 0 ? -1 : Row(first).NextSibling;
    }

    /// <summary>A label, metadata or a stereotype: what makes a relation's end a declaration.</summary>
    private bool IsExplicit(int row) {
        ref UsecaseElementData data = ref Data<UsecaseElementData>(row);
        return data.Kind is UsecaseElementKind.Ellipse or UsecaseElementKind.Rectangle || data.HasStereotype || HasChild(row, SyntaxKind.UsecaseMetadata);
    }

    private bool HasChild(int row, SyntaxKind kind) {
        for (int child = Row(row).FirstChild; child >= 0; child = Row(child).NextSibling) {
            if (Row(child).Kind == kind)
                return true;
        }
        return false;
    }

    // ---- ids ----------------------------------------------------------------------------

    /// <summary>Writes the id of <paramref name="name"/> past the arena's end, without keeping it.</summary>
    private Span<char> Stage(SourceSpan name, bool generated) {
        if (_length + name.Length > _arena.Length) {
            char[] next = ArrayPool<char>.Shared.Rent(Math.Max(256, Math.Max(_arena.Length * 2, _length + name.Length)));
            _arena.AsSpan(0, _length).CopyTo(next);
            if (_arena.Length > 0)
                ArrayPool<char>.Shared.Return(_arena);
            _arena = next;
        }
        Span<char> id = _arena.AsSpan(_length, name.Length);
        name.Of(Source).CopyTo(id);
        if (generated) {
            for (Span<char> rest = id; rest.IndexOfAnyExcept(s_word) is var i and >= 0; rest = rest[(i + 1)..])
                rest[i] = '_';
        }
        return id;
    }

    /// <summary>Keeps the id <see cref="Stage"/> wrote last, <paramref name="length"/> characters long.</summary>
    private SourceSpan Keep(int length) {
        var key = new SourceSpan(_length, length);
        _length += length;
        return key;
    }

    private int Find(SourceSpan name, bool generated) => _symbolTable.Find(_arena, Stage(name, generated), _symbolKeys.Span);

    private int AddSymbol(SourceSpan name, bool generated, in Symbol symbol) {
        Stage(name, generated);
        _symbolKeys.Add(Keep(name.Length));
        int index = _symbols.Add(symbol);
        _symbolTable.Add(_arena, index, _symbolKeys.Span);
        return index;
    }

    // ---- declarations -------------------------------------------------------------------

    /// <summary>v12's checks of a declaration against the id's earlier one: another kind, or a generated id on either side.</summary>
    private bool Clash(int symbol, Kind kind, bool generated, SourceSpan range) {
        if (symbol < 0)
            return false;
        ref Symbol origin = ref _symbols[symbol];
        if (origin.Kind == kind && !origin.Generated && !generated)
            return false;
        Fail(range, DiagnosticCode.DuplicateIdentifier);
        return true;
    }

    private void Declare(int row, int boundary) {
        ref UsecaseElementData data = ref Data<UsecaseElementData>(row);
        Kind kind = data.Kind == UsecaseElementKind.Actor ? Kind.Actor : Kind.Usecase;
        int symbol = Find(data.Id, data.Quoted);
        if (Clash(symbol, kind, data.Quoted, data.Id))
            return;
        var draft = new State {
            Kind = kind,
            Range = data.Id,
            Label = data.HasLabel ? data.Label : data.Id,
            Markdown = (data.Form & TextForm.Markdown) != 0,
            Shape = data.Kind switch {
                UsecaseElementKind.Rectangle => Shape.Rectangle,
                UsecaseElementKind.Ellipse => Shape.Ellipse,
                // A use case declared on a line of its own is an ellipse.
                _ when kind == Kind.Usecase && Row(Row(row).Parent).Kind != SyntaxKind.UsecaseRelation && !IsSource(row) => Shape.Ellipse,
                _ => Shape.None,
            },
            Stereotype = data.Stereotype,
            HasStereotype = data.HasStereotype,
            Business = -1,
        };
        SourceSpan parentId = default;
        if (boundary >= 0) {
            ref UsecaseBoundaryData parent = ref Data<UsecaseBoundaryData>(boundary);
            parentId = parent.Id;
            Stage(parent.Id, parent.Quoted);
            (draft.Parent, draft.HasParent) = (Keep(parent.Id.Length), true);
        }
        int state;
        if (symbol < 0) {
            state = _states.Add(draft);
            AddSymbol(data.Id, data.Quoted, new Symbol { Range = data.Id, Kind = kind, Generated = data.Quoted, State = state });
        }
        else {
            state = _symbols[symbol].State;
            Merge(ref _states[state], draft, parentId);
        }
        for (int child = Row(row).FirstChild; child >= 0; child = Row(child).NextSibling) {
            if (Row(child).Kind == SyntaxKind.UsecaseMetadata)
                Property(ref _states[state], child, replace: false);
        }
    }

    /// <summary>
    /// A later declaration of an element: v12's conflict checks, then what it adds. A second boundary is reported at its name,
    /// <paramref name="parentId"/>, as Mermaid does.
    /// </summary>
    private void Merge(ref State existing, in State draft, SourceSpan parentId) {
        if (existing.Markdown != draft.Markdown || !existing.Label.Of(Source).SequenceEqual(draft.Label.Of(Source)))
            Fail(draft.Range, DiagnosticCode.DuplicateIdentifier);
        if (draft.Shape != Shape.None && existing.Shape != Shape.None && draft.Shape != existing.Shape)
            Fail(draft.Range, DiagnosticCode.DuplicateIdentifier);
        if (draft.HasParent && existing.HasParent && !draft.Parent.Of(_arena).SequenceEqual(existing.Parent.Of(_arena)))
            Fail(parentId, DiagnosticCode.DuplicateIdentifier);
        if (draft.HasStereotype && existing.HasStereotype && !draft.Stereotype.Of(Source).SequenceEqual(existing.Stereotype.Of(Source)))
            Fail(draft.Range, DiagnosticCode.DuplicateIdentifier);
        if (existing.Shape == Shape.None)
            existing.Shape = draft.Shape;
        if (!existing.HasParent)
            (existing.Parent, existing.HasParent) = (draft.Parent, draft.HasParent);
        if (!existing.HasStereotype)
            (existing.Stereotype, existing.HasStereotype) = (draft.Stereotype, draft.HasStereotype);
    }

    private void Boundary(int row) {
        ref UsecaseBoundaryData data = ref Data<UsecaseBoundaryData>(row);
        int symbol = Find(data.Id, data.Quoted);
        bool registered = !Clash(symbol, Kind.Boundary, data.Quoted, data.Id);
        var draft = new State { Kind = Kind.Boundary, Range = data.Id, Label = data.HasLabel ? data.Label : data.Id, Markdown = (data.Form & TextForm.Markdown) != 0 };
        int existing = _boundaryTable.Find(_arena, Stage(data.Id, data.Quoted), _boundaryKeys.Span);
        if (existing >= 0) {
            ref State earlier = ref _boundaries[existing];
            if (earlier.Markdown != draft.Markdown || !earlier.Label.Of(Source).SequenceEqual(draft.Label.Of(Source)))
                Fail(data.Id, DiagnosticCode.DuplicateIdentifier);
            return;
        }
        _boundaryKeys.Add(Keep(data.Id.Length));
        _boundaryTable.Add(_arena, _boundaries.Add(draft), _boundaryKeys.Span);
        if (registered && symbol < 0) {
            AddSymbol(data.Id, data.Quoted, new Symbol { Range = data.Id, Kind = Kind.Boundary, Generated = data.Quoted, State = -1 });
        }
    }

    /// <summary>A JSON table's object: Mermaid reads it as it parses, and reports where the text stops being JSON.</summary>
    private void CheckJson(SourceSpan body) {
        ReadOnlySpan<char> text = body.Of(Source);
        byte[] bytes = ArrayPool<byte>.Shared.Rent(Encoding.UTF8.GetByteCount(text));
        try {
            int length = Encoding.UTF8.GetBytes(text, bytes);
            var reader = new Utf8JsonReader(bytes.AsSpan(0, length), new JsonReaderOptions { MaxDepth = 32 });
            try {
                while (reader.Read()) {
                }
            }
            catch (JsonException exception) {
                // The reader counts lines and bytes; the source counts characters.
                int line = (int)(exception.LineNumber ?? 0), start = 0;
                for (; line > 0 && bytes.AsSpan(start, length - start).IndexOf((byte)'\n') is var newline and >= 0; line--)
                    start += newline + 1;
                int at = Math.Min(start + (int)(exception.BytePositionInLine ?? 0), length);
                int offset = body.Start + Encoding.UTF8.GetCharCount(bytes.AsSpan(0, at));
                Fail(new SourceSpan(Math.Min(offset, body.End - 1), 1), DiagnosticCode.InvalidJson);
            }
        }
        finally {
            ArrayPool<byte>.Shared.Return(bytes);
        }
    }

    /// <summary>A JSON table or an edge id: its id may be declared once only.</summary>
    private void Unique(SourceSpan name, Kind kind) {
        if (Find(name, false) >= 0) {
            Fail(name, DiagnosticCode.DuplicateIdentifier);
            return;
        }
        AddSymbol(name, false, new Symbol { Range = name, Kind = kind, State = -1 });
    }

    // ---- relations ----------------------------------------------------------------------

    private void Relation(int row, int previous) {
        ref UsecaseRelationData data = ref Data<UsecaseRelationData>(row);
        int source = Row(row).FirstChild, target = Target(row);
        if (source < 0 || target < 0)
            return;
        // The source's classes and metadata are on the row that read it first.
        bool actor = previous >= 0 && Row(previous).Kind == SyntaxKind.UsecaseElement && Data<UsecaseElementData>(previous).Kind == UsecaseElementKind.Actor;
        Kind from = End(source, previous >= 0 && Row(previous).Kind == SyntaxKind.UsecaseElement ? previous : source, actor);
        Kind to = End(target, target, false);
        bool fits = from is Kind.Actor or Kind.Usecase or Kind.Json;
        if (!fits || to is not (Kind.Actor or Kind.Usecase or Kind.Json)) {
            Fail(Data<UsecaseElementData>(fits ? target : source).Id, DiagnosticCode.InvalidEdge);
            return;
        }
        bool wrong = data.Kind switch {
            UsecaseRelationKind.Include or UsecaseRelationKind.Extend => from != Kind.Usecase || to != Kind.Usecase,
            UsecaseRelationKind.Generalization => from is not (Kind.Actor or Kind.Usecase) || from != to,
            // Only a point, a reversed point or no marker at all joins a JSON table.
            _ => (from == Kind.Json || to == Kind.Json) && (data.Start, data.End) is not ((FlowchartArrowHead.None, FlowchartArrowHead.Arrow) or (FlowchartArrowHead.Arrow, FlowchartArrowHead.None) or (FlowchartArrowHead.None, FlowchartArrowHead.None)),
        };
        if (wrong) {
            // Mermaid reports a relation of the wrong kinds at its arrow.
            ReadOnlySpan<char> text = Source;
            int arrow = Row(source).Span.End, end = Row(row).Span.End;
            while (arrow < end && text[arrow] is ' ' or '\t')
                arrow++;
            Fail(SourceSpan.FromBounds(arrow, end), DiagnosticCode.InvalidEdge);
        }
    }

    /// <summary>v12's <c>resolveEndpoint</c>: the kind of what the end names; a name nothing declares becomes a use case.</summary>
    private Kind End(int row, int written, bool declares) {
        ref UsecaseElementData data = ref Data<UsecaseElementData>(row);
        if (HasChild(written, SyntaxKind.StyleClassReference) && !declares && !IsExplicit(written))
            Fail(data.Id, DiagnosticCode.InvalidIdentifier);
        int symbol = Find(data.Id, data.Quoted);
        if (symbol >= 0)
            return _symbols[symbol].Kind;
        int state = _states.Add(new State { Kind = Kind.Usecase, Range = data.Id, Label = data.HasLabel ? data.Label : data.Id, Shape = Shape.Ellipse, Business = -1 });
        AddSymbol(data.Id, data.Quoted, new Symbol { Range = data.Id, Kind = Kind.Usecase, Generated = data.Quoted, State = state });
        return Kind.Usecase;
    }

    // ---- metadata -----------------------------------------------------------------------

    /// <summary>A standalone <c>Id@{ … }</c>, or a boundary's own: it resolves once every declaration is known.</summary>
    private void Assign(SourceSpan target, bool quoted, int row) {
        if (!HasChild(row, SyntaxKind.UsecaseMetadata))
            return;
        int symbol = Find(target, quoted);
        if (symbol < 0) {
            Fail(target, DiagnosticCode.InvalidIdentifier);
            return;
        }
        Kind kind = _symbols[symbol].Kind;
        for (int child = Row(row).FirstChild; child >= 0; child = Row(child).NextSibling) {
            if (Row(child).Kind != SyntaxKind.UsecaseMetadata)
                continue;
            ref UsecaseMetadataData property = ref Data<UsecaseMetadataData>(child);
            ReadOnlySpan<char> key = property.Key.Of(Source), value = property.Value.Of(Source);
            bool valid = kind switch {
                Kind.Actor or Kind.Usecase => Property(ref _states[_symbols[symbol].State], child, replace: true),
                // A boundary of another declaration's id has the boundary's own metadata.
                Kind.Boundary => key is "type" && value is "rect" or "package",
                Kind.Edge => key is "animate" ? Flag(property, out _) : key is "animation" && !Flag(property, out _) && value is "fast" or "slow",
                _ => false,
            };
            if (!valid && kind is not (Kind.Actor or Kind.Usecase))
                Fail(property.Key, DiagnosticCode.InvalidAttributes);
        }
    }

    /// <summary>An unquoted <c>true</c> or <c>false</c>.</summary>
    private bool Flag(in UsecaseMetadataData property, out bool value) {
        ReadOnlySpan<char> text = property.Value.Of(Source);
        value = text is "true";
        return text is "true" or "false" && !Quoted(property.Value);
    }

    private bool Quoted(SourceSpan value) => value.Start > 0 && Source[value.Start - 1] is '"' or '\'';

    /// <summary>
    /// <c>type</c>, <c>icon</c> or <c>business</c> of an actor, <c>business</c> of a use case. A declaration may not change what
    /// an earlier one set; a standalone <c>Id@{ … }</c> (<paramref name="replace"/>) may. Reports an invalid one; whether it was valid.
    /// </summary>
    private bool Property(ref State state, int row, bool replace) {
        ref UsecaseMetadataData property = ref Data<UsecaseMetadataData>(row);
        ReadOnlySpan<char> key = property.Key.Of(Source), value = property.Value.Of(Source);
        bool flag = Flag(property, out bool on);
        bool conflict = false;
        if (key is "business" && flag) {
            sbyte business = on ? (sbyte)1 : (sbyte)0;
            conflict = !replace && state.Business >= 0 && state.Business != business;
            if (!conflict)
                state.Business = business;
        }
        else if (state.Kind == Kind.Actor && key is "type" && !flag && value is "normal" or "hollow" or "awesome") {
            Geometry geometry = value switch { "normal" => Geometry.Normal, "hollow" => Geometry.Hollow, _ => Geometry.Awesome };
            conflict = !replace && state.Geometry != Geometry.None && state.Geometry != geometry;
            if (!conflict)
                state.Geometry = geometry;
        }
        else if (state.Kind == Kind.Actor && key is "icon" && !flag) {
            conflict = !replace && state.HasIcon && !state.Icon.Of(Source).SequenceEqual(value);
            if (!conflict)
                (state.Icon, state.HasIcon) = (property.Value, true);
        }
        else {
            Fail(property.Key, DiagnosticCode.InvalidAttributes);
            return false;
        }
        if (conflict)
            Fail(property.Key, DiagnosticCode.DuplicateIdentifier);
        return true;
    }

    /// <summary>What cannot be drawn together: an icon with a type, a business actor drawn otherwise, a business rectangle.</summary>
    private void CheckElement(in State state) {
        bool wrong = state.Kind == Kind.Actor
            ? (state.HasIcon && state.Geometry is not (Geometry.None or Geometry.Normal)) || (state.Business == 1 && (state.HasIcon || state.Geometry == Geometry.Awesome))
            : state.Shape == Shape.Rectangle && state.Business == 1;
        if (wrong)
            Fail(state.Range, DiagnosticCode.InvalidAttributes);
    }

    /// <summary>The targets of <c>class A,B c</c> and <c>style A …</c>: each must name something declared.</summary>
    private void Targets(int row) {
        ReadOnlySpan<char> source = Source;
        int at = Row(row).Span.Start;
        while (at < source.Length && s_word.Contains(source[at]))
            at++;
        bool list = Row(row).Kind == SyntaxKind.StyleClassAssignment;
        while (true) {
            while (at < source.Length && source[at] is ' ' or '\t')
                at++;
            int start = at;
            while (at < source.Length && s_word.Contains(source[at]))
                at++;
            if (at == start)
                return;
            var name = SourceSpan.FromBounds(start, at);
            if (Find(name, false) < 0)
                Fail(name, DiagnosticCode.InvalidIdentifier);
            while (at < source.Length && source[at] is ' ' or '\t')
                at++;
            if (!list || at >= source.Length || source[at] != ',')
                return;
            at++;
        }
    }
}
