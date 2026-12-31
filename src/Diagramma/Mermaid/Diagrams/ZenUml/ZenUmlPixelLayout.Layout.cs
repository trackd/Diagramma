
namespace Diagramma.Mermaid.Diagrams.ZenUml;

/// <summary>
/// Where Mermaid 13 puts the columns, rows and frames of a ZenUML diagram (diagram-zenuml/src/layout), in linear passes over
/// the items. A row's line stands half a pixel into its pixel row, as 13.0.0 draws it.
/// </summary>
internal sealed partial class ZenUmlPixelLayout {
    /// <summary>The room between rows, and above the first row of a block.</summary>
    private const float RowGap = 16;
    /// <summary>A message's line below the top of its row, and its text's baseline and its number's above the line.</summary>
    private const float LineOffset = 15.5f, LabelRise = 2.5f, NumberRise = 3.5f;
    /// <summary>An occurrence's width, how far it starts left of the lifeline and how far one inside another is moved right.</summary>
    private const float OccurrenceWidth = 15, OccurrenceHalf = 7;
    /// <summary>The room a message's text needs beside itself between two lifelines.</summary>
    private const float LabelRoom = 25;
    private const float FrameStep = 10, FrameMinimum = 100, FragmentTab = 25, GuardRow = 28, FragmentFoot = 11, ContentLeft = 11;
    /// <summary>The rows a reference and a divider take, and the divider's box.</summary>
    private const float ReferenceHeight = 74, DividerHeight = 40, DividerBox = 28;
    /// <summary>A comment's line: Mermaid 13's <c>COMMENT_LINE_HEIGHT</c> (diagram-zenuml/src/layout/metrics.ts:15).</summary>
    private const float CommentLineHeight = 20;
    /// <summary>The drawing below the last row.</summary>
    private const float Foot = 41, FootRoom = 26;
    /// <summary>What 13.0.0 leaves out of a frame's height for the results of the calls in it; more would close it over its last row.</summary>
    private const float MostDebt = 8;

    /// <summary>The left border's width, and the right ends of the columns with the messages, of all columns and of the texts beside them.</summary>
    private float _left, _slotsRight, _contentRight, _rightEdge, _borderLeft, _borderRight;

    /// <summary>Places the columns, from 0 at the left end of the first one's room.</summary>
    private void PlaceColumns() {
        int capacity = _columns.Count;
        foreach (Item item in _items) {
            if (item.Kind == ItemKind.Message && item.From != item.To)
                capacity++;
        }

        ZenUmlColumnSpacing.Constraint[] rented = ArrayPool<ZenUmlColumnSpacing.Constraint>.Shared.Rent(capacity);
        try {
            float width = Solve(rented, 1);
            if (_options.Width is float host && width > Room(host)) {
                // Too wide for the host: the texts give way, evenly, down to their longest words.
                float room = Room(host), least = Solve(rented, 0);
                Solve(rented, least >= room ? 0 : (room - least) / (width - least));
                _narrow = true;
            }
            _narrow |= Exact;
        }
        finally {
            ArrayPool<ZenUmlColumnSpacing.Constraint>.Shared.Return(rented);
        }
        _rightEdge = MathF.Max(FrameMinimum, _columns[^1].X + (_columns[^1].Slot / 2));
    }

    /// <summary>Whether the host asked for a distance between the headers, which the texts of messages then keep to; a document's own is the least.</summary>
    private bool Exact => _options.NodeSpacing != 50 && !_settings.ActorMargin.HasValue;

    /// <summary>What a host leaves for the columns beside the frames.</summary>
    private float Room(float host) => host - ((ContentLeft + _outerMargin + (_frameLevels * FrameStep)) * 2);

    /// <summary>Whether the texts of messages wrap to fit the host.</summary>
    private bool _narrow;

