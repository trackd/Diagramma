using static Diagramma.Layout.Cells.GraphLayout;
using static Diagramma.Mermaid.Parsing.Tokens.SyntaxReader;

namespace Diagramma.Mermaid.Diagrams.ZenUml;

/// <summary>
/// ZenUML's cell drawing. Mermaid 13 draws ZenUML text with "the sequence diagram's line and endpoint conventions"
/// (diagram-zenuml/src/ascii.ts) over its own cell layout; Diagramma draws it through the sequence diagram's cell layout
/// (<see cref="SequenceTextLayout"/>), which says the same: participants in order (the implicit caller a dot, a header's
/// <c>@annotator</c> and <c>&lt;&lt;stereotype&gt;&gt;</c> over its name), each message in order with Mermaid's flat cell number
/// (<c>1. call()</c>; an assignment's implicit return has none), a call's activation for its block, returns and implicit
/// returns dotted, async messages with an open head, fragments as frames headed <c>alt [cond]</c> with sections
/// <c>[else]</c>, <c>[catch e]</c>, comments as notes beside their sender, references as notes over their participants and
/// dividers as rules. A participant group is a box round its members' columns under its label, and a participant a
/// <c>new</c> creates is headed at that message, as Mermaid 13 draws both.
/// </summary>
internal static class ZenUmlTextLayout {
    internal static bool Arrange(MermaidDocument document, int availableWidth, out TextScene? scene) {
        scene = null;
        if (document.HasErrors)
            return false;
        int[] participantIndex = ArrayPool<int>.Shared.Rent(document.NodeCount);
        try {
            participantIndex.AsSpan(0, document.NodeCount).Fill(-1);
            return new Arranger(document, participantIndex).Run(availableWidth, out scene);
        }
        finally {
            ArrayPool<int>.Shared.Return(participantIndex);
        }
    }

    private sealed class Arranger(MermaidDocument document, int[] participantIndex) {
        private readonly List<Node> _participants = [];
        private readonly List<SequenceTextLayout.Event> _events = [];
        private readonly List<SequenceTextLayout.Frame> _frames = [];
        private readonly List<int> _nesting = [];
        private List<SequenceTextLayout.Bar>? _activations;
        private List<SequenceTextLayout.Band>? _groups;
        private bool[]? _used; // participants a message or a note has reached
        private int[]? _active; // open activations per participant
        private readonly bool _showNumbers = ZenUmlConfiguration.ZenUmlGeometry(document).ShowNumbers ?? true;
        private readonly bool _markdown = ThemeReader.MarkdownAlwaysOn(document);
        private int _number;
        private int _notes;
        private int _maxDepth;
        private string? _title;

        private ref SyntaxRow Row(int row) => ref document.Row(row);
        private ref ZenUmlStatementData Statement(int row) => ref document.Table<ZenUmlStatementData>().Items[document.Row(row).Payload];
        private bool Fail(SourceSpan span, DiagnosticCode code, in Cap cap = default) => document.Fail(span, code, cap);

        internal bool Run(int availableWidth, out TextScene? scene) {
            scene = null;
            int root = -1;
            bool starter = false;
            foreach (ZenUmlDiagram diagram in document.Descendants<ZenUmlDiagram>()) {
                root = diagram.Node.Index;
                starter = diagram.HasImplicitStarter;
            }
            if (root < 0)
                return false;
            if (starter)
                _participants.Add(new Node("●") { Shape = ShapeKind.InitialState });
            foreach (ZenUmlParticipant participant in document.Descendants<ZenUmlParticipant>()) {
                if (participant.IsCanonical && !Participant(participant))
                    return false;
            }
            if (!Groups())
                return false;
            for (int row = 1; row < document.NodeCount; row++) {
                if (Row(row).Kind == SyntaxKind.Title && !Title(row))
                    return false;
            }
            if (!Walk(root))
                return false;
            if (_participants.Count == 0) {
                if (_events.Count == 0 && (_title is null || LabelWarnings.t_text))
                    return SceneComposer.TitleAlone(document, _title, Row(root).Span, availableWidth, out scene);
                // A blank column as wide as the widest reference line, so a frame drawn before any participant keeps its words whole.
                int widest = 0;
                foreach (SequenceTextLayout.Event item in _events) {
                    foreach (Range line in item.Text.AsSpan().Split('\n'))
                        widest = Math.Max(widest, TerminalCells.Measure(item.Text.AsSpan()[line]));
                }
                _participants.Add(new Node("$empty") { Shape = ShapeKind.Text, Lines = { new string(' ', widest) } });
            }
            if ((_participants.Count * 2) + _notes + _frames.Count + (_activations?.Count ?? 0) + (_groups?.Count ?? 0) > SequenceTextLayout.MaxElements)
                return Fail(Row(root).Span, DiagnosticCode.TooManyStatements, new Cap(SequenceTextLayout.MaxElements, "participant boxes, groups, notes, frames and activations"));
            return (SequenceTextLayout.Arrange(document.Source, availableWidth, _participants, _events, _frames, _activations, _notes, _maxDepth,
                        ZenUmlConfiguration.ZenUmlGeometry(document).MirrorActors is true, out scene, _groups, namesLow: false)
                    && SceneComposer.Caption(scene!, _title, availableWidth, out scene, longText: true))
                || Fail(Row(root).Span, DiagnosticCode.LayoutFailed);
        }

