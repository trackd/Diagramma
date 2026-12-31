using static Diagramma.Layout.Cells.GraphLayout;
using static Diagramma.Mermaid.Parsing.Tokens.SyntaxReader;
using Canvas = Diagramma.Rendering.Cells.CellCanvas;

namespace Diagramma.Mermaid.Diagrams.Sequence;

/// <summary>
/// Sequence scene path: parse into a <see cref="MermaidDocument"/>, then <see cref="Arranger"/> turns the tree into timeline events and
/// lay them out on a cell canvas. Participants are taken in row order (first mention); statements are walked in tree order,
/// because a block's closing <c>end</c> is an event of its own. Renderer limits are reported as 3xx diagnostics.
/// </summary>
internal static class SequenceTextLayout {
    // The shared limits (Mermaid 13's, as ZenUML counts them): participants, notes, frames and activation bars are boxes,
    // messages and notes are events on the timeline, and frames and activations nest.
    internal const int MaxParticipants = MermaidLimits.MaxNodes;
    internal const int MaxEvents = MermaidLimits.MaxEdges;
    internal const int MaxNotes = MermaidLimits.MaxNodes;
    internal const int MaxFrames = MermaidLimits.MaxNodes;
    internal const int MaxNesting = MermaidLimits.MaxDepth;
    internal const int MaxActivations = MermaidLimits.MaxNodes;
    internal const int MaxActivationDepth = MermaidLimits.MaxDepth;
    internal const int MaxElements = MermaidLimits.MaxNodes;

    /// <summary>Arranges a parsed sequence diagram. Renderer limits and unsupported statements are reported on the document.</summary>
    internal static bool Arrange(MermaidDocument document, int availableWidth, out TextScene? scene) {
        scene = null;
        if (document.HasErrors)
            return false;
        bool wrap = SequenceConfiguration.SequenceWrap(document).Value == true;
        bool mirrorActors = SequenceConfiguration.SequenceMirrorActors(document) ?? true;
        bool showNumbers = SequenceConfiguration.SequenceShowNumbers(document) ?? false;
        (float? width, float? height, float? margin, float? padding, SourceSpan span) = SequenceConfiguration.SequenceGeometry(document);
        if (width is not null || height is not null || margin is not null || padding is not null)
            document.Report(DiagnosticSeverity.Warning, span, DiagnosticCode.NotRendered);
        // Mermaid 13 wraps at `width`, in cells of 8 px, and at 19 cells at least (diagram-sequence layout/metrics.ts), less two on each side.
        int wrapWidth = Math.Clamp((int)MathF.Round((width ?? 0) / 8), 19, 240) - 4;
        int[] participantIndex = ArrayPool<int>.Shared.Rent(document.NodeCount);
        // A participant no statement uses has no column (-1); a box asks of each of its rows.
        participantIndex.AsSpan(0, document.NodeCount).Fill(-1);
        try {
            return new Arranger(document, participantIndex, showNumbers, wrap, wrapWidth).Run(availableWidth, mirrorActors, out scene);
        }
        finally {
            ArrayPool<int>.Shared.Return(participantIndex);
        }
    }

    /// <summary>One row of the timeline: a message, a note (<see cref="Note"/> 1 over, 2 left of, 3 right of), a frame's start (1), branch (2), end (3) or divider (4), or an activation change.</summary>
    internal sealed class Event(int from, int to, string text, bool dotted, SequenceArrowHead head = SequenceArrowHead.None, int note = 0) {
        internal readonly int From = from;
        internal readonly int To = to;
        internal readonly string Text = text;
        internal readonly bool Dotted = dotted;
        /// <summary>The message's head, or none (<c>-&gt;</c>, <c>--&gt;</c>): Mermaid 13's text draws no head there.</summary>
        internal readonly SequenceArrowHead Head = head;
        internal readonly int Note = note;
        internal readonly List<string> Lines = [];
        internal int X;
        internal int Y;
        internal int Width;
        internal int Height;
        internal int FrameKind;
        internal int Frame;
        internal int Depth;
        internal int Activation;
        /// <summary>Whether this message creates <see cref="To"/>: its header is drawn here, at the message's end, and its lifeline starts under it.</summary>
        internal bool Creates;
        /// <summary>Whether <see cref="Head"/> stands at the sender (<c>/|-</c>), not the receiver.</summary>
        internal bool AtSender;
        /// <summary>The participant this message destroys (its sender or receiver), whose footer is drawn at the message's end and whose lifeline stops there; -1 for none.</summary>
        internal int Destroys = -1;
        /// <summary>Whether the message has an arrowhead at its sender too (<c>&lt;&lt;-&gt;&gt;</c>).</summary>
        internal bool Both;
        /// <summary>Whether the sender's or the receiver's end is a central circle (<c>()</c>), drawn on its lifeline.</summary>
        internal bool FromCircle, ToCircle;
        /// <summary>Whether the text wraps as Mermaid 13's does (`wrap:`, or the `wrap` setting), not only where the drawing has no room.</summary>
        internal bool Wraps;
        /// <summary>For a message to another participant, the two neighbours its label stands between: this column and the next.</summary>
        internal int Lane;
    }

    /// <summary>A group of participants (ZenUML's <c>group</c>): a box round the columns <see cref="First"/> to <see cref="Last"/>, its label on top.</summary>
    internal sealed class Band(int first, int last, string label) {
        internal readonly int First = first;
        internal readonly int Last = last;
        internal readonly string Label = label;
        internal readonly List<string> Lines = [];
        /// <summary>How much further right its side stands, for the label of a message the last member sends itself or a note beside it.</summary>
        internal int Grown;
        /// <summary>How much further left its side stands, for a note beside the first member.</summary>
        internal int GrownLeft;
    }

    internal sealed class Frame(int start, int depth) {
        internal readonly int Start = start;
        internal readonly int Depth = depth;
        internal int End = -1;
    }

    internal sealed class Bar(int participant, int start, int depth) {
        internal readonly int Participant = participant;
        internal readonly int Start = start;
        internal readonly int Depth = depth;
        internal int End = -1;
        internal int X;
        internal int Y;
        internal int Height;
    }

    private sealed class Arranger(MermaidDocument document, int[] participantIndex, bool showNumbers, bool wrap, int wrapWidth) {
        private readonly List<Node> _participants = [];
        private readonly List<Event> _events = [];
        private readonly List<Frame> _frames = [];
        private readonly List<int> _nesting = [];
        private List<Bar>? _activations;
        private Dictionary<int, List<int>>? _active;
        private bool _number;
        private double _next = 1;
        private double _step = 1;
        private int _notes;
        private int _maxDepth;
        private string? _title;
        private List<int>? _created;
        private List<int>? _destroyed;
        private List<Band>? _boxes;
        private readonly bool _markdown = MermaidLabelText.MarkdownAlwaysOn(document, "sequence", byDefault: false);

        private ref SyntaxRow Row(int row) => ref document.Row(row);
        private ref T Data<T>(int row) where T : struct => ref document.Table<T>().Items[document.Row(row).Payload];
        private bool Fail(SourceSpan span, DiagnosticCode code, in Cap cap = default) => document.Fail(span, code, cap);

        internal bool Run(int availableWidth, bool mirrorActors, out TextScene? scene) {
            scene = null;
            int diagram = -1;
            bool[]? used = SequenceConfiguration.UsedParticipants(document);
            for (int row = 1; row < document.NodeCount; row++) {
                SyntaxKind kind = Row(row).Kind;
                if (kind == SyntaxKind.SequenceDiagram && diagram < 0)
                    diagram = row;
                else if (kind == SyntaxKind.SequenceParticipant && (used is null || used[row]) && !Participant(row))
                    return false;
            }

            if (diagram < 0 || !Walk(diagram) || !Boxes())
                return false;
            if (_participants.Count == 0)
                return SceneComposer.TitleAlone(document, _title, Row(diagram).Span, availableWidth, out scene);
            if ((_participants.Count * 2) + _notes + _frames.Count + (_activations?.Count ?? 0) > MaxElements)
                return Fail(Row(diagram).Span, DiagnosticCode.TooManyStatements, new Cap(MaxElements, "participant boxes, notes, frames and activations"));
            return (Arrange(document.Source, availableWidth, _participants, _events, _frames, _activations, _notes, _maxDepth, mirrorActors, out scene, _boxes, wrapWidth: wrapWidth)
                    && SceneComposer.Caption(scene!, _title, availableWidth, out scene, longText: true))
                || Fail(Data<SequenceDiagramData>(diagram).Keyword, DiagnosticCode.LayoutFailed);
        }