    /// <summary>Spaces the columns with each text given its longest word and <paramref name="share"/> of what it wants beyond; returns the width.</summary>
    private float Solve(ZenUmlColumnSpacing.Constraint[] constraints, float share) {
        int count = 0;
        for (int i = 1; i < _columns.Count; i++)
            constraints[count++] = new(i - 1, i, (_columns[i - 1].Slot + _columns[i].Slot) / 2);
        foreach (Item item in _items) {
            if (item.Kind != ItemKind.Message || item.From == item.To || Exact)
                continue;
            float wanted = MathF.Round(item.Text!.Size.X, MidpointRounding.AwayFromZero);
            if (share < 1) {
                float least = MathF.Min(wanted, MathF.Ceiling(MathF.Max(_messageFont.Size * 5, WordWidth(item.Label, (item as StyledMessage)?.Runs, _messageFont))));
                wanted = least + ((wanted - least) * share);
            }
            constraints[count++] = new(Math.Min(item.From, item.To), Math.Max(item.From, item.To),
                wanted + LabelRoom + (Creates(item) ? _columns[item.To].Slot / 2 : 0));
        }
        ZenUmlColumnSpacing.Solve(_columns.Count, constraints.AsSpan(0, count), this, static (renderer, column, x) => renderer._columns[column].X = x);
        float start = _columns[0].Slot / 2;
        foreach (Column column in _columns)
            column.X += start;
        return _columns[^1].X + (_columns[^1].Slot / 2);
    }

    /// <summary>Whether a message draws the box of the participant it creates.</summary>
    private bool Creates(Item item) => item.MessageKind == ZenUmlStatementKind.Create && _columns[item.To].CreatedBy == item.Row;

    /// <summary>The state of the walk over the rows.</summary>
    private struct Rows {
        internal float Y, Debt, Lowest;
        /// <summary>The innermost open frame, and the innermost open block of either kind.</summary>
        internal int Frame, Container;
        internal int Calls;
        /// <summary>No row stands in the open block yet.</summary>
        internal bool Fresh;
        /// <summary>A comment has begun the next statement's row.</summary>
        internal bool Begun;
    }

    /// <summary>Gives each item its row, from the top down, and each frame the columns it spans.</summary>
    private void LayoutItems() {
        var rows = new Rows {
            Y = _headerBottom - 12,
            Frame = -1,
            Container = -1,
            Fresh = true,
            Lowest = _headerBottom
        };
        foreach (Column column in _columns)
            column.Active = 0;
        for (int index = 0; index < _items.Count; index++) {
            Item item = _items[index];
            switch (item.Kind) {
                case ItemKind.Message when IsResult(index):
                    ResultRow(item, ref rows);
                    break;
                case ItemKind.Message:
                    BeginRow(ref rows);
                    MessageRow(index, item, ref rows);
                    break;
                case ItemKind.EndCall:
                    EndCall(item, ref rows);
                    break;
                case ItemKind.BeginFrame:
                    BeginRow(ref rows);
                    BeginFrame(index, (FrameItem)item, ref rows);
                    break;
                case ItemKind.Branch:
                    BranchRow((GuardItem)item, ref rows);
                    break;
                case ItemKind.EndFrame:
                    EndFrame((FrameItem)_items[item.Match], ref rows);
                    break;
                case ItemKind.Comment:
                    BeginRow(ref rows);
                    rows.Begun = true;
                    if (_items[index + 1].Kind == ItemKind.BeginFrame)
                        item.Match = index + 1;
                    CommentRow(item, ref rows);
                    break;
                case ItemKind.Reference:
                    BeginRow(ref rows);
                    ReferenceRow(item, ref rows);
                    break;
                case ItemKind.Divider:
                    BeginRow(ref rows);
                    DividerRow(item, ref rows);
                    break;
            }
        }
        _bottom = MathF.Max(rows.Y - rows.Debt + Foot, rows.Lowest + FootRoom);
    }

    /// <summary>Whether the message is the result of an assigned call, which closes the call's occurrence.</summary>
    private bool IsResult(int index) => _items[index].MessageKind == ZenUmlStatementKind.Return && index + 1 < _items.Count
        && _items[index + 1] is { Kind: ItemKind.EndCall } end && end.Row == _items[index].Row;

    /// <summary>Whether nothing follows in the item's block.</summary>
    private bool IsLast(int index) => index + 1 < _items.Count && (_items[index + 1].Kind is ItemKind.EndCall or ItemKind.Branch or ItemKind.EndFrame || IsResult(index + 1));

    private void BeginRow(ref Rows rows) {
        if (rows.Begun) {
            rows.Begun = false;
            return;
        }
        // 13.0.0 rules off every row of a par but the first.
        if (rows.Container >= 0 && rows.Container == rows.Frame && _items[rows.Frame] is FrameItem { Fragment: ZenUmlFragmentKind.Par } frame) {
            if (rows.Fresh) {
                rows.Y += RowGap;
            }
            else {
                (frame.Rules ??= []).Add(rows.Y + 0.5f);
                rows.Y += 1;
            }
        }
        else if (rows.Fresh) {
            rows.Y += RowGap;
        }

        rows.Fresh = false;
    }

