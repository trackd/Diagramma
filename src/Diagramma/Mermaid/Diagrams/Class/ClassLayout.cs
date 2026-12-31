using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using System.Runtime.InteropServices;
using static Diagramma.Layout.Cells.GraphLayout;
using static Diagramma.Mermaid.Parsing.Styles.StyleDirectives;
using static Diagramma.Mermaid.Parsing.Tokens.SyntaxReader;

namespace Diagramma.Mermaid.Diagrams.Class;

/// <summary>
/// Class scene path: parse into a <see cref="MermaidDocument"/>, then <see cref="Arranger"/> turns the rows into the shared graph layout
/// and append notes. Pixel headers retain first-mention types, source-ordered annotations and independently updated labels;
/// cells retain their original label replay. Members are appended last. Namespaces are
/// clusters. Renderer limits and unrendered statements are 3xx diagnostics.
/// </summary>
internal static class ClassLayout {
    internal const int MaxLayoutNodes = MermaidLimits.MaxNodes;
    internal const int MaxLayoutEdges = MermaidLimits.MaxEdges;
    internal const int MaxMembers = 128;
    internal const int MaxNotes = MermaidLimits.MaxNodes;
    internal const int MaxNoteLength = MermaidLimits.MaxLabelLength;
    /// <summary>Starts the node ids of lollipop interfaces; a backtick ends a quoted class name, so none has one.</summary>
    internal const string InterfacePrefix = "`interface";

    internal static bool Arrange(MermaidDocument document, int availableWidth, out TextScene? scene) {
        scene = null;
        if (document.HasErrors)
            return false;
        return Read(document, false, out Arranger? layout) && layout.Layout(availableWidth, out scene);
    }

    /// <summary>Arranges parsed rows in pixels using host item, depth, text and style budgets. Null when it cannot be drawn.</summary>
    internal static PixelGraph? Arrange(MermaidDocument document, in LayoutSettings options) {
        LayoutSettings typography = ThemeReader.DiagramTypography(document, options);
        return Read(document, true, out Arranger? layout, options.MaxLabelLength, options.MaxNodes, options.MaxEdges, options.MaxDepth, options.MaxStyleEntries) ? layout.Arrange(typography) : null;
    }

    internal static bool Arrange(MermaidDocument document, in LayoutSettings options, string? caption, out PixelSceneBuilder scene, out Vector2 size) {
        scene = new PixelSceneBuilder(options.DrawnOnce);
        size = default;
        if (Arrange(document, options) is not { } graph)
            return false;
        using LayeredGraph layout = graph.Graph;
        size = graph.Draw(scene, caption);
        ClassInteractions.Attach(document, graph, scene);
        return true;
    }

    private static bool Read(MermaidDocument document, bool pixels, [NotNullWhen(true)] out Arranger? layout,
        int maximumTextLength = MaxNoteLength, int maximumNodes = MaxLayoutNodes, int maximumEdges = MaxLayoutEdges,
        int maximumDepth = 0, int maximumStyles = MermaidLimits.MaxStyleEntries) {
        layout = null;
        int[] graphIndex = ArrayPool<int>.Shared.Rent(document.NodeCount);
        try {
            layout = new Arranger(document, graphIndex, pixels, maximumTextLength, maximumNodes, maximumEdges, maximumDepth, maximumStyles);
            for (int row = 1; row < document.NodeCount; row++) {
                bool ok = document.Row(row).Kind switch {
                    SyntaxKind.ClassDiagram => layout.Diagram(row),
                    SyntaxKind.ClassNode => layout.Class(row),
                    SyntaxKind.ClassNamespace => layout.Namespace(row),
                    SyntaxKind.ClassDeclaration => layout.Declaration(row),
                    SyntaxKind.ClassMember => layout.Member(row),
                    SyntaxKind.ClassAnnotation => layout.Annotation(row),
                    SyntaxKind.ClassRelation => layout.Relation(row),
                    SyntaxKind.ClassNote => layout.Note(row),
                    SyntaxKind.ClassDirection => layout.Direction(row),
                    SyntaxKind.ClassReferenceStatement => true,
                    SyntaxKind.StyleClassDefinition or SyntaxKind.StyleClassAssignment or SyntaxKind.StyleStatement => layout.Style(row),
                    SyntaxKind.StyleClassReference => layout.ClassRef(row),
                    SyntaxKind.Click => pixels || layout.NotRendered(row, DiagnosticSeverity.Info),
                    _ => true,
                };
                if (!ok)
                    return false;
            }

            return layout.Finish();
        }
        finally {
            ArrayPool<int>.Shared.Return(graphIndex);
        }
    }