        private bool Wraps(SequenceTextWrap own) => own == SequenceTextWrap.Wrap || (wrap && own == SequenceTextWrap.Default);

        private bool Participant(int row) {
            ref SequenceParticipantData data = ref Data<SequenceParticipantData>(row);
            if (_participants.Count == MaxParticipants)
                return Fail(data.Id, DiagnosticCode.TooManyNodes, Cap.Nodes(MaxParticipants, "participants", host: false));
            // Mermaid 13's text boxes an actor's name in a rounded box, created or not (diagram-sequence ascii); the SVG draws the figure.
            var node = new Node(CutText.Cooked(document.Text(data.Id))) {
                Shape = data.Kind == SequenceParticipantKind.Actor ? ShapeKind.RoundedRectangle : ShapeKind.Rectangle,
            };
            if (data.HasAlias) {
                node.Label = SequenceLabelText.Read(document, data.Alias, data.AliasForm, _markdown);
                if (!ValidDiagramLabel(node.Label))
                    return Fail(data.Alias, DiagnosticCode.InvalidLabelText);
            }
            else if ((_markdown && !MermaidLabelText.IsUnderscoredName(document.Text(data.Id))) || document.Text(data.Id) is ['"', '`', ..]) {
                node.Label = SequenceLabelText.Read(document, data.Id, TextForm.Plain, _markdown);
                if (!ValidDiagramLabel(node.Label))
                    return Fail(data.Id, DiagnosticCode.InvalidLabelText);
            }
            if (Wraps(data.Wrap) && !Wrap(node.Label, wrapWidth, node.Lines))
                return Fail(data.Id, DiagnosticCode.LayoutFailed);

            // A created participant's header is drawn where the first message reaches it.
            if (data.Created)
                (_created ??= []).Add(_participants.Count);
            participantIndex[row] = _participants.Count;
            _participants.Add(node);
            return true;
        }

        /// <summary>Arranges <paramref name="parent"/>'s children in source order; blocks recurse at most <see cref="MaxNesting"/> deep.</summary>
        private bool Walk(int parent) {
            for (int row = Row(parent).FirstChild; row >= 0; row = Row(row).NextSibling) {
                bool ok = Row(row).Kind switch {
                    SyntaxKind.SequenceParticipant => true,
                    SyntaxKind.SequenceAutonumber => Autonumber(row),
                    SyntaxKind.SequenceActivation => Activation(row),
                    SyntaxKind.SequenceMessage => Message(row),
                    SyntaxKind.SequenceNote => Note(row),
                    SyntaxKind.SequenceBlock => Block(row),
                    SyntaxKind.SequenceBranch => Branch(row),
                    // A box's participants were read with the rest; its frame is drawn round their columns (Boxes).
                    SyntaxKind.SequenceBox => true,
                    SyntaxKind.SequenceDestroy => Destroy(row),
                    SyntaxKind.Title => Title(row),
                    SyntaxKind.Directive or SyntaxKind.Setting or SyntaxKind.AccessibleTitle or SyntaxKind.AccessibleDescription => true,
                    _ => NotRendered(row),
                };
                if (!ok)
                    return false;
            }

            return true;
        }

        /// <summary><c>title</c>: a caption above the diagram. The last one wins.</summary>
        private bool Title(int row) {
            SourceSpan text = new Title(new SyntaxNode(document, row)).TextSpan;
            _title = SequenceLabelText.Read(document, text, TextForm.Plain, _markdown);
            return ValidDiagramLabel(_title) || Fail(text, DiagnosticCode.InvalidLabelText);
        }

        /// <summary>Statements of no other kind parse but have no terminal rendering.</summary>
        private bool NotRendered(int row) => Fail(Row(row).Span, DiagnosticCode.NotRendered);

        /// <summary>Each <c>box</c> as a band round its participants' columns, labelled with its title, as Mermaid 13's text frames it.</summary>
        private bool Boxes() {
            for (int row = 1; row < document.NodeCount; row++) {
                if (Row(row).Kind != SyntaxKind.SequenceBox)
                    continue;
                int first = int.MaxValue, last = -1;
                for (int child = Row(row).FirstChild; child >= 0; child = Row(child).NextSibling) {
                    if (Row(child).Kind != SyntaxKind.SequenceParticipant || participantIndex[child] < 0)
                        continue;
                    first = Math.Min(first, participantIndex[child]);
                    last = Math.Max(last, participantIndex[child]);
                }
                // A box whose participants stand apart (one of them named before it) frames those between them too, as in the SVG.
                if (last < 0)
                    continue;
                string label = SequenceLabelText.Read(document, Data<SequenceBoxData>(row).Title, TextForm.Plain, _markdown);
                if (!ValidDiagramLabel(label))
                    return Fail(Data<SequenceBoxData>(row).Title, DiagnosticCode.InvalidLabelText);
                (_boxes ??= []).Add(new(first, last, label));
            }
            return true;
        }

        /// <summary><c>destroy</c>: the next message to or from the participant draws its footer there, as Mermaid 13's text does.</summary>
        private bool Destroy(int row) {
            int participant = Data<SequenceTargetData>(row).Participant;
            if (participant >= 0 && participantIndex[participant] >= 0 && !(_destroyed ??= []).Contains(participantIndex[participant]))
                _destroyed.Add(participantIndex[participant]);
            return true;
        }

        private bool Room(int row) => _events.Count < MaxEvents || Fail(Row(row).Span, DiagnosticCode.TooManyStatements, new Cap(MaxEvents, "messages, notes and other steps"));

        private bool Autonumber(int row) {
            ref SequenceAutonumberData data = ref Data<SequenceAutonumberData>(row);
            _number = !data.Off;
            if (!data.StartSpan.IsEmpty) {
                _next = data.Start;
                _step = data.StepSpan.IsEmpty ? 1 : data.Step;
            }

            return true;
        }

        private bool Activation(int row) {
            ref SequenceTargetData data = ref Data<SequenceTargetData>(row);
            if (data.Participant < 0)
                return true;
            if (!Room(row) || !Activate(participantIndex[data.Participant], data.Activate, _events.Count, row))
                return false;
            _events.Add(new(0, 0, string.Empty, false) { Activation = data.Activate ? 1 : -1 });
            return true;
        }

        private bool Message(int row) {
            ref SequenceMessageData data = ref Data<SequenceMessageData>(row);
            if (!Room(row))
                return false;
            string text = SequenceLabelText.Read(document, data.Text, TextForm.Plain, _markdown);
            if (!ValidDiagramLabel(text))
                return Fail(data.Text, DiagnosticCode.InvalidLabelText);
            if (_number || showNumbers) {
                text = _next.ToString(CultureInfo.InvariantCulture) + ". " + text;
            }
            _next = SequenceNumbering.Advance(_next, _step);

            int from = participantIndex[data.From];
            int to = participantIndex[data.To];
            _events.Add(new(from, to, text, data.Line == SequenceLineStyle.Dotted, data.Head) {
                Depth = _nesting.Count,
                AtSender = data.Reverse,
                Both = data.Bidirectional,
                FromCircle = data.FromCentral,
                ToCircle = data.ToCentral,
                Wraps = Wraps(data.Wrap),
                Creates = from != to && _created is not null && _created.Remove(to),
                Destroys = from == to || _destroyed is null ? -1 : _destroyed.Remove(to) ? to : _destroyed.Remove(from) ? from : -1,
            });
            return data.Activation switch {
                SequenceActivationChange.Activate => Activate(to, true, _events.Count - 1, row),
                SequenceActivationChange.Deactivate => Activate(from, false, _events.Count - 1, row),
                _ => true,
            };
        }