    private static void EndRow(float lowest, ref Rows rows) {
        rows.Lowest = MathF.Max(rows.Lowest, lowest);
        rows.Y += RowGap;
        rows.Fresh = false;
    }

    /// <summary>What a text needs above its line beyond the one line of the usual size that a row has room for.</summary>
    private static float ExtraLines(PixelText text) =>
        (MathF.Max(0, text.Lines.Count - 1) * text.Font.LineHeight) + MathF.Max(0, text.Font.Ascent - 24);

    private void MessageRow(int index, Item item, ref Rows rows) {
        Column source = _columns[item.From], target = _columns[item.To];
        item.FromDepth = source.Active;
        item.ToDepth = target.Active;
        item.Outer = rows.Frame;
        bool self = item.From == item.To, isReturn = item.MessageKind == ZenUmlStatementKind.Return;
        Touch(rows.Frame, item.From);
        if (!isReturn || Statement(item.Row).ExplicitArrow)
            Touch(rows.Frame, item.To);
        if (_narrow)
            NarrowText(item, self);
        float extra = MathF.Max(ExtraLines(item.Text!), Overflow(item.NumberText));
        item.Y = rows.Y;
        rows.Y += extra;
        bool calls = item.MessageKind is ZenUmlStatementKind.Sync or ZenUmlStatementKind.Create;
        if (item.MessageKind == ZenUmlStatementKind.Create) {
            if (Creates(item)) {
                target.Top = rows.Y;
                item.Line = rows.Y + (target.Height / 2);
                rows.Y += target.Height;
                item.Top = rows.Y - 2;
            }
            else {
                item.Line = rows.Y + LineOffset;
                item.Top = item.Line - 2;
                rows.Y += HeaderHeight;
            }
        }
        else if (self && isReturn) {
            item.Line = rows.Y + LineOffset;
            rows.Y += IsLast(index) && rows.Calls > 0 ? 4 : 20;
        }
        else if (self) {
            // Where the loop starts; its text is 4 px above that in a call and 7 in a signal.
            item.Line = rows.Y + (calls ? 17 : 22);
            item.Top = rows.Y + 29;
            rows.Y += calls ? 31 : 44;
        }
        else if (isReturn && rows.Calls > 0 && IsLast(index)) {
            item.Line = rows.Y + LineOffset + 1;
        }
        else {
            item.Line = rows.Y + LineOffset;
            item.Top = item.Line - 1.5f;
            rows.Y += RowGap;
        }
        if (calls) {
            target.Active++;
            rows.Calls++;
            item.Container = rows.Container;
            rows.Container = index;
            item.Debt = rows.Debt;
            rows.Fresh = true;
        }
        else {
            EndRow(self ? item.Line + 13 : item.Line, ref rows);
        }
    }

    /// <summary>Wraps a message's text to the room that a narrow host leaves it.</summary>
    private void NarrowText(Item item, bool self) {
        float room = self ? MathF.Max(80, Room(_options.Width ?? _rightEdge) - _columns[item.From].X - 16)
            : MathF.Abs(_columns[item.To].X - _columns[item.From].X) - LabelRoom - (Creates(item) ? _columns[item.To].Slot / 2 : 0);
        List<PixelTextLine>? runs = (item as StyledMessage)?.Runs;
        room = MathF.Max(room, MathF.Max(_messageFont.Size * 5, MathF.Min(WordWidth(item.Label, runs, _messageFont) + 1, _wrapCap)));
        if (item.Text!.Size.X > room + 0.5f)
            item.Text = Wrapped(item.Label, runs, _messageFont, room);
    }

    /// <summary>The result `a` of `a = B.read()`: it closes the occurrence, two pixels above its end.</summary>
    private void ResultRow(Item item, ref Rows rows) {
        Item call = _items[rows.Container];
        item.Outer = rows.Frame;
        item.FromDepth = _columns[item.From].Active;
        item.ToDepth = _columns[item.To].Active;
        if (_narrow)
            NarrowText(item, false);
        bool block = !rows.Fresh || Statement(call.Row).HasBlock;
        if (call.MessageKind == ZenUmlStatementKind.Create)
            TakeBack(call.Debt, ref rows);
        rows.Y += (block ? 2 + RowGap : 22 + 12) + ExtraLines(item.Text!);
        item.Y = item.Line = rows.Y - 1.5f;
        item.Result = true;
        // 13.0.0 keeps 46 px below a result (diagram-zenuml/src/layout/layout.ts coreDiagramHeight).
        rows.Lowest = MathF.Max(rows.Lowest, item.Line + 46 + 13 - FootRoom);
        call.Bottom = rows.Y;
        if (block && call.MessageKind == ZenUmlStatementKind.Sync)
            rows.Debt += 4;
    }

