using System.Numerics;
using System.Text.Json;
using static Diagramma.Layout.Cells.GraphLayout;
using static Diagramma.Mermaid.Parsing.Styles.StyleDirectives;
using static Diagramma.Mermaid.Parsing.Tokens.SyntaxReader;

namespace Diagramma.Mermaid.Diagrams.Usecase;

/// <summary>Use case diagrams in pixels: actors, use cases and tables as nodes of a layered graph, and boundaries around them.</summary>
internal sealed class UsecaseLayout {
    private enum Kind : byte { Reference, Actor, UseCase, Boundary, Json, Relation }

    /// <summary>What all the mentions of one id say together.</summary>
    private sealed class Symbol(string id) {
        internal readonly string Id = id;
        internal Kind Kind;
        internal SourceSpan Span;
        internal string? Label, Stereotype, Parent, Type, Icon;
        internal bool Rectangle, Business, Declared, Blank;
        internal List<string[]>? Rows;
        /// <summary>The label's styled lines in pixels, or null for plain text.</summary>
        internal List<PixelTextLine>? Runs;
        internal int Index = -1;
        internal bool Animate;
        /// <summary>A relation's <c>animation</c>, the seconds of a run (<see cref="StrokePattern.AnimationSeconds"/>); 0 for none.</summary>
        internal byte Seconds;
    }

    private readonly MermaidDocument _document;
    private readonly Dictionary<string, Symbol> _symbols = new(StringComparer.Ordinal);
    private readonly List<Symbol> _order = [];
    /// <summary>Whether the labels' styles are read too: a drawing in pixels, not in cells.</summary>
    private bool _pixels;
    private bool? _markdown;
    /// <summary>The styled labels of the boxes and then of the relations, each in order (<see cref="PixelRichLabel"/>).</summary>
    private List<PixelRichLabel>? _rich;

    private UsecaseLayout(MermaidDocument document) {
        _document = document;
    }

    internal static bool Arrange(MermaidDocument document, in LayoutSettings options, string? caption, out PixelSceneBuilder scene, out Vector2 size) {
        scene = new PixelSceneBuilder(options.DrawnOnce);
        size = default;
        if (new UsecaseLayout(document).Arrange(options) is not { } graph)
            return false;
        using LayeredGraph layout = graph.Graph;
        size = graph.Draw(scene, caption);
        return true;
    }

    /// <summary>
    /// Mermaid 13's text output (diagram-usecase's ascii.ts): the same graph laid out in cells, an actor as the three-line figure with
    /// its labels under it, a use case as a box (rounded for an oval), a JSON table as a key/value box, a note as a box on a dotted
    /// line to what it is about, and a boundary as a frame.
    /// </summary>
    internal static bool Arrange(MermaidDocument document, int width, out TextScene? scene) {
        scene = null;
        if (document.HasErrors)
            return false;
        var layout = new UsecaseLayout(document);
        var styles = new StyleRegistry(lenient: true);
        string direction = "LR";
        if (!layout.Read(styles, ref direction))
            return false;
        var nodes = new List<Node>();
        bool groups = false;
        foreach (Symbol symbol in layout._order) {
            if (symbol.Kind == Kind.Relation)
                continue;
            if (!layout.Check(symbol))
                return false;
            symbol.Index = nodes.Count;
            groups |= symbol.Kind == Kind.Boundary;
            string label = symbol.Label ?? symbol.Id;
            var node = new Node(symbol.Id) {
                Label = symbol.Stereotype is null ? label : string.Concat("«", symbol.Stereotype, "»\n", label),
                Shape = symbol.Kind switch {
                    Kind.Boundary => ShapeKind.Cluster,
                    Kind.Json => ShapeKind.Entity,
                    Kind.Actor => ShapeKind.Actor,
                    _ => symbol.Rectangle ? ShapeKind.Rectangle : ShapeKind.RoundedRectangle,
                },
                Figure = symbol.Kind == Kind.Actor,
                UseCase = symbol.Kind == Kind.UseCase,
                SourceSpan = symbol.Span,
            };
            // A table's rows follow its name, a line each (GraphLayout.TableHeader).
            if (symbol.Rows is { Count: > 0 } rows) {
                node.Table = rows;
                node.Label += new string('\n', rows.Count);
            }
            nodes.Add(node);
        }
        layout.Parents(nodes);
        var edges = new List<Edge>();
        var notes = new List<Note>();
        if (!layout.Connect(styles, edges, notes, default, out SourceSpan keyword))
            return false;
        for (int index = 0; index < edges.Count; index++) {
            Edge edge = edges[index];
            edges[index] = edge with {
                // A circle, a cross or a generalization's hollow triangle is an end drawn in the arrowhead's cell, as on a flowchart's edge.
                Arrow = edge.ToMarker is not (null or EdgeMarker.None),
                FromArrow = edge.FromMarker is not (null or EdgeMarker.None),
                ToMark = CellMark(edge.ToMarker),
                FromMark = CellMark(edge.FromMarker),
                FromMarker = null,
                ToMarker = null,
            };
        }
        foreach (Note note in notes) {
            edges.Add(new Edge(nodes.Count, layout._symbols[note.Target].Index, string.Empty, false, true));
            nodes.Add(new Node(string.Concat("note-", note.Target)) { Label = note.Text });
        }
        // Mermaid 13 writes no text for an empty diagram.
        if (nodes.Count == 0)
            return document.FailEmpty();
        styles.Apply(nodes);
        if (!MermaidLimits.FitsCellLayout(document, nodes.Count))
            return false;
        return (groups
            ? ArrangeCompound(nodes, edges, direction.AsMemory(), document.SourceMemory, MermaidLimits.TextColumns(width), out scene)
            : GraphLayout.Arrange(nodes, edges, direction.AsMemory(), document.SourceMemory, MermaidLimits.TextColumns(width), out scene)) || layout.Fail(keyword, DiagnosticCode.LayoutFailed);
    }