    private sealed class Arranger(MermaidDocument document, int[] graphIndex, bool pixels, int maximumTextLength,
        int maximumNodes, int maximumEdges, int maximumDepth, int maximumStyles) {
        private struct Header {
            internal SourceSpan Type;
            internal SourceSpan LastSpan;
            internal List<SourceSpan>? Annotations;
        }

        private Dictionary<int, Header>? _headers;
        /// <summary>The cell path's first annotation of each class, drawn above its name.</summary>
        private Dictionary<int, SourceSpan>? _annotations, _cellTypes;
        private readonly record struct NamespaceEntry(int Index, bool Explicit);
        private Dictionary<ClassNamespaceKey, NamespaceEntry>? _namespaceIndex;
        private readonly List<Node> _nodes = [];
        private readonly List<Edge> _edges = [];
        private readonly List<Note> _notes = [];
        private List<int>? _noteParents;
        private readonly Dictionary<int, List<string>> _members = [];
        /// <summary>The cell path's methods of each class, which go in a compartment under its attributes (<see cref="_members"/>).</summary>
        private Dictionary<int, List<string>>? _methods;
        private Dictionary<int, List<LabelDecoration>>? _memberDecorations;
        /// <summary>For each class with a styled member, the runs of each of its rows, null for a plain one.</summary>
        private Dictionary<int, List<List<PixelTextRun>?[]?>>? _memberRuns;
        private StyleRegistry? _styles;
        /// <summary>The node of each lollipop's interface, and of the class it is on.</summary>
        private List<(int Node, int Class)>? _interfaces;
        private int _namespaceCount;
        private string _direction = "TD";
        private SourceSpan _keyword;
        private bool _hasStatements;
        private bool _namespaces;
        private readonly bool _markdownAlwaysOn = ThemeReader.MarkdownAlwaysOn(document);
        /// <summary><c>class.hierarchicalNamespaces: false</c>: each written namespace is one flat group titled with its whole name (Mermaid 13 <c>namespaceGroups</c>).</summary>
        private readonly bool _flatNamespaces = !ThemeReader.HierarchicalNamespaces(document);
        private Dictionary<string, int>? _flatNamespaceIndex;
        private Dictionary<int, List<PixelTextLine>>? _richLabels;
        private Dictionary<int, (List<PixelTextLine>? From, List<PixelTextLine>? To)>? _terminalRuns;

        private ref SyntaxRow Row(int row) => ref document.Row(row);
        private ref T Data<T>(int row) where T : struct => ref document.Table<T>().Items[document.Row(row).Payload];
        private ReadOnlySpan<char> Text(SourceSpan span) => document.Text(span);

        // Mermaid 13 reads an annotation's `#name;` / `#123;` codes and `&name;` references as it reads any label's (class
        // tokenValue, then the box's readLabel).
        private ReadOnlySpan<char> AnnotationText(SourceSpan span) {
            ReadOnlySpan<char> text = Text(span);
            return MermaidText.NeedsDecoding(text) ? MermaidText.Decode(text) : text;
        }

        internal bool Diagram(int row) {
            _keyword = Data<ClassDiagramData>(row).Keyword;
            _hasStatements = Row(row).FirstChild >= 0;
            return true;
        }

        internal bool Class(int row) {
            SourceSpan name = Data<ClassNodeData>(row).Class;
            if (name.IsEmpty) {
                // Only lollipops name it: each of them draws its own interface.
                graphIndex[row] = -1;
                return true;
            }
            // Mermaid 13 counts the classes alone (diagram-class parser/base.ts checkNodes): namespaces and notes each have as much
            // room again, and a lollipop's interfaces are bounded by the relations.
            if (_nodes.Count - _namespaceCount - (_interfaces?.Count ?? 0) >= maximumNodes)
                return document.FailOnce(name, DiagnosticCode.TooManyNodes, Cap.Nodes(maximumNodes, "classes", pixels));
            if (!pixels && !ClassNames.WithinCellLimit(document, name))
                return document.FailOnce(name, DiagnosticCode.InvalidIdentifier);
            string id = ClassNames.Text(document, name);
            string title = Title(id, out int lines);
            graphIndex[row] = _nodes.Count;
            _nodes.Add(new Node(id) { Shape = ShapeKind.Class, Label = title, HeaderLines = lines > 1 ? lines : 0, SourceSpan = name });
            return true;
        }

        /// <summary>
        /// A backtick name's title: Mermaid draws each of its lines on its own, without the blanks around it
        /// (<c>`This↵  Title`</c> is <c>This</c> over <c>Title</c>). The id keeps the name as written.
        /// </summary>
        private static string Title(string id, out int lines) {
            lines = id.AsSpan().Count('\n') + 1;
            if (lines == 1)
                return id;
            char[] rented = ArrayPool<char>.Shared.Rent(id.Length);
            try {
                int length = 0;
                foreach (Range range in id.AsSpan().Split('\n')) {
                    if (length > 0)
                        rented[length++] = '\n';
                    ReadOnlySpan<char> line = id.AsSpan(range).Trim();
                    line.CopyTo(rented.AsSpan(length));
                    length += line.Length;
                }
                return new string(rented, 0, length);
            }
            finally {
                ArrayPool<char>.Shared.Return(rented);
            }
        }

        /// <summary>
        /// The interface at the end of a lollipop: the name written there, as a node of this relation only. Its id has a character
        /// no class name can have, so that notes, styles and clicks on a class of the same name do not reach it.
        /// </summary>
        private bool Interface(in ClassReference name, int owner, out int index) {
            index = _nodes.Count;
            // Mermaid shows a generic type there with its tildes.
            MermaidLabelText parsed = !name.Generics.IsEmpty
                ? new(Decode(string.Concat(ClassNames.Text(document, name.Id), "~", Text(name.Generics), "~")), null)
                : ClassNames.Literal(document, name.Id) || !ClassNames.HasSpace(Text(name.Id))
                    ? MermaidLabelText.Read(document, name.Id, _markdownAlwaysOn)
                    : new(ClassNames.Text(document, name.Id), null);
            if (!ValidText(name.Id, parsed.Text))
                return false;
            if (parsed.Runs is { } runs)
                (_richLabels ??= [])[index] = runs;
            _nodes.Add(new Node(InterfacePrefix + (_interfaces?.Count ?? 0).ToString(CultureInfo.InvariantCulture)) {
                Shape = ShapeKind.Text,
                Label = parsed.Text,
                Ast = AstNames.On ? new("i:", ClassNames.Text(document, name.Id)) : null,
                SourceSpan = name.Id,
            });
            (_interfaces ??= []).Add((index, owner));
            return true;
        }

        /// <summary>
        /// A namespace, in cells as in pixels: a dotted name is a group in a group, and a namespace written again (relabelled or
        /// reopened) is the group it named before, as Mermaid 13 draws it.
        /// </summary>
        internal bool Namespace(int row) {
            if (!pixels && !ClassNames.WithinCellLimit(document, Data<ClassNamespaceData>(row).Name))
                return document.FailOnce(Data<ClassNamespaceData>(row).Name, DiagnosticCode.InvalidIdentifier);
            return Groups(row);
        }

        /// <summary>The name of the namespace whose braces a namespace of row <paramref name="row"/> stands in, with a dot after it.</summary>
        private string Outer(int row) => Row(Row(row).Parent) is { Kind: SyntaxKind.ClassNamespace } && _nodes[graphIndex[Row(row).Parent]].Ast is { Prefix: not null } outer ? outer.Name + "." : string.Empty;

        private bool Groups(int row) {
            if (_flatNamespaces)
                return FlatNamespace(row);
            ref ClassNamespaceData data = ref Data<ClassNamespaceData>(row);
            bool literal = ClassNames.Literal(document, data.Name), labeled = data.Label.Start > 0;
            int parentRow = Row(row).Parent;
            int parent = Row(parentRow).Kind == SyntaxKind.ClassNamespace ? graphIndex[parentRow] : -1;
            Dictionary<ClassNamespaceKey, NamespaceEntry> names = _namespaceIndex ??= new(new ClassNamespaceComparer(document));
            foreach (Range range in Text(data.Name).Split('.')) {
                var span = new SourceSpan(data.Name.Start + range.Start.Value, range.End.Value - range.Start.Value);
                bool last = range.End.Value == data.Name.Length;
                var key = new ClassNamespaceKey(parent, span, literal);
                if (!names.TryGetValue(key, out NamespaceEntry entry)) {
                    SourceSpan owner = last ? Row(row).Span : span;
                    if (_namespaceCount >= maximumNodes)
                        return document.FailOnce(Text(data.Name).Contains('.') ? span : owner, DiagnosticCode.TooManyNodes, Cap.Nodes(maximumNodes, "namespaces", pixels));
                    int depth = 1;
                    for (int ancestor = parent; ancestor >= 0; ancestor = _nodes[ancestor].Parent)
                        depth++;
                    if (depth > (pixels ? maximumDepth : MermaidLimits.MaxDepth))
                        return document.FailOnce(Text(data.Name).Contains('.') ? span : owner, DiagnosticCode.NestingTooDeep, Cap.Depth(pixels ? maximumDepth : MermaidLimits.MaxDepth, "Namespaces", pixels));
                    string label = last && labeled ? string.Empty : ClassNames.Text(document, span, literal);
                    if (!ValidText(span, label))
                        return false;
                    entry = new(_nodes.Count, false);
                    _namespaceCount++;
                    _nodes.Add(new Node("$namespace" + entry.Index.ToString(CultureInfo.InvariantCulture)) {
                        Shape = ShapeKind.Cluster,
                        Label = label,
                        Parent = parent,
                        // One that only stands in the name of another has no id, as Mermaid 13 has no statement for it.
                        Ast = AstName.None,
                        SourceSpan = owner,
                    });
                    names.Add(key, entry);
                }
                if (last) {
                    Node node = _nodes[entry.Index];
                    if (labeled) {
                        var parsed = MermaidLabelText.Read(document, data.Label, _markdownAlwaysOn);
                        if (!ValidText(data.Label, parsed.Text))
                            return false;
                        node.Label = parsed.Text;
                        if (parsed.Runs is { } runs)
                            (_richLabels ??= [])[entry.Index] = runs;
                        else
                            _richLabels?.Remove(entry.Index);
                    }
                    if (AstNames.On && !entry.Explicit)
                        node.Ast = new("s:", string.Concat(Outer(row), Text(data.Name)));
                    if (!entry.Explicit || labeled)
                        node.SourceSpan = Row(row).Span;
                    names[key] = entry with { Explicit = true };
                    graphIndex[row] = entry.Index;
                }
                parent = entry.Index;
            }
            _namespaces = true;
            return true;
        }

        /// <summary>
        /// A namespace when <c>class.hierarchicalNamespaces</c> is false: one top-level group per written namespace, titled with
        /// its qualified name (an enclosing namespace's name, a dot, then its own), as Mermaid 13's <c>namespaceGroups</c>.
        /// </summary>
        private bool FlatNamespace(int row) {
            ref ClassNamespaceData data = ref Data<ClassNamespaceData>(row);
            int parentRow = Row(row).Parent;
            string own = ClassNames.Text(document, data.Name, ClassNames.Literal(document, data.Name));
            string label = Row(parentRow).Kind == SyntaxKind.ClassNamespace ? string.Concat(_nodes[graphIndex[parentRow]].Label, ".", own) : own;
            if (!ValidText(data.Name, label))
                return false;
            Dictionary<string, int> groups = _flatNamespaceIndex ??= new(StringComparer.Ordinal);
            if (!groups.TryGetValue(label, out int index)) {
                if (_namespaceCount >= maximumNodes)
                    return document.FailOnce(Row(row).Span, DiagnosticCode.TooManyNodes, Cap.Nodes(maximumNodes, "namespaces", pixels));
                _namespaceCount++;
                index = _nodes.Count;
                _nodes.Add(new Node("$namespace" + index.ToString(CultureInfo.InvariantCulture)) {
                    Shape = ShapeKind.Cluster,
                    Label = label,
                    SourceSpan = Row(row).Span,
                });
                groups.Add(label, index);
            }
            graphIndex[row] = index;
            _namespaces = true;
            return true;
        }

        /// <summary>
        /// The type behind a name or label: in pixels that of the first mention of the class, in cells the first one written, which
        /// Mermaid 13 drops where the class was named before without it.
        /// </summary>
        private bool Generic(in ClassReference reference) {
            if (reference.Generics.IsEmpty)
                return true;
            var written = SourceSpan.FromBounds(reference.Id.Start, reference.Generics.End + 1);
            if (pixels) {
                if (Data<ClassNodeData>(reference.Row).Class != reference.Id)
                    return true;
                if (!ValidText(written, Text(reference.Generics)))
                    return false;
                ref Header header = ref CollectionsMarshal.GetValueRefOrAddDefault(_headers ??= [], graphIndex[reference.Row], out _);
                header.Type = reference.Generics;
                header.LastSpan = written;
                return true;
            }
            if (!ValidDiagramLabel(Text(written)))
                return document.FailOnce(written, DiagnosticCode.InvalidLabelText);
            (_cellTypes ??= []).TryAdd(graphIndex[reference.Row], reference.Generics);
            return true;
        }

        internal bool Declaration(int row) {
            ref ClassDeclarationData data = ref Data<ClassDeclarationData>(row);
            if (!Generic(data.Owner))
                return false;
            if (!data.HasLabel)
                return true;
            MermaidLabelText parsed = pixels ? MermaidLabelText.Read(document, data.Label, _markdownAlwaysOn) : default;
            string label = pixels ? parsed.Text : CellLabel(data.Label);
            if (!ValidText(data.Label, label))
                return false;
            Node node = _nodes[graphIndex[data.Owner.Row]];
            node.Label = label;
            if (pixels) {
                node.HeaderLines = label.AsSpan().Count('\n') + 1;
                if (_headers is not null && _headers.TryGetValue(graphIndex[data.Owner.Row], out Header header)) {
                    header.LastSpan = data.Label;
                    _headers[graphIndex[data.Owner.Row]] = header;
                }
            }
            if (parsed.Runs is { } runs)
                (_richLabels ??= [])[graphIndex[data.Owner.Row]] = runs;
            else
                _richLabels?.Remove(graphIndex[data.Owner.Row]);
            return true;
        }

        internal bool Annotation(int row) {
            ref ClassAnnotationData data = ref Data<ClassAnnotationData>(row);
            if (!Generic(data.Owner))
                return false;
            Node node = _nodes[graphIndex[data.Owner.Row]];
            if (pixels) {
                ref Header header = ref CollectionsMarshal.GetValueRefOrAddDefault(_headers ??= [], graphIndex[data.Owner.Row], out _);
                (header.Annotations ??= []).Add(data.Name);
                header.LastSpan = data.Name;
                return true;
            }
            // Mermaid 13's text output draws the first annotation only, on a line of its own above the name (measureBox in
            // diagram-class's layout/box.ts); it goes on in Finish, so a later label or generic keeps it.
            (_annotations ??= []).TryAdd(graphIndex[data.Owner.Row], data.Name);
            return true;
        }

        internal bool Member(int row) {
            ref ClassMemberData data = ref Data<ClassMemberData>(row);
            if (data.Statement && !Generic(data.Owner))
                return false;
            // A member is read as a whole, unless all of it after its visibility is a markdown string (diagram-class box.ts readMember).
            ReadOnlySpan<char> member = Text(data.Text).Trim();
            if (member is ['+' or '-' or '#' or '~', '"', '`', .., '`', '"'])
                member = member[1..];
            LabelWarnings.CheckWritten(document, data.Text, member);
            string text;
            List<PixelTextLine>? styled = null;
            // ~T~ is Mermaid's generic syntax, shown as <T>.
            bool formatted = (pixels || data.Classifier == ClassMemberClassifier.None) && ClassMemberText.NeedsFormatting(document, data);
            if (formatted) {
                text = ClassMemberText.Read(document, data);
                // Its characters are decoded and its `<` are text already.
                if (_markdownAlwaysOn && MemberRuns(data.Text, text.Replace("&", "&amp;").Replace("<", "&lt;")) is { } generic)
                    (text, styled) = (generic.Text, pixels ? generic.Runs : null);
            }
            else {
                ReadOnlySpan<char> written = Text(data.Text);
                int end = written.Length;
                int classifier = -1;
                if (pixels && data.Classifier != ClassMemberClassifier.None) {
                    char marker = data.Classifier == ClassMemberClassifier.Static ? '$' : '*';
                    if (written[^1] == marker) {
                        end--;
                    }
                    else if (data.Kind == ClassMemberKind.Method) {
                        int afterClose = data.Parameters.End + 1;
                        if (afterClose < data.Text.End && afterClose < data.ReturnType.Start && document.SourceText[afterClose] == marker)
                            classifier = afterClose - data.Text.Start;
                    }
                }
                if (data.Kind == ClassMemberKind.Method && !data.ReturnType.IsEmpty && !Text(data.ReturnType).StartsWith(":")) {
                    int returnOffset = data.ReturnType.Start - data.Text.Start;
                    ReadOnlySpan<char> prefix = written[..returnOffset].TrimEnd();
                    if (classifier >= 0)
                        prefix = prefix[..classifier].TrimEnd();
                    written = string.Concat(prefix, " : ", written[returnOffset..end]).AsSpan();
                }
                else if (classifier >= 0) {
                    written = string.Concat(written[..classifier], written[(classifier + 1)..end]).AsSpan();
                }
                else {
                    written = written[..end];
                }
                if (MemberRuns(data.Text, written) is { } label)
                    (text, styled) = (label.Text, pixels ? label.Runs : null);
                else
                    text = Decode(written);
            }
            if (!pixels && !ValidDiagramLabel(text))
                return document.FailOnce(data.Text, DiagnosticCode.InvalidLabelText);
            if (!pixels && !formatted && text.Contains('~')) {
                var builder = new StringBuilder(text.Length);
                bool generic = false;
                for (int i = 0; i < text.Length; i++) {
                    char c = text[i];
                    if (i == 0 && c == '~' && data.Visibility == ClassMemberVisibility.Package) {
                        builder.Append(c);
                        continue;
                    }
                    if (c == '~') {
                        builder.Append(generic ? '>' : '<');
                        generic = !generic;
                    }
                    else {
                        builder.Append(c);
                    }
                }

                if (generic)
                    return document.FailOnce(data.Text, DiagnosticCode.UnbalancedBracket);
                text = builder.ToString();
            }

            Comparison.MemberNote note = default;
            if (document.MemberNotes?.TryGetValue(data.Text.Start, out note) == true) {
                if (text.Contains('('))
                    note = note with { Mark = note.Mark | Comparison.MemberNote.Operation };
                text += note.Text;
                if (styled is { Count: > 0 })
                    styled[^1].Runs.Add(new(note.Text));
                foreach (PixelTextLine line in styled ?? []) {
                    foreach (ref PixelTextRun run in CollectionsMarshal.AsSpan(line.Runs))
                        run = run with { Decoration = run.Decoration | note.Mark };
                }
            }

            if (pixels && !ValidText(data.Text, text))
                return false;

            int owner = graphIndex[data.Owner.Row];
            if (!_members.TryGetValue(owner, out List<string>? lines))
                _members[owner] = lines = [];
            if (!pixels) {
                // Mermaid 13 draws a class's attributes, then its methods, each in a compartment of its own (model.ts addMember).
                List<string>? methods = null;
                _methods?.TryGetValue(owner, out methods);
                if (lines.Count + (methods?.Count ?? 0) >= MaxMembers)
                    return document.FailOnce(Row(row).Span, DiagnosticCode.TooManyStatements, Cap.Nodes(MaxMembers, "members of a class", host: false));
                if (data.Kind == ClassMemberKind.Method) {
                    if (methods is null)
                        (_methods ??= []).Add(owner, methods = []);
                    lines = methods;
                }
            }
            else if (lines.Count >= maximumNodes) {
                return document.FailOnce(Row(row).Span, DiagnosticCode.TooManyStatements, Cap.Nodes(maximumNodes, "members of a class", pixels));
            }

            if (pixels) {
                List<LabelDecoration>? decorations = null;
                _memberDecorations?.TryGetValue(owner, out decorations);
                if (data.Classifier != ClassMemberClassifier.None || note.Mark != LabelDecoration.None || decorations is not null) {
                    if (decorations is null) {
                        decorations = [];
                        foreach (string previous in lines) {
                            foreach (Range _ in previous.AsSpan().Split('\n'))
                                decorations.Add(LabelDecoration.None);
                        }
                        _memberDecorations ??= [];
                        _memberDecorations.Add(owner, decorations);
                    }
                    LabelDecoration decoration = data.Classifier switch {
                        ClassMemberClassifier.Static => LabelDecoration.Underline,
                        ClassMemberClassifier.Abstract => LabelDecoration.Italic,
                        _ => LabelDecoration.None,
                    } | note.Mark;
                    foreach (Range _ in text.AsSpan().Split('\n'))
                        decorations.Add(decoration);
                }
                List<List<PixelTextRun>?[]?>? cells = null;
                if (_memberRuns?.TryGetValue(owner, out cells) == true || styled is not null) {
                    if (cells is null) {
                        (_memberRuns ??= []).Add(owner, cells = []);
                        foreach (string previous in lines) {
                            foreach (Range _ in previous.AsSpan().Split('\n'))
                                cells.Add(null);
                        }
                    }
                    if (styled is not null) {
                        foreach (PixelTextLine line in styled)
                            cells.Add([line.Runs]);
                    }
                    else {
                        foreach (Range _ in text.AsSpan().Split('\n'))
                            cells.Add(null);
                    }
                }
            }
            lines.Add(text);
            return true;
        }

        /// <summary>
        /// A member with tags in it, or written wholly as a markdown string after its visibility (diagram-class layout/box.ts readMember),
        /// with the runs of its words where they are styled; null for any other, unless every label is markdown. A visibility before
        /// markdown is text, so <c>- name</c> stays a private member and starts no list.
        /// </summary>
        private MermaidLabelText? MemberRuns(SourceSpan span, ReadOnlySpan<char> written) {
            bool visible = written is ['+' or '-' or '#' or '~', ..];
            ReadOnlySpan<char> body = visible ? written[1..] : written;
            bool markdown = body is ['"', '`', .., '`', '"'] && body.Length > 4 && !body[2..^2].Contains('`');
            if (markdown) {
                body = body[2..^2];
            }
            else {
                markdown = _markdownAlwaysOn && MermaidLabelText.NeedsMarkup(body, true) && !MermaidLabelText.HasMath(body);
                if (!markdown && !(pixels && written.Contains('<')))
                    return null;
            }
            string source = !markdown ? written.ToString() : visible ? string.Concat("\\", written[..1], body) : body.ToString();
            var label = MermaidLabelText.ReadDecoded(document, span, source, markdown);
            return label.Runs is { } runs && LabelMarkup.Styled(runs) ? label : label with { Runs = null };
        }

        internal bool Relation(int row) {
            ref ClassRelationData data = ref Data<ClassRelationData>(row);
            if (!Cardinality(data.FromCardinality, out MermaidLabelText fromText) || !Cardinality(data.ToCardinality, out MermaidLabelText toText)
                || (!data.IsFromInterface && !Generic(data.From)) || (!data.IsToInterface && !Generic(data.To))) {
                return false;
            }

            if (pixels && ((data.FromEnd != ClassRelationEnd.None && data.ToEnd != ClassRelationEnd.None) || data.FromEnd == ClassRelationEnd.Lollipop || data.ToEnd == ClassRelationEnd.Lollipop))
                return Ended(ref data, row, fromText, toText);
            if (!pixels)
                return CellRelation(ref data, row, fromText, toText);

            string label = RelationLabel(data.Label);
            if (!ValidText(data.Label, label))
                return false;
            if (_edges.Count >= maximumEdges)
                return document.FailOnce(data.Operator, DiagnosticCode.TooManyEdges, Cap.Edges(maximumEdges, "relationships", pixels));
            bool fromMarker = data.FromEnd != ClassRelationEnd.None;
            ClassRelationEnd marker = fromMarker ? data.FromEnd : data.ToEnd;
            bool dashed = data.Line == ClassLineStyle.Dashed;
            RelationKind kind = marker switch {
                ClassRelationEnd.Inheritance => dashed ? RelationKind.Realization : RelationKind.Inheritance,
                ClassRelationEnd.Composition => RelationKind.Composition,
                ClassRelationEnd.Aggregation => RelationKind.Aggregation,
                ClassRelationEnd.Arrow when dashed => RelationKind.Dependency,
                _ => RelationKind.Association,
            };
            // Arrow-like markers end the edge; diamonds start it.
            bool arrowLike = marker is ClassRelationEnd.Inheritance or ClassRelationEnd.Arrow;
            bool reverse = marker != ClassRelationEnd.None && (fromMarker == arrowLike);
            string? fromMultiplicity = fromText.Text.Length == 0 ? null : fromText.Text;
            string? toMultiplicity = toText.Text.Length == 0 ? null : toText.Text;
            int from = graphIndex[data.From.Row];
            int to = graphIndex[data.To.Row];
            Terminals(reverse ? toText.Runs : fromText.Runs, reverse ? fromText.Runs : toText.Runs);
            _edges.Add(new(reverse ? to : from, reverse ? from : to, label, arrowLike, dashed, Relation: kind,
                FromMultiplicity: reverse ? toMultiplicity : fromMultiplicity, ToMultiplicity: reverse ? fromMultiplicity : toMultiplicity) {
                // As in Mermaid, the class written first comes first, whichever end the marker is on.
                ReverseRanking = reverse,
                SourceSpan = Row(row).Span,
            });
            return true;
        }

        /// <summary>
        /// A relation as Mermaid 13's text output draws it (diagram-class's layout/prepare.ts <c>relationEdges</c>, ascii/edges.ts): from the
        /// class written first to the other, each end's marker at its own end, two-way ones too, and each multiplicity past its end's marker.
        /// A lollipop whose other end has no marker ends at its interface, the name written there as bare text.
        /// </summary>
        private bool CellRelation(ref ClassRelationData data, int row, in MermaidLabelText fromText, in MermaidLabelText toText) {
            string label = RelationLabel(data.Label);
            if (!ValidText(data.Label, label))
                return false;
            if (_edges.Count >= maximumEdges)
                return document.FailOnce(data.Operator, DiagnosticCode.TooManyEdges, Cap.Edges(maximumEdges, "relationships", pixels));
            int from = graphIndex[data.From.Row], to = graphIndex[data.To.Row];
            if ((data.IsFromInterface && !Interface(data.From, to, out from)) || (data.IsToInterface && !Interface(data.To, from, out to)))
                return false;
            bool dashed = data.Line == ClassLineStyle.Dashed;
            // What the link says it is: the marker at the end written second, else the first's.
            RelationKind kind = (data.ToEnd != ClassRelationEnd.None ? data.ToEnd : data.FromEnd) switch {
                ClassRelationEnd.Inheritance => dashed ? RelationKind.Realization : RelationKind.Inheritance,
                ClassRelationEnd.Composition => RelationKind.Composition,
                ClassRelationEnd.Aggregation => RelationKind.Aggregation,
                ClassRelationEnd.Arrow when dashed => RelationKind.Dependency,
                _ => RelationKind.Association,
            };
            _edges.Add(new(from, to, label, false, dashed, Relation: kind,
                FromMultiplicity: fromText.Text.Length == 0 ? null : fromText.Text, ToMultiplicity: toText.Text.Length == 0 ? null : toText.Text) {
                FromMarker = Marker(data.FromEnd),
                ToMarker = Marker(data.ToEnd),
                SourceSpan = Row(row).Span,
            });
            return true;
        }

        /// <summary>A two-way relation, or one with a lollipop: each end has the marker written there.</summary>
        private bool Ended(ref ClassRelationData data, int row, in MermaidLabelText fromText, in MermaidLabelText toText) {
            string label = RelationLabel(data.Label);
            if (!ValidText(data.Label, label))
                return false;
            if (_edges.Count >= maximumEdges)
                return document.FailOnce(data.Operator, DiagnosticCode.TooManyEdges, Cap.Edges(maximumEdges, "relationships", pixels));
            int from = graphIndex[data.From.Row], to = graphIndex[data.To.Row];
            if ((data.IsFromInterface && !Interface(data.From, to, out from)) || (data.IsToInterface && !Interface(data.To, from, out to)))
                return false;
            Terminals(fromText.Runs, toText.Runs);
            _edges.Add(new(from, to, label, false, data.Line == ClassLineStyle.Dashed,
                FromMultiplicity: fromText.Text.Length == 0 ? null : fromText.Text,
                ToMultiplicity: toText.Text.Length == 0 ? null : toText.Text) { FromMarker = Marker(data.FromEnd), ToMarker = Marker(data.ToEnd), SourceSpan = Row(row).Span });
            return true;
        }

        private void Terminals(List<PixelTextLine>? from, List<PixelTextLine>? to) {
            from = TerminalRuns(from);
            to = TerminalRuns(to);
            if (from is not null || to is not null)
                (_terminalRuns ??= []).Add(_edges.Count, (from, to));
        }

        private static List<PixelTextLine>? TerminalRuns(List<PixelTextLine>? lines) {
            if (lines is null)
                return null;
            foreach (PixelTextLine line in lines) {
                if (line.Bullet >= 0)
                    return lines;
                foreach (PixelTextRun run in line.Runs) {
                    if (run.Styled)
                        return lines;
                }
            }
            return null;
        }

        private static EdgeMarker Marker(ClassRelationEnd end) => end switch {
            ClassRelationEnd.Inheritance => EdgeMarker.Triangle,
            ClassRelationEnd.Composition => EdgeMarker.Diamond,
            ClassRelationEnd.Aggregation => EdgeMarker.HollowDiamond,
            ClassRelationEnd.Arrow => EdgeMarker.Arrow,
            ClassRelationEnd.Lollipop => EdgeMarker.Circle,
            _ => EdgeMarker.None,
        };

        private string RelationLabel(SourceSpan span) {
            if (span.IsEmpty)
                return string.Empty;
            if (!pixels)
                return CellLabel(span);
            var parsed = MermaidLabelText.Read(document, span, _markdownAlwaysOn);
            if (parsed.Runs is { } runs)
                (_richLabels ??= [])[~_edges.Count] = runs;
            return parsed.Text;
        }

        /// <summary>A label at a relation's end, decoded; cells write it on one line.</summary>
        private bool Cardinality(SourceSpan span, out MermaidLabelText label) {
            label = new(string.Empty, null);
            if (span.IsEmpty && span.Start == 0)
                return true;
            if (pixels) {
                label = MermaidLabelText.Read(document, span, _markdownAlwaysOn);
                return ValidText(span, label.Text);
            }
            label = new(CellLabel(span).Replace('\n', ' '), null);
            return ValidText(span, label.Text);
        }

        /// <summary>The plain text of a label, read as the pixels read it.</summary>
        private string CellLabel(SourceSpan span) {
            LabelWarnings.CheckWritten(document, span);
            return LabelMarkup.Decode(document, null, Text(span), quoted: MermaidLabelText.IsQuoted(document, span));
        }

        private const string NoteWithoutClass = "No class has this name, so the note is drawn without a line to one. A generic class is named without its type here.";
        private const string BacktickTarget = "A `cssClass` list names its classes without backticks, so this name styles none.";

        internal bool Note(int row) {
            ref ClassNoteData data = ref Data<ClassNoteData>(row);
            if (pixels) {
                if (_notes.Count >= maximumNodes)
                    return document.FailOnce(Row(row).Span, DiagnosticCode.TooManyNodes, Cap.Nodes(maximumNodes, "notes", host: true));
            }
            else if (_notes.Count == MaxNotes) {
                return document.FailOnce(Row(row).Span, DiagnosticCode.TooManyStatements, Cap.Nodes(MaxNotes, "notes", host: false));
            }

            string text;
            List<PixelTextLine>? runs = null;
            if (!data.Block) {
                (text, runs) = NoteText(Text(data.Text));
            }
            else {
                // The first line is kept as written after the quote; later lines are trimmed, comment-free and non-empty.
                var builder = new StringBuilder();
                ReadOnlySpan<char> lines = Text(data.Text);
                bool first = true;
                int count = 0;
                foreach (Range range in lines.SplitAny('\r', '\n')) {
                    count++;
                }

                int index = 0;
                foreach (Range range in lines.SplitAny('\r', '\n')) {
                    index++;
                    bool last = index == count;
                    if (first) {
                        builder.Append(lines[range].TrimEnd());
                        first = false;
                        continue;
                    }

                    ReadOnlySpan<char> line = WithoutComment(lines[range]).Trim();
                    if (line.IsEmpty && !last)
                        continue;
                    if (!pixels && builder.Length + line.Length + (last ? 1 : 0) > MaxNoteLength)
                        return document.FailOnce(data.Text, DiagnosticCode.LabelTooLong, Cap.Length(MaxNoteLength, "A note", host: false));
                    builder.Append('\n').Append(line);
                }

                (text, runs) = NoteText(builder.ToString());
            }

            if (pixels && !ValidText(data.Text, text))
                return false;

            int targetRow = data.Target.IsEmpty ? -1 : ClassNames.Find(document, data.Target);
            // A note for a name that only lollipops have, or none, is a floating one.
            if (targetRow >= 0 && !Data<ClassNodeData>(targetRow).IsClass)
                targetRow = -1;
            if (targetRow < 0 && !data.Target.IsEmpty)
                document.Report(DiagnosticSeverity.Warning, data.Target, DiagnosticCode.InvalidNote, NoteWithoutClass, default);
            string target = targetRow < 0 ? string.Empty : ClassNames.Text(document, Data<ClassNodeData>(targetRow).Id);
            _notes.Add(new(target, text, false) { SourceSpan = Row(row).Span, Runs = runs });
            return true;

            // A markdown string and a tag as <b> keep their styles in pixels (diagram-class layout/prepare.ts noteViews).
            MermaidLabelText NoteText(ReadOnlySpan<char> written) {
                ReadOnlySpan<char> inner = Unquote(written.Trim());
                bool markdownString = MermaidLabelText.TakeMarkdownString(ref inner, unquote: false, quoted: true);
                if (!markdownString && !_markdownAlwaysOn && !(pixels && inner.Contains('<'))) {
                    LabelWarnings.Check(document, Data<ClassNoteData>(row).Text, inner, false);
                    return new(Decode(written), null);
                }
                var label = MermaidLabelText.ReadText(document, Data<ClassNoteData>(row).Text, inner, _markdownAlwaysOn, markdownString: markdownString);
                return pixels ? label : label with { Runs = null };
            }
        }

        private bool ValidText(SourceSpan span, ReadOnlySpan<char> text) {
            if (ValidDiagramLabel(text, maxLength: pixels ? maximumTextLength : MermaidLimits.MaxLabelLength))
                return true;
            if (!pixels)
                return document.FailOnce(span, DiagnosticCode.InvalidLabelText);
            document.ErrorOnce(span, text.Length > maximumTextLength ? DiagnosticCode.TextTooLong : DiagnosticCode.InvalidLabelText, Cap.Length(maximumTextLength, "A label", host: true, text.Length));
            return false;
        }

        internal bool Direction(int row) {
            _direction = DiagramDirections.Keyword(Data<ClassDirectionData>(row).Direction);
            return true;
        }

        internal bool Style(int row) {
            var node = new SyntaxNode(document, row);
            _styles ??= new(pixels, hostEntries: pixels ? maximumStyles : null, decorationResets: pixels);
            // On the text path a style Mermaid 13's text cannot read costs only that style.
            bool parsed = node.Is<StyleClassAssignment>() ? CssClass(node.As<StyleClassAssignment>())
                : pixels ? _styles.Parse(Text(Row(row).Span)) : TextDrops.Style(document, _styles, Row(row).Span, Text(Row(row).Span), "colours and styles");
            return parsed || document.FailOnce(Row(row).Span, _styles.LimitExceeded ? DiagnosticCode.StyleLimitExceeded : DiagnosticCode.InvalidStyle, _styles.Over);
        }

        /// <summary>
        /// <c>cssClass "A,B c" name</c>: the string's names are the classes' ids, blanks included, without their generic part
        /// (<c>C1~T~</c> is <c>C1</c>), as Mermaid finds the class.
        /// </summary>
        private bool CssClass(StyleClassAssignment assignment) {
            ReadOnlySpan<char> targets = Text(assignment.TargetsSpan), classes = Text(assignment.ClassesSpan);
            foreach (Range range in targets.Split(',')) {
                ReadOnlySpan<char> name = targets[range].Trim();
                if (name.IndexOf('~') is > 0 and int generic)
                    name = name[..generic];
                if (name.Contains('`')) {
                    (int offset, int length) = range.GetOffsetAndLength(targets.Length);
                    document.Report(DiagnosticSeverity.Warning, SourceSpan.FromBounds(assignment.TargetsSpan.Start + offset, assignment.TargetsSpan.Start + offset + length),
                        DiagnosticCode.InvalidStyle, BacktickTarget, default);
                }
                else if (!name.IsEmpty && !_styles!.AddClasses(name.ToString(), classes)) {
                    if (pixels || _styles.LimitExceeded)
                        return false;
                    TextDrops.Warn(document, assignment.Node.Span, "colours and styles");
                    return true;
                }
            }
            return true;
        }

        internal bool ClassRef(int row) {
            _styles ??= new(pixels, hostEntries: pixels ? maximumStyles : null, decorationResets: pixels);
            return _styles.AddClass(_nodes[graphIndex[new StyleClassReference(new SyntaxNode(document, row)).Owner.Index]].Id, Text(Row(row).Span))
                || document.FailOnce(Row(row).Span, DiagnosticCode.StyleLimitExceeded, _styles.Over);
        }

        internal bool NotRendered(int row, DiagnosticSeverity severity) {
            document.Report(severity, Row(row).Span, DiagnosticCode.NotRendered);
            return true;
        }

        /// <summary>What both layouts need after the last row, while the row map is rented.</summary>
        internal bool Finish() {
            if (_nodes.Count == 0 && (pixels ? !_hasStatements : _notes.Count == 0))
                return document.FailOnce(_keyword, DiagnosticCode.EmptyDiagram);
            if (pixels) {
                if (!Headers())
                    return false;
                foreach (Node node in _nodes) {
                    if (node.Label.Length > maximumTextLength && !ValidText(node.SourceSpan ?? _keyword, node.Label))
                        return false;
                }
            }
            if (_cellTypes is not null) {
                foreach ((int index, SourceSpan type) in _cellTypes)
                    _nodes[index].Label = string.Concat(_nodes[index].Label, "<", Text(type), ">");
            }
            if (_annotations is not null) {
                foreach ((int index, SourceSpan name) in _annotations) {
                    Node node = _nodes[index];
                    string annotation = string.Concat("«", AnnotationText(name), "»");
                    node.Label = annotation + "\n" + node.Label;
                    node.HeaderLines = Math.Max(1, node.HeaderLines) + 1;
                    if (_richLabels is { } labels && labels.TryGetValue(index, out List<PixelTextLine>? runs))
                        runs.Insert(0, new PixelTextLine([new(annotation)]));
                }
            }
            if (pixels) {
                foreach ((int index, List<string> lines) in _members) {
                    if (lines.Count > 0)
                        _nodes[index].Label += "\n" + string.Join('\n', lines);
                }
            }
            else {
                Compartments();
            }

            if (_namespaces) {
                // Each note stands in the namespace it is written in, or in none.
                if (_notes.Count > 0) {
                    _noteParents = new(_notes.Count);
                    for (int row = 1; row < document.NodeCount; row++) {
                        if (Row(row).Kind != SyntaxKind.ClassNote)
                            continue;
                        int parent = Row(row).Parent;
                        _noteParents.Add(Row(parent).Kind == SyntaxKind.ClassNamespace ? graphIndex[parent] : -1);
                    }
                }
                for (int row = 1; row < document.NodeCount; row++) {
                    if (Row(row).Kind == SyntaxKind.ClassNode && graphIndex[row] >= 0) {
                        int parent = Row(row).Parent;
                        _nodes[graphIndex[row]].Parent = Row(parent).Kind == SyntaxKind.ClassNamespace ? graphIndex[parent] : -1;
                    }
                }
                // An interface stands beside its class.
                foreach ((int node, int owner) in CollectionsMarshal.AsSpan(_interfaces))
                    _nodes[node].Parent = _nodes[owner].Parent;
            }

            if (_styles is not null) {
                _styles.Apply(_nodes, groups: false);
                // Not even the default class definition is for interfaces.
                foreach ((int node, _) in CollectionsMarshal.AsSpan(_interfaces))
                    _nodes[node].Style = default;
            }
            return true;
        }

        /// <summary>
        /// Each class box's label on the cell path: its header, its attributes and its methods, as Mermaid 13's text output draws a class
        /// (<c>measureBox</c> in diagram-class's layout/box.ts, with a border and no padding): a compartment with no member is one blank row,
        /// and <c>class.hideEmptyMembersBox</c> leaves it out. The layout puts a rule over each compartment (<see cref="Node.MethodSource"/>).
        /// </summary>
        private void Compartments() {
            bool hideEmpty = ThemeReader.GraphMetrics(document).HideEmpty == true;
            for (int index = 0; index < _nodes.Count; index++) {
                Node node = _nodes[index];
                if (node.Shape != ShapeKind.Class)
                    continue;
                _members.TryGetValue(index, out List<string>? attributes);
                List<string>? methods = null;
                _methods?.TryGetValue(index, out methods);
                int attributeCount = attributes?.Count ?? 0, methodCount = methods?.Count ?? 0;
                if (hideEmpty && attributeCount + methodCount == 0)
                    continue;
                int header = node.Label.AsSpan().Count('\n') + 1, above = header;
                var label = new StringBuilder(node.Label);
                if (!hideEmpty || attributeCount > 0) {
                    label.Append('\n');
                    above++;
                    if (attributeCount > 0) {
                        label.AppendJoin('\n', attributes!);
                        foreach (string attribute in attributes!)
                            above += attribute.AsSpan().Count('\n');
                        above += attributeCount - 1;
                    }
                }
                if (!hideEmpty || methodCount > 0) {
                    label.Append('\n');
                    if (methodCount > 0)
                        label.AppendJoin('\n', methods!);
                    if (above > header)
                        node.MethodSource = (ushort)above;
                }
                node.Label = label.ToString();
                node.HeaderLines = header;
            }
        }

        private bool Headers() {
            if (_headers is null)
                return true;
            foreach ((int index, Header header) in _headers) {
                Node node = _nodes[index];
                int length = node.Label.Length + (header.Type.IsEmpty ? 0 : header.Type.Length + 2);
                if (header.Annotations is { } annotations) {
                    foreach (SourceSpan name in annotations)
                        length += name.Length + 3;
                }

                if (length > maximumTextLength) {
                    document.ErrorOnce(header.LastSpan, DiagnosticCode.TextTooLong, Cap.Length(maximumTextLength, "A class's name with its type and annotations", host: true, length));
                    return false;
                }
                string text;
                if (header.Annotations is { Count: > 0 } names) {
                    var builder = new StringBuilder(length);
                    foreach (SourceSpan name in names)
                        builder.Append('«').Append(AnnotationText(name)).Append("»\n");
                    builder.Append(node.Label);
                    if (!header.Type.IsEmpty)
                        builder.Append('<').Append(Text(header.Type)).Append('>');
                    text = builder.ToString();
                }
                else {
                    text = string.Concat(node.Label, "<", Text(header.Type), ">");
                }
                node.Label = text;
                node.HeaderLines = text.AsSpan().Count('\n') + 1;
                List<PixelTextLine>? runs = null;
                bool plain = _richLabels?.TryGetValue(index, out runs) != true;
                if (plain && header.Annotations is { Count: > 0 } over) {
                    runs = [];
                    foreach (Range line in node.Label.AsSpan().Split('\n'))
                        runs.Add(new PixelTextLine([new(node.Label[line])]));
                    runs.RemoveRange(0, over.Count);
                    (_richLabels ??= [])[index] = runs;
                }
                if (runs is not null) {
                    if (!plain && !header.Type.IsEmpty && runs.Count > 0)
                        runs[^1].Runs.Add(new(string.Concat("<", Text(header.Type), ">")));
                    if (header.Annotations is { } styledNames) {
                        // The name is bold and what is over it is not (diagram-class layout/box.ts measureBox).
                        foreach (PixelTextLine name in runs) {
                            foreach (ref PixelTextRun run in CollectionsMarshal.AsSpan(name.Runs))
                                run = run with { Decoration = run.Decoration | LabelDecoration.Bold };
                        }

                        int line = 0;
                        foreach (SourceSpan name in styledNames)
                            runs.Insert(line++, new PixelTextLine([new(string.Concat("«", AnnotationText(name), "»"))]));
                    }
                }
            }
            return true;
        }

        internal bool Layout(int width, out TextScene? scene) {
            scene = null;
            if (!MermaidLimits.FitsCellLayout(document, _nodes.Count + _notes.Count))
                return false;
            // A note is a box of its own with a line to its class, as in Mermaid 13 (`noteViews` in diagram-class layout/prepare.ts), so it
            // takes its place in the ranks like any other; a floating one has no line.
            int classes = _nodes.Count, relations = _edges.Count;
            try {
                for (int i = 0; i < _notes.Count; i++) {
                    Note note = _notes[i];
                    int target = note.Target.Length == 0 ? -1 : classes - 1;
                    while (target >= 0 && _nodes[target].Id != note.Target)
                        target--;
                    if ((target < 0 && note.Target.Length > 0) || !ValidDiagramLabel(note.Text, literal: true))
                        return document.FailOnce(_keyword, DiagnosticCode.LayoutFailed);
                    int index = _nodes.Count;
                    _nodes.Add(new Node(NoteLayout.NotePrefix + i.ToString(CultureInfo.InvariantCulture)) {
                        Label = note.Text,
                        Parent = _noteParents?[i] ?? -1,
                        Shape = ShapeKind.RoundedRectangle,
                        SourceSpan = note.SourceSpan,
                        Style = new() { Stroke = TextColor.Of(0xb9a557), Fill = TextColor.Of(0x443a26), Color = TextColor.Of(0xffffe0) }
                    });
                    if (target >= 0)
                        _edges.Add(new(index, target, string.Empty, false, true));
                }
                bool laidOut = _namespaces
                    ? ArrangeCompound(_nodes, _edges, _direction.AsMemory(), document.SourceMemory, MermaidLimits.TextColumns(width), out scene)
                    : GraphLayout.Arrange(_nodes, _edges, _direction.AsMemory(), document.SourceMemory, MermaidLimits.TextColumns(width), out scene);
                if (!laidOut)
                    return document.FailOnce(_keyword, DiagnosticCode.LayoutFailed);
            }
            finally {
                _nodes.RemoveRange(classes, _nodes.Count - classes);
                _edges.RemoveRange(relations, _edges.Count - relations);
            }
            // Mermaid 13 writes the drawing from its first drawn row and column (finish and trimmed in shared/ascii/diagram.ts); a
            // namespace's top level keeps a margin to route in, which goes where nothing is drawn.
            scene = CellCanvas.Cropped(scene!);
            // The key goes under the drawing once the scene parser has put the title over it.
            ClassKey.t_drawn = ClassKey.Of(_edges, _notes.Count);
            return true;
        }

        internal PixelGraph? Arrange(in LayoutSettings options) {
            ThemeReader.GraphGeometry geometry = ThemeReader.GraphMetrics(document);
            foreach (Node node in _nodes) {
                if (node.Shape == ShapeKind.Class) {
                    node.HideEmptyMembers = geometry.HideEmpty;
                }
                // Wrapped only to fit the host (Mermaid 13 never wraps class text).
                if (node.Shape is ShapeKind.Class or ShapeKind.Cluster)
                    node.PixelWrapWidth = float.PositiveInfinity;
            }
            // `class.nodeSpacing` runs across the flow and `class.rankSpacing` along it, 50 each when unset (diagram-class layout/prepare.ts graphSpacing).
            // `class.padding` is the room around each part of a class box (diagram-class layout/box.ts); the layout pads a class box
            // 1.2 times its options' padding (12 from the default 10), so the source's value is given at that ratio.
            LayoutSettings layout = options with {
                Padding = (geometry.Padding / 1.2f) ?? options.Padding,
                Margin = geometry.Margin ?? options.Margin,
                NodeSpacing = geometry.NodeSpacing ?? options.NodeSpacing,
                RankSpacing = geometry.RankSpacing ?? options.RankSpacing,
                TitleShift = ThemeReader.TitleShift(document),
                RootTitlePad = 8,
                GroupTitlePlace = FlowchartConfiguration.GroupTitlePosition(document, ThemeReader.Found.ClassGroupTitlePosition, topOnly: false)
            };
            // Mermaid 13's class ink is one rule for every family (diagram-class theme/table.ts classText: primaryTextColor in
            // the classic family, textColor in redux); palette slots only where the theme writes a palette
            // (shared/src/svg/document.ts paletteSlots).
            if (options.Theme is { } theme) {
                int slot = 0;
                foreach (Node node in _nodes) {
                    if (node.Shape == ShapeKind.Class) {
                        SceneStyle defaults = new() { Color = TextColor.Of(theme.ClassText ?? theme.NodeText) };
                        defaults = defaults.Merge(theme.NodeSlot(slot++));
                        node.Style = defaults.Merge(PixelClusters.Ink(node.Style, theme));
                    }
                    else if (node.Shape == ShapeKind.Cluster) {
                        node.Style = PixelClusters.TitleInk(node.Style, theme);
                    }
                    // A lollipop's interface name is class text too (render/render.ts classText).
                    else if (theme.ClassText?.Rgb is int ink && node.Shape == ShapeKind.Text && node.Id.StartsWith(InterfacePrefix, StringComparison.Ordinal)) {
                        node.Style = new SceneStyle { Color = TextColor.Of(ink) }.Merge(node.Style);
                    }
                }
                // A relation label is inked in classEdgeLabelColor, which falls back to textColor, not classText (theme/table.ts).
                for (int i = 0; i < _edges.Count; i++) {
                    // Multiplicities are class text (render/render.ts classText).
                    _edges[i] = _edges[i] with {
                        Style = new SceneStyle { Color = TextColor.Of(theme.EdgeLabelText ?? theme.Text) }.Merge(_edges[i].Style),
                        EndColor = TextColor.Of(theme.ClassText ?? theme.NodeText)
                    };
                }
            }
            List<Note> notes = _notes.ConvertAll(static note => note with { Left = true });
            List<PixelRichLabel>? rich = null;
            if (_richLabels is { Count: > 0 } || _memberDecorations is { Count: > 0 } || _memberRuns is { Count: > 0 } || _terminalRuns is { Count: > 0 }) {
                int count = _richLabels?.Count ?? 0;
                if (_memberDecorations is { } memberDecorations) {
                    foreach (int owner in memberDecorations.Keys) {
                        if (_richLabels is null || !_richLabels.ContainsKey(owner))
                            count++;
                    }
                }

                if (_terminalRuns is { } terminalRuns) {
                    foreach (int edge in terminalRuns.Keys) {
                        if (_richLabels is null || !_richLabels.ContainsKey(~edge))
                            count++;
                    }
                }

                rich = new(count + (_memberRuns?.Count ?? 0));
                for (int i = 0; i < _nodes.Count; i++) {
                    List<PixelTextLine>? runs = null;
                    List<LabelDecoration>? decorations = null;
                    _richLabels?.TryGetValue(i, out runs);
                    _memberDecorations?.TryGetValue(i, out decorations);
                    List<List<PixelTextRun>?[]?>? cells = null;
                    _memberRuns?.TryGetValue(i, out cells);
                    if (runs is not null || decorations is not null || cells is not null)
                        rich.Add(new(i, runs, null) { TableRowDecorations = decorations, TableCells = cells, OwnWeight = _headers is { } headers && headers.TryGetValue(i, out Header header) && header.Annotations is not null });
                }
                for (int i = 0; i < _edges.Count; i++) {
                    List<PixelTextLine>? runs = null;
                    (List<PixelTextLine>? From, List<PixelTextLine>? To) terminal = default;
                    _richLabels?.TryGetValue(~i, out runs);
                    _terminalRuns?.TryGetValue(i, out terminal);
                    if (runs is not null || terminal.From is not null || terminal.To is not null)
                        rich.Add(new(~i, runs, null) { FromMultiplicity = terminal.From, ToMultiplicity = terminal.To });
                }
            }
            (EdgeCurve? curve, EdgeRouting routing) = ThemeReader.TypeRouting(document, curvedByDefault: false);
            var graph = PixelGraph.Arrange(_nodes, _edges, notes, _direction, layout, responsiveLayout: true, classDiagram: true, richLabels: rich, noteParents: _noteParents, routing: routing,
                // Namespaces and notes are padded by class.padding too, 16 and 6 when unset (diagram-class layout/prepare.ts GROUP_PAD, NOTE_PAD).
                compoundPadding: geometry.Padding ?? 16, notePadding: geometry.Padding ?? 6);
            if (graph is null) {
                MermaidLimits.FailLayout(document, _keyword);
            }
            else {
                MermaidLimits.ReportSimplified(document, graph.Graph.Simplified);
                graph.AvoidHeaderEdges = true;
                graph.HopStyle = ThemeReader.GraphLineHops(document);
                graph.Curve = curve;
            }
            return graph;
        }
    }
}