        private bool Note(int row) {
            ref SequenceNoteData data = ref Data<SequenceNoteData>(row);
            // A note over one participant widens for its text; any other still wraps where it has no room.
            if (data.Wrap == SequenceTextWrap.NoWrap && (data.Placement != SequenceNotePlacement.Over || data.First != data.Second))
                document.Report(DiagnosticSeverity.Warning, data.WrapSpan, DiagnosticCode.NotRendered);
            string text = SequenceLabelText.Read(document, data.Text, TextForm.Plain, _markdown);
            if (!ValidDiagramLabel(text))
                return Fail(data.Text, DiagnosticCode.InvalidLabelText);
            if (++_notes > MaxNotes)
                return Fail(Row(row).Span, DiagnosticCode.TooManyStatements, Cap.Nodes(MaxNotes, "notes", host: false));
            if (!Room(row))
                return false;
            int side = data.Placement switch {
                SequenceNotePlacement.Over => 1,
                SequenceNotePlacement.LeftOf => 2,
                _ => 3,
            };
            _events.Add(new(participantIndex[data.First], participantIndex[data.Second], text, false, note: side) { Depth = _nesting.Count, Wraps = Wraps(data.Wrap) });
            return true;
        }

        private bool Block(int row) {
            ref SequenceBlockData data = ref Data<SequenceBlockData>(row);
            if (!RuntimeHelpers.TryEnsureSufficientExecutionStack())
                return Fail(data.Header, DiagnosticCode.NestingTooDeep);
            // Mermaid 13's text draws what a rect holds and not the rect.
            if (data.Block == SequenceBlockKind.Rect)
                return Walk(row);
            if (_nesting.Count >= MaxNesting)
                return Fail(data.Header, DiagnosticCode.NestingTooDeep, Cap.Depth(MaxNesting, "Frames", host: false));
            if (_frames.Count >= MaxFrames)
                return Fail(data.Header, DiagnosticCode.TooManyStatements, Cap.Nodes(MaxFrames, "frames", host: false));
            if (!Room(row))
                return false;
            // The frame title is the keyword and the guard in brackets.
            string title = Header(data);
            if (!ValidDiagramLabel(title))
                return Fail(data.Header, DiagnosticCode.InvalidLabelText);
            int index = _frames.Count;
            _frames.Add(new(_events.Count, _nesting.Count));
            _events.Add(new(0, 0, title, false) { FrameKind = 1, Frame = index });
            _nesting.Add(index);
            _maxDepth = Math.Max(_maxDepth, _nesting.Count);
            if (!Walk(row) || !Room(row))
                return false;
            _nesting.RemoveAt(_nesting.Count - 1);
            _frames[index].End = _events.Count;
            _events.Add(new(0, 0, string.Empty, false) { FrameKind = 3, Frame = index });
            return true;
        }

        /// <summary>
        /// A block's header as Mermaid 13's text writes it: the block's keyword (<c>par</c> for <c>par_over</c> too), then its
        /// guard in brackets (<c>alt [isWell]</c>). A later section (<paramref name="branch"/>: else, and, option) is headed by
        /// its guard alone (<c>[isSick]</c>), the dashed rule above it marking the section; with no guard it has no heading.
        /// </summary>
        private string Header(in SequenceBlockData data, bool branch = false) {
            string keyword = branch ? string.Empty : data.Block switch {
                SequenceBlockKind.Loop => "loop",
                SequenceBlockKind.Alt => "alt",
                SequenceBlockKind.Opt => "opt",
                SequenceBlockKind.Par => "par",
                SequenceBlockKind.Critical => "critical",
                SequenceBlockKind.Break => "break",
                _ => SequenceLabelText.Decode(document, data.Label.IsEmpty ? data.Header : SourceSpan.FromBounds(data.Header.Start, data.Label.Start), TextForm.Plain),
            };
            return data.Label.IsEmpty ? keyword
                : string.Concat(keyword, branch ? "[" : " [", SequenceLabelText.Read(document, data.Label, TextForm.Plain, _markdown), "]");
        }

        private bool Branch(int row) {
            ref SequenceBlockData data = ref Data<SequenceBlockData>(row);
            if (!Room(row))
                return false;
            string text = Header(data, branch: true);
            if (text.Length > 0 && !ValidDiagramLabel(text))
                return Fail(data.Header, DiagnosticCode.InvalidLabelText);
            _events.Add(new(0, 0, text, false) { FrameKind = 2, Frame = _nesting[^1] });
            return Walk(row);
        }

        private bool Activate(int participant, bool start, int at, int row) {
            _active ??= [];
            if (!_active.TryGetValue(participant, out List<int>? stack))
                _active[participant] = stack = [];
            if (start) {
                _activations ??= [];
                if (stack.Count >= MaxActivationDepth)
                    return Fail(Row(row).Span, DiagnosticCode.NestingTooDeep, Cap.Depth(MaxActivationDepth, "Activations", host: false));
                if (_activations.Count >= MaxActivations)
                    return Fail(Row(row).Span, DiagnosticCode.TooManyStatements, Cap.Nodes(MaxActivations, "activations", host: false));
                int index = _activations.Count;
                _activations.Add(new(participant, at, stack.Count));
                stack.Add(index);
                return true;
            }

            if (stack.Count == 0)
                return false; // the parser reported it
            _activations![stack[^1]].End = at;
            stack.RemoveAt(stack.Count - 1);
            return true;
        }
    }

    /// <summary>
    /// The deepest activation bar on each participant's lifeline at each event, found by halving: a participant's changes in the order
    /// of the events, so that a message looks through no bars.
    /// </summary>
    private sealed class BarDepths {
        private readonly int[] _first;
        private readonly (int From, int Depth)[] _changes;

        internal BarDepths(List<Bar> bars, int participants) {
            // A bar is beside the texts of the events after its start, up to its end.
            var ends = new List<(int Participant, int At, int Depth, bool Opens)>(bars.Count * 2);
            int deepest = 0;
            foreach (Bar bar in bars) {
                deepest = Math.Max(deepest, bar.Depth);
                if (bar.End >= 0 && bar.End <= bar.Start)
                    continue;
                ends.Add((bar.Participant, bar.Start + 1, bar.Depth, true));
                if (bar.End >= 0)
                    ends.Add((bar.Participant, bar.End + 1, bar.Depth, false));
            }
            ends.Sort(static (a, b) => a.Participant != b.Participant ? a.Participant.CompareTo(b.Participant) : a.At.CompareTo(b.At));
            _first = new int[participants + 1];
            _changes = new (int, int)[ends.Count];
            int[] open = new int[deepest + 1];
            int depth = -1, participant = 0;
            for (int i = 0; i < ends.Count; i++) {
                (int owner, int at, int own, bool opens) = ends[i];
                for (; participant < owner; participant++)
                    _first[participant + 1] = i;
                if (i > 0 && ends[i - 1].Participant != owner) {
                    Array.Clear(open);
                    depth = -1;
                }
                open[own] += opens ? 1 : -1;
                depth = Math.Max(depth, own);
                while (depth >= 0 && open[depth] <= 0)
                    depth--;
                _changes[i] = (at, depth);
            }
            for (; participant < participants; participant++)
                _first[participant + 1] = ends.Count;
        }

        /// <summary>The depth of the deepest bar beside the text of event <paramref name="at"/>, or -1.</summary>
        internal int At(int participant, int at) {
            int low = _first[participant], start = low, high = _first[participant + 1];
            while (low < high) {
                int middle = (low + high) / 2;
                if (_changes[middle].From <= at)
                    low = middle + 1;
                else
                    high = middle;
            }
            return low == start ? -1 : _changes[low - 1].Depth;
        }
    }