    private bool Fail(SourceSpan span, DiagnosticCode code, in Cap cap = default) {
        _document.Error(span, code, cap);
        return false;
    }

    private PixelGraph? Arrange(in LayoutSettings options) {
        UsecaseConfiguration.UsecaseMetrics geometry = UsecaseConfiguration.UsecaseGeometry(_document);
        (LabelFont? actorFamily, LabelFont? usecaseFamily) = UsecaseConfiguration.UsecaseFamilies(_document, options);
        PixelFontOverride? actorFont = geometry.ActorFontSize.HasValue || geometry.ActorWeight.HasValue || actorFamily.HasValue
            ? new(geometry.ActorFontSize, actorFamily, geometry.ActorWeight) : null;
        PixelFontOverride? usecaseFont = geometry.FontSize.HasValue || geometry.Weight.HasValue || usecaseFamily.HasValue
            ? new(geometry.FontSize, usecaseFamily, geometry.Weight) : null;
        var styles = new StyleRegistry(lenient: true, hostEntries: options.MaxStyleEntries);
        string direction = "LR";
        _pixels = true;
        if (!Read(styles, ref direction))
            return null;

        var nodes = new List<Node>();
        var edges = new List<Edge>();
        int boundaryIndex = 0;
        foreach (Symbol symbol in _order) {
            if (symbol.Kind != Kind.Relation && !Check(symbol))
                return null;
        }
        foreach (Symbol symbol in ByKind()) {
            symbol.Index = nodes.Count;
            string label = symbol.Label ?? symbol.Id;
            SceneStyle style = styles.Resolve(symbol.Id);
            // Mermaid 13 outlines actors and use cases 2 px, boundaries and JSON tables 1 px in every theme (render/metrics.ts DRAW).
            byte outline = style.StrokeWidth ?? (byte)(symbol.Kind is Kind.Actor or Kind.UseCase ? 2 : 1);
            // Actors and use cases take their slot under `rotate`, where the theme has a palette at all; a boundary has a counter of its own under
            // both schemes, and a JSON table no slot (diagram-usecase render/paint.ts).
            bool rotate = geometry.ColorScheme == UsecaseConfiguration.UsecaseColorScheme.Rotate && options.Theme is not { ReduxColorSlots: false } && symbol.Kind is Kind.Actor or Kind.UseCase;
            // An authored role variable (usecaseActorBkg, usecaseBkg, usecaseBoundaryBkg and their borders) beats the role's
            // fallback and palette slot, and a class or style beats it.
            UsecaseThemeColors role = options.Theme?.Usecase ?? default;
            (int? roleFill, int? roleStroke) = symbol.Kind switch {
                Kind.Actor => (role.ActorFill, role.ActorStroke),
                Kind.UseCase => (role.UseCaseFill, role.UseCaseStroke),
                Kind.Boundary => (role.BoundaryFill, role.BoundaryStroke),
                _ => (null, null),
            };
            if (role.Text is { } ink && symbol.Kind is Kind.Actor or Kind.UseCase or Kind.Json)
                style = new SceneStyle { Color = TextColor.Of(ink) }.Merge(style);
            if (roleFill is not null || roleStroke is not null)
                style = new SceneStyle { Stroke = roleStroke is { } s ? TextColor.Of(s) : default, Fill = roleFill is { } f ? TextColor.Of(f) : default }.Merge(style);
            // Role colours from palette slots only where the theme writes a palette (diagram-usecase theme/table.ts slot()).
            if (rotate || options.Theme is { ReduxColorSlots: true }) {
                SceneStyle defaults = rotate ? Slot(options.Theme, nodes.Count) : symbol.Kind switch {
                    // A dark theme's slots have no fill: a boundary's is usecaseBoundaryBkg, the theme's clusterBkg.
                    Kind.Boundary => Slot(options.Theme, boundaryIndex++) is var slot && options.Theme is { IsDark: true } dark ? slot with { Fill = TextColor.Of(dark.ClusterFill) } : slot,
                    Kind.Actor => Slot(options.Theme, 5),
                    Kind.UseCase => Slot(options.Theme, 1),
                    _ => default,
                };
                if (rotate && options.Theme?.ReduxColorSlots != true)
                    defaults = new() { Stroke = defaults.Stroke };
                style = defaults.Merge(style);
            }
            nodes.Add(new Node(symbol.Id) {
                Label = symbol.Stereotype is null ? label : "«" + symbol.Stereotype + "»\n" + label,
                Shape = symbol.Kind switch {
                    Kind.Boundary => ShapeKind.Cluster,
                    Kind.Json => ShapeKind.Entity,
                    Kind.Actor => symbol.Icon is not null ? PixelShapes.ActorIcon : symbol.Type switch { "hollow" => PixelShapes.ActorHollow, "awesome" => PixelShapes.ActorAwesome, _ => PixelShapes.Actor },
                    _ => symbol.Rectangle ? ShapeKind.Rectangle : PixelShapes.Ellipse,
                },
                Style = style with { StrokeWidth = outline },
                Ast = !AstNames.On ? null : symbol.Kind switch { Kind.Actor => new("actor:", symbol.Id), Kind.Json => new("json:", symbol.Id), _ => null },
                Table = symbol.Rows,
                Slash = symbol.Business,
                Tab = symbol.Kind == Kind.Boundary && symbol.Type == "package",
                // Mermaid 13 holds a use case's label block at least minNodeWidth (120) wide and wraps it at wrappingWidth (120);
                // an oval adds its 20 px inset each side and a rectangle 16 (diagram-usecase layout/metrics.ts, prepare.ts).
                MinPixelWidth = symbol.Kind == Kind.UseCase ? (geometry.MinimumWidth ?? 120) + (symbol.Rectangle ? 32 : 40) : symbol.Kind == Kind.Json ? geometry.MinimumWidth ?? 120 : 0,
                // Its stereotype, or the empty line of a label with nothing in it that can be drawn: a label written empty has none.
                HeaderLines = symbol.Stereotype is not null || symbol.Blank ? 1 : 0,
                PixelFont = symbol.Kind == Kind.Actor ? actorFont : symbol.Kind == Kind.UseCase ? usecaseFont : null,
                // usecase.wrappingWidth (default 120) wraps use case and actor labels; a boundary's title is wrapped at 200 (layout/metrics.ts titleWrap).
                PixelWrapWidth = symbol.Kind is Kind.Actor or Kind.UseCase ? MathF.Max(1, geometry.WrapWidth ?? 120) : symbol.Kind == Kind.Boundary ? 200 : 0,
                SourceSpan = symbol.Span,
            });
        }
        StyleLabels(nodes);
        Parents(nodes);
        var notes = new List<Note>();
        if (!Connect(styles, edges, notes, LineRoles(options.Theme), out SourceSpan keyword))
            return null;
        // Mermaid 13's use case sizes in every theme; the base font is the theme's fontSize (16 px classic, 14 redux).
        var hostDefaults = new LayoutSettings();
        float fontSize = options.Theme?.Tokens.FontSize ?? 16;
        LayoutSettings layout = options with {
            Font = fontSize == 16 ? options.Font : options.Font with { Size = MathF.Max(1, options.Font.Size * (fontSize / 16)) },
            Margin = options.Margin == hostDefaults.Margin ? 20 : options.Margin,
        };
        // `usecase.nodeSpacing` runs across the flow, `rankSpacing` along it (diagram-usecase layout/prepare.ts layered spacing).
        layout = layout with {
            RankSpacing = geometry.RankSpacing ?? layout.RankSpacing,
            NodeSpacing = geometry.NodeSpacing ?? layout.NodeSpacing,
            Margin = geometry.Margin ?? layout.Margin
        };
        // `classDef default` styles a note too, which no class reaches (diagram-usecase layout/prepare.ts noteView).
        if (styles.Resolve(string.Empty) is var common && common != default) {
            for (int n = 0; n < notes.Count; n++)
                notes[n] = notes[n] with { Style = common };
        }
        // A note is never a member of a boundary (Mermaid 13 layout/notes.ts), even when its target is: it sits beside
        // the boundary, not in it.
        int[]? noteParents = notes.Count == 0 ? null : new int[notes.Count];
        if (noteParents is not null)
            Array.Fill(noteParents, -1);
        // Usecase draws S-curves unless its curve keys name a stepped one (Mermaid 13's USECASE_CURVE, curveRouting).
        (EdgeCurve? curve, EdgeRouting routing) = ThemeReader.TypeRouting(_document, curvedByDefault: true);
        PixelGraph? graph = Place(notes);
        if (graph is null) {
            MermaidLimits.FailLayout(_document, keyword);
            return null;
        }
        if (notes.Count > 0) {
            int[] targets = new int[notes.Count];
            for (int n = 0; n < targets.Length; n++)
                targets[n] = _symbols[notes[n].Target].Index;
            if (UsecaseNotes.Away(graph, notes, targets) is { } away && Place(UsecaseNotes.Turned(notes, away)) is { } again
                && (UsecaseNotes.Away(again, notes, targets)?.Count ?? 0) < away.Count) {
                graph = again;
            }
        }
        MermaidLimits.ReportSimplified(_document, graph.Graph.Simplified);
        graph.Curve = curve;
        return graph;

        PixelGraph? Place(List<Note> placed) {
            return PixelGraph.Arrange(nodes, edges, placed, direction, layout, responsiveLayout: true, usecaseDiagram: true, richLabels: _rich, noteParents: noteParents, routing: routing,
            notePadding: 10, noteMinWidth: geometry.MinimumWidth ?? 120, noteWrapWidth: MathF.Max(1, geometry.WrapWidth ?? 120));
        }
    }