        /// <summary>A participant's header: Mermaid 13's cell header writes the <c>@annotator</c>, then the stereotype, then the name.</summary>
        private bool Participant(ZenUmlParticipant participant) {
            if (_participants.Count == SequenceTextLayout.MaxParticipants)
                return Fail(participant.NameSpan, DiagnosticCode.TooManyNodes, Cap.Nodes(SequenceTextLayout.MaxParticipants, "participants", host: false));
            string id = participant.GetNameText();
            string label = participant.Label.SequenceEqual(participant.Name)
                && participant.LabelInstanceSpan == participant.InstanceSpan
                && ZenUmlText.ShouldDecodeValue(document, participant.LabelSpan) == ZenUmlText.ShouldDecodeValue(document, participant.NameSpan)
                ? id : participant.GetLabelText();
            var node = new Node(id);
            if (!participant.AnnotatorSpan.IsEmpty && !Line(node, string.Concat("@", document.Text(participant.AnnotatorSpan)), participant.AnnotatorSpan))
                return false;
            if (!participant.StereotypeSpan.IsEmpty && !Line(node, string.Concat("<<", ZenUmlShortcodes.Resolve(document.Text(participant.StereotypeSpan).ToString()), ">>"), participant.StereotypeSpan))
                return false;
            if (!participant.ShortcodeSpan.IsEmpty)
                label = ZenUmlShortcodes.Head(document.Text(participant.ShortcodeSpan), label);
            label = PlainText(label, participant.Node.Span);
            if (!ValidDiagramLabel(label))
                return Fail(participant.LabelSpan, DiagnosticCode.InvalidLabelText);
            node.Label = label;
            foreach (Range range in label.AsSpan().Split('\n'))
                node.Lines.Add(label[range]);
            participantIndex[participant.Node.Index] = _participants.Count;
            _participants.Add(node);
            return true;
        }

        /// <summary>
        /// Each group with a member, as Mermaid 13 boxes it (layout/layout.ts buildGroups): round the columns from its first member
        /// to its last. A participant belongs to the group that declared it last.
        /// </summary>
        private bool Groups() {
            foreach (ZenUmlGroup group in document.Descendants<ZenUmlGroup>()) {
                int first = int.MaxValue, last = -1;
                foreach (ZenUmlParticipant participant in document.Descendants<ZenUmlParticipant>()) {
                    if (!participant.IsCanonical || !participant.TryGetGroup(out ZenUmlGroup own) || own.Node.Index != group.Node.Index)
                        continue;
                    int index = participantIndex[participant.Node.Index];
                    first = Math.Min(first, index);
                    last = Math.Max(last, index);
                }
                if (last < 0)
                    continue;
                string label = PlainText(group.GetLabelText(), group.Node.Span);
                if (!ValidDiagramLabel(label) && label.Length > 0)
                    return Fail(group.LabelSpan, DiagnosticCode.InvalidLabelText);
                (_groups ??= []).Add(new(first, last, label));
            }
            return true;
        }

        private bool Line(Node node, string text, SourceSpan span) {
            if (!ValidDiagramLabel(text))
                return Fail(span, DiagnosticCode.InvalidLabelText);
            node.Lines.Add(text);
            return true;
        }