    /// <summary>
    /// Lays out participants, lifelines, frames, activation bars, notes and messages on a cell canvas. With <paramref name="namesLow"/>
    /// a name that cannot stand in the middle of its box stands on the row below it, as Mermaid 13's sequence text has it
    /// (diagram-sequence's ascii/draw.ts): a name of one line is level with the second line of one of two.
    /// The columns part for the labels of the messages, as Mermaid 13 parts them (<c>actorMargins</c> in its layout/columns.ts), so that a
    /// label stands between two lifelines and over none; where the width asked for has no room, labels wrap between words. Text that
    /// <see cref="Event.Wraps"/> is written in lines of <paramref name="wrapWidth"/> cells.
    /// </summary>
    internal static bool Arrange(string source, int availableWidth, List<Node> participants, List<Event> events, List<Frame> frames, List<Bar>? activations, int notes, int maxDepth, bool mirrorActors, out TextScene? scene, List<Band>? groups = null, bool namesLow = true, int wrapWidth = 15) {
        // The headers are all as wide as the widest while the drawing fits the width asked for; where it does not, each is as wide as its own
        // name, as Mermaid 13 has them always, so that short names do not push the drawing past the width.
        bool wider = t_requestedWidth is > 0 and int columns && columns < availableWidth, own = wider;
        if (ArrangeOnce(source, availableWidth, participants, events, frames, activations, notes, maxDepth, mirrorActors, out scene, groups, namesLow, wrapWidth, over: false, out bool noRoom, ownWidths: own))
            return true;
        if (!wider && participants.Count > 1) {
            Forget(events, groups);
            if (ArrangeOnce(source, availableWidth, participants, events, frames, activations, notes, maxDepth, mirrorActors, out scene, groups, namesLow, wrapWidth, over: false, out bool none, ownWidths: own = true))
                return true;
            noRoom |= none;
        }
        // So long that it draws at no width with its labels between the lifelines: they run on over them, in fewer lines, before it is refused.
        if (!noRoom || availableWidth < 240 || (t_wordsWidened && !t_breakWords))
            return false;
        // At the width asked for first, where the drawing has fewer cells, then at the most there is; and with the words of the outer notes
        // broken only where neither draws.
        int asked = t_requestedWidth;
        for (int attempt = asked > 0 && asked < availableWidth ? 0 : 1; attempt < 4; attempt++) {
            Forget(events, groups);
            if (ArrangeOnce(source, (attempt & 1) == 0 && asked > 0 ? Math.Min(asked, availableWidth) : availableWidth, participants, events, frames, activations, notes, maxDepth, mirrorActors, out scene, groups, namesLow, wrapWidth, over: true, out _, whole: attempt < 2, ownWidths: own))
                return true;
        }
        return false;
    }

    /// <summary>Forgets the lines of a layout, so that the diagram can be laid out again.</summary>
    private static void Forget(List<Event> events, List<Band>? groups) {
        foreach (Event item in events)
            item.Lines.Clear();
        if (groups is null)
            return;
        foreach (Band group in groups) {
            group.Lines.Clear();
            group.Grown = group.GrownLeft = 0;
        }
    }