    /// <summary>Declarations first, as they decide what the ends of relations are wherever they are written; then metadata.</summary>
    private bool Read(StyleRegistry styles, ref string direction) {
        for (int row = 1; row < _document.NodeCount; row++) {
            var node = new SyntaxNode(_document, row);
            SourceSpan span = _document.Row(row).Span;
            bool valid = true;
            switch (_document.Row(row).Kind) {
                case SyntaxKind.UsecaseDirection:
                    direction = DiagramDirections.Keyword(new UsecaseDirection(node).Direction);
                    break;
                case SyntaxKind.StyleClassDefinition or SyntaxKind.StyleClassAssignment or SyntaxKind.StyleStatement:
                    valid = styles.Parse(_document.Text(span)) || Fail(span, styles.LimitExceeded ? DiagnosticCode.StyleLimitExceeded : DiagnosticCode.InvalidStyle, styles.Over);
                    break;
                case SyntaxKind.UsecaseElement:
                    valid = Element(styles, new UsecaseElement(node));
                    break;
                case SyntaxKind.UsecaseBoundary: {
                    var boundary = new UsecaseBoundary(node);
                    Symbol symbol = Find(Id(boundary.Id, boundary.IsQuoted), span);
                    // A boundary written again with the same title is the same boundary, with the members of both
                    // (diagram-usecase parser/build.ts collectBoundary); another title was refused when it was read.
                    if (symbol is { Kind: Kind.Boundary, Declared: true }) {
                        valid = Classes(styles, node, symbol);
                        break;
                    }
                    valid = Declare(symbol, Kind.Boundary, span, once: true) && Text(boundary.HasTitle ? boundary.Title : boundary.Id, boundary.TitleForm, boundary.TitleSpan, out symbol.Label, out symbol.Runs, name: !boundary.HasTitle && !boundary.IsQuoted);
                    valid = valid && Classes(styles, node, symbol);
                    break;
                }
                case SyntaxKind.UsecaseJson: {
                    var json = new UsecaseJson(node);
                    Symbol symbol = Find(json.Id.ToString(), span);
                    valid = Declare(symbol, Kind.Json, span, once: true);
                    symbol.Label = symbol.Id;
                    symbol.Rows = [];
                    valid = valid && Rows(json, symbol.Rows);
                    valid = valid && Classes(styles, node, symbol);
                    break;
                }
                case SyntaxKind.UsecaseRelation when new UsecaseRelation(node) is { IdSpan.IsEmpty: false } relation:
                    valid = Declare(Find(relation.Id.ToString(), span), Kind.Relation, relation.IdSpan, once: true);
                    break;
            }
            if (!valid)
                return false;
        }
        // Then metadata, which may be about what is declared later.
        for (int row = 1; row < _document.NodeCount; row++) {
            if (_document.Row(row).Kind != SyntaxKind.UsecaseMetadata)
                continue;
            var metadata = new UsecaseMetadata(new SyntaxNode(_document, row));
            SyntaxNode owner = metadata.Node.Parent;
            string id = owner.Kind switch {
                SyntaxKind.UsecaseElement => Id(new UsecaseElement(owner).Id, new UsecaseElement(owner).IsQuoted),
                SyntaxKind.UsecaseBoundary => Id(new UsecaseBoundary(owner).Id, new UsecaseBoundary(owner).IsQuoted),
                _ => Id(new UsecaseAssignment(owner).Target, owner.Data<UsecaseAssignmentData>().Quoted),
            };
            if (!_symbols.TryGetValue(id, out Symbol? symbol)) {
                Fail(owner.Span, DiagnosticCode.InvalidIdentifier);
                return false;
            }
            if (!Apply(symbol, metadata))
                return false;
        }
        return true;
    }