    private void EndCall(Item item, ref Rows rows) {
        Item call = _items[item.Match];
        if (call.Bottom == 0) {
            if (call.MessageKind == ZenUmlStatementKind.Create)
                TakeBack(call.Debt, ref rows);
            // Mermaid 13 leaves no room in braces that hold nothing (diagram-zenuml/src/layout/core-vertical.ts measureCall).
            rows.Y += rows.Fresh && !Statement(call.Row).HasBlock ? 22 : 2;
            call.Bottom = rows.Y;
        }
        call.Bottom = MathF.Max(call.Bottom, call.Top + 24);
        _columns[call.To].Active--;
        rows.Calls--;
        rows.Container = call.Container;
        EndRow(call.Bottom, ref rows);
    }

    /// <summary>
    /// 13.0.0 does not count the 4 px that the result of a call with a block takes in the height of what holds the call. Several in
    /// one frame would run past its foot there; here at most <see cref="MostDebt"/>, half the gap below a row, is left out.
    /// </summary>
    private static void TakeBack(float before, ref Rows rows) {
        rows.Y -= Math.Clamp(rows.Debt - before, 0, MostDebt);
        rows.Debt = before;
    }

    private void CommentRow(Item item, ref Rows rows) {
        bool fragment = item.Match >= 0;
        List<PixelTextLine>? runs = ReadMarkdown(ref item.Label, Statement(item.Row).CommentSource);
        item.Text = runs is null ? _chart.Wrap(item.Label, _options.Font, float.PositiveInfinity) : new PixelText(runs, _options.Font, float.PositiveInfinity, false);
        item.FromDepth = item.Sender >= 0 ? _columns[item.Sender].Active : 0;
        item.Outer = rows.Frame;
        item.Y = rows.Y + (fragment ? 1 : 0);
        if (!fragment)
            rows.Y += CommentHeight(item);
    }

    private static float CommentHeight(Item item) => CommentLineHeight * Math.Max(1, item.Text!.Lines.Count);

    private void ReferenceRow(Item item, ref Rows rows) {
        (float left, float right) = ReferenceBounds(item);
        item.Outer = rows.Frame;
        item.NumberText = Measured(item.Number);
        item.Heading = _chart.Wrap("REF", _tabFont, float.PositiveInfinity);
        List<PixelTextLine>? runs = ReadMarkup(ref item.Label, _document.Row(item.Row).Span);
        item.Text = Wrapped(item.Label, runs, _options.Font, right - left - 20);
        item.Y = rows.Y;
        rows.Y += MathF.Max(ReferenceHeight, 54 + item.Text.Size.Y);
        item.Bottom = rows.Y;
        foreach (ZenUmlReference reference in new ZenUmlStatement(new(_document, item.Row)).References) {
            if (!reference.TryGetParticipant(out ZenUmlParticipant named))
                continue;
            int column = ColumnOf(named.Canonical.Node.Index);
            Fold(rows.Frame, column, 1, column, 1);
        }
        if (rows.Frame < 0)
            (_borderLeft, _borderRight) = (MathF.Max(_borderLeft, FrameStep), MathF.Max(_borderRight, FrameStep));
        EndRow(item.Bottom, ref rows);
    }

    private void DividerRow(Item item, ref Rows rows) {
        item.Label = Emoji(item.Label);
        List<PixelTextLine>? runs = ReadMarkup(ref item.Label, _document.Row(item.Row).Span);
        item.Text = Wrapped(item.Label, runs, _options.Font, _narrow ? MathF.Max(HeaderWidth, _rightEdge - 40) : _wrapCap);
        float more = Overflow(item.Text);
        item.Y = rows.Y;
        item.Line = rows.Y + ((DividerHeight + more) / 2);
        item.Bottom = item.Line + ((DividerBox + more) / 2);
        rows.Y += DividerHeight + more;
        EndRow(item.Bottom, ref rows);
    }

    private PixelText? Measured(string? number) => number is null ? null
        : _chart.WrapBounded(number, _numberFont, _options.Width is float host ? MathF.Max(40, host / 4) : float.PositiveInfinity);