        private bool Title(int row) {
            SourceSpan text = new Title(new SyntaxNode(document, row)).TextSpan;
            _title = PlainText(document.Text(text).ToString(), text);
            return ValidDiagramLabel(_title) || Fail(text, DiagnosticCode.InvalidLabelText);
        }

        /// <summary>
        /// Text output draws no markup: tags go, a written break breaks the line, a character reference is its character, and an emoji shortcode (<c>[rocket]</c>) is its
        /// glyph, as Mermaid 13 draws every ZenUML label but a reference's title.
        /// </summary>
        private string PlainText(string text, SourceSpan span = default, bool shortcodes = true) {
            if (!span.IsEmpty) {
                ReadOnlySpan<char> inner = text;
                bool markdown = MermaidLabelText.TakeMarkdownString(ref inner, unquote: false) || _markdown;
                LabelWarnings.Check(document, span, inner, markdown);
            }
            text = Unmarked(text);
            return shortcodes ? ZenUmlShortcodes.Resolve(text) : text;
        }

        private string Unmarked(string text, bool expression = false) {
            ReadOnlySpan<char> inner = text;
            if (!expression && (MermaidLabelText.TakeMarkdownString(ref inner, unquote: false) || _markdown)) {
                RichLabel.TryReadZenUmlMarkdown(inner.ToString().AsMemory(), out _, out string plain);
                return plain;
            }
            text = MermaidText.ReadBreaks(WithoutMarkup(text, markdown: false));
            if (!text.AsSpan().ContainsAny('\t', '\r'))
                return MermaidText.DecodeReferences(text);
            // A tab is a blank and a carriage return a line break; Mermaid 13 drops the blanks round each line.
            string[] lines = text.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n').Replace('\t', ' ').Split('\n', StringSplitOptions.TrimEntries);
            return MermaidText.DecodeReferences(string.Join('\n', lines));
        }

        /// <summary>A guard as <see cref="PlainText"/> draws it, its shortcodes read inside its brackets only (Mermaid 13 resolves the label, then brackets it).</summary>
        private string Guard(string text) {
            text = Unmarked(text, expression: true);
            int open = text.IndexOf('['), close = text.LastIndexOf(']');
            if (open < 0 || close <= open)
                return text;
            string inner = text[(open + 1)..close], resolved = ZenUmlShortcodes.Resolve(inner);
            return ReferenceEquals(inner, resolved) ? text : string.Concat(text.AsSpan(0, open + 1), resolved, text.AsSpan(close));
        }

        private int Index(int participant) => participant < 0 ? 0 : Math.Max(0, participantIndex[participant]);

        private bool Room(int row) => _events.Count < SequenceTextLayout.MaxEvents || Fail(Row(row).Span, DiagnosticCode.TooManyStatements, new Cap(SequenceTextLayout.MaxEvents, "messages, notes and other steps"));

        /// <summary>Arranges <paramref name="parent"/>'s statements in source order; fragments and calls recurse at most <see cref="SequenceTextLayout.MaxNesting"/> deep.</summary>
        private bool Walk(int parent) {
            for (int row = Row(parent).FirstChild; row >= 0; row = Row(row).NextSibling) {
                if (Row(row).Kind != SyntaxKind.ZenUmlStatement)
                    continue;
                ref ZenUmlStatementData statement = ref Statement(row);
                if (!statement.Comment.IsEmpty && !Comment(row, statement))
                    return false;
                bool ok = statement.Kind switch {
                    ZenUmlStatementKind.Fragment => Fragment(row),
                    ZenUmlStatementKind.Reference => Reference(row),
                    ZenUmlStatementKind.Divider => Divider(row),
                    _ => Message(row),
                };
                if (!ok)
                    return false;
            }
            return true;
        }

        private bool Note(int row, int first, int second, string text, SourceSpan span, int side = 1) {
            text = PlainText(text, span, shortcodes: side == 3);
            if (!ValidDiagramLabel(text))
                return Fail(span, DiagnosticCode.InvalidLabelText);
            if (++_notes > SequenceTextLayout.MaxNotes)
                return Fail(Row(row).Span, DiagnosticCode.TooManyStatements, Cap.Nodes(SequenceTextLayout.MaxNotes, "comments", host: false));
            if (!Room(row))
                return false;
            _events.Add(new(first, second, text, false, note: side) { Depth = _nesting.Count });
            Use(first, second);
            return true;
        }