    /// <summary>A reference is a use case; an actor's type and a use case's shape must suit <c>business</c>.</summary>
    private bool Check(Symbol symbol) {
        if (symbol.Kind == Kind.Reference)
            symbol.Kind = Kind.UseCase;
        if (symbol.Kind == Kind.Actor && (symbol.Type ?? "normal") is not ("normal" or "hollow") && symbol.Business)
            return Fail(symbol.Span, DiagnosticCode.InvalidAttributes);
        return symbol.Kind != Kind.UseCase || !symbol.Rectangle || !symbol.Business || Fail(symbol.Span, DiagnosticCode.InvalidAttributes);
    }

    private void Parents(List<Node> nodes) {
        foreach (Symbol symbol in _order) {
            if (symbol.Index >= 0 && symbol.Parent is { } parent)
                nodes[symbol.Index].Parent = _symbols[parent].Index;
        }
    }

    /// <summary>The relations, as edges, and the notes, in source order; <paramref name="keyword"/> is the header word.</summary>
    private bool Connect(StyleRegistry styles, List<Edge> edges, List<Note> notes, in UsecaseThemeColors role, out SourceSpan keyword) {
        keyword = default;
        for (int row = 1; row < _document.NodeCount; row++) {
            var node = new SyntaxNode(_document, row);
            switch (_document.Row(row).Kind) {
                case SyntaxKind.UsecaseDiagram: {
                    // "usecase" or "usecase-beta": the header word.
                    int start = _document.Row(row).Span.Start;
                    keyword = new(start, _document.SourceText[start..].StartsWith("usecase-beta", StringComparison.Ordinal) ? "usecase-beta".Length : "usecase".Length);
                    break;
                }
                case SyntaxKind.UsecaseRelation:
                    if (!Relation(new UsecaseRelation(node), styles, edges, role))
                        return false;
                    break;
                case SyntaxKind.UsecaseNote: {
                    var note = new UsecaseNote(node);
                    string target = note.Target.ToString();
                    if (!_symbols.TryGetValue(target, out Symbol? symbol) || symbol.Kind is not (Kind.Actor or Kind.UseCase)) {
                        Fail(note.TargetSpan, DiagnosticCode.InvalidNote);
                        return false;
                    }
                    if (!Text(note.Text, note.TextForm, note.TextSpan, out string? text, out List<PixelTextLine>? runs))
                        return false;
                    notes.Add(new Note(target, text!, true) { Runs = runs });
                    break;
                }
            }
        }
        return true;
    }