    /// <summary>
    /// One layout of <c>Arrange</c>. With <paramref name="over"/> the columns stand as close as their headers let them and a label
    /// runs on over the lifelines, and with <paramref name="whole"/> no word of a note beside the outer ones is broken.
    /// With <paramref name="ownWidths"/> each header is as wide as its own name, not as the widest.
    /// <paramref name="noRoom"/> says that the drawing has more rows or cells than one may have, or no room for a label.
    /// </summary>
    private static bool ArrangeOnce(string source, int availableWidth, List<Node> participants, List<Event> events, List<Frame> frames, List<Bar>? activations, int notes, int maxDepth, bool mirrorActors, out TextScene? scene, List<Band>? groups, bool namesLow, int wrapWidth, bool over, out bool noRoom, bool whole = false, bool ownWidths = false) {
        scene = null;
        noRoom = false;
        int width = Math.Min(availableWidth, 240);
        int deepestBar = 0;
        if (activations is { Count: > 0 }) {
            deepestBar = int.MinValue;
            foreach (Bar bar in activations)
                deepestBar = Math.Max(deepestBar, bar.Depth);
        }
        // A group's box stands two cells out from its first and last header, clear of the frames.
        int margin = 2 + maxDepth + deepestBar + (groups is { Count: > 0 } ? 2 : 0);
        int available = (width - (margin * 2) - ((participants.Count - 1) * 6)) / participants.Count;
        int boxWidth = Math.Min(20, ownWidths ? Math.Max(5, available) : available);
        if (boxWidth < 5)
            return false;
        if (participants.Count == 0)
            throw Folds.NoElements();
        int widestHeader = int.MinValue, tallestHeader = int.MinValue;
        bool actors = false;
        foreach (Node participant in participants) {
            // A name with line breaks is written on lines of its own.
            if (participant.Lines.Count == 0 && participant.Label.Contains('\n')) {
                foreach (Range line in participant.Label.AsSpan().Split('\n'))
                    participant.Lines.Add(participant.Label[line]);
            }
            widestHeader = Math.Max(widestHeader, HeaderWidth(participant));
            tallestHeader = Math.Max(tallestHeader, participant.Lines.Count);
            actors |= participant.Shape == ShapeKind.Actor;
        }
        int desired = widestHeader + 2;
        if (groups is not null) {
            // A group's label fits over its columns: the headers widen for it, as Mermaid 13 widens the columns.
            foreach (Band group in groups)
                desired = Math.Max(desired, GroupShare(group));
        }
        boxWidth = Math.Min(boxWidth, Math.Max(5, desired));
        // A header wider than the usual 20 cells widens every column to hold it, up to the width asked for, as Mermaid 13's text
        // sizes its boxes to their names (the text refused the diagram).
        if (widestHeader + 2 > boxWidth)
            boxWidth = Math.Min(available, widestHeader + 2);
        // Where one name is too long for every column to be as wide as it, each has its own width, as in Mermaid 13's text.
        int[]? boxes = null;
        if (ownWidths || widestHeader + 2 > boxWidth) {
            boxes = new int[participants.Count];
            for (int i = 0; i < boxes.Length; i++)
                boxes[i] = Math.Max(5, HeaderWidth(participants[i]) + 2);
            // The headers under a group's label widen for it here too, up to the usual 20 cells.
            if (groups is not null) {
                foreach (Band group in groups) {
                    int share = GroupShare(group);
                    for (int i = group.First; i <= group.Last; i++)
                        boxes[i] = Math.Max(boxes[i], Math.Min(20, share));
                }
            }
        }
        BarDepths? barDepths = activations is { Count: > 0 } ? new(activations, participants.Count) : null;
        // The group whose last member each participant is, and whether one starts at it.
        Band?[]? ending = null;
        Band?[]? starting = null;
        if (groups is not null) {
            ending = new Band?[participants.Count];
            starting = new Band?[participants.Count];
            foreach (Band group in groups) {
                ending[group.Last] ??= group;
                starting[group.First] ??= group;
            }
            // A label right of a group's last member stays in the group, and a note beside its last or its first.
            for (int index = 0; index < events.Count; index++) {
                Event item = events[index];
                if (!over && item.FrameKind == 0 && item.Activation == 0 && item.Note == 0 && item.From == item.To && EndingAt(item.From) is { } own)
                    own.Grown = Math.Max(own.Grown, Past(item.From, index) + Widest(item) + 2 - Side(own));
                else if (!over && namesLow && item.Note == 3 && EndingAt(item.From) is { } last)
                    last.Grown += Math.Max(0, Widest(item) + 5 - Side(last));
                else if (!over && item.Note == 2 && StartingAt(item.From) is { } start)
                    start.GrownLeft += Math.Max(0, Widest(item) + 5 - LeftSide(start));
            }
        }
        // The room between each header and the next: what the labels there need on one line, and at least, their longest word.
        int[] gaps = new int[participants.Count], least = new int[participants.Count];
        gaps.AsSpan().Fill(6);
        least.AsSpan().Fill(6);
        for (int index = 0; index < events.Count && !over; index++) {
            Event item = events[index];
            if (item.FrameKind != 0 || item.Activation != 0)
                continue;
            if (item.Note == 1 && item.From == item.To) {
                // A note over one participant stays clear of its neighbours' lifelines, or it would read as a note over them.
                int half = (Widest(item) / 2) + 3;
                if (item.From > 0)
                    Part(item.From - 1, half - Boxes(item.From - 1), 6);
                if (item.From < participants.Count - 1)
                    Part(item.From, half - Boxes(item.From), 6);
            }
            else if (Between(item)) {
                // A note beside a participant stands between its lifeline and the next one there, a blank from each.
                // Its group's side goes round it, and it stands clear of the side of a group next to it.
                int lane = item.Note == 2 ? item.From - 1 : item.From, around = 5 - Boxes(lane);
                Band? left = EndingAt(lane), right = StartingAt(lane + 1);
                if ((item.Note == 2 ? right : left) is not null)
                    around = 10 - Boxes(lane) + (item.Note == 2 ? Right(lane) : Left(lane + 1)) + ((item.Note == 2 ? left : right) is null ? 0 : 2);
                else if ((item.Note == 2 ? left : right) is { } next)
                    around += item.Note == 2 ? Side(next) : LeftSide(next);
                Part(lane, Widest(item) + around, Math.Min(LongestWord(item), Widest(item)) + around);
            }
            else if (item.Note == 0 && Math.Abs(item.From - item.To) <= 1) {
                Label(index, item, Math.Min(item.From, item.To));
            }
        }
        // The label of a message past others stands between two neighbours too, not over the lifelines on its way: where there is most
        // room, or of equal places in the middle, or nearer the sender.
        for (int index = 0; index < events.Count && !over; index++) {
            Event item = events[index];
            int first = Math.Min(item.From, item.To), last = Math.Max(item.From, item.To);
            if (item.FrameKind != 0 || item.Activation != 0 || item.Note != 0 || last - first < 2)
                continue;
            int best = first;
            for (int lane = first + 1; lane < last; lane++) {
                int off = Math.Abs((2 * lane) + 1 - first - last), bestOff = Math.Abs((2 * best) + 1 - first - last);
                if (gaps[lane] > gaps[best] || (gaps[lane] == gaps[best] && (off < bestOff || (off == bestOff && item.From > item.To))))
                    best = lane;
            }
            Label(index, item, best);
        }
        // Two groups side by side, each with its side moved out.
        if (groups is not null) {
            foreach (Band group in groups) {
                if (group.First > 0)
                    Part(group.First - 1, (EndingAt(group.First - 1)?.Grown ?? 0) + group.GrownLeft + 6, 6);
            }
        }
        // The labels and notes left of the first column and right of the last keep room for their longest word, too: the columns have the rest.
        int before = 0, after = 0;
        for (int index = 0; index < events.Count && (!over || whole); index++) {
            Event item = events[index];
            if (item.FrameKind != 0 || item.Activation != 0 || item.Note == 1 || (item.Note == 0 && item.From != item.To))
                continue;
            int word = Math.Min(LongestWord(item), Widest(item));
            if (t_breakWords && !whole)
                word = Math.Min(word, 8);
            if (item.Note == 2 && item.From == 0)
                before = Math.Max(before, word + item.Depth + 4 - margin - Left(0));
            else if (item.Note != 2 && item.From == participants.Count - 1)
                after = Math.Max(after, word + item.Depth + (item.Note == 3 ? 5 : 2 + Past(item.From, index)) - margin - Right(item.From));
        }
        int columnRoom = width - (margin * 2) - (boxes is null ? participants.Count * boxWidth : Folds.Sum(boxes)) - before - after;
        if (whole && Folds.Sum(gaps.AsSpan(0, gaps.Length - 1)) > columnRoom)
            return false;
        if (!Fit(gaps, least, columnRoom))
            return false;
        int[] columns = new int[participants.Count];
        int canvasWidth = 0, firstColumn = 0;
        PlaceColumns();
        if (groups is not null) {
            foreach (Band group in groups) {
                if (group.First == 0) {
                    group.GrownLeft = Math.Clamp(width - canvasWidth - after, 0, group.GrownLeft);
                    canvasWidth += group.GrownLeft;
                    firstColumn += group.GrownLeft;
                }
                group.Grown = group.Last < participants.Count - 1 ? Math.Min(group.Grown, gaps[group.Last] - 6) : Math.Clamp(width - canvasWidth - before, 0, group.Grown);
                if (group.Last == participants.Count - 1)
                    canvasWidth += group.Grown;
            }
            foreach (Band group in groups) {
                if (group.First > 0)
                    group.GrownLeft = Math.Clamp(gaps[group.First - 1] - 6 - (EndingAt(group.First - 1)?.Grown ?? 0), 0, group.GrownLeft);
            }
        }
        int unwidened = columns[^1] + Box(columns.Length - 1) + (margin * 2);
        // A note beside the first or the last column has only the margin: where a word of it does not fit there, the drawing widens on
        // that side to hold its lines, up to the width asked for, as Mermaid 13's text draws it (it refused the diagram). So does it for
        // the label of a message to its own sender, which stands right of the lifeline.
        for (int index = 0; index < events.Count; index++) {
            Event item = events[index];
            bool self = item.Note == 0 && item.From == item.To;
            if (item.FrameKind != 0 || item.Activation != 0 || (item.Note is not (2 or 3) && item.From != item.To) || (!over && Between(item)) || (self && item.From < participants.Count - 1))
                continue;
            if (item.Note == 1) {
                // A note over the first or the last participant is as wide as its lines too: the drawing widens on that side.
                int note = Widest(item) + 2, start = Center(item.From) - (note / 2), spare = Math.Max(0, width - canvasWidth);
                int left = item.From > 0 ? 0 : Math.Clamp(1 + item.Depth - start, 0, spare);
                int right = item.From < participants.Count - 1 ? 0 : Math.Clamp(start + note + item.Depth + 1 - canvasWidth, 0, spare - left);
                canvasWidth += left + right;
                firstColumn += left;
                continue;
            }
            int room = self ? canvasWidth - item.Depth - Center(item.From) - 1 - Past(item.From, index) : item.Note == 2 ? Center(item.From) - item.Depth - 4 : canvasWidth - item.Depth - (Center(item.From) + 2) - 3;
            int word = 0, line = 0;
            foreach (Range part in item.Text.AsSpan().Split('\n')) {
                ReadOnlySpan<char> text = item.Text.AsSpan()[part];
                line = Math.Max(line, TerminalCells.Measure(text));
                foreach (Range piece in text.Split(' '))
                    word = Math.Max(word, TerminalCells.Measure(text[piece]));
            }
            if (item.Wraps)
                line = word = Widest(item);
            // A ZenUML comment in lines as wide as Mermaid 13's.
            if (!namesLow && item.Note == 3)
                line = word = CommentWidth(item);
            // A blank between the lifeline and its label, too.
            if (self)
                line++;
            // In the last resort rows are what is short: whole lines there, too.
            if ((self || over ? line : word) <= room)
                continue;
            // Each side leaves the other the room kept for its longest word.
            int kept = item.Note == 2 ? after - (canvasWidth - unwidened - (firstColumn - margin)) : before - (firstColumn - margin);
            int more = Math.Min(Math.Max(0, width - canvasWidth - Math.Max(0, kept)), line - room);
            canvasWidth += more;
            if (item.Note == 2)
                firstColumn += more;
        }
        // A header written on several lines (ZenUML's badge and stereotype over the name) is as tall as they are.
        int boxHeight = Math.Max(actors ? 5 : 3, tallestHeader + 2);
        for (int i = 0; i < participants.Count; i++) {
            Node participant = participants[i];
            if (HeaderWidth(participant) > Box(i) - 2)
                return false;
            if (namesLow && (boxHeight & 1) == 0 && participant.Shape != ShapeKind.Actor && (Math.Max(1, participant.Lines.Count) & 1) != 0) {
                if (participant.Lines.Count == 0)
                    participant.Lines.Add(participant.Label);
                participant.Lines.Insert(0, string.Empty);
            }
        }
        // The headers stand under the groups' labels: the box's top, the tallest label and a blank row.
        int headerTop = 0;
        if (groups is { Count: > 0 }) {
            foreach (Band group in groups) {
                if (group.Label.Length > 0 && !Wrap(group.Label, columns[group.Last] + Box(group.Last) - columns[group.First], group.Lines))
                    return false;
                headerTop = Math.Max(headerTop, group.Lines.Count + 2);
            }
        }
        int cursor = headerTop + boxHeight + 2;
        int[]? ends = null;
        foreach (Node participant in participants)
            participant.Y = headerTop;

        for (int index = 0; index < events.Count; index++) {
            Event item = events[index];
            if (item.Activation != 0) {
                item.Y = cursor++;
                continue;
            }

            if (item.FrameKind != 0) {
                item.Y = cursor;
                if (item.FrameKind != 3 && !Wrap(item.Text, canvasWidth - 4 - (FrameDepth(item) * 2), item.Lines))
                    return false;
                item.Height = item.FrameKind == 3 ? 1 : item.Lines.Count + 1;
                cursor += item.Height + 1;
                continue;
            }

            int from = Center(item.From);
            int to = Center(item.To);
            item.X = item.Note switch {
                2 => 1 + item.Depth,
                3 => from + 2,
                _ => Math.Min(from, to) + 1
            };
            item.Width = item.Note == 2 ? from - item.X - 1 : canvasWidth - item.Depth - item.X - 1;
            if (item.Note is 2 or 3 && !over) {
                // Between two lifelines, or beside the outer one, as wide as its lines and next to its participant.
                bool between = Between(item);
                if (item.Note == 2 && between)
                    item.X = Center(item.From - 1) + 2;
                int first = item.X, end = item.Note == 2 ? from - 2 : between ? Center(item.From + 1) - 2 : canvasWidth - item.Depth - 2;
                // In its group, and clear of the next one, but where no word fits so.
                if (item.Note == 2) {
                    first = StartingAt(item.From) is { } own ? from - LeftSide(own) + 2 : between && EndingAt(item.From - 1) is { } next ? Center(item.From - 1) + Side(next) + 2 : first;
                    if (end - Math.Max(first, item.X) - 1 >= LongestWord(item))
                        item.X = Math.Max(first, item.X);
                }
                else if (namesLow) {
                    int last = EndingAt(item.From) is { } own ? from + Side(own) - 2 : between && StartingAt(item.From + 1) is { } next ? Center(item.From + 1) - LeftSide(next) - 2 : end;
                    if (Math.Min(last, end) - item.X - 1 >= LongestWord(item))
                        end = Math.Min(last, end);
                }
                item.Width = Math.Min(end - item.X + 1, Math.Max(1, namesLow ? Widest(item) : CommentWidth(item)) + 2);
                if (item.Note == 2)
                    item.X = end - item.Width + 1;
            }
            if (item.Note == 1) {
                int first = Math.Min(item.From, item.To), last = Math.Max(item.From, item.To);
                item.X = Math.Max(1, Math.Min(from, to) - Left(first));
                item.Width = Math.Min(canvasWidth - item.X - 1, Math.Abs(to - from) + Left(first) + Right(last));
                if (item.From == item.To) {
                    // A note over one participant is as wide as its lines, about the lifeline, and clear of its neighbours'.
                    int left = item.From > 0 ? Center(item.From - 1) + 1 : 1 + item.Depth;
                    int right = item.From < participants.Count - 1 ? Center(item.From + 1) - 1 : canvasWidth - item.Depth - 2;
                    item.Width = Math.Min(right - left + 1, Math.Max(Box(item.From), Widest(item) + 2));
                    item.X = Math.Clamp(from - (item.Width / 2), left, right - item.Width + 1);
                }
            }

            if (item.Note == 0 && !over) {
                // Between two lifelines, or right of its own, clear of a bar on either.
                int column = from == to ? item.From : item.Lane;
                item.X = Center(column) + Past(column, index);
                int end = column < participants.Count - 1 ? Center(column + 1) - Before(column + 1, index) : canvasWidth - item.Depth - 2;
                // A group's side between them too, but where no word fits beside it.
                if (groups is not null) {
                    int inX = item.X, inEnd = end;
                    if (EndingAt(column) is { } left) {
                        if (from == to)
                            inEnd = Math.Min(end, from + Side(left) - 1);
                        else
                            inX = Math.Max(inX, Center(column) + Side(left) + 1);
                    }
                    if (from != to && StartingAt(column + 1) is { } right)
                        inEnd = Math.Min(inEnd, Center(column + 1) - LeftSide(right) - 1);
                    if (inEnd - inX + 1 >= Math.Min(LongestWord(item), end - item.X + 1))
                        (item.X, end) = (inX, inEnd);
                }
                item.Width = end - item.X + 1;
            }

            int labelWidth = item.Width - (item.Note > 0 ? 2 : 0);
            if (item.Wraps) {
                // A message across columns has the room between two of them; a note over several is as wide as they are.
                int most = from != to && item.Note is 0 or 1 ? labelWidth : wrapWidth;
                labelWidth = Math.Min(labelWidth, most);
                if (item.Note is 2 or 3) {
                    int note = Math.Min(item.Width, Widest(item) + 2);
                    if (item.Note == 2)
                        item.X += item.Width - note;
                    item.Width = note;
                }
            }
            if (labelWidth < 1 || !Wrap(item.Text, labelWidth, item.Lines)) {
                noRoom = true;
                return false;
            }
            item.Y = cursor;
            item.Height = item.Note > 0 ? item.Lines.Count + 2 : item.Lines.Count + (item.From == item.To ? 3 : item.Creates || item.Destroys >= 0 ? boxHeight : 1);
            if (item.Destroys >= 0)
                (ends ??= new int[participants.Count])[item.Destroys] = item.Y + item.Lines.Count;
            // A created participant's header stands under the message's label, the arrow at its middle row.
            if (item.Creates)
                participants[item.To].Y = item.Y + item.Lines.Count;
            cursor += item.Height + 1;
        }

        int footer = cursor + 1;
        // A destroyed participant's footer stands where it was destroyed, its lifeline ending above it (0: at the foot).
        int End(int index) {
            return ends is not null && ends[index] > 0 ? ends[index] : footer;
        }

        int canvasHeight = footer + (mirrorActors ? boxHeight : 0) + (groups is { Count: > 0 } ? 1 : 0);
        if (canvasHeight > MermaidLimits.MaxLongTextRows) {
            noRoom = true;
            return false;
        }
        if (!MermaidLimits.FitsLongText(canvasWidth, canvasHeight)) {
            // So long that its columns must be closer: as wide as its rows leave room for, the labels in more lines.
            Forget(events, groups);
            if (ArrangeOnce(source, MermaidLimits.MaxLongTextCells / canvasHeight, participants, events, frames, activations, notes, maxDepth, mirrorActors, out scene, groups, namesLow, wrapWidth, over, out _, whole, ownWidths))
                return true;
            noRoom = true;
            return false;
        }
        var canvas = new Canvas(canvasWidth, canvasHeight);
        if (activations is not null) {
            foreach (Bar activation in activations) {
                activation.X = Center(activation.Participant) - 1 + activation.Depth;
                activation.Y = EventPoint(events[activation.Start]);
                int end = activation.End < 0 ? footer - 1 : EventPoint(events[activation.End]);
                activation.Height = Math.Min(footer - activation.Y, Math.Max(2, end - activation.Y + 1));
            }
        }

        for (int i = 0; i < participants.Count; i++) {
            Node participant = participants[i];
            participant.X = firstColumn + columns[i];
            if (participant.Shape != ShapeKind.Actor && participant.Lines.Count == 0)
                participant.Lines.Add(participant.Label);
            if (participant.Shape == ShapeKind.InitialState) {
                // Where a ZenUML starts: a mark alone, not a box (the shape stands for it in the scene).
                canvas.TextShape(participant.X, participant.Y, Box(i), boxHeight, participant.Id);
                canvas.Label(participant.X + (Box(i) / 2), participant.Y + (boxHeight / 2), "●");
                continue;
            }
            canvas.Node(participant, Box(i), boxHeight);
        }

        if (groups is not null) {
            // Lines, so that a message crossing a group's side joins it.
            foreach (Band group in groups) {
                int left = participants[group.First].X - 2 - group.GrownLeft, right = participants[group.Last].X + Box(group.Last) + 1 + group.Grown, bottom = canvasHeight - 1;
                canvas.Line(left, 0, right, 0, false);
                canvas.Line(right, 0, right, bottom, false);
                canvas.Line(right, bottom, left, bottom, false);
                canvas.Line(left, bottom, left, 0, false);
                for (int i = 0; i < group.Lines.Count; i++)
                    canvas.Label(left + ((right - left + 1 - TerminalCells.Measure(group.Lines[i])) / 2), 1 + i, group.Lines[i]);
            }
        }

        foreach (Frame frame in frames) {
            Event start = events[frame.Start];
            var node = new Node("$frame" + frame.Start) {
                X = frame.Depth + 1,
                Y = start.Y,
                Shape = ShapeKind.Cluster
            };
            node.Lines.AddRange(start.Lines);
            canvas.Node(node, canvasWidth - 2 - (frame.Depth * 2), events[frame.End].Y - start.Y + 1);
        }

        if (activations is not null) {
            for (int i = 0; i < activations.Count; i++) {
                Bar activation = activations[i];
                int start = activation.Y;
                int bottom = start + activation.Height;
                for (int row = start; row <= bottom; row++) {
                    bool hidden = row == bottom || NoteOverBar(activation, row);
                    if (!hidden)
                        continue;
                    if (row > start) {
                        var bar = new Node("$activation" + i + "." + start) {
                            X = activation.X,
                            Y = start,
                            Shape = ShapeKind.Activation
                        };
                        canvas.Node(bar, 3, row - start);
                    }

                    start = row + 1;
                }
            }
        }

        for (int i = 0; i < participants.Count; i++) {
            Node original = participants[i];
            if (mirrorActors || End(i) != footer) {
                var bottom = new Node(original.Id + "$footer") {
                    Label = original.Label,
                    Shape = original.Shape,
                    X = original.X,
                    Y = End(i)
                };
                if (original.Shape != ShapeKind.Actor)
                    bottom.Lines.AddRange(original.Lines);
                canvas.Node(bottom, Box(i), boxHeight);
            }
            int x = Center(i);
            int top = original.Y + boxHeight;
            int end = End(i);
            if (notes == 0 && activations is null) {
                canvas.Line(x, top, x, end - 1, true);
                continue;
            }

            for (int row = top; row < end; row++) {
                bool hidden = NoteAt(x, row) || ActiveAt(x, row);
                if (!hidden)
                    continue;
                Lifeline(x, top, row - 1);
                top = row + 1;
            }

            Lifeline(x, top, end - 1);
        }

        int noteId = 0;
        foreach (Event item in events) {
            if (item.Activation != 0)
                continue;
            if (item.FrameKind != 0) {
                if (item.FrameKind is 2 or 4) {
                    // A branch is a dotted rule inside its frame; a divider a solid one across the diagram.
                    int x = FrameDepth(item) + 1;
                    canvas.Line(x, item.Y, canvasWidth - x - 1, item.Y, item.FrameKind == 2);
                    for (int i = 0; i < item.Lines.Count; i++)
                        canvas.Label(x + 1, item.Y + i + 1, item.Lines[i]);
                }

                continue;
            }

            if (item.Note > 0) {
                var node = new Node("$note" + noteId++) {
                    X = item.X,
                    Y = item.Y
                };
                node.Lines.AddRange(item.Lines);
                canvas.Node(node, item.Width, item.Height);
                continue;
            }

            // Each line in the middle of its room, or beside the loop to its own sender, a blank from the lifeline where there is room.
            int blank = 1;
            foreach (string line in item.Lines)
                blank = Math.Min(blank, item.Width - TerminalCells.Measure(line));
            for (int i = 0; i < item.Lines.Count; i++)
                canvas.Label(item.X + (over ? 0 : item.From == item.To ? blank : (item.Width - TerminalCells.Measure(item.Lines[i])) / 2), item.Y + i, item.Lines[i]);
            int from = Center(item.From);
            int to = Center(item.To);
            int y = item.Y + item.Lines.Count + (item.Creates || item.Destroys >= 0 ? boxHeight / 2 : 0);
            if (item.From != item.To) {
                int sign = Math.Sign(to - from);
                from = item.Destroys == item.From ? participants[item.From].X + (sign > 0 ? Box(item.From) : -1) : Endpoint(item.From, sign, y);
                to = item.Creates || item.Destroys == item.To ? participants[item.To].X + (sign > 0 ? -1 : Box(item.To)) : Endpoint(item.To, -sign, y);
            }
            else {
                from = Endpoint(item.From, 1, y);
            }

            int first = canvas.StrokeCount;
            bool sent = item.Both || item.AtSender, received = item.Head != SequenceArrowHead.None && !item.AtSender;
            if (item.From == item.To) {
                int side = from + 3 < canvasWidth ? 1 : -1, loop = from + (3 * side);
                canvas.Line(from, y, loop, y, item.Dotted);
                canvas.Line(loop, y, loop, y + 2, item.Dotted);
                canvas.Line(loop, y + 2, received || item.ToCircle ? from : from + side, y + 2, item.Dotted);
                if (received)
                    Head(item.ToCircle && from == Center(item.To) ? from + side : from, y + 2, item, leftward: side > 0, start: false);
                if (sent)
                    Head(from + side, y, item, leftward: side > 0, start: true);
                if (item.FromCircle)
                    canvas.Put(Center(item.From), y, '●');
                if (item.ToCircle)
                    canvas.Put(Center(item.To), y + 2, '●');
            }
            else {
                // The sender's end joins its lifeline, with a head there beside it; a receiver without a head keeps its lifeline whole. So
                // a line without heads still says who sent it, as Mermaid 13's text has it.
                int side = Math.Sign(to - from);
                bool room = Math.Abs(to - from) > 2;
                bool beside = item.Creates || item.Destroys == item.To;
                canvas.Line(from, y, received || item.ToCircle || beside || !room ? to : to - side, y, item.Dotted);
                if (received)
                    Head(room && item.ToCircle && !beside && to == Center(item.To) ? to - side : to, y, item, leftward: side < 0, start: false);
                if (sent)
                    Head(room ? from + side : from, y, item, leftward: side > 0, start: true);
                if (item.FromCircle)
                    canvas.Put(Center(item.From), y, '●');
                if (item.ToCircle && !item.Creates)
                    canvas.Put(Center(item.To), y, '●');
            }

            canvas.Link(new(item.From, item.To, item.Text, received, item.Dotted) { FromArrow = sent }, first);
        }

        if (!canvas.TryBuild(out string cells))
            return false;
        scene = canvas.Scene(source, cells);
        return true;

        // A message's head, as Mermaid 13's text writes it (headGlyph in diagram-sequence's ascii/draw.ts): an arrow, a cross, a bracket
        // for async, and for a half head a harpoon with its barb up or down. A half head at the sender is turned back along the line,
        // so its top half has the barb down (ARROW_HEADS in its model.ts).
        void Head(int x, int y, Event item, bool leftward, bool start) {
            switch (item.Head) {
                case SequenceArrowHead.Filled:
                    canvas.SequenceArrow(x, y, leftward ? '◀' : '▶');
                    break;
                case SequenceArrowHead.Cross:
                    canvas.Put(x, y, '✕');
                    break;
                case SequenceArrowHead.Async:
                    canvas.Put(x, y, leftward ? '(' : ')');
                    break;
                default:
                    bool up = (item.Head is SequenceArrowHead.FilledTop or SequenceArrowHead.StickTop) != start;
                    canvas.Put(x, y, up ? leftward ? '↼' : '⇀' : leftward ? '↽' : '⇁');
                    break;
            }
        }

        // A lifeline's stretch between two notes or bars; a line of one cell has no ends to join, so it is put.
        void Lifeline(int x, int top, int bottom) {
            if (top < bottom)
                canvas.Line(x, top, x, bottom, true);
            else if (top == bottom)
                canvas.Put(x, top, '┆');
        }

        // A participant's box, and how much of it stands left and right of its lifeline.
        int Box(int index) {
            return boxes is null ? boxWidth : boxes[index];
        }

        int Left(int index) {
            return Box(index) / 2;
        }

        int Right(int index) {
            return Box(index) - (Box(index) / 2);
        }
        // What the boxes of a column and the next take of the room between their lifelines.
        int Boxes(int lane) {
            return Right(lane) + Left(lane + 1);
        }

        int Center(int index) {
            return firstColumn + columns[index] + Left(index);
        }

        void PlaceColumns() {
            for (int i = 1; i < columns.Length; i++)
                columns[i] = columns[i - 1] + Box(i - 1) + gaps[i - 1];
            canvasWidth = columns[^1] + Box(columns.Length - 1) + (margin * 2);
            firstColumn = margin;
        }

        // How far right of its lifeline a participant's room starts at an event, and how far left of it its room ends: past the bar there.
        int Past(int participant, int at) {
            return Active(participant, at) is >= 0 and int depth ? depth + 2 : 1;
        }

        int Before(int participant, int at) {
            return Active(participant, at) >= 0 ? 2 : 1;
        }

        // The deepest bar on a participant's lifeline beside an event's text, or -1: one its own message ends, not one it starts.
        int Active(int participant, int at) {
            return barDepths?.At(participant, at) ?? -1;
        }

        // The group whose last member a participant is, how far right of its lifeline its side stands, and the group whose first member another is, and how far left of its lifeline.
        Band? EndingAt(int participant) {
            return ending?[participant];
        }

        int Side(Band group) {
            return Right(group.Last) + 1 + group.Grown;
        }

        Band? StartingAt(int participant) {
            return starting?[participant];
        }

        int LeftSide(Band group) {
            return Left(group.First) + 2 + group.GrownLeft;
        }

        // Parts a column from the next by what they need, and by the least.
        void Part(int column, int wanted, int atLeast) {
            gaps[column] = Math.Max(gaps[column], wanted);
            least[column] = Math.Max(least[column], atLeast);
        }

        // Parts the two neighbours a message's label stands between for it, with a blank each side.
        void Label(int index, Event item, int lane) {
            item.Lane = lane;
            if (lane == participants.Count - 1)
                return;
            int around = Past(lane, index) + Before(lane + 1, index) - 1 - Boxes(lane);
            if (groups is not null) {
                // Beside a group's side, not over it, and the side clear of the next header.
                if (EndingAt(lane) is { } own)
                    around = item.From == item.To ? Side(own) + 4 - Right(lane) - Widest(item) : Math.Max(Past(lane, index), Side(own) + 1) + Before(lane + 1, index) - 1 - Boxes(lane);
                if (item.From != item.To && StartingAt(lane + 1) is { } next)
                    around += Math.Max(0, LeftSide(next) + 1 - Before(lane + 1, index));
            }
            Part(lane, Widest(item) + 2 + around, Math.Min(LongestWord(item), Widest(item)) + around);
        }

        // Whether a note stands between its participant's lifeline and the next one. A ZenUML comment crosses the lifelines on its way, as
        // Mermaid 13 draws it: it belongs to the statement under it, not to a participant.
        bool Between(Event item) {
            return (item.Note == 2 && item.From > 0) || (item.Note == 3 && namesLow && item.From < participants.Count - 1);
        }

        // The cells a ZenUML comment's lines take: at most the 40 of Mermaid 13's text, or its longest word.
        int CommentWidth(Event item) {
            return Math.Min(Widest(item), Math.Max(40, LongestWord(item)));
        }

        int LongestWord(Event item) {
            int longest = 0;
            foreach (Range line in item.Text.AsSpan().Split('\n')) {
                ReadOnlySpan<char> text = item.Text.AsSpan()[line];
                foreach (Range word in text.Split(' '))
                    longest = Math.Max(longest, TerminalCells.Measure(text[word]));
            }
            return item.Wraps ? Math.Min(longest, wrapWidth) : longest;
        }

        // The widest line of a message's or a note's text, in lines of wrapWidth where it wraps.
        int Widest(Event item) {
            int widest = 0;
            foreach (Range part in item.Text.AsSpan().Split('\n')) {
                ReadOnlySpan<char> rest = item.Text.AsSpan()[part];
                while (!rest.IsEmpty) {
                    int length = TerminalCells.WrapLength(rest, item.Wraps ? wrapWidth : width, out int consumed);
                    if (consumed == 0)
                        break;
                    widest = Math.Max(widest, TerminalCells.Measure(rest[..length]));
                    rest = rest[consumed..];
                }
            }
            return widest;
        }

        int FrameDepth(Event item) {
            return item.FrameKind == 4 ? item.Depth : frames[item.Frame].Depth;
        }

        bool NoteOverBar(Bar bar, int y) {
            if (notes == 0)
                return false;
            foreach (Event item in events) {
                if (item.Note > 0 && y >= item.Y && y < item.Y + item.Height && bar.X < item.X + item.Width && bar.X + 3 > item.X)
                    return true;
            }

            return false;
        }

        bool NoteAt(int x, int y) {
            if (notes == 0)
                return false;
            foreach (Event item in events) {
                if (item.Note > 0 && x >= item.X && x < item.X + item.Width && y >= item.Y && y < item.Y + item.Height)
                    return true;
            }

            return false;
        }

        bool ActiveAt(int x, int y) {
            if (activations is null)
                return false;
            foreach (Bar item in activations) {
                if (x >= item.X && x < item.X + 3 && y >= item.Y && y < item.Y + item.Height)
                    return true;
            }

            return false;
        }

        // Where a bar starts or ends: the message's arrow, or the row under the header a creation draws.
        int EventPoint(Event item) {
            return item.Activation != 0 ? item.Y : item.Y + item.Lines.Count + (item.From == item.To ? 2 : item.Creates || item.Destroys >= 0 ? boxHeight : 0);
        }

        int Endpoint(int participant, int side, int y) {
            int x = Center(participant);
            if (activations is null)
                return x;
            int depth = -1;
            foreach (Bar activation in activations) {
                if (activation.Participant == participant && activation.Depth >= depth && y >= activation.Y && y < activation.Y + activation.Height) {
                    depth = activation.Depth;
                    x = activation.X + (side > 0 ? 2 : 0);
                }
            }

            return x;
        }
    }