    private void BeginFrame(int index, FrameItem item, ref Rows rows) {
        item.Outer = rows.Frame;
        item.Container = rows.Container;
        item.Nesting = rows.Frame < 0 ? 0 : ((FrameItem)_items[rows.Frame]).Nesting + 1;
        item.Debt = rows.Debt;
        item.Y = rows.Y;
        float comment = index > 0 && _items[index - 1] is { Kind: ItemKind.Comment } note && note.Row == item.Row ? CommentHeight(note) : 0;
        item.Tab = rows.Y + 1 + comment;
        item.NumberText = Measured(item.Number);
        if (item.To >= 0) {
            item.ToDepth = _columns[item.To].Active;
            TouchOne(item, item.To);
        }
        else if (_columns[0].Row == -1) {
            TouchOne(item, 0);
        }

        ReadCaption(item, _document.Row(item.Row).Span);
        item.TabWidth = TabWidth(item);
        item.TabHeight = FragmentTab + Overflow(item.Heading);
        item.Need = MathF.Ceiling(item.TabWidth) + 22;
        rows.Y = item.Tab + item.TabHeight;
        if (item.Guard is not null || item.Text is not null) {
            item.Need = MathF.Max(item.Need, GuardWidth(item) + 10);
            rows.Y += GuardRow + Overflow(item.Text);
        }
        rows.Frame = rows.Container = index;
        rows.Fresh = true;
    }

    private void BranchRow(GuardItem item, ref Rows rows) {
        var frame = (FrameItem)_items[item.Match];
        TakeBack(frame.Debt, ref rows);
        ReadCaption(item, _document.Row(item.Row).Span);
        bool alt = frame.Fragment == ZenUmlFragmentKind.Alt;
        item.Y = rows.Y + 8;
        frame.Need = MathF.Max(frame.Need, GuardWidth(item) + (alt ? 14 : 18));
        rows.Y = item.Y + (alt ? 29 : 21) + Overflow(item.Text);
        rows.Lowest = MathF.Max(rows.Lowest, item.Y);
        rows.Container = item.Match;
        rows.Fresh = true;
    }

    private void EndFrame(FrameItem item, ref Rows rows) {
        TakeBack(item.Debt, ref rows);
        rows.Y += FragmentFoot;
        item.Bottom = rows.Y;
        rows.Frame = item.Outer;
        rows.Container = item.Container;
        if (item.RightColumn < 0)
            (item.LeftColumn, item.RightColumn) = (-1, -1);
        else
            Fold(item.Outer, item.LeftColumn, item.LeftDepth + 1, item.RightColumn, item.RightDepth + 1);
        item.LeftDepth++;
        item.RightDepth++;
        if (item.Outer < 0)
            (_borderLeft, _borderRight) = (MathF.Max(_borderLeft, item.LeftDepth * FrameStep), MathF.Max(_borderRight, item.RightDepth * FrameStep));
        EndRow(item.Bottom, ref rows);
    }

    private static float Overflow(PixelText? text) => text is null ? 0 : MathF.Max(0, text.Size.Y - text.Font.LineHeight);
    private static float TabWidth(Item item) => 26 + NumberInset(item) + item.Heading!.Size.X + 14;
    private static float NumberInset(Item item) => item.NumberText is { } number ? number.Size.X + 14 : 0;
    private static float GuardWidth(GuardItem item) => TextLeft(item) + (item.Text?.Size.X ?? 0);
    /// <summary>Where the condition starts behind its keyword.</summary>
    private static float TextLeft(GuardItem item) => item.Guard is { } keyword ? keyword.Size.X + (item.Text is null ? 0 : item.Section ? 8 : 4) : 0;