    /// <summary>An id, or one made of a label: whatever is not a letter, digit or underscore becomes one.</summary>
    private static string Id(ReadOnlySpan<char> written, bool quoted) {
        if (!quoted)
            return written.ToString();
        var id = new StringBuilder(written.Length);
        foreach (char c in written)
            id.Append(char.IsAsciiLetterOrDigit(c) ? c : '_');
        return id.ToString();
    }

    private Symbol Find(string id, SourceSpan span) {
        if (!_symbols.TryGetValue(id, out Symbol? symbol)) {
            _symbols[id] = symbol = new Symbol(id) { Span = span };
            _order.Add(symbol);
        }
        return symbol;
    }

    private bool Declare(Symbol symbol, Kind kind, SourceSpan span, bool once = false) {
        if ((symbol.Kind != Kind.Reference && symbol.Kind != kind) || (once && symbol.Declared))
            return Fail(span, DiagnosticCode.DuplicateIdentifier);
        (symbol.Kind, symbol.Declared) = (kind, true);
        return true;
    }

    /// <summary>
    /// The styled labels of the boxes, after a stereotype's own line, and what Mermaid 13 draws a JSON table with: 1 px lines, where
    /// a use case has 2 (diagram-usecase render/metrics.ts DRAW).
    /// </summary>
    private void StyleLabels(List<Node> nodes) {
        foreach (Symbol symbol in _order) {
            if (symbol.Kind == Kind.Relation)
                continue;
            Node node = nodes[symbol.Index];
            if (symbol.Kind == Kind.Json && node.Style.StrokeWidth is null)
                node.Style = node.Style with { StrokeWidth = 1 };
            if (symbol.Runs is not { } runs)
                continue;
            if (symbol.Stereotype is not null)
                runs = [new([new PixelTextRun(node.Label[..node.Label.IndexOf('\n')])]), .. runs];
            (_rich ??= []).Add(new PixelRichLabel(symbol.Index, runs, null));
        }
        // The graph reads them in the order of its boxes, where a boundary comes after its members.
        _rich?.Sort(static (a, b) => a.Node.CompareTo(b.Node));
    }