    /// <summary>
    /// Narrows the gaps between columns to <paramref name="room"/> cells in all, the widest first and none under its least, where a word
    /// of a label would be cut: false when they do not fit so, for the drawing to be tried wider, and words are cut only when that fails
    /// too (<see cref="t_breakWords"/>).
    /// </summary>
    private static bool Fit(int[] gaps, int[] least, int room) {
        Span<int> between = gaps.AsSpan(0, gaps.Length - 1);
        int sum = Folds.Sum(between);
        for (bool words = true; sum > room; words = false) {
            if (!words && !t_breakWords) {
                t_wordsWidened = true;
                return false;
            }
            while (sum > room) {
                int widest = -1, next = 6;
                for (int i = 0; i < between.Length; i++) {
                    if (between[i] <= (words ? least[i] : 6))
                        continue;
                    if (widest < 0 || between[i] > between[widest])
                        (widest, next) = (i, widest < 0 ? next : Math.Max(next, between[widest]));
                    else
                        next = Math.Max(next, between[i]);
                }
                if (widest < 0)
                    break;
                int cut = Math.Min(sum - room, Math.Max(1, between[widest] - Math.Max(next, words ? least[widest] : 6)));
                between[widest] -= cut;
                sum -= cut;
            }
            if (!words)
                break;
        }
        return sum <= room;
    }

    /// <summary>How wide each header under a group must be for the group's label to fit over them.</summary>
    private static int GroupShare(Band group) {
        int members = group.Last - group.First + 1, label = 0;
        ReadOnlySpan<char> text = group.Label;
        foreach (Range line in text.Split('\n'))
            label = Math.Max(label, TerminalCells.Measure(text[line]));
        return (label - ((members - 1) * 6) + members - 1) / members;
    }

    /// <summary>The widest line of a participant's header: its label, or the lines it was given.</summary>
    private static int HeaderWidth(Node participant) {
        if (participant.Lines.Count == 0)
            return TerminalCells.Measure(participant.Label);
        int widest = 0;
        foreach (string line in participant.Lines)
            widest = Math.Max(widest, TerminalCells.Measure(line));
        return widest;
    }
}