    /// <summary>
    /// Reads what a fragment or a section shows: the word of the tab, or a `section`'s title in its place, and the keyword and
    /// condition below it (diagram-zenuml/src/layout/fragment-labels.ts). The label of the scene's part names all of it.
    /// </summary>
    private void ReadCaption(GuardItem item, SourceSpan span) {
        string keyword, written = string.Empty, word = string.Empty, guard = string.Empty;
        bool condition, titled = false;
        if (item is FrameItem frame) {
            SourceSpan label = Statement(item.Row).Label;
            condition = !label.IsEmpty;
            titled = condition && frame.Fragment == ZenUmlFragmentKind.Section;
            (keyword, word) = frame.Fragment switch {
                ZenUmlFragmentKind.Alt => ("alt", "ALT"),
                ZenUmlFragmentKind.Loop => ("loop", "LOOP"),
                ZenUmlFragmentKind.Opt => ("opt", "OPT"),
                ZenUmlFragmentKind.Par => ("par", "PAR"),
                ZenUmlFragmentKind.Try => ("try", "TRY"),
                ZenUmlFragmentKind.Critical => ("critical", "CRITICAL"),
                _ => ("section", "SECTION"),
            };
            // Mermaid 13 heads an alt or opt condition with "if" (layout/fragment-labels.ts fragmentGuardText).
            if (frame.Fragment is ZenUmlFragmentKind.Alt or ZenUmlFragmentKind.Opt) {
                (written, guard) = ("if", condition || frame.Fragment == ZenUmlFragmentKind.Alt ? "IF" : string.Empty);
            }
            else if (frame.Fragment == ZenUmlFragmentKind.Loop) {
                (written, guard) = LoopKeyword(item.Row) switch {
                    "while" => ("while", "WHILE"),
                    "for" => ("for", "FOR"),
                    "forEach" => ("forEach", "FOREACH"),
                    "foreach" => ("foreach", "FOREACH"),
                    _ => (string.Empty, "LOOP"),
                };
            }

            if (frame.Fragment == ZenUmlFragmentKind.Loop && !condition)
                guard = string.Empty;
            item.Label = ZenUmlText.GuardLabel(_document, keyword, label, written);
        }
        else {
            ref ZenUmlSectionData data = ref _document.Table<ZenUmlSectionData>().Items[_document.Row(item.Row).Payload];
            condition = !data.Label.IsEmpty;
            item.Section = _items[item.Match] is not FrameItem { Fragment: ZenUmlFragmentKind.Alt };
            (keyword, guard) = data.Kind switch {
                ZenUmlSectionKind.ElseIf => ("else if", "ELSE IF"),
                ZenUmlSectionKind.Else => ("else", "ELSE"),
                ZenUmlSectionKind.Catch => ("catch", "CATCH"),
                ZenUmlSectionKind.Finally => ("finally", "FINALLY"),
                _ => (Source(data.Keyword), Source(data.Keyword)),
            };
        }
        if (word.Length > 0)
            item.Heading = _chart.Wrap(word, _tabFont, float.PositiveInfinity);
        if (guard.Length > 0)
            item.Guard = _chart.Wrap(guard, item.Section ? _tabFont : _guardFont, float.PositiveInfinity);
        // The label reads `alt [if ready]`; only the condition has shortcodes, not its brackets.
        int start = keyword.Length + 2 + (written.Length > 0 ? written.Length + 1 : 0);
        if (condition && item.Label[start..^1] is var inner && Emoji(inner) is var drawn && !ReferenceEquals(inner, drawn))
            item.Label = string.Concat(item.Label.AsSpan(0, start), drawn, "]");
        string whole = item.Label;
        // A condition is an expression, whose `*` and `_` are no marks (diagram-zenuml/src/layout/rows.ts).
        List<PixelTextLine>? runs = ReadMarkup(ref item.Label, span, plain: true);
        if (!condition)
            return;
        string plain = whole[start..^1];
        runs = ReadMarkup(ref plain, span, plain: true);
        float room = _wrapCap;
        if (_narrow) {
            FrameItem outer = item as FrameItem ?? (FrameItem)_items[item.Match];
            float left = outer.LeftColumn < _columns.Count ? _columns[outer.LeftColumn].X - (_columns[outer.LeftColumn].Slot / 2) : 0;
            room = MathF.Min(room, MathF.Max(MathF.Max(_options.Font.Size * 5, WordWidth(plain, runs, _options.Font) + 1),
                Room(_options.Width ?? 0) - left - 30 - (titled ? NumberInset(item) + 40 : item.Guard?.Size.X ?? 0)));
        }
        PixelText text = Wrapped(plain, runs, _options.Font, room);
        if (titled)
            item.Heading = text;
        else if (plain.Length > 0)
            item.Text = text;
    }

    private void Touch(int frame, int column) {
        if (frame >= 0)
            TouchOne((FrameItem)_items[frame], column);
    }

    private static void TouchOne(FrameItem frame, int column) => Take(frame, column, 0, column, 0);

    private void Fold(int frame, int left, int leftDepth, int right, int rightDepth) {
        if (frame >= 0)
            Take((FrameItem)_items[frame], left, leftDepth, right, rightDepth);
    }