    private bool Text(ReadOnlySpan<char> written, TextForm form, SourceSpan span, out string? text, out List<PixelTextLine>? runs, bool name = false) {
        runs = null;
        // A markdown string spans lines; Mermaid cuts the comment lines and directives in it before it reads the diagram.
        bool markdown = (form & TextForm.Markdown) != 0;
        if (markdown)
            written = string.Join('\n', MermaidText.WithoutComments(written).ToString().Split('\n', StringSplitOptions.TrimEntries));
        written = Shown(written);
        _markdown ??= MermaidLabelText.MarkdownAlwaysOn(_document, "usecase", byDefault: false);
        (text, List<PixelTextLine>? styled) = MermaidLabelText.ReadText(_document, span, written, _markdown.Value && !name, markdownString: markdown);
        if (_pixels)
            runs = styled;
        return ValidDiagramLabel(text, literal: true) || Fail(span, DiagnosticCode.InvalidLabelText);
    }

    /// <summary>
    /// A text with its entity codes read, which Mermaid 13 does before it looks for tags and breaks in it (diagram-usecase
    /// parser/text.ts shown): <c>#amp;lt;</c> is a <c>&lt;</c>. Only an escaped tag, <c>#lt;b#gt;</c>, stays the text it is, where Mermaid
    /// 13 makes a tag of it and loses the text. A <c>#</c> that is left is no code any more.
    /// </summary>
    private static ReadOnlySpan<char> Shown(ReadOnlySpan<char> written) {
        if (!written.Contains('#') || !written.Contains(';'))
            return written;
        string source = written.ToString().Replace("#lt;", "#amp;lt;", StringComparison.Ordinal).Replace("#gt;", "#amp;gt;", StringComparison.Ordinal)
            .Replace("#60;", "#amp;lt;", StringComparison.Ordinal).Replace("#62;", "#amp;gt;", StringComparison.Ordinal);
        string shown = EventModelingData.DecodeEntities(source);
        return shown.Contains('#') ? shown.Replace("#", "#35;", StringComparison.Ordinal).Replace("&#35;", "&#", StringComparison.Ordinal) : shown;
    }

    /// <summary>An unquoted label without the directives the parser cut from it.</summary>
    private static string WithoutDirectives(ReadOnlySpan<char> label) {
        char[] rented = ArrayPool<char>.Shared.Rent(label.Length);
        try {
            return new string(rented.AsSpan(0, UsecaseSyntaxParser.WithoutDirectives(label, rented)).Trim());
        }
        finally {
            ArrayPool<char>.Shared.Return(rented);
        }
    }

    private bool Classes(StyleRegistry styles, SyntaxNode node, Symbol symbol) {
        foreach (StyleClassReference name in node.Children<StyleClassReference>()) {
            if (!styles.AddClass(symbol.Id, name.Name))
                return Fail(name.Node.Span, DiagnosticCode.StyleLimitExceeded, styles.Over);
        }

        return true;
    }

    /// <summary>The actors first and then the use cases, whichever was written first (diagram-usecase layout/prepare.ts); the boundaries last.</summary>
    private IEnumerable<Symbol> ByKind() {
        foreach (Kind kind in (Kind[])[Kind.Actor, Kind.UseCase, Kind.Json, Kind.Boundary]) {
            foreach (Symbol symbol in _order) {
                if (symbol.Kind == kind)
                    yield return symbol;
            }
        }
    }

    private bool Element(StyleRegistry styles, UsecaseElement element) {
        Symbol symbol = Find(Id(element.Id, element.IsQuoted), element.Node.Span);
        bool declared = element.Kind != UsecaseElementKind.Reference;
        if (declared && !Declare(symbol, element.Kind == UsecaseElementKind.Actor ? Kind.Actor : Kind.UseCase, element.IdSpan))
            return false;
        if (element.Kind is UsecaseElementKind.Ellipse or UsecaseElementKind.Rectangle)
            symbol.Rectangle = element.Kind == UsecaseElementKind.Rectangle;
        if (element.HasLabel && (declared || symbol.Label is null)) {
            if (!Text(element.LabelForm == TextForm.Plain && element.Label.Contains("%%{", StringComparison.Ordinal) ? WithoutDirectives(element.Label) : element.Label, element.LabelForm, element.LabelSpan, out string? label, out List<PixelTextLine>? runs))
                return false;
            (symbol.Label, symbol.Runs) = (label, runs);
            symbol.Blank = label is { Length: 0 } && element.Label.Length > 0;
        }
        if (element.HasStereotype) {
            symbol.Stereotype = EventModelingData.DecodeEntities(element.Stereotype); // drawn as written but for its entity codes
            if (!ValidDiagramLabel(symbol.Stereotype, literal: true))
                return Fail(element.StereotypeSpan, DiagnosticCode.InvalidLabelText);
        }
        if (!Classes(styles, element.Node, symbol))
            return false;
        if (element.Node.Parent.Kind == SyntaxKind.UsecaseBoundary) {
            var boundary = new UsecaseBoundary(element.Node.Parent);
            string parent = Id(boundary.Id, boundary.IsQuoted);
            if (symbol.Parent is { } other && other != parent)
                return Fail(element.IdSpan, DiagnosticCode.DuplicateIdentifier);
            symbol.Parent = parent;
        }
        return true;
    }