        /// <summary>A comment, as a note beside the participant Mermaid 13 sets it at: the sender, a creation's left end, a reference's first participant.</summary>
        private bool Comment(int row, in ZenUmlStatementData statement) {
            int column = 0;
            if (statement.Kind == ZenUmlStatementKind.Reference) {
                foreach (ZenUmlReference reference in new ZenUmlStatement(new SyntaxNode(document, row)).References) {
                    column = Index(reference.TryGetParticipant(out ZenUmlParticipant named) ? named.Node.Index : -1);
                    break;
                }
            }
            else if (statement.Kind is not (ZenUmlStatementKind.Fragment or ZenUmlStatementKind.Divider)) {
                int from = Index(statement.From), to = Index(statement.To);
                column = statement.Kind == ZenUmlStatementKind.Create && to < from ? to : from;
            }
            string text = ZenUmlText.Comment(document, statement.Comment, statement.AdditionalComment);
            // A comment that says nothing has no box, as in Mermaid 13.
            return string.IsNullOrWhiteSpace(PlainText(text)) || Note(row, column, column, text, statement.CommentSource, side: 3);
        }

        private bool Reference(int row) {
            int first = int.MaxValue, last = -1;
            var statement = new ZenUmlStatement(new SyntaxNode(document, row));
            foreach (ZenUmlReference reference in statement.References) {
                int index = Index(reference.TryGetParticipant(out ZenUmlParticipant named) ? named.Node.Index : -1);
                first = Math.Min(first, index);
                last = Math.Max(last, index);
            }
            if (last < 0)
                first = last = 0;
            return Note(row, first, last, string.Concat("ref\n", ZenUmlText.Label(document, statement.LabelSpan)), statement.LabelSpan);
        }

        private bool Divider(int row) {
            if (!Room(row))
                return false;
            SourceSpan span = Statement(row).Label;
            string text = PlainText(document.Text(span).ToString(), span);
            if (!ValidDiagramLabel(text))
                return Fail(span, DiagnosticCode.InvalidLabelText);
            _events.Add(new(0, 0, text, false) { FrameKind = 4, Depth = _nesting.Count });
            return true;
        }

        /// <summary>A fragment: a frame headed by its kind and first condition (<c>alt [x]</c>), each later section a rule headed <c>[else]</c> or <c>[catch e]</c>.</summary>
        private bool Fragment(int row) {
            ref ZenUmlStatementData statement = ref Statement(row);
            if (_nesting.Count >= SequenceTextLayout.MaxNesting)
                return Fail(Row(row).Span, DiagnosticCode.NestingTooDeep, Cap.Depth(SequenceTextLayout.MaxNesting, "Frames", host: false));
            if (_frames.Count >= SequenceTextLayout.MaxFrames)
                return Fail(Row(row).Span, DiagnosticCode.TooManyStatements, Cap.Nodes(SequenceTextLayout.MaxFrames, "frames", host: false));
            if (!Room(row))
                return false;
            string keyword = statement.Fragment switch {
                ZenUmlFragmentKind.Alt => "alt",
                ZenUmlFragmentKind.Loop => "loop",
                ZenUmlFragmentKind.Opt => "opt",
                ZenUmlFragmentKind.Par => "par",
                ZenUmlFragmentKind.Try => "try",
                ZenUmlFragmentKind.Critical => "critical",
                _ => "section",
            };
            string title = Guard(ZenUmlText.GuardLabel(document, keyword, statement.Label));
            if (!ValidDiagramLabel(title))
                return Fail(statement.Label, DiagnosticCode.InvalidLabelText);
            int index = _frames.Count;
            _frames.Add(new(_events.Count, _nesting.Count));
            _events.Add(new(0, 0, title, false) { FrameKind = 1, Frame = index });
            _nesting.Add(index);
            _maxDepth = Math.Max(_maxDepth, _nesting.Count);
            bool first = true;
            for (int section = Row(row).FirstChild; section >= 0; section = Row(section).NextSibling) {
                if (Row(section).Kind != SyntaxKind.ZenUmlSection)
                    continue;
                if (!first && !Section(section, index))
                    return false;
                if (!Walk(section))
                    return false;
                first = false;
            }
            if (!Room(row))
                return false;
            _nesting.RemoveAt(_nesting.Count - 1);
            _frames[index].End = _events.Count;
            _events.Add(new(0, 0, string.Empty, false) { FrameKind = 3, Frame = index });
            return true;
        }