    /// <summary>Widens a frame to the columns of what it holds. A frame in it that ends at the same column pushes it a step out.</summary>
    private static void Take(FrameItem frame, int left, int leftDepth, int right, int rightDepth) {
        if (left < frame.LeftColumn)
            (frame.LeftColumn, frame.LeftDepth) = (left, leftDepth);
        else if (left == frame.LeftColumn)
            frame.LeftDepth = Math.Max(frame.LeftDepth, leftDepth);
        if (right > frame.RightColumn)
            (frame.RightColumn, frame.RightDepth) = (right, rightDepth);
        else if (right == frame.RightColumn)
            frame.RightDepth = Math.Max(frame.RightDepth, rightDepth);
    }

    /// <summary>Gives the frames their sides and the drawing its width, and moves all of it right of the left border.</summary>
    private void LayoutEdges() {
        float slots = _rightEdge, least = 0;
        foreach (Item item in _items) {
            if (item.Kind != ItemKind.Message)
                continue;
            float width = MathF.Round(item.Text!.Size.X, MidpointRounding.AwayFromZero);
            if (item.From == item.To) {
                _rightEdge = MathF.Max(_rightEdge, _columns[item.From].X + width);
                // A return to oneself has no loop, so its text counts as any message's (core-right-edge.ts fitMessageLabels).
                if (item.MessageKind == ZenUmlStatementKind.Return)
                    _rightEdge = MathF.Max(_rightEdge, End(item.From, item.FromDepth) + 29 + item.Text!.Size.X);
            }
            else {
                MessageEnds(item, out float from, out float to);
                float middle = LabelMiddle(item, from, to);
                _rightEdge = MathF.Max(_rightEdge, middle + (width / 2) + 10);
                least = MathF.Min(least, middle - (width / 2));
            }
            if (item.NumberText is { } number)
                least = MathF.Min(least, NumberRight(item) - number.Size.X - 8);
        }
        _slotsRight = MathF.Max(200, slots);
        float target = _rightEdge + _borderRight;
        foreach (Item item in _items) {
            if (item is not FrameItem frame)
                continue;
            if (frame.LeftColumn < 0) {
                frame.Left = -FrameStep * frame.LeftDepth;
                frame.Right = MathF.Max(200, slots) - (FrameStep * frame.LeftDepth);
            }
            else {
                Column first = _columns[frame.LeftColumn], end = _columns[frame.RightColumn];
                float slot = first.X - (first.Slot / 2);
                frame.Left = slot - (FrameStep * frame.LeftDepth);
                frame.Right = MathF.Max(end.X + (end.Slot / 2), slot + FrameMinimum) + (FrameStep * frame.RightDepth);
            }
            float reach = target - (FrameStep * frame.Nesting);
            if (frame.Right >= reach - 20 && frame.Right < reach)
                frame.Right = reach;
        }
        foreach (Item item in _items) {
            if (item.Kind == ItemKind.Comment && item.Text is { } comment) {
                float right = CommentLeft(item) + comment.Size.X;
                least = MathF.Min(least, CommentLeft(item));
                _contentRight = MathF.Max(_contentRight, right);
                int frame = item.Match >= 0 ? item.Match : item.Outer; // 13.0.0 lets a comment run out of its frame
                if (frame >= 0)
                    ((FrameItem)_items[frame]).Right = MathF.Max(((FrameItem)_items[frame]).Right, right + 4);
            }
            else if (item.Kind == ItemKind.Reference) {
                float right = ReferenceBounds(item).Right;
                if (item.Outer >= 0)
                    ((FrameItem)_items[item.Outer]).Right = MathF.Max(((FrameItem)_items[item.Outer]).Right, right + FrameStep);
                _rightEdge = MathF.Max(_rightEdge, right - _borderRight);
            }
            else if (item.Kind == ItemKind.Divider) {
                float half = DividerWidth(item) / 2, middle = MathF.Max(200, slots) / 2;
                least = MathF.Min(least, middle - half);
                _contentRight = MathF.Max(_contentRight, middle + half);
            }
            if (item.Kind != ItemKind.Message || item.From != item.To || item.MessageKind == ZenUmlStatementKind.Return)
                continue;
            float at = End(item.From, item.FromDepth);
            float widest = MathF.Round(MathF.Max(at + 28.5f, at + 5 + item.Text!.Size.X)) + 10;
            if (item.Outer >= 0)
                ((FrameItem)_items[item.Outer]).Right = MathF.Max(((FrameItem)_items[item.Outer]).Right, widest);
            _rightEdge = MathF.Max(_rightEdge, widest - _borderRight);
        }
        for (int i = _items.Count - 1; i >= 0; i--) { // a frame's children follow it
            if (_items[i] is not FrameItem frame)
                continue;
            frame.Right = MathF.Max(frame.Right, frame.Left + frame.Need);
            if (frame.Outer >= 0) {
                var outer = (FrameItem)_items[frame.Outer];
                outer.Right = MathF.Max(outer.Right, frame.Right + FrameStep);
            }
            _rightEdge = MathF.Max(_rightEdge, frame.Right - _borderRight);
        }
        float border = ContentLeft + _borderLeft;
        _left = _outerMargin + border + MathF.Max(0, FrameStep - border - least);
        _width = MathF.Max(_rightEdge, _contentRight - _borderRight) + _left + ContentLeft + _borderRight + _outerMargin;
        foreach (Column column in _columns)
            column.X += _left;
        foreach (Item item in _items) {
            if (item is FrameItem frame) {
                frame.Left += _left;
                frame.Right += _left;
            }
        }
    }