    private bool Apply(Symbol symbol, UsecaseMetadata metadata) {
        string value = metadata.Value.ToString();
        bool known = (symbol.Kind, metadata.Key.ToString()) switch {
            (Kind.Actor, "type") => value is "normal" or "hollow" or "awesome" && Set(out symbol.Type),
            (Kind.Actor, "icon") => value.Length > 0 && Set(out symbol.Icon),
            (Kind.Actor or Kind.UseCase or Kind.Reference, "business") => value is "true" or "false" && (symbol.Business = value is "true") is var _,
            (Kind.Boundary, "type") => value is "rect" or "package" && Set(out symbol.Type),
            // An animation moves the line whatever `animate` says (diagram-usecase render/edges.ts animateEdge).
            (Kind.Relation, "animate") => (symbol.Animate = value is "true") is var _,
            (Kind.Relation, "animation") => (symbol.Seconds = value is "slow" ? StrokePattern.SlowSeconds : StrokePattern.FastSeconds) is var _,
            _ => false,
        };
        if (!known || (symbol.Icon is not null && (symbol.Type ?? "normal") != "normal") || (symbol.Icon is not null && symbol.Business))
            return Fail(metadata.Node.Span, DiagnosticCode.InvalidAttributes);
        if (symbol.Icon is not null)
            _document.Report(DiagnosticSeverity.Info, metadata.Node.Span, DiagnosticCode.NotRendered);
        return true;

        bool Set(out string? target) {
            target = value;
            return true;
        }
    }

    private static SceneStyle Slot(DiagramTheme? theme, int index) => theme?.PaletteStyle(index) ?? DiagramTheme.ReduxNodeStyle(index);

    // Where the theme writes a palette, include and extend lines take borderColorArray slots 10 and 2 unless their variable is set
    // (diagram-usecase theme/table.ts slot()); else the line colour.
    private static UsecaseThemeColors LineRoles(DiagramTheme? theme) {
        UsecaseThemeColors role = theme?.Usecase ?? default;
        return theme is not { ReduxColorSlots: true } ? role : role with {
            IncludeLine = role.IncludeLine ?? DiagramTheme.ReduxNodeStyle(10).Stroke.Rgb,
            ExtendLine = role.ExtendLine ?? DiagramTheme.ReduxNodeStyle(2).Stroke.Rgb,
        };
    }

    // Mermaid 13 draws every relation label 10 px, whatever the font size (diagram-usecase layout/metrics.ts edgeFontSize).
    private static readonly PixelFontOverride EdgeFont = new(10, null);

    private bool Relation(UsecaseRelation relation, StyleRegistry styles, List<Edge> edges, in UsecaseThemeColors role) {
        Buffer16<int> endsBuffer = default;
        Span<int> ends = endsBuffer[..2];
        Buffer16<Kind> kindsBuffer = default;
        Span<Kind> kinds = kindsBuffer[..2];
        int count = 0;
        foreach (UsecaseElement end in relation.Ends) {
            Symbol symbol = _symbols[Id(end.Id, end.IsQuoted)];
            if (count == 2 || symbol.Kind is Kind.Boundary or Kind.Relation)
                return Fail(end.Node.Span, DiagnosticCode.InvalidEdge);
            (ends[count], kinds[count]) = (symbol.Index, symbol.Kind);
            count++;
        }
        bool association = relation.Kind == UsecaseRelationKind.Association;
        bool valid = count == 2 && relation.Kind switch {
            UsecaseRelationKind.Include or UsecaseRelationKind.Extend => kinds[0] == Kind.UseCase && kinds[1] == Kind.UseCase,
            UsecaseRelationKind.Generalization => kinds[0] == kinds[1] && kinds[0] is Kind.Actor or Kind.UseCase,
            _ => (kinds[0] != Kind.Json && kinds[1] != Kind.Json) || (relation.FromEnd is FlowchartArrowHead.None or FlowchartArrowHead.Arrow && relation.ToEnd is FlowchartArrowHead.None or FlowchartArrowHead.Arrow),
        };
        if (!valid)
            return Fail(relation.Node.Span, DiagnosticCode.InvalidEdge);
        string? label = relation.Kind switch { UsecaseRelationKind.Include => "«include»", UsecaseRelationKind.Extend => "«extend»", _ => string.Empty };
        List<PixelTextLine>? runs = null;
        if (relation.HasLabel && !Text(relation.Label, relation.LabelForm, relation.LabelSpan, out label, out runs))
            return false;
        if (runs is not null)
            (_rich ??= []).Add(new PixelRichLabel(~edges.Count, runs, null));
        // usecaseIncludeLine and usecaseExtendLine draw their lines, unless a style sets the stroke; `classDef default` styles every line too
        // (diagram-usecase render/edges.ts).
        SceneStyle style = (relation.Kind switch {
            UsecaseRelationKind.Include when role.IncludeLine is { } line => new SceneStyle { Stroke = TextColor.Of(line) },
            UsecaseRelationKind.Extend when role.ExtendLine is { } line => new SceneStyle { Stroke = TextColor.Of(line) },
            _ => default,
        }).Merge(styles.Resolve(relation.IdSpan.IsEmpty ? string.Empty : relation.Id.ToString()));
        bool dotted = !association && relation.Kind != UsecaseRelationKind.Generalization;
        if (AstNames.On && !relation.IdSpan.IsEmpty)
            AstNames.Tell((edges, edges.Count), new AstName("rel:", relation.Id.ToString()));
        edges.Add(new Edge(ends[0], ends[1], label!, false, dotted) {
            FromMarker = Marker(relation.FromEnd),
            ToMarker = relation.Kind == UsecaseRelationKind.Generalization ? EdgeMarker.Triangle : Marker(relation.ToEnd),
            Style = style with { StrokeDash = Pattern(relation.IdSpan.IsEmpty ? null : _symbols[relation.Id.ToString()], style, dotted) },
            Length = Math.Clamp(relation.Length, 1, 32),
            PixelFont = EdgeFont,
        });
        return true;

        // An include and an extend line are dashed 3, an author's pattern wins, and an animated line's 9 5 over both; caps are
        // butt, round on an animated line, or the author's (diagram-usecase render/edges.ts drawEdge). Null for a solid line.
        static StrokePattern? Pattern(Symbol? relation, in SceneStyle style, bool dotted) {
            return relation is { } named && (named.Animate || named.Seconds != 0)
                ? StrokePattern.Animated(named.Seconds != 0 ? named.Seconds : StrokePattern.FastSeconds, style.LineCap)
                : style.Dashes(dotted ? (3, 3) : null, StrokeCap.Butt);
        }

        static EdgeMarker Marker(FlowchartArrowHead mark) {
            return mark switch { FlowchartArrowHead.Arrow => EdgeMarker.Arrow, FlowchartArrowHead.Circle => EdgeMarker.Circle, FlowchartArrowHead.Cross => EdgeMarker.Cross, _ => EdgeMarker.None };
        }
    }