        /// <summary>A later section's heading, as Mermaid 13 formats it (layout/fragment-labels.ts formatGuardLabel): <c>[kind label]</c>, or <c>[kind]</c>.</summary>
        private bool Section(int section, int frame) {
            if (!Room(section))
                return false;
            ref ZenUmlSectionData data = ref document.Table<ZenUmlSectionData>().Items[Row(section).Payload];
            string kind = data.Kind switch {
                ZenUmlSectionKind.ElseIf => "else if",
                ZenUmlSectionKind.Else => "else",
                ZenUmlSectionKind.Catch => "catch",
                ZenUmlSectionKind.Finally => "finally",
                _ => document.Text(data.Keyword).ToString(),
            };
            string text = data.Label.IsEmpty ? string.Concat("[", kind, "]") : ZenUmlText.GuardLabel(document, string.Empty, data.Label, kind)[1..];
            text = Guard(text);
            if (!ValidDiagramLabel(text))
                return Fail(data.Label, DiagnosticCode.InvalidLabelText);
            _events.Add(new(0, 0, text, false) { FrameKind = 2, Frame = frame });
            return true;
        }

        /// <summary>A message: a call (solid, filled head, activating its target for its block), an async message (the async head, <c>)</c>) or a return (dotted).</summary>
        private bool Message(int row) {
            ref ZenUmlStatementData statement = ref Statement(row);
            if (!Room(row))
                return false;
            int from = Index(statement.From), to = Index(statement.To);
            ZenUmlStatementKind kind = statement.Kind;
            string label;
            if (kind == ZenUmlStatementKind.Create) {
                // Mermaid 13's cell label of a creation (layout/measure.ts formatCreateLabel): `new Type(args)`, the type as this
                // creation writes it, which a participant declared as `a:Type` or read from a quoted `"b:Type"` is not named by.
                SourceSpan type = statement.Label;
                label = string.Create(CultureInfo.InvariantCulture, $"new {ZenUmlText.Label(document, type)}({document.Text(statement.Arguments).Trim()})");
                if (label.Length > MermaidLimits.MaxLabelLength)
                    return Fail(Row(row).Span, DiagnosticCode.TextTooLong, Cap.Length(MermaidLimits.MaxLabelLength, "A label", host: false, label.Length));
            }
            else if (kind == ZenUmlStatementKind.Sync) {
                long length = statement.ChainCount > 0
                    ? ZenUmlText.ChainLength(document, statement.ChainStart, statement.ChainCount) + ZenUmlText.ArgumentsLength(document, statement.Arguments)
                    : ZenUmlText.InvocationLength(document, statement.Method, statement.Arguments, kind, ZenUmlText.ShouldDecodeValue(document, statement.Method))
                        + ZenUmlText.PrefixLength(document, statement.Method, false);
                if (length > MermaidLimits.MaxLabelLength)
                    return Fail(Row(row).Span, DiagnosticCode.TextTooLong, Cap.Length(MermaidLimits.MaxLabelLength, "A label", host: false, length));
                label = statement.ChainCount > 0
                    ? ZenUmlText.ChainInvocation(document, statement.ChainStart, statement.ChainCount, statement.Arguments, (int)length)
                    : ZenUmlText.Invocation(document, statement.Method, statement.Arguments, creation: false, (int)length);
            }
            else {
                label = kind == ZenUmlStatementKind.Return ? ZenUmlText.DecoratedLabel(document, statement.Label) : document.Text(statement.Label).ToString();
            }
            // A call to the same participant has no return to show its result, so it reads `a = read()`.
            bool assigned = !statement.Assignee.IsEmpty;
            if (assigned && from == to) {
                long length = ZenUmlText.AssignmentLength(document, statement.AssigneeType, statement.Assignee);
                if (length + label.Length + 3 > MermaidLimits.MaxLabelLength)
                    return Fail(Row(row).Span, DiagnosticCode.TextTooLong, Cap.Length(MermaidLimits.MaxLabelLength, "A label", host: false, length + label.Length + 3));
                label = string.Concat(ZenUmlText.Assignment(document, statement.AssigneeType, statement.Assignee, (int)length), " = ", label);
            }
            bool wasUsed = _used is not null && _used[to];
            if (!Add(row, from, to, label, dotted: kind == ZenUmlStatementKind.Return, kind == ZenUmlStatementKind.Async ? SequenceArrowHead.Async : SequenceArrowHead.Filled, numbered: true))
                return false;
            // The participant's first creation heads it, unless it creates itself (as the pixel drawing has it) or a message or a note
            // reached it before: its lifeline is drawn from the top then.
            _events[^1].Creates = kind == ZenUmlStatementKind.Create && from != to && statement.To >= 0 && !wasUsed
                && new ZenUmlParticipant(new SyntaxNode(document, statement.To)).TryGetCreation(out ZenUmlStatement creation) && creation.Node.Index == row;
            if (kind is not (ZenUmlStatementKind.Sync or ZenUmlStatementKind.Create))
                return true;
            // A creation with no block and no result is its arrow alone, as Mermaid 13 draws it: the new participant does nothing yet.
            if (_events[^1].Creates && !assigned && !HasStatements(row))
                return true;
            if (!Activate(to, true, _events.Count - 1, row) || !Walk(row))
                return false;
            // The implicit return of an assignment is labelled with the variable and its type, as the SVG has it: Mermaid 13's text drops the type.
            if (assigned && from != to) {
                long length = ZenUmlText.AssignmentLength(document, statement.AssigneeType, statement.Assignee);
                if (length > MermaidLimits.MaxLabelLength)
                    return Fail(Row(row).Span, DiagnosticCode.TextTooLong, Cap.Length(MermaidLimits.MaxLabelLength, "A label", host: false, length));
                if (!Room(row) || !Add(row, to, from, ZenUmlText.Assignment(document, statement.AssigneeType, statement.Assignee, (int)length), dotted: true, SequenceArrowHead.Filled, numbered: false))
                    return false;
            }
            if (!Room(row) || !Activate(to, false, _events.Count, row))
                return false;
            _events.Add(new(0, 0, string.Empty, false) { Activation = -1 });
            return true;
        }