    /// <summary>Where a message leaves or meets a column to the right of it, <paramref name="depth"/> occurrences deep: the outermost one's edge.</summary>
    private float End(int column, int depth) => _columns[column].X + 1 + (depth * OccurrenceHalf);

    /// <summary>
    /// The ends of a message's line (diagram-zenuml/src/layout/message-rows.ts): the edge of the occurrence that faces the other
    /// end, or the lifeline without one.
    /// </summary>
    private void MessageEnds(Item item, out float from, out float to) {
        Column source = _columns[item.From], target = _columns[item.To];
        bool right = target.X > source.X;
        int leaving = item.FromDepth, meeting = item.ToDepth;
        from = right ? End(item.From, leaving) : source.X + (leaving == 0 ? 0 : (leaving - 2) * OccurrenceHalf);
        if (Creates(item))
            to = target.X + ((right ? -target.Width : target.Width) / 2);
        else if (item.MessageKind is ZenUmlStatementKind.Sync or ZenUmlStatementKind.Create)
            to = right ? target.X + ((meeting - 1) * OccurrenceHalf) : End(item.To, meeting + 1);
        else
            to = right ? target.X + (meeting == 0 ? 0 : (meeting - 2) * OccurrenceHalf) : End(item.To, meeting);
        if (item.Result) {
            from += 1;
            to += 1;
        }
    }

    /// <summary>The middle of a message's text, half a head's length away from the head.</summary>
    private static float LabelMiddle(Item item, float from, float to) =>
        ((from + to) / 2) + (MathF.Sign(from - to) * (item.MessageKind == ZenUmlStatementKind.Create ? 3 : 3.5f));

    /// <summary>The right end of a message's number, left of the message and of its text.</summary>
    private float NumberRight(Item item) {
        if (item.From == item.To)
            return End(item.From, item.FromDepth) - 4;
        MessageEnds(item, out float from, out float to);
        return MathF.Min(MathF.Min(from, to) - 4, LabelMiddle(item, from, to) - (item.Text!.Size.X / 2) - 2);
    }

    private static float DividerWidth(Item item) => item.Text!.Size.X + 18;

    /// <summary>The sides of a reference: a frame around the columns it names, or all of them without any.</summary>
    private (float Left, float Right) ReferenceBounds(Item item) {
        float left = float.PositiveInfinity, right = 0;
        foreach (ZenUmlReference reference in new ZenUmlStatement(new(_document, item.Row)).References) {
            if (!reference.TryGetParticipant(out ZenUmlParticipant named))
                continue;
            Column column = _columns[ColumnOf(named.Canonical.Node.Index)];
            left = MathF.Min(left, column.X - (column.Slot / 2));
            right = MathF.Max(right, column.X + (column.Slot / 2));
        }
        if (!float.IsFinite(left))
            return (_left, _left + MathF.Max(_slotsRight, _rightEdge));
        right = MathF.Max(right, left + FrameMinimum) + FrameStep;
        return (left - FrameStep, item.Heading is null ? right : MathF.Max(right, left - FrameStep + MathF.Ceiling(TabWidth(item)) + 2));
    }

    /// <summary>
    /// A comment starts a pixel right of its sender's lifeline, or of the occurrence on it (diagram-zenuml/src/layout/core-comment.ts:20,
    /// message-rows.ts:303-306), and a fragment's inside its frame.
    /// </summary>
    private float CommentLeft(Item item) => item.Match >= 0 ? ((FrameItem)_items[item.Match]).Left + 1 : End(item.To, item.FromDepth);
}