    // ----- JSON

    private bool Rows(UsecaseJson json, List<string[]> rows) {
        try {
            // As UTF-8, which the document reads in place; from a string it rents a second buffer.
            byte[] body = new byte[Encoding.UTF8.GetByteCount(json.Body)];
            Encoding.UTF8.GetBytes(json.Body, body);
            using var parsed = JsonDocument.Parse(body, new JsonDocumentOptions { MaxDepth = 32 });
            Visit(parsed.RootElement, string.Empty);
        }
        catch (JsonException) {
            return Fail(json.BodySpan, DiagnosticCode.InvalidValue);
        }
        foreach (string[] row in rows) {
            foreach (string cell in row) {
                if (!ValidDiagramLabel(cell, literal: true))
                    return Fail(json.BodySpan, DiagnosticCode.InvalidLabelText);
            }
        }
        return rows.Count <= 2000 || Fail(json.BodySpan, DiagnosticCode.TooManyNodes, new Cap(2000, "rows of a JSON block", count: rows.Count));

        void Visit(JsonElement value, string path) {
            switch (value.ValueKind) {
                case JsonValueKind.Object: {
                    // A property that comes again has its last value in its first place.
                    var names = new List<string>();
                    var values = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
                    foreach (JsonProperty property in value.EnumerateObject()) {
                        if (!values.ContainsKey(property.Name))
                            names.Add(property.Name);
                        values[property.Name] = property.Value;
                    }
                    if (names.Count == 0) // also the table's own object, as in Mermaid 13
                        rows.Add([path, "{}"]);
                    foreach (string name in names)
                        Visit(values[name], path.Length == 0 ? name : path + "." + name);
                    break;
                }
                case JsonValueKind.Array when value.GetArrayLength() == 0:
                    rows.Add([path, "[]"]);
                    break;
                case JsonValueKind.Array: {
                    bool scalars = true;
                    foreach (JsonElement item in value.EnumerateArray())
                        scalars &= item.ValueKind is not (JsonValueKind.Array or JsonValueKind.Object);
                    int index = 0;
                    foreach (JsonElement item in value.EnumerateArray()) {
                        if (scalars)
                            rows.Add([index == 0 ? path : string.Empty, Scalar(item)]);
                        else
                            Visit(item, path + "[" + index.ToString(CultureInfo.InvariantCulture) + "]");
                        index++;
                    }
                    break;
                }
                default:
                    rows.Add([path, Scalar(value)]);
                    break;
            }
        }

        // A cell is a line.
        static string Scalar(JsonElement value) {
            return value.ValueKind == JsonValueKind.String ? value.GetString()!.ReplaceLineEndings(" ") : value.GetRawText();
        }
    }
}