        /// <summary>Marks the participants from <paramref name="first"/> to <paramref name="second"/> as drawn on: a later creation no longer heads them.</summary>
        private void Use(int first, int second) {
            if (_participants.Count == 0)
                return; // A reference before any participant: its frame stands on the blank column added after the walk.
            _used ??= new bool[_participants.Count];
            _used.AsSpan(Math.Min(first, second), Math.Abs(second - first) + 1).Fill(true);
        }

        private bool HasStatements(int parent) {
            for (int row = Row(parent).FirstChild; row >= 0; row = Row(row).NextSibling) {
                if (Row(row).Kind == SyntaxKind.ZenUmlStatement)
                    return true;
            }
            return false;
        }

        /// <summary>Adds a message; Mermaid 13's cell layout numbers every message but an implicit return, flat (message-rows.ts emitMessage).</summary>
        private bool Add(int row, int from, int to, string label, bool dotted, SequenceArrowHead head, bool numbered) {
            label = PlainText(label, Row(row).Span);
            if (numbered && _showNumbers)
                label = string.Create(CultureInfo.InvariantCulture, $"{++_number}. {label}");
            if (!ValidDiagramLabel(label))
                return Fail(Row(row).Span, DiagnosticCode.InvalidLabelText);
            _events.Add(new(from, to, label, dotted, head) { Depth = _nesting.Count });
            Use(from, from);
            Use(to, to);
            return true;
        }

        private bool Activate(int participant, bool start, int at, int row) {
            _active ??= new int[_participants.Count];
            if (start) {
                _activations ??= [];
                if (_active[participant] >= SequenceTextLayout.MaxActivationDepth)
                    return Fail(Row(row).Span, DiagnosticCode.NestingTooDeep, Cap.Depth(SequenceTextLayout.MaxActivationDepth, "Activations", host: false));
                if (_activations.Count >= SequenceTextLayout.MaxActivations)
                    return Fail(Row(row).Span, DiagnosticCode.TooManyStatements, Cap.Nodes(SequenceTextLayout.MaxActivations, "activations", host: false));
                _activations.Add(new(participant, at, _active[participant]++));
                return true;
            }
            _active[participant]--;
            for (int i = _activations!.Count - 1; i >= 0; i--) {
                if (_activations[i].Participant == participant && _activations[i].End < 0) {
                    _activations[i].End = at;
                    break;
                }
            }
            return true;
        }
    }
}
