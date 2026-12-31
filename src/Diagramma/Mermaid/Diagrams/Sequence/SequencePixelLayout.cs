using System.Numerics;
using static Diagramma.Mermaid.Parsing.Tokens.SyntaxReader;

namespace Diagramma.Mermaid.Diagrams.Sequence;

/// <summary>
/// Sequence pixel path: the tree is walked once into timeline items, columns are spread just far enough for the text between
/// them, then a cursor runs down the items. Unlike the cell path it also draws <c>rect</c>, <c>box</c>, <c>create</c>,
/// <c>destroy</c> and cross, async and bidirectional arrows.
/// </summary>
internal sealed class SequencePixelLayout {
    // Lines 1 px and 2 px wide.
    private const float Thin = PixelScene.LinePixel, Thick = 2 * PixelScene.LinePixel;
    private const float EdgeWidth = 1.2f, LifelineWidth = 0.6f, LoopWidth = 32;
    private const float Gap = 10, TextGap = 12, HeadLength = 9, HeadWidth = 8, MinBox = 80;
    private readonly MermaidDocument _document;
    private readonly LayoutSettings _options;
    private readonly Dictionary<int, int> _columnOf = [];
    private readonly List<Column> _columns = [];
    private readonly List<Item> _items = [];
    private readonly List<Group> _groups = [];
    private readonly List<Frame> _frames = [];
    private readonly List<Bar> _bars = [];
    private bool _number;
    private bool _showNumbers;
    private double _next = 1, _step = 1;
    private int _depth;
    private int _creating = -1, _destroying = -1;
    private PixelText? _title;
    private bool? _wrap;
    private bool _markdown;
    private bool _mirrorActors;
    private bool _compactSpacing;
    private float? _participantWidth, _participantHeight, _actorMargin, _wrapPadding;
    private float? _diagramMarginX, _diagramMarginY, _bottomMarginAdj;
    private bool? _useMaxWidth;
    private float? _activationWidth, _noteMargin, _boxMargin, _boxTextMargin, _labelWidth, _labelHeight;
    private bool? _rightAngles;
    private float _selfReach = float.NegativeInfinity;
    private string? _messageAlign, _noteAlign;
    private SequenceConfiguration.SequenceFonts _fonts;
    private float BarWidth => _activationWidth ?? 10;
    private float BarStep => BarWidth / 2;
    private float FramePad => _boxMargin ?? 10;
    private float FrameTextGap => _boxTextMargin ?? TextGap;
    private float FrameGap => _boxMargin ?? Gap;
    private float BoxMarginY => _boxMargin ?? 10;
    private bool ExplicitFrameMetrics => _boxMargin.HasValue || _boxTextMargin.HasValue || _labelHeight.HasValue || _labelWidth.HasValue || _fonts.SourceMessage;
    private bool SquareSelf => _rightAngles ?? false;
    private const float SelfWidth = 45;
    private float SelfHeight => _rightAngles == true ? 25 : 20;

    internal enum ItemKind : byte { Message, Note, Open, Branch, Close }

    internal sealed class Column {
        internal SourceSpan SourceSpan { get; init; }
        internal required string Id { get; init; }
        internal required PixelText Text { get; init; }
        internal required SequenceParticipantKind Kind { get; init; }
        internal int Group { get; init; } = -1;
        internal Vector2 Size { get; set; }
        internal float X { get; set; }
        /// <summary>The header's center, lower for a participant created on the way.</summary>
        internal float HeadY { get; set; }
        internal float Bottom { get; set; } = float.NaN;
        /// <summary>The center of the bottom box drawn where a mirrored participant is destroyed (Mermaid 13 <c>rows.ts</c> <c>lifecycle</c>).</summary>
        internal float FootY { get; set; } = float.NaN;
        internal int CreatedBy { get; set; } = -1;
        internal List<int> Active { get; } = [];
        internal float Top => HeadY + (Size.Y / 2);
    }

    internal class Item {
        internal SourceSpan SourceSpan { get; init; }
        internal required ItemKind Kind { get; init; }
        internal PixelText? Text { get; set; }
        internal SourceSpan TextSpan { get; init; }
        internal bool Wrap { get; init; }
        internal string? Number { get; init; }
        internal PixelText? NumberText { get; init; }
        internal int From { get; init; }
        internal int To { get; init; }
        internal bool Dotted { get; init; }
        internal SequenceArrowHead Head { get; init; }
        internal bool Both { get; init; }
        internal bool Reverse { get; init; }
        internal bool FromCentral { get; init; }
        internal bool ToCentral { get; init; }
        /// <summary>The last bar that ends after this item, and -1 where none does (<see cref="Bar.EndedBefore"/> leads to the others).</summary>
        internal int EndedBar { get; set; } = -1;
        /// <summary>Where the next item starts.</summary>
        internal float After { get; set; }
        internal SequenceNotePlacement Placement { get; init; }
        internal Frame? Frame { get; init; }
        /// <summary>Open activations at each end when the message arrives.</summary>
        internal int FromBars { get; set; }
        internal int ToBars { get; set; }
        /// <summary>The text's or note's rectangle, and the arrow's line for a message.</summary>
        internal Vector2 Min { get; set; }
        internal Vector2 Max { get; set; }
        internal float Y { get; set; }
        internal int Destroys { get; set; } = -1;
        internal bool IsSelf => From == To;
    }

    internal sealed class Frame {
        internal SourceSpan SourceSpan { get; init; }
        internal required SequenceBlockKind Kind { get; init; }
        internal string Keyword => KeywordFor(Kind);
        internal static string KeywordFor(SequenceBlockKind kind) => kind switch {
            SequenceBlockKind.Loop => "loop",
            SequenceBlockKind.Alt => "alt",
            SequenceBlockKind.Opt => "opt",
            SequenceBlockKind.Par => "par",
            SequenceBlockKind.Critical => "critical",
            SequenceBlockKind.Break => "break",
            _ => "rect",
        };
        internal required string PartText { get; init; }
        internal required PixelText? Label { get; set; }
        internal SourceSpan LabelSpan { get; init; }
        internal required int Depth { get; init; }
        internal bool IsRect => Kind == SequenceBlockKind.Rect;
        internal RgbaColor? Fill { get; init; }
        internal float Left { get; set; } = float.PositiveInfinity;
        internal float Right { get; set; } = float.NegativeInfinity;
        internal float Top { get; set; }
        internal float Bottom { get; set; }
        internal float TagWidth { get; set; }
        internal float TagHeight { get; set; }
        internal float Reach { get; set; } = float.NegativeInfinity;
    }

    internal sealed record Group(PixelText? Text, RgbaColor? Fill, SourceSpan SourceSpan);

    internal sealed class Bar {
        internal required int Column { get; init; }
        internal required int Depth { get; init; }
        internal float Top { get; set; }
        internal float Bottom { get; set; } = float.NaN;
        internal int StartItem { get; init; }
        internal int EndItem { get; set; } = -1;
        internal bool AfterStart { get; init; }
        internal bool AfterEnd { get; set; }
        internal int EndedBefore { get; set; } = -1;
    }

    private SequencePixelLayout(MermaidDocument document, in LayoutSettings options) {
        _document = document;
        // Mermaid 13's one layout in every theme; without a theme, the default theme's colours.
        _options = options.Theme is null ? options with { Theme = DiagramTheme.Mermaid12 } : options;
    }

    // What tests check the drawing against.
    internal IReadOnlyList<Column> Columns => _columns;
    internal IReadOnlyList<Item> Items => _items;
    internal IReadOnlyList<Frame> Frames => _frames;
    internal IReadOnlyList<Bar> Bars => _bars;

    internal static bool Arrange(MermaidDocument document, in LayoutSettings options, string? caption, out PixelSceneBuilder scene, out Vector2 size) =>
        Arrange(document, options, caption, out scene, out size, out _);

    internal static bool Arrange(MermaidDocument document, in LayoutSettings options, string? caption, out PixelSceneBuilder scene, out Vector2 size, out SequencePixelLayout layout) {
        scene = new PixelSceneBuilder(options.DrawnOnce);
        size = default;
        layout = new SequencePixelLayout(document, options);
        if (!layout.Read(caption))
            return false;
        scene.UseMaxWidth = layout._useMaxWidth;
        size = layout.Draw(scene);
        return true;
    }

    private ref SyntaxRow Row(int row) => ref _document.Row(row);
    private ref T Data<T>(int row) where T : struct => ref _document.Table<T>().Items[_document.Row(row).Payload];
    private float LineHeight => _options.Font.LineHeight;
    private float ActorMargin => _actorMargin ?? (_compactSpacing ? MathF.Min(_options.NodeSpacing, 20 * _options.Font.Size / 16) : _options.NodeSpacing);
    private float ParticipantWidth => _participantWidth ?? (150 * _options.Font.Size / 16);
    // Mermaid 13 draws a box 2·boxMargin.x outside its members' margins, which hold boxTextMargin.x (layout/layout.ts boxLayoutsOf,
    // layout/columns.ts boxSizes): 25 by default.
    /// <summary>
    /// What Mermaid 13 adds between column i and the next for their boxes: boxMargin and the box's own margin leaving one,
    /// that margin entering one; the margin is boxTextMargin, where Diagramma widens a box for its label by itself
    /// (diagram-sequence layout/columns.ts boxSizes, placeColumns).
    /// </summary>
    private float BoxGap(int i) {
        int left = _columns[i].Group, right = _columns[i + 1].Group;
        if (left == right)
            return 0;
        return (left >= 0 ? (_boxMargin ?? 10) + BoxSideMargin : 0) + (right >= 0 ? BoxSideMargin : 0);
    }
    private float BoxSideMargin => _boxTextMargin ?? 5;
    private float GroupPadding => _boxMargin is null && _boxTextMargin is null ? (_compactSpacing ? 10 : 25) : (2 * (_boxMargin ?? 10)) + (_boxTextMargin ?? 5);
    private float WrapPadding => _wrapPadding ?? _options.Padding;
    private LabelFont SequenceFont => Tokens.Font(_options.Font);
    private float SequenceLineHeight => _fonts.Message.LineHeight;
    private float NoteLineHeight => _fonts.Note.LineHeight;
    private float FrameLineHeight => SequenceLineHeight;
    private LabelFont FrameFont => _fonts.Message;
    private float CaptionWrapWidth {
        get {
            if (_wrap is false)
                return float.PositiveInfinity;
            return MathF.Min(_options.WrapWidth, 120 * _options.Font.Size / 16);
        }
    }
    private LabelDecoration MessageDecoration => _fonts.MessageBold ? LabelDecoration.Bold : LabelDecoration.None;
    private LabelDecoration NoteDecoration => _fonts.NoteBold ? LabelDecoration.Bold : LabelDecoration.None;
    private LabelDecoration ActorDecoration => _fonts.ActorBold ? LabelDecoration.Bold : LabelDecoration.None;
    // The theme's lengths (diagram-sequence theme/table.ts `NEO` against `CLASSIC`); every other length is the one layout's.
    private ThemeTokens Tokens => _options.Theme?.Tokens ?? ThemeTokens.Classic;
    private bool Modern => Tokens.Family != ThemeFamily.Classic;
    // The theme has palette slots, which only paint.
    private bool ColorSlots => _options.Theme?.ReduxColorSlots == true;
    // actorGlyphBand: 44 in the redux family, none in the classic one, or the author's; the band model's gaps, glyph to label
    // and label to lifeline (layout/metrics.ts glyphLabelGap, labelLifelineGap).
    private float GlyphBand => _options.Theme?.SequenceGlyphBand ?? Tokens.Sequence.GlyphBand;
    private const float GlyphGap = 6, StackOffset = 6;
    // The dark theme's own white messages and frame border give way to a line and a border a host sets over it.
    private int SignalColor => Role(_options.Theme!.SequenceSignal?.Rgb, _options.Theme.ModernDefaults.SequenceSignal?.Rgb, _options.Theme.Line.Rgb, _options.Theme.ModernDefaults.Line.Rgb);
    private int SignalTextColor => (_options.Theme!.SequenceSignalText ?? _options.Theme.Text).Rgb;
    private int FragmentBorder => Role(_options.Theme!.SequenceFragmentBorder?.Rgb, _options.Theme.ModernDefaults.SequenceFragmentBorder?.Rgb, _options.Theme.ActorStroke.Rgb, _options.Theme.ModernDefaults.ActorStroke.Rgb);
    private int Role(int? own, int? theme, int general, int themeGeneral) =>
        own is { } color && (_options.Theme!.SlotsOverAuthored || own != theme || general == themeGeneral) ? color : general;
    // actorRadius: 6 in the redux family, 3 in the classic one (diagram-sequence theme/table.ts NEO, CLASSIC).
    private float ActorRadius => _options.Theme?.SequenceActorRadius ?? Tokens.Sequence.ActorRadius;
    private bool SlotsOverAuthored => ColorSlots && _options.Theme!.SlotsOverAuthored;
    private bool ParticipantSlots => SlotsOverAuthored || (ColorSlots && _options.Theme!.ActorFill == _options.Theme.ModernDefaults.ActorFill && _options.Theme.ActorStroke == _options.Theme.ModernDefaults.ActorStroke);
    private bool ActivationSlots => SlotsOverAuthored || (ColorSlots && _options.Theme!.ActivationFill == _options.Theme.ModernDefaults.ActivationFill && _options.Theme.ActivationStroke == _options.Theme.ModernDefaults.ActivationStroke);

    private float WrapWidth(SequenceTextWrap wrap) => wrap switch {
        SequenceTextWrap.Wrap => SequenceWrapWidth,
        SequenceTextWrap.NoWrap => float.PositiveInfinity,
        // Mermaid 13 wraps a label without its own `wrap:` only when `wrap` or `sequence.wrap` is true
        // (diagram-sequence layout/env.ts autoWrapOf, geometry.ts, columns.ts), as v12 did.
        _ => _wrap == true ? SequenceWrapWidth : float.PositiveInfinity,
    };

    private float TitleWrapWidth => _wrap != false && _options.Width is float available
        ? MathF.Max(1, available - (2 * (_diagramMarginX ?? _options.Margin)))
        : float.PositiveInfinity;

    private float SequenceWrapWidth => _participantWidth == 0 ? _options.WrapWidth : _participantWidth is not null || _wrapPadding is not null
        ? MathF.Max(1, ParticipantWidth - (2 * WrapPadding)) : _options.WrapWidth;

    private bool Fail(SourceSpan span, DiagnosticCode code, in Cap cap = default) {
        _document.Error(span, code, cap);
        return false;
    }

    private bool Text(SourceSpan span, float wrap, bool bold, out PixelText? text, out string value, LabelFont? font = null, float? lineHeight = null, TextForm form = TextForm.Plain, bool breakLongWords = false, bool name = false) {
        text = null;
        // A participant named `__init__` keeps its marks.
        if (!SequenceLabelText.TryReadMarkdown(_document, span, form, _markdown && !(name && MermaidLabelText.IsUnderscoredName(_document.Text(span))), out List<PixelTextLine>? runs, out value))
            value = span.IsEmpty ? string.Empty : MermaidText.OneSpace(SequenceLabelText.Decode(_document, span, form));
        if (!ValidText(value, span))
            return false;
        if (value.Length == 0)
            return true;
        text = runs is null ? new PixelText(value.AsMemory(), font ?? _options.Font, wrap, bold, lineHeight, breakLongWords: breakLongWords)
            : new PixelText(runs, font ?? _options.Font, wrap, bold, lineHeight, breakLongWords);
        return true;
    }

    /// <summary>A message's or note's text again, broken at another width.</summary>
    private PixelText Rewrapped(Item item, in LabelFont font, float width, bool bold, float lineHeight) {
        List<PixelTextLine>? runs = (item as RichNote)?.Runs;
        string value = string.Empty;
        if (runs is null && !SequenceLabelText.TryReadMarkdown(_document, item.TextSpan, TextForm.Plain, _markdown, out runs, out value))
            value = MermaidText.OneSpace(SequenceLabelText.Decode(_document, item.TextSpan, TextForm.Plain));
        return runs is null ? new(value.AsMemory(), font, width, bold, lineHeight) : new(runs, font, width, bold, lineHeight);
    }

    private bool ValidText(ReadOnlySpan<char> value, SourceSpan span) {
        if (value.Length > _options.MaxLabelLength)
            return Fail(span, DiagnosticCode.TextTooLong, Cap.Length(_options.MaxLabelLength, "A label", host: true, value.Length));
        return ValidDiagramLabel(value, maxLength: _options.MaxLabelLength) || Fail(span, DiagnosticCode.InvalidLabelText);
    }

    private bool Read(string? caption) {
        int diagram = -1;
        (_wrap, _) = SequenceConfiguration.SequenceWrap(_document);
        _markdown = MermaidLabelText.MarkdownAlwaysOn(_document, "sequence", byDefault: false);
        _mirrorActors = SequenceConfiguration.SequenceMirrorActors(_document) ?? true;
        _showNumbers = SequenceConfiguration.SequenceShowNumbers(_document) ?? false;
        (float? width, float? height, float? margin, float? padding, SourceSpan span) = SequenceConfiguration.SequenceGeometry(_document);
        (_participantWidth, _participantHeight, _actorMargin, _wrapPadding) = (width, height, margin, padding);
        (_diagramMarginX, _diagramMarginY, _bottomMarginAdj, _useMaxWidth) = SequenceConfiguration.SequencePresentation(_document);
        (_activationWidth, _noteMargin, _boxMargin, _boxTextMargin, _labelWidth, _labelHeight, _rightAngles) = SequenceConfiguration.SequenceDetails(_document);
        (_messageAlign, _noteAlign) = SequenceConfiguration.SequenceAlignment(_document);
        _fonts = SequenceConfiguration.SequenceTypography(_document, _options, SequenceFont);
        var groupOf = new Dictionary<int, int>();
        _title = PixelText.Title(caption, _options, _fonts.Title, TitleWrapWidth, false);
        for (int row = 1; row < _document.NodeCount; row++) {
            switch (Row(row).Kind) {
                case SyntaxKind.SequenceDiagram when diagram < 0:
                    diagram = row;
                    break;
                case SyntaxKind.SequenceBox:
                    groupOf[row] = _groups.Count;
                    if (!AddGroup(row))
                        return false;
                    break;
            }
        }
        bool[]? used = SequenceConfiguration.UsedParticipants(_document);
        for (int row = 1; row < _document.NodeCount; row++) {
            if (Row(row).Kind == SyntaxKind.SequenceParticipant && (used is null || used[row]) && !AddColumn(row, groupOf.GetValueOrDefault(Row(row).Parent, -1)))
                return false;
        }
        if (diagram < 0 || !Walk(diagram))
            return false;
        return true;
    }

    private bool AddGroup(int row) {
        ref SequenceBoxData data = ref Data<SequenceBoxData>(row);
        RgbaColor? fill = null;
        if (!data.Color.IsEmpty)
            fill = Color(data.Color);
        float width = data.Wrap == SequenceTextWrap.Default && _wrap is null ? float.PositiveInfinity : WrapWidth(data.Wrap);
        if (!Text(data.Title, width, _fonts.SourceMessage && _fonts.MessageBold, out PixelText? title, out _,
            font: _fonts.Message, lineHeight: SequenceLineHeight)) {
            return false;
        }

        _groups.Add(new Group(title, fill, Row(row).Span));
        return true;
    }

    private RgbaColor? Color(SourceSpan span) {
        ReadOnlySpan<char> text = _document.Text(span).Trim();
        if (text.Contains("%%", StringComparison.Ordinal))
            text = CutText.Cooked(text);
        if (CssColor.TryRead(text, out RgbaColor ink))
            return ink;
        // A system colour or keyword (`Background`, `inherit`) has no colour of its own here: no fill, nothing lost.
        if (!text.IsEmpty && !(SequenceBoxColor.IsColor(text) && !text.Contains('(')))
            _document.Report(DiagnosticSeverity.Warning, span, DiagnosticCode.NotRendered);
        return null;
    }

    // Mermaid 13 fills a `rect` with no colour, or with one it refuses, in rectBkgColor (diagram-sequence render/render.ts
    // `authorColor`, paint.ts `rect`).
    private RgbaColor? RectFill(SourceSpan span) =>
        Color(span) ?? (_options.Theme?.SequenceRectFill is { } fill ? new RgbaColor(fill) : null);

    private bool AddColumn(int row, int group) {
        ref SequenceParticipantData data = ref Data<SequenceParticipantData>(row);
        if (_columns.Count == _options.MaxNodes)
            return Fail(data.Id, DiagnosticCode.TooManyNodes, Cap.Nodes(_options.MaxNodes, "participants", host: true));
        LabelFont font = _fonts.Actor;
        float wrap = WrapWidth(data.Wrap);
        if (ParticipantWidth > 0 && float.IsFinite(wrap))
            wrap = MathF.Min(wrap, MathF.Max(1, ParticipantWidth - (WrapPadding * 2)));
        if (!Text(data.HasAlias ? data.Alias : data.Id, wrap, _fonts.ActorBold, out PixelText? text, out _,
            font: font, lineHeight: null, form: data.HasAlias ? data.AliasForm : TextForm.Plain, name: !data.HasAlias)) {
            return false;
        }

        float nameHeight = text?.Size.Y ?? 0; // A blank name takes no line.
        text ??= new PixelText(" ".AsMemory(), font, float.PositiveInfinity, _fonts.ActorBold);
        // Mermaid 13 gives every kind a column `width` wide at least and its label's width with wrapPadding, and a row 65 tall
        // at least, or as tall as the glyph band's stack (diagram-sequence layout/columns.ts measureColumns, bandStack); the
        // symbol is drawn inside it (render/symbols.ts).
        float textHeight = nameHeight + (GlyphBand > 0 ? GlyphBand + (GlyphGap * 2) : _options.Padding * 2);
        Vector2 size = new(MathF.Max(ParticipantWidth, text.Size.X + (WrapPadding * 2)), MathF.Max(_participantHeight ?? (65 * _options.Font.Size / 16), textHeight));
        _columnOf[row] = _columns.Count;
        _columns.Add(new Column {
            SourceSpan = Row(row).Span,
            Id = CutText.Cooked(_document.Text(data.Id)),
            Text = text,
            Kind = data.Kind,
            Group = group,
            Size = size,
        });
        return true;
    }

    /// <summary>Reads a container's children in source order, because a block's end is an item of its own.</summary>
    private bool Walk(int parent) {
        for (int row = Row(parent).FirstChild; row >= 0; row = Row(row).NextSibling) {
            // Mermaid 13 numbers the statements without a name of their own.
            if (AstNames.On && Row(row).Kind is not (SyntaxKind.SequenceParticipant or SyntaxKind.SequenceMessage or SyntaxKind.SequenceNote or SyntaxKind.SequenceBlock or SyntaxKind.SequenceBox))
                AstNames.Next(this);
            bool ok = Row(row).Kind switch {
                SyntaxKind.SequenceParticipant => Declared(row),
                SyntaxKind.SequenceAutonumber => Autonumber(row),
                SyntaxKind.SequenceActivation => Activation(row),
                SyntaxKind.SequenceDestroy => Destroy(row),
                SyntaxKind.SequenceMessage => Message(row),
                SyntaxKind.SequenceNote => Note(row),
                SyntaxKind.SequenceBlock => Block(row),
                SyntaxKind.SequenceBranch => Branch(row),
                SyntaxKind.Title => Title(row),
                SyntaxKind.Directive or SyntaxKind.Setting or SyntaxKind.AccessibleTitle or SyntaxKind.AccessibleDescription or SyntaxKind.SequenceBox => true,
                _ => NotRendered(row),
            };
            if (!ok)
                return false;
        }
        return true;
    }

    private bool NotRendered(int row) {
        _document.Report(DiagnosticSeverity.Warning, Row(row).Span, DiagnosticCode.NotRendered);
        return true;
    }

    private bool Title(int row) {
        if (!Text(new Title(new SyntaxNode(_document, row)).TextSpan, TitleWrapWidth, false, out PixelText? title, out _, font: _fonts.Title))
            return false;
        _title = title;
        return true;
    }

    private bool Declared(int row) {
        // A participant hidden by `hideUnusedParticipants` has no column.
        if (Data<SequenceParticipantData>(row).Created && _columnOf.TryGetValue(row, out int column))
            _creating = column;
        return true;
    }

    private bool Destroy(int row) {
        if (Data<SequenceTargetData>(row).Participant is var participant and >= 0 && _columnOf.TryGetValue(participant, out int column))
            _destroying = column;
        return true;
    }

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
        // An activation of a participant that nothing adds has no lifeline to stand on.
        if (data.Participant < 0)
            return true;
        int column = _columnOf[data.Participant];
        if (!Activate(column, data.Activate, row))
            return false;
        // `activate` right after the message that arrives: the arrow ends at the new bar, as with `->>+`.
        if (data.Activate && _items.Count > 0 && _items[^1] is { Kind: ItemKind.Message } last && last.To == column && !last.IsSelf)
            last.ToBars = _columns[column].Active.Count;
        return true;
    }

    private bool Activate(int column, bool start, int row) {
        List<int> active = _columns[column].Active;
        if (start) {
            if (_bars.Count == _options.MaxEdges)
                return Fail(Row(row).Span, DiagnosticCode.TooManyStatements, Cap.Edges(_options.MaxEdges, "activations", host: true));
            active.Add(_bars.Count);
            _bars.Add(new Bar { Column = column, Depth = active.Count - 1, StartItem = _items.Count - 1, AfterStart = _items.Count == 0 || _items[^1].Kind != ItemKind.Message });
            return true;
        }
        if (active.Count == 0)
            return false; // the parser reported it
        Bar bar = _bars[active[^1]];
        bar.EndItem = _items.Count - 1;
        bar.AfterEnd = _items.Count == 0 || _items[^1].Kind != ItemKind.Message;
        if (_items.Count > 0)
            (bar.EndedBefore, _items[^1].EndedBar) = (_items[^1].EndedBar, active[^1]);
        active.RemoveAt(active.Count - 1);
        return true;
    }

    private bool Room(int row) => _items.Count < _options.MaxEdges || Fail(Row(row).Span, DiagnosticCode.TooManyStatements, Cap.Edges(_options.MaxEdges, "messages, notes and other steps", host: true));

    private bool Message(int row) {
        ref SequenceMessageData data = ref Data<SequenceMessageData>(row);
        if (!Room(row))
            return false;
        string? number = null;
        if (_number || _showNumbers) {
            number = _next.ToString(CultureInfo.InvariantCulture);
        }
        _next = SequenceNumbering.Advance(_next, _step);
        bool modernWrap = data.Wrap == SequenceTextWrap.Wrap || (data.Wrap == SequenceTextWrap.Default && _wrap == true);
        float wrap = WrapWidth(data.Wrap);
        if (modernWrap)
            wrap = MathF.Min(wrap, MathF.Max(1, ParticipantWidth - (2 * WrapPadding)));
        if (!Text(data.Text, wrap, _fonts.MessageBold, out PixelText? text, out _,
            font: _fonts.Message, lineHeight: SequenceLineHeight)) {
            return false;
        }

        int from = _columnOf[data.From], to = _columnOf[data.To];
        float numberSize = number is { Length: > 5 } ? 12 : number is { Length: > 3 } ? 10 : 12;
        PixelText? numberText = number is not null
            ? new PixelText(number.AsMemory(), _fonts.Message with { Size = _options.Font.Size * (numberSize / 16) }, float.PositiveInfinity, _fonts.MessageBold) : null;
        if (number is { Length: > 5 } && numberText is not null)
            _columns[from].Size = new(MathF.Max(_columns[from].Size.X, numberText.Size.X + (_options.Font.Size * 0.75f)), _columns[from].Size.Y);
        var item = new Item {
            SourceSpan = Row(row).Span,
            Kind = ItemKind.Message,
            Text = text,
            TextSpan = data.Text,
            Wrap = modernWrap,
            Number = number,
            From = from,
            To = to,
            Dotted = data.Line == SequenceLineStyle.Dotted,
            Head = data.Head,
            Both = data.Bidirectional,
            NumberText = numberText,
            Reverse = data.Reverse,
            FromCentral = data.FromCentral,
            ToCentral = data.ToCentral,
        };
        _items.Add(item);
        if (_creating >= 0 && to == _creating && !item.IsSelf) {
            _columns[to].CreatedBy = _items.Count - 1;
        }
        else {
            // A message that creates a participant leaves a `destroy` before it to the next one (Mermaid 13 parser/builder.ts).
            if (_destroying >= 0 && (from == _destroying || to == _destroying))
                item.Destroys = _destroying;
            _destroying = -1;
        }
        _creating = -1;
        item.FromBars = _columns[from].Active.Count;
        if (data.Activation == SequenceActivationChange.Activate && !Activate(to, true, row))
            return false;
        item.ToBars = _columns[to].Active.Count;
        return data.Activation != SequenceActivationChange.Deactivate || Activate(from, false, row);
    }

    private bool Note(int row) {
        ref SequenceNoteData data = ref Data<SequenceNoteData>(row);
        float wrap = WrapWidth(data.Wrap);
        int first = _columnOf[data.First], second = _columnOf[data.Second];
        if (float.IsFinite(wrap) && (data.Placement != SequenceNotePlacement.Over || first == second)) {
            float width = data.Placement == SequenceNotePlacement.Over ? MathF.Max(ParticipantWidth, _columns[first].Size.X) : ParticipantWidth;
            wrap = MathF.Min(wrap, MathF.Max(1, width - (WrapPadding * 2)));
        }
        if (!Room(row))
            return false;
        Item note;
        ReadOnlyMemory<char> raw = _document.SourceMemory.Slice(data.Text.Start, data.Text.Length);
        if (raw.Span.Contains("%%", StringComparison.Ordinal))
            raw = CutText.Cooked(raw.Span).AsMemory();
        bool richNote = !_markdown && raw.Span.Contains('<') && !raw.Span.Trim().StartsWith("\"`");
        if (richNote)
            LabelWarnings.Check(_document, data.Text, raw.Span, false);
        if (richNote && RichLabel.TryReadSequence(raw, out List<PixelTextLine>? runs, out string value)) {
            if (!ValidText(value, data.Text))
                return false;
            note = new RichNote {
                Kind = ItemKind.Note,
                Runs = runs,
                Text = value.Length == 0 ? null : new PixelText(runs, _fonts.Note, wrap, _fonts.NoteBold, NoteLineHeight),
                SourceSpan = Row(row).Span,
                TextSpan = data.Text,
                Wrap = float.IsFinite(WrapWidth(data.Wrap)),
                From = Math.Min(first, second),
                To = Math.Max(first, second),
                Placement = data.Placement
            };
        }
        else {
            if (!Text(data.Text, wrap, _fonts.NoteBold, out PixelText? text, out _, font: _fonts.Note, lineHeight: NoteLineHeight))
                return false;
            note = new Item {
                Kind = ItemKind.Note,
                Text = text,
                SourceSpan = Row(row).Span,
                TextSpan = data.Text,
                Wrap = float.IsFinite(WrapWidth(data.Wrap)),
                From = Math.Min(first, second),
                To = Math.Max(first, second),
                Placement = data.Placement
            };
        }
        _items.Add(note);
        return true;
    }

    private sealed class RichNote : Item {
        internal required List<PixelTextLine> Runs { get; init; }
    }

    private bool Block(int row) {
        ref SequenceBlockData data = ref Data<SequenceBlockData>(row);
        if (_depth >= _options.MaxDepth || !RuntimeHelpers.TryEnsureSufficientExecutionStack())
            return Fail(data.Header, DiagnosticCode.NestingTooDeep, _depth >= _options.MaxDepth ? Cap.Depth(_options.MaxDepth, "Frames", host: true) : default);
        if (!Room(row))
            return false;
        bool rect = data.Block == SequenceBlockKind.Rect;
        PixelText? label = null;
        string labelText = string.Empty;
        float captionWrap = CaptionWrapWidth;
        if (!rect && !Text(data.Label, captionWrap, _fonts.MessageBold, out label, out labelText,
            font: _fonts.Message, lineHeight: SequenceLineHeight, breakLongWords: float.IsFinite(captionWrap))) {
            return false;
        }

        string keyword = Frame.KeywordFor(data.Block);
        var frame = new Frame { SourceSpan = Row(row).Span, Kind = data.Block, Label = label, LabelSpan = data.Label, PartText = label is null ? keyword : string.Concat(keyword, " ", labelText), Depth = _depth, Fill = rect ? RectFill(data.Label) : null };
        if (AstNames.On) {
            AstNames.Tell(frame, rect ? AstNames.Next(this).ToString(CultureInfo.InvariantCulture)
                : data.Block == SequenceBlockKind.Par && _document.Text(Row(row).Span).StartsWith("par_over", StringComparison.OrdinalIgnoreCase) ? "par_over" : frame.Keyword);
        }

        _frames.Add(frame);
        _items.Add(new Item { Kind = ItemKind.Open, Frame = frame });
        _depth++;
        if (!Walk(row) || !Room(row))
            return false;
        _depth--;
        _items.Add(new Item { Kind = ItemKind.Close, Frame = frame });
        return true;
    }

    private bool Branch(int row) {
        ref SequenceBlockData data = ref Data<SequenceBlockData>(row);
        float captionWrap = CaptionWrapWidth;
        if (!Room(row) || !Text(data.Label, captionWrap, _fonts.MessageBold, out PixelText? label, out _,
            font: _fonts.Message, lineHeight: SequenceLineHeight, breakLongWords: float.IsFinite(captionWrap))) {
            return false;
        }

        Frame frame = null!;
        int open = 0;
        for (int i = _items.Count - 1; i >= 0; i--) {
            if (_items[i].Kind == ItemKind.Close) {
                open++;
            }
            else if (_items[i].Kind == ItemKind.Open && open-- == 0) {
                frame = _items[i].Frame!;
                break;
            }
        }
        _items.Add(new Item { Kind = ItemKind.Branch, Frame = frame, Text = label, TextSpan = data.Label });
        return Walk(row);
    }

    private Vector2 NoteSize(Item note) {
        Vector2 text = note.Text?.Size ?? new(0, NoteLineHeight);
        Vector2 size = text + new Vector2((_noteMargin ?? _options.Padding) * 2,
            _noteMargin is { } margin ? margin * 2 : _options.Padding * 2);
        if (note.Placement != SequenceNotePlacement.Over || note.From == note.To) {
            float width = note.Placement == SequenceNotePlacement.Over ? MathF.Max(ParticipantWidth, _columns[note.From].Size.X)
                : _compactSpacing && _participantWidth is null ? MinBox * _options.Font.Size / 16
                // A note beside a participant is as wide as its box (diagram-sequence layout/geometry.ts noteX).
                : note.Wrap ? ParticipantWidth : MathF.Max(ParticipantWidth, _columns[note.From].Size.X);
            size.X = note.Placement == SequenceNotePlacement.Over && note.Wrap && _noteMargin is null && _noteAlign is null ? width : MathF.Max(width, size.X);
        }
        return size;
    }

    private float OutsideNoteReserve() {
        if (_columns.Count == 0)
            return 0;
        int last = _columns.Count - 1;
        float left = 0, right = 0;
        float halfGap = ActorMargin / 2;
        float leftGap = _activationWidth.HasValue ? MathF.Max(halfGap, (BarWidth / 2) + Gap) : halfGap;
        float rightGap = _activationWidth.HasValue ? MathF.Max(halfGap, Reach(last) + Gap) : halfGap;
        foreach (Item note in _items) {
            if (note.Kind != ItemKind.Note)
                continue;
            if (note.Placement == SequenceNotePlacement.LeftOf && note.From == 0)
                left = MathF.Max(left, NoteSize(note).X + leftGap - (_columns[0].Size.X / 2));
            else if (note.Placement == SequenceNotePlacement.RightOf && note.From == last)
                right = MathF.Max(right, NoteSize(note).X + rightGap - (_columns[last].Size.X / 2));
        }
        return left + right;
    }

    /// <summary>The farthest activation bars reach from a lifeline.</summary>
    private float Reach(int column) {
        int deepest = -1;
        foreach (Bar bar in _bars)
            deepest = bar.Column == column ? Math.Max(deepest, bar.Depth) : deepest;
        return deepest < 0 ? 0 : (BarWidth / 2) + (deepest * BarStep);
    }

    /// <summary>Places the lifelines: each as far left as the boxes, texts and notes before it allow.</summary>
    private void PlaceColumns() {
        // After[a] lists (b, distance): column b is at least that far right of column a.
        var after = new List<(int Right, float Distance)>[_columns.Count];
        for (int i = 0; i < after.Length; i++) {
            after[i] = [];
            if (i + 1 < _columns.Count) {
                float groups = BoxGap(i);
                float spacing = _actorMargin ?? ActorMargin;
                float distance = ((_columns[i].Size.X + _columns[i + 1].Size.X) / 2) + spacing + groups;
                if (_columns[i].Group != _columns[i + 1].Group)
                    distance = MathF.Max(distance, GroupReach(i) + GroupReach(i + 1) + Gap);
                after[i].Add((i + 1, distance + CreatedRoom(i + 1)));
            }
        }
        // Boxes that hold no participant are not drawn and take no room.
        if (!_columns.Exists(static column => column.Group >= 0))
            _groups.Clear();
        if (_groups.Count > 0) {
            for (int group = 0; group < _groups.Count; group++) {
                if (_groups[group].Text is not { } title)
                    continue;
                int first = -1, last = -1;
                float minimum = 0;
                for (int column = 0; column < _columns.Count; column++) {
                    if (_columns[column].Group != group)
                        continue;
                    if (first < 0)
                        first = column;
                    else
                        minimum += after[last][0].Distance;
                    last = column;
                }
                if (last > first) {
                    float required = title.Size.X + 16 - (GroupPadding * 2) - ((_columns[first].Size.X + _columns[last].Size.X) / 2);
                    if (required > minimum)
                        after[first].Add((last, required));
                }
            }
        }
        // Mermaid 13 adds a box's margins to the gap its members' messages and notes widen (diagram-sequence
        // layout/columns.ts placeColumns); a host too narrow for the full spacing keeps that room for itself.
        void Add(int left, int right, float distance) {
            after[left].Add((right, distance + (right == left + 1 && !_compactSpacing ? BoxGap(left) + CreatedRoom(right) : 0)));
        }
        // Half a created participant's box more stands before it (layout/columns.ts placeColumns).
        float CreatedRoom(int column) {
            return !_compactSpacing && _columns[column].CreatedBy >= 0 ? _columns[column].Size.X / 2 : 0;
        }

        foreach (Item item in _items) {
            float text = item.Text?.Size.X ?? 0;
            if (item.Kind == ItemKind.Message && !item.IsSelf) {
                int left = Math.Min(item.From, item.To), right = Math.Max(item.From, item.To);
                if (right - left > 1)
                    continue;
                // An arrow to a participant created or destroyed here ends at its box, not at its lifeline: Mermaid 13 counts no room for
                // the box of a destroyed one, which a long label then covers, so that room is kept here.
                bool created = _columns[item.To].CreatedBy >= 0 && ReferenceEquals(_items[_columns[item.To].CreatedBy], item);
                float box = created && _compactSpacing ? _columns[item.To].Size.X / 2 : !created && _mirrorActors && item.Destroys >= 0 ? _columns[item.Destroys].Size.X / 2 : 0;
                Add(left, right, text + (WrapPadding * 2) + MathF.Max(_compactSpacing ? 0 : ActorMargin, box));
            }
            else if (item.Kind == ItemKind.Message && item.From + 1 < _columns.Count) {
                // Mermaid 13 widens the gap after a self message's column by half its padded label, which is centred on the
                // lifeline (diagram-sequence layout/columns.ts selfRoom); the loop keeps its own room.
                Add(item.From, item.From + 1, MathF.Max((text / 2) + WrapPadding + (_compactSpacing ? 0 : ActorMargin), Reach(item.From) + SelfWidth + Gap + (BarWidth / 2)));
            }
            else if (item.Kind == ItemKind.Note) {
                // Mermaid 13 widens the gap a note stands in by its text, wrapPadding and actorMargin (diagram-sequence
                // layout/columns.ts noteGaps); a wide noteMargin or activation keeps the box clear of the next lifeline.
                float width = NoteSize(item).X, padded = text + (WrapPadding * 2), margin = _compactSpacing ? 0 : ActorMargin;
                switch (item.Placement) {
                    case SequenceNotePlacement.RightOf when item.From + 1 < _columns.Count:
                        Add(item.From, item.From + 1, MathF.Max(padded + margin, Reach(item.From) + width + (Gap * 2) + (BarWidth / 2)));
                        break;
                    case SequenceNotePlacement.LeftOf when item.From > 0:
                        Add(item.From - 1, item.From, MathF.Max(padded + margin, Reach(item.From - 1) + width + (Gap * 2) + (BarWidth / 2)));
                        break;
                    case SequenceNotePlacement.Over when item.From == item.To:
                        if (item.From + 1 < _columns.Count)
                            Add(item.From, item.From + 1, MathF.Max((padded / 2) + margin, (width / 2) + Gap + (BarWidth / 2)));
                        if (item.From > 0)
                            Add(item.From - 1, item.From, MathF.Max((padded / 2) + margin, (width / 2) + Gap + Reach(item.From - 1)));
                        break;
                    case SequenceNotePlacement.Over:
                        Add(item.To - 1, item.To, (padded / 2) + ActorMargin);
                        if (item.To + 1 < _columns.Count && item.To - 1 != item.From)
                            Add(item.From, item.From + 1, (padded / 2) + ActorMargin);
                        break;
                }
            }
        }
        for (int i = 0; i < _columns.Count; i++) {
            foreach ((int right, float distance) in after[i])
                _columns[right].X = MathF.Max(_columns[right].X, _columns[i].X + distance);
        }
        {
            foreach (Item message in _items) {
                if (message.Kind != ItemKind.Message || !message.Wrap || message.Text is null)
                    continue;
                float span = 0;
                if (!message.IsSelf) {
                    (float start, float stop) = LineSpan(message);
                    span = MathF.Abs(stop - start);
                }
                // Mermaid 13 (diagram-sequence layout/geometry.ts messageWrap, #1239): a label between neighbouring
                // columns wraps inside its span, wrapPadding clear of each lifeline; any other keeps v12's wider rule.
                // A host's own WrapWidth still caps either.
                bool neighbours = !message.IsSelf && Math.Abs(message.From - message.To) == 1;
                float width = neighbours ? MathF.Max(1, span - (WrapPadding * 2)) : MathF.Max(ParticipantWidth, span + (WrapPadding * 2));
                if (_options.HasWrapWidth)
                    width = MathF.Min(_options.WrapWidth, width);
                if (message.Text.Lines.Count == 1 && message.Text.Size.X <= width)
                    continue;
                message.Text = Rewrapped(message, _fonts.Message, width, _fonts.MessageBold, SequenceLineHeight);
            }
            foreach (Item note in _items) {
                if (note.Kind != ItemKind.Note || note.Placement != SequenceNotePlacement.Over || note.From == note.To || !note.Wrap || note.Text is null)
                    continue;
                float width = MathF.Max(1, _columns[note.To].X - _columns[note.From].X + ActorMargin - (WrapPadding * 2));
                if (note.Text.Lines.Count == 1 && note.Text.Size.X <= width)
                    continue;
                note.Text = Rewrapped(note, _fonts.Note, width, _fonts.NoteBold, NoteLineHeight);
            }
            RewrapCaptions();
        }
    }

    /// <summary>
    /// Mermaid 13 wraps a fragment's captions, brackets and all, to its reach: the widest message inside it, less
    /// labelBoxWidth for each message met, and wrapPadding clear of each side, never below labelBoxWidth (diagram-sequence
    /// layout/geometry.ts message, layout/rows.ts titleOf). A host's WrapWidth, or a host too narrow for the full spacing, still caps it.
    /// </summary>
    private void RewrapCaptions() {
        if (_frames.Count == 0)
            return;
        float labelBox = _labelWidth ?? (50 * _options.Font.Size / 16);
        var reach = new Dictionary<Frame, (float From, float To, float Width)>();
        var open = new List<Frame>();
        foreach (Item item in _items) {
            switch (item.Kind) {
                case ItemKind.Open when !item.Frame!.IsRect:
                    open.Add(item.Frame);
                    reach[item.Frame] = (float.PositiveInfinity, float.NegativeInfinity, 0);
                    break;
                case ItemKind.Close when !item.Frame!.IsRect:
                    open.Remove(item.Frame);
                    break;
                case ItemKind.Message when open.Count > 0: {
                    (float from, float to) = item.IsSelf ? default : LineSpan(item);
                    float own = item.Wrap || item.Text is null ? 0 : item.Text.Size.X + (WrapPadding * 2);
                    float width = MathF.Max(own, MathF.Max(MathF.Abs(to - from) + (WrapPadding * 2), ParticipantWidth));
                    foreach (Frame frame in open) {
                        (float left, float right, float span) = reach[frame];
                        if (item.IsSelf) {
                            // A column's x in Mermaid 13 is its left edge.
                            Column column = _columns[item.From];
                            float edge = column.X - (column.Size.X / 2);
                            left = MathF.Min(left, MathF.Min(edge - (width / 2), edge - (column.Size.X / 2)));
                            right = MathF.Max(right, MathF.Max(edge + (width / 2), edge + (column.Size.X / 2)));
                            span = MathF.Max(span, right - left) - labelBox;
                        }
                        else {
                            // Mermaid 13 takes a line to the left by its ends as they are, start and stop.
                            (left, right) = (MathF.Min(left, from), MathF.Max(right, to));
                            span = MathF.Max(span, width) - labelBox;
                        }
                        reach[frame] = (left, right, span);
                    }
                    break;
                }
                case ItemKind.Note when open.Count > 0: {
                    (float from, float to) = NoteSpan(item);
                    foreach (Frame frame in open) {
                        (float left, float right, float span) = reach[frame];
                        (left, right) = (MathF.Min(left, from), MathF.Max(right, to));
                        reach[frame] = (left, right, MathF.Max(span, right - left) - labelBox);
                    }
                    break;
                }
            }
        }
        float brackets = FrameFont.Measure("[]", _fonts.MessageBold);
        float Width(Frame frame) {
            float width = MathF.Max(reach.GetValueOrDefault(frame).Width - (WrapPadding * 2), labelBox);
            // A host too narrow for the full spacing keeps the 120 px captions it narrows them to.
            if (_compactSpacing)
                width = MathF.Min(width, CaptionWrapWidth);
            return MathF.Max(1, _options.HasWrapWidth ? MathF.Min(_options.WrapWidth, width) : width);
        }
        PixelText? Caption(SourceSpan span, PixelText? text, float width) {
            if (text is null || (text.Lines.Count == 1 && text.Size.X + brackets <= width))
                return text;
            // The first line has one bracket and the last the other: lines of the whole width, unless either of these two has no room for its own.
            if (!Text(span, width, _fonts.MessageBold, out PixelText? wrapped, out _, font: _fonts.Message, lineHeight: SequenceLineHeight, breakLongWords: true)
                || (wrapped is { Lines: { Count: > 0 } lines } && (lines.Count == 1 || MathF.Max(lines[0].Width, lines[^1].Width) + (brackets / 2) > width)
                    && !Text(span, MathF.Max(1, width - (lines.Count == 1 ? brackets : brackets / 2)), _fonts.MessageBold, out wrapped, out _, font: _fonts.Message, lineHeight: SequenceLineHeight, breakLongWords: true))) {
                return text;
            }

            return wrapped;
        }
        foreach (Frame frame in _frames) {
            if (!frame.IsRect)
                frame.Label = Caption(frame.LabelSpan, Rewidened(frame.LabelSpan, frame.Label), Width(frame));
        }
        foreach (Item item in _items) {
            if (item.Kind == ItemKind.Branch && !item.Frame!.IsRect)
                item.Text = Caption(item.TextSpan, Rewidened(item.TextSpan, item.Text), Width(item.Frame));
        }
    }

    /// <summary>A caption on one line again, so a wider reach can take back a break the first measure made.</summary>
    private PixelText? Rewidened(SourceSpan span, PixelText? text) =>
        text is null || text.Lines.Count == 1
            || !Text(span, float.PositiveInfinity, _fonts.MessageBold, out PixelText? line, out _, font: _fonts.Message, lineHeight: SequenceLineHeight)
            ? text : line;

    /// <summary>Where a note stands from left to right.</summary>
    private (float Left, float Right) NoteSpan(Item item) {
        float width = NoteSize(item).X, from = _columns[item.From].X, to = _columns[item.To].X;
        if (item.Placement == SequenceNotePlacement.Over && item.From != item.To) {
            float over = to - from + ActorMargin, start = from - (ActorMargin / 2);
            return (start, start + (_noteMargin.HasValue || _noteAlign is not null ? MathF.Max(width, over) : over));
        }
        float left = item.Placement switch {
            SequenceNotePlacement.RightOf => from + (_activationWidth.HasValue ? MathF.Max(ActorMargin / 2, Reach(item.From) + Gap) : ActorMargin / 2),
            SequenceNotePlacement.LeftOf => from - (_activationWidth.HasValue ? MathF.Max(ActorMargin / 2, (BarWidth / 2) + Gap) : ActorMargin / 2) - width,
            _ => ((from + to) / 2) - (width / 2),
        };
        return (left, left + width);
    }

    /// <summary>Runs down the items and gives everything its vertical place. Returns the footer's top.</summary>
    private float PlaceItems(float top) {
        _selfReach = float.NegativeInfinity;
        // Mermaid 13 gives every participant the tallest one's height, and starts the rows below the first row's labels, which
        // hang below a classic symbol (layout/columns.ts measureColumns, layout/layout.ts).
        float headers = 0;
        foreach (Column column in _columns)
            headers = MathF.Max(headers, column.Size.Y);
        float rows = headers;
        foreach (Column column in _columns) {
            column.Size = new(column.Size.X, headers);
            column.HeadY = top + (column.Size.Y / 2);
            if (column.CreatedBy < 0)
                rows = MathF.Max(rows, LabelY(column, false) + (column.Text.Size.Y / 2));
        }
        float y = top + rows;
        var open = new List<Frame>();
        for (int i = 0; i < _items.Count; i++) {
            Item item = _items[i];
            switch (item.Kind) {
                case ItemKind.Message:
                    y = PlaceMessage(i, item, y);
                    if (item.IsSelf) {
                        // Mermaid 13 holds a self message's loop selfLoopAdvance and selfLoopReserve (30 each) below its line, in
                        // the drawing and, a boxMargin further for each level, in every open frame (layout/rows.ts boundMessage,
                        // layout/bounds.ts insert).
                        float reach = item.Y + 60;
                        _selfReach = MathF.Max(_selfReach, reach);
                        for (int k = 0; k < open.Count; k++)
                            open[k].Reach = MathF.Max(open[k].Reach, reach + ((open.Count - k) * FrameGap));
                    }
                    break;
                case ItemKind.Note: {
                    (float left, float right) = NoteSpan(item);
                    item.Min = new(left, y + FrameGap);
                    item.Max = new(right, item.Min.Y + NoteSize(item).Y);
                    y = item.Max.Y;
                    break;
                }
                case ItemKind.Open: {
                    Frame frame = item.Frame!;
                    frame.Top = y + FrameGap;
                    frame.Reach = float.NegativeInfinity;
                    frame.TagWidth = frame.IsRect ? 0 : FrameFont.Measure(frame.Keyword, _fonts.MessageBold) + MathF.Max(6, (_boxTextMargin ?? 5) * 2);
                    if (!frame.IsRect && ExplicitFrameMetrics)
                        frame.TagWidth = MathF.Max(frame.TagWidth, _options.Font.Measure(frame.Keyword, _fonts.MessageBold) + 6);
                    if (!frame.IsRect)
                        frame.TagWidth = MathF.Max(_labelWidth ?? (50 * _options.Font.Size / 16), frame.TagWidth);
                    // Mermaid 13: max(labelBoxHeight, the keyword) + labelBoxExtraHeight, 15 in the redux family and 0 in the classic
                    // one (layout/rows.ts, theme/table.ts).
                    frame.TagHeight = MathF.Max(_labelHeight ?? (20 * _options.Font.Size / 16), MathF.Max(7, FrameLineHeight))
                        + (_options.Theme?.SequenceLabelBoxExtraHeight ?? Tokens.Sequence.LabelBoxExtraHeight);
                    // The rows below start past boxMargin, boxTextMargin and the title's room, max(title, labelBoxHeight); a
                    // frame without a title takes none (layout/rows.ts fragment titleRoom).
                    if (!frame.IsRect) {
                        y = frame.Top + FrameGap + (_boxTextMargin ?? 5)
                            + (frame.Label is null ? 0 : MathF.Max(_labelHeight ?? (20 * _options.Font.Size / 16), frame.Label.Size.Y));
                    }
                    else {
                        y = frame.Top + FrameGap; // layout/rows.ts rect.
                    }

                    open.Add(frame);
                    break;
                }
                case ItemKind.Branch:
                    item.Y = y + FrameGap + (_boxTextMargin ?? 5);
                    y = item.Y + FrameGap
                        + (item.Text is null ? 0 : MathF.Max(_labelHeight ?? 20, item.Text.Size.Y));
                    if (item.Text is not null)
                        item.Frame!.Reach = MathF.Max(item.Frame.Reach, item.Y + FrameGap + (_boxTextMargin ?? 5) + item.Text.Size.Y);
                    break;
                default: {
                    Frame frame = item.Frame!;
                    // It reaches boxMargin past the last row it holds, and is as tall as its tab and captions (layout/rows.ts closeFrame).
                    frame.Bottom = MathF.Max(MathF.Max(y, frame.Reach), frame.IsRect ? 0 : frame.Top + frame.TagHeight);
                    if (frame.Label is { } caption)
                        frame.Bottom = MathF.Max(frame.Bottom, frame.Top + FrameGap + (_boxTextMargin ?? 5) + caption.Size.Y);
                    y = frame.Bottom;
                    open.Remove(frame);
                    if (open.Count > 0)
                        open[^1].Reach = MathF.Max(open[^1].Reach, y + FrameGap);
                    // A frame that holds nothing spans the participants (columnSpan), with no margin of its own.
                    if (frame.Left > frame.Right) {
                        (frame.Left, frame.Right) = _columns.Count == 0 ? (0, 0)
                            : (_columns[0].X - (_columns[0].Size.X / 2) + FramePad, _columns[^1].X + (_columns[^1].Size.X / 2) - FramePad);
                    }
                    // Room for its header, then for a frame around it.
                    frame.Left -= FramePad;
                    float brackets = _fonts.SourceMessage ? FrameFont.Measure("[]", _fonts.MessageBold) : 12;
                    frame.Right = MathF.Max(frame.Right + FramePad, frame.Left + frame.TagWidth + (frame.Label is null ? 0 : frame.Label.Size.X + brackets));
                    Include(open, frame.Left, frame.Right);
                    break;
                }
            }
            if (item.Kind is ItemKind.Message or ItemKind.Note) {
                if (open.Count > 0)
                    open[^1].Reach = MathF.Max(open[^1].Reach, (item.Kind == ItemKind.Message ? item.Y : y) + FrameGap);
                if (item.Kind == ItemKind.Note) {
                    Include(open, item.Min.X, item.Max.X);
                }
                else {
                    // Up to the lifelines it runs between, 1 px each side, or the bars open on them (layout/geometry.ts barBounds).
                    (int left, int leftBars, int right, int rightBars) = _columns[item.From].X <= _columns[item.To].X
                        ? (item.From, item.FromBars, item.To, item.ToBars) : (item.To, item.ToBars, item.From, item.FromBars);
                    Include(open, MathF.Min(item.Text is null ? float.PositiveInfinity : item.Min.X, _columns[left].X - (leftBars > 0 ? BarWidth / 2 : 1)),
                        MathF.Max(item.Text is null ? float.NegativeInfinity : item.Max.X, _columns[right].X + MathF.Max(BarEdge(rightBars), 1)));
                }
                if (item.Kind == ItemKind.Message && item.IsSelf) {
                    // Mermaid 13 bounds a self message half the participant width, or half its label, either side of where
                    // it starts, and out to its 60 px loop (layout/rows.ts boundMessage, selfLoop): a frame holds all that.
                    float start = _columns[item.From].X + SelfStart(item);
                    float half = MathF.Max((item.Text?.Size.X ?? 0) / 2, ParticipantWidth / 2);
                    Include(open, start - half, start + MathF.Max(half, 60));
                }
                int boxed = item.Kind != ItemKind.Message ? -1 : _columns[item.To].CreatedBy == i ? item.To : _mirrorActors && !item.IsSelf ? item.Destroys : -1;
                if (boxed >= 0) {
                    // The box or figure drawn on the message, up to where the arrow would meet it, and noteMargin below it (layout/rows.ts
                    // lifecycle); a figure's name too, where it is wider.
                    float half = MathF.Max(HalfSymbol(_columns[boxed]), _columns[boxed].Text.Size.X / 2) - 1 - (boxed == item.To ? ThemeEndGap : 0), reach = item.Y + (_columns[boxed].Size.Y / 2) + (_noteMargin ?? 10);
                    Include(open, _columns[boxed].X - half, _columns[boxed].X + half);
                    _selfReach = MathF.Max(_selfReach, reach + (open.Count * FrameGap));
                    for (int k = 0; k < open.Count; k++)
                        open[k].Reach = MathF.Max(open[k].Reach, reach + ((open.Count - k) * FrameGap));
                }
            }
            item.After = y;
            // The frames around the end of a bar hold it (layout/rows.ts deactivate); one too short to see hangs below that end.
            for (int ended = item.EndedBar; ended >= 0; ended = _bars[ended].EndedBefore) {
                PlaceBar(_bars[ended], float.NaN);
                float bar = BarMin(_bars[ended]).X;
                Include(open, bar, bar + BarWidth);
                float reach = _bars[ended].Bottom;
                _selfReach = MathF.Max(_selfReach, reach + (open.Count * FrameGap));
                for (int k = 0; k < open.Count; k++)
                    open[k].Reach = MathF.Max(open[k].Reach, reach + ((open.Count - k) * FrameGap));
            }
            if (item.Kind == ItemKind.Branch && item.Text is { } label && float.IsFinite(item.Frame!.Left))
                item.Frame.Right = MathF.Max(item.Frame.Right, item.Frame.Left + label.Size.X + (FrameTextGap * 2));
        }
        return y + (FrameGap * 2);

        static void Include(List<Frame> open, float left, float right) {
            if (open.Count > 0)
                (open[^1].Left, open[^1].Right) = (MathF.Min(open[^1].Left, left), MathF.Max(open[^1].Right, right));
        }
    }

    private float PlaceMessage(int index, Item item, float y) {
        Vector2 text = item.Text?.Size ?? Vector2.Zero;
        Column from = _columns[item.From], to = _columns[item.To];
        float textToLine = text.Y > 0 ? SequenceLineHeight : 0;
        item.Min = new(0, y + FrameGap);
        if (item.IsSelf) {
            // Mermaid 13 centres a self message's label on where its loop starts: the label's span is that one point
            // (diagram-sequence layout/rows.ts messageLabel, alignX).
            float start = from.X + SelfStart(item), left = start - (text.X / 2);
            // Mermaid 13 leaves boxMargin out above a square self message, and advances past either loop by the same room: the
            // square one drops 25 rather than 20 below its line, into that room, selfLoopAdvance 30 (layout/rows.ts boundMessage).
            item.Min = new(left, y + (SquareSelf ? 0 : FrameGap));
            item.Y = item.Min.Y + text.Y + textToLine;
            item.Max = new(MathF.Max(left + text.X, start + SelfWidth), item.Min.Y + text.Y);
            if (SquareSelf)
                item.Max = new(MathF.Max(item.Max.X, start + MathF.Max(ParticipantWidth / 2, text.X / 2)), item.Max.Y);
            y = item.Y + 30;
        }
        else {
            (float start, float stop) = LineSpan(item);
            float center = (start + stop) / 2;
            // A box drawn on the message, of a participant created or destroyed by it, has half its height above the line, and
            // the label stands in what is left of the line (layout/rows.ts boundMessage reserve, lifecycle).
            int boxed = to.CreatedBy == index ? item.To : _mirrorActors ? item.Destroys : -1;
            item.Y = item.Min.Y + text.Y + textToLine;
            if (boxed >= 0) {
                center += (HalfSymbol(_columns[boxed]) + (boxed == item.To ? 3 : 0)) / 2 * MathF.Sign(from.X + to.X - (2 * _columns[boxed].X));
                item.Y = MathF.Max(item.Y, y + (_columns[boxed].Size.Y / 2));
                item.Min = new(0, item.Y - text.Y - textToLine);
            }
            float left = center - (text.X / 2);
            item.Min = new(_compactSpacing && _messageAlign is null ? BetweenLifelines(index, item, left, text.X) : left, item.Min.Y);
            item.Max = item.Min + text;
            y = item.Y;
            if (to.CreatedBy == index) {
                to.HeadY = item.Y;
                y = MathF.Max(y, Below(to));
            }
        }
        if (item.Destroys >= 0) {
            Column destroyed = _columns[item.Destroys];
            if (_mirrorActors && !item.IsSelf) {
                // Mermaid draws the participant's bottom box on the destroying message, which ends at the box.
                destroyed.FootY = item.Y;
                destroyed.Bottom = item.Y - (destroyed.Size.Y / 2);
                y = MathF.Max(y, item.Y + (destroyed.Size.Y / 2));
            }
            else {
                destroyed.Bottom = item.IsSelf ? item.Y + SelfHeight : item.Y;
                y = item.IsSelf ? y + Gap : MathF.Max(y, item.Y + (destroyed.Size.Y / 2));
            }
        }
        if (_messageAlign is { } align && item.Text is not null) {
            (Vector2 start, Vector2 end) = Ends(item);
            float left = MathF.Min(start.X, end.X), right = MathF.Max(start.X, end.X);
            float x = align switch {
                "left" => left + WrapPadding,
                "right" => right - WrapPadding - text.X,
                _ => (left + right - text.X) / 2,
            };
            item.Min = new(x, item.Min.Y);
            item.Max = new(item.IsSelf ? MathF.Max(x + text.X, MathF.Max(start.X, end.X) + SelfWidth) : x + text.X, item.Max.Y);
        }
        if (item.Text is not null) {
            float top = MessageLabelTop(text.Y, item.IsSelf, item.Y);
            if (item.Number is not null)
                top = ClearOfNumber(item.Min.X, text, top, from.X, item.Y);
            item.Min = new(item.Min.X, top);
            item.Max = new(item.Max.X, top + text.Y);
        }
        return y;
    }

    /// <summary>
    /// Where a message label starts in a host too narrow for the full spacing, whose columns stand closer than Mermaid 13's: as near as
    /// it can to its place at <paramref name="left"/> with no lifeline the message passes through it, or there if no gap has the room.
    /// </summary>
    private float BetweenLifelines(int index, Item item, float left, float width) {
        const float clear = 3;
        int last = Math.Max(item.From, item.To);
        float best = left, moved = float.PositiveInfinity, gap = float.NaN;
        for (int i = Math.Min(item.From, item.To); i <= last; i++) {
            Column column = _columns[i];
            // A lifeline runs from its participant's box, once created, to the bottom the message that destroys it sets.
            if (i != item.From && i != item.To && (column.CreatedBy > index || !float.IsNaN(column.Bottom)))
                continue;
            if (!float.IsNaN(gap) && column.X - clear - width is float most && most >= gap) {
                float at = Math.Clamp(left, gap, most);
                if (MathF.Abs(at - left) < moved)
                    (best, moved) = (at, MathF.Abs(at - left));
            }
            gap = column.X + clear;
        }
        return best;
    }

    /// <summary>
    /// The top of a message label (Mermaid 13, diagram-sequence layout/rows.ts messageLabelY): its last baseline sits the message
    /// font's em plus boxMargin, less the 10 px lead and half the wrap padding, above the line (9 px at the defaults), and the
    /// label never reaches below its line. A square self message keeps no boxMargin between its text and its line.
    /// </summary>
    private float MessageLabelTop(float height, bool self, float lineY) {
        LabelFont font = _fonts.Message;
        float gap = self && SquareSelf ? 0 : FrameGap;
        float rise = font.Size + gap - 10 - (WrapPadding / 2);
        float lastBaseline = height - SequenceLineHeight + font.Ascent;
        return MathF.Min(lineY - rise - lastBaseline, lineY - height);
    }

    /// <summary>
    /// A label over its message's sequence number moves up to 2 px clear of the number's 12 px circle on the line (Mermaid 13,
    /// layout/rows.ts clearOfNumber): a self message's, centred on its lifeline, or one a narrow span brings to the numbered end.
    /// </summary>
    private static float ClearOfNumber(float left, Vector2 label, float top, float centerX, float lineY) {
        const float reach = 12 + 2;
        float dx = MathF.Max(MathF.Max(left - centerX, centerX - (left + label.X)), 0);
        return dx >= reach ? top : MathF.Min(top, lineY - MathF.Sqrt((reach * reach) - (dx * dx)) - label.Y);
    }

    /// <summary>How far right of the lifeline the outermost of some open bars reaches.</summary>
    private float BarEdge(int bars) => bars == 0 ? 0 : (BarWidth / 2) + ((bars - 1) * BarStep);

    /// <summary>Where a self message leaves its lifeline: the outermost bar's edge, or the lifeline's 1 px half width (lifelineHalf).</summary>
    private float SelfEdge(int bars) => bars == 0 ? 1 : BarEdge(bars);

    /// <summary>Where the room and the label of a self message start: 4 px further where a circle stands on the lifeline (centralOffset).</summary>
    private float SelfStart(Item item) => SelfEdge(item.FromBars) + SelfGap(item) + (item.FromCentral ? 4 : 0);

    // A loop with a head at each end starts and ends messageEndGap off the lifeline (layout/geometry.ts messageX).
    private float SelfGap(Item item) => item.Both ? _options.Theme?.SequenceMessageEndGap ?? ThemeEndGap : 0;

    /// <summary>What the stages of <see cref="Draw"/> hand on: the vertical placement and the frame.</summary>
    private struct DrawState {
        internal float VisibleFont, TitleHeight, GroupTopOffset, MarginY, Footer, FootHeight, Bottom, Width, Height;
    }

    private Vector2 Draw(PixelSceneBuilder scene) {
        var state = new DrawState {
            VisibleFont = FitSpacing()
        };
        PlaceVertically(ref state);
        PlaceAcross(ref state);
        MeasureHeight(ref state);
        // About what is recorded: a message is its line, head and text, a participant its boxes, texts and lifeline.
        scene.Reserve((4 * _items.Count) + (8 * _columns.Count), 8 * _items.Count, _items.Count + (2 * _columns.Count));
        scene.ReserveParts(_items.Count + _columns.Count);
        scene.ReserveAreas(2 * (_items.Count + _columns.Count));
        DrawShapes(scene, in state);
        DrawTexts(scene, in state);
        return new(state.Width, state.Height);
    }

    /// <summary>The smallest font drawn; whether the host is too narrow for the full spacing, and the headers and notes narrowed if so.</summary>
    private float FitSpacing() {
        float visibleFont = _fonts.Actor.Size;
        foreach (Item item in _items) {
            if (item.Text is { } text)
                visibleFont = MathF.Min(visibleFont, text.MinimumFontSize);
        }

        foreach (Frame frame in _frames) {
            if (!frame.IsRect)
                visibleFont = MathF.Min(visibleFont, FrameFont.Size);
        }
        // Participants are Mermaid 13's size in every theme, so a narrow host narrows them in every theme too.
        if (_options.Width is float available
            && _actorMargin is null && _diagramMarginX is null && _options.NodeSpacing == 50 && !_options.HasMargin) {
            float intrinsicWidth = (2 * MathF.Max(_options.Margin, 50 * _options.Font.Size / 16)) + (Math.Max(0, _columns.Count - 1) * ActorMargin);
            foreach (Column column in _columns)
                intrinsicWidth += column.Size.X;
            intrinsicWidth += OutsideNoteReserve();
            _compactSpacing = available * visibleFont < intrinsicWidth * 8;
        }
        if (_compactSpacing && _participantWidth is null) {
            foreach (Column column in _columns) {
                float headerWidth = column.Kind switch {
                    // A figure keeps its symbol's width (the boundary's bar reaches 2.5 radii left), a box kind a small box.
                    SequenceParticipantKind.Actor or SequenceParticipantKind.Control or SequenceParticipantKind.Entity => MathF.Max(60 * _options.Font.Size / 16, column.Text.Size.X),
                    SequenceParticipantKind.Boundary => MathF.Max(110 * _options.Font.Size / 16, column.Text.Size.X),
                    // The name stands in the middle, clear of the open end on the right.
                    SequenceParticipantKind.Queue => MathF.Max(MinBox * _options.Font.Size / 16, column.Text.Size.X + MathF.Max(WrapPadding * 2, (4 * QueueCap(column.Size.Y)) + 6)),
                    _ => MathF.Max(MinBox * _options.Font.Size / 16, column.Text.Size.X + (WrapPadding * 2)),
                };
                column.Size = new(MathF.Min(column.Size.X, headerWidth), column.Size.Y);
            }
            float noteWidth = MathF.Max(1, (MinBox * _options.Font.Size / 16) - (WrapPadding * 2));
            foreach (Item note in _items) {
                if (note.Kind != ItemKind.Note || note.Placement == SequenceNotePlacement.Over || !note.Wrap || note.Text is null || note.Text.Size.X <= noteWidth)
                    continue;
                note.Text = Rewrapped(note, _fonts.Note, noteWidth, _fonts.NoteBold, NoteLineHeight);
            }
        }
        return visibleFont;
    }

    /// <summary>Half the width of the ends of a queue's cylinder on its side.</summary>
    private static float QueueCap(float height) => height / 2 / (2.5f + (height / 50));

    /// <summary>The columns, the items down from the title and group headers, and the bars.</summary>
    private float TitleRoom(float title, float margin) {
        float band = 40 * _options.Font.Size / 16;
        return MathF.Max(MathF.Max(band, (title + band) / 2), title - margin);
    }

    private void PlaceVertically(ref DrawState state) {
        PlaceColumns();
        // Mermaid 13 centres the title in a 40 px band above the drawing's top margin (diagram-sequence layout/layout.ts titleOf,
        // titleBand); a taller title reaches out of the band on both sides, as far as the margin below it goes.
        state.MarginY = _diagramMarginY ?? _options.Margin;
        state.TitleHeight = _title is null ? 0 : TitleRoom(_title.Size.Y, state.MarginY);
        // Mermaid 13 (diagram-sequence layout/layout.ts): with boxes the participants start boxMargin.y and the tallest box
        // label down, a box's top stands boxMargin.y/2 above where they would start without boxes, and the drawing grows up
        // to hold a box that reaches past its top margin.
        // The top margin is diagramMarginY: the host margin and 2 unless authored.
        float top = _diagramMarginY is null ? 2 * _options.Font.Size / 16 : 0, groupHeight = 0;
        state.GroupTopOffset = top;
        if (_groups.Count > 0) {
            float lift = MathF.Max(0, (BoxMarginY / 2) - (state.MarginY + top));
            groupHeight = lift + BoxMarginY;
            foreach (Group group in _groups)
                groupHeight = MathF.Max(groupHeight, lift + BoxMarginY + (group.Text?.Size.Y ?? 0));
            state.GroupTopOffset = top + lift - (BoxMarginY / 2);
        }
        state.Footer = PlaceItems(state.MarginY + top + state.TitleHeight + groupHeight);
        float footHeight = 0;
        foreach (Column column in _columns) {
            if (_mirrorActors && float.IsNaN(column.Bottom))
                footHeight = MathF.Max(footHeight, column.Size.Y);
        }
        state.FootHeight = footHeight;
        PlaceBars(state.Footer);
    }

    /// <summary>The drawing's width, with everything moved right of its side margin.</summary>
    private void PlaceAcross(ref DrawState state) {
        float sideMargin = _diagramMarginX ?? (!_compactSpacing ? MathF.Max(_options.Margin, 50 * _options.Font.Size / 16) : _options.Margin);
        float low = _columns.Count == 0 ? 0 : float.PositiveInfinity;
        float high = _columns.Count == 0 ? 0 : float.NegativeInfinity;
        const float columnGroupPadding = 5;
        foreach (Column column in _columns) {
            float padding = column.Group >= 0 ? columnGroupPadding : 0;
            Span(column.X - (column.Size.X / 2) - padding, column.X + (column.Size.X / 2) + padding);
        }
        foreach (Item item in _items) {
            if (item.Kind is ItemKind.Message or ItemKind.Note)
                Span(item.Min.X, item.Max.X);
            if (item.Kind == ItemKind.Message && item.IsSelf) {
                // Mermaid 13 bounds a self message half the participant width, or half its label, either side of where it
                // starts (layout/rows.ts boundMessage): an activation bar moves that start, and the drawing widens with it.
                float start = _columns[item.From].X + SelfStart(item);
                float half = MathF.Max((item.Text?.Size.X ?? 0) / 2, ParticipantWidth / 2);
                Span(start - half, start + half);
            }
        }
        foreach (Frame frame in _frames)
            Span(frame.Left, frame.Right);
        if (_activationWidth.HasValue) {
            foreach (Bar bar in _bars)
                Span(BarMin(bar).X, BarMin(bar).X + BarWidth);
        }

        for (int g = 0; g < _groups.Count; g++) {
            (float left, float right) = GroupSpan(g);
            if (left <= right) {
                // Mermaid 13 keeps diagramMarginX beside a box's inner edge, 2 boxMargin inside its rect, and lets the rect
                // reach into it, to the drawing's edge (diagram-sequence layout/columns.ts placeColumns, layout/layout.ts
                // viewBox); its stroke stays inside here.
                float inset = _compactSpacing ? 0 : MathF.Max(0, MathF.Min(2 * (_boxMargin ?? 10), sideMargin - (LifelineWidth / 2)));
                Span(left + inset, right - inset);
            }
        }
        // Frames and self calls may extend beyond the columns used by the initial fit probe.
        // Reclaim only implicit outside margins after measuring that overhang; no second layout pass.
        if (!_compactSpacing && _groups.Count == 0 && _options.Width is float hostWidth
            && _actorMargin is null && _diagramMarginX is null && _options.NodeSpacing == 50 && !_options.HasMargin
            && hostWidth * state.VisibleFont < (high - low + (sideMargin * 2)) * 8) {
            sideMargin = _options.Margin;
        }

        float width = high - low + (sideMargin * 2), shift = sideMargin - low;
        // A title wider than the drawing with its margins widens the page to its own ends (layout/layout.ts enclose).
        if (_title is { } wide && wide.Size.X > width) {
            shift += (wide.Size.X - width) / 2;
            width = wide.Size.X;
        }
        foreach (Column column in _columns)
            column.X += shift;
        foreach (Item item in _items)
            (item.Min, item.Max) = (item.Min + new Vector2(shift, 0), item.Max + new Vector2(shift, 0));
        foreach (Frame frame in _frames)
            (frame.Left, frame.Right) = (frame.Left + shift, frame.Right + shift);
        state.Width = width;

        void Span(float left, float right) {
            (low, high) = (MathF.Min(low, left), MathF.Max(high, right));
        }
    }

    /// <summary>The bottom of the footer and the drawing's height.</summary>
    private void MeasureHeight(ref DrawState state) {
        float bottom = state.Footer + state.FootHeight;
        // Without footers the drawing ends at its lowest content, which a self message's loop room reaches past the rows
        // (layout/rows.ts boundMessage selfLoopReserve; layout/layout.ts viewBox).
        float content = _mirrorActors ? bottom : MathF.Max(bottom, _selfReach + (2 * FrameGap));
        float height = content + (_groups.Count > 0 ? BoxMarginY : 0) + state.MarginY + (_options.Theme?.SequenceActorFooterPadding is { } footer && _columns.Count > 0 ? footer
            : Tokens.Sequence.ActorFooterPadding * _options.Font.Size / 16);
        if (Modern && !_mirrorActors) {
            float referenceHeight = height - (Gap * 2) + (_diagramMarginY is null ? 2 * _options.Font.Size / 16 : 0);
            height = MathF.Max(content + 1, referenceHeight);
        }
        else if (!Modern && !_mirrorActors) {
            // Mermaid 13 closes the drawing diagramMarginY below its rows, which end 2 boxMargin above the lifelines' ends, or at
            // those ends where they reach further (layout/layout.ts viewBox, enclose; the footer row at b.y + 2 boxMargin).
            // A drawing with boxes ends boxMargin.y lower before the margin (layout/layout.ts: shown boxes bump the bounds once more).
            float margin = (_diagramMarginY ?? 10) + (_groups.Count > 0 ? BoxMarginY : 0);
            height = MathF.Max(MathF.Max(bottom, bottom - (2 * FrameGap) + margin), _selfReach + margin);
        }
        if (_mirrorActors)
            // Mermaid 13: the bottom margin is diagramMarginY (10) and bottomMarginAdj, 1 unless authored (layout/layout.ts viewBox,
            // layout/metrics.ts); the top one is the host margin and 2.
            height += (_bottomMarginAdj ?? 1) + (_diagramMarginY is null ? 2 * _options.Font.Size / 16 : 0);
        // Mermaid 13 grows the drawing to hold a name that hangs below a classic footer symbol (layout/layout.ts enclose).
        if (_mirrorActors) {
            foreach (Column column in _columns) {
                if (float.IsNaN(column.Bottom))
                    height = MathF.Max(height, state.Footer + LabelY(column, true) + (column.Text.Size.Y / 2));
            }
        }
        (state.Bottom, state.Height) = (bottom, height);
        // ...and to hold the boxes, which reach below a small diagramMarginY (layout/layout.ts enclose).
        if (_groups.Count > 0)
            state.Height = MathF.Max(height, GroupBottom(state));
    }

    /// <summary>
    /// Where a box ends (Mermaid 13 layout/layout.ts boxLayoutsOf): boxMargin.y below the rows, which end 2 boxMargin above
    /// the lifelines' ends; with mirrored participants boxMargin.y below the bounds, which the footer row and boxMargin.y
    /// more took down.
    /// </summary>
    private float GroupBottom(in DrawState state) => _mirrorActors ? state.Bottom + (2 * BoxMarginY) : state.Footer - BoxMarginY;

    /// <summary>Colored areas, lifelines, bars, frames, arrows, notes and participants, each with its part.</summary>
    private void DrawShapes(PixelSceneBuilder scene, in DrawState state) {
        // A participant's part has its index.
        foreach (Column column in _columns)
            scene.Part(ScenePartKind.Node, column.Id, column.Text.Whole, sourceSpan: column.SourceSpan);
        // Mermaid 13 casts the theme's shadow from boxes, a frame's tag, notes and every participant but the stick figure
        // (diagram-sequence render.ts, symbols.ts), and none from bars, lifelines, frames or a rect block.
        bool casts = _options.Theme?.CastsShadow == true;
        // Colored areas, lifelines, bars, frames, arrows, notes, boxes; then all text.
        for (int g = 0; g < _groups.Count; g++) {
            (float left, float right) = GroupSpan(g);
            if (left > right)
                continue;
            int part = scene.Part(ScenePartKind.Group, string.Empty, _groups[g].Text?.Whole ?? string.Empty, sourceSpan: _groups[g].SourceSpan, ast: AstNames.On ? new("box:", Number: g + 1) : null);
            float groupTop = state.MarginY + state.TitleHeight + state.GroupTopOffset;
            float groupBottom = GroupBottom(state);
            scene.Area(part, new(left, groupTop), new(right, groupBottom));
            Vector2 min = new(left, groupTop), max = new(right, groupBottom);
            if (_groups[g].Fill is { } fill)
                Fill(scene, min, max, 0, fill, casts);
            else if (casts)
                GraphDrawing.DropShadowOutline(scene, min, max, Thin, _options.Theme);
            scene.StrokeRectangle(min, max, 0, _options.Theme!.NodeStroke, Thin);
        }
        foreach (Frame frame in _frames) {
            if (frame.Fill is { } fill)
                scene.FillRectangle(new(frame.Left, frame.Top), new(frame.Right, frame.Bottom), 0, fill);
        }
        foreach (Frame frame in _frames) {
            scene.Area(scene.Part(ScenePartKind.Group, string.Empty, frame.PartText, sourceSpan: frame.SourceSpan,
                ast: AstNames.Written(frame) is not { } written ? null : frame.IsRect ? new("st:", written) : new("f:", written, "#", AstName.Counted)), new(frame.Left, frame.Top), new(frame.Right, frame.Bottom));
        }

        for (int i = 0; i < _columns.Count; i++) {
            Column column = _columns[i];
            float start = column.HeadY - (column.Size.Y / 2) + LifelineOffset(column);
            float end = float.IsNaN(column.Bottom) ? state.Footer : column.Bottom;
            scene.Line(i, new(column.X, start), new(column.X, end));
            DrawLifeline(scene, column.X, start, end);
        }
        foreach (Bar bar in _bars) {
            scene.Area(bar.Column, BarMin(bar), BarMin(bar) + new Vector2(BarWidth, bar.Bottom - bar.Top));
            SceneStyle? slot = ActivationSlots ? _options.Theme!.SlotStyle(bar.Column) : null;
            if (_options.Theme is { } theme)
                scene.FillRectangle(BarMin(bar), BarMin(bar) + new Vector2(BarWidth, bar.Bottom - bar.Top), 0, slot?.Fill.Rgb ?? theme.ActivationFill);
            scene.StrokeRectangle(BarMin(bar), BarMin(bar) + new Vector2(BarWidth, bar.Bottom - bar.Top), 0, slot?.Stroke.Rgb ?? _options.Theme?.ActivationStroke ?? PixelScene.Foreground, Thin);
        }
        foreach (Frame frame in _frames)
            DrawFrame(scene, frame);
        foreach (Item item in _items) {
            if (item.Kind == ItemKind.Branch)
                Line(scene, new(item.Frame!.Left, item.Y), new(item.Frame.Right, item.Y), Thick, true, FragmentBorder, (3, 3));
            else if (item.Kind == ItemKind.Message)
                DrawMessage(scene, item);
        }
        foreach (Item item in _items) {
            if (item.Kind != ItemKind.Note)
                continue;
            scene.Area(scene.Part(ScenePartKind.Note, string.Empty, item.Text?.Whole ?? string.Empty, item.From, sourceSpan: item.SourceSpan), item.Min, item.Max);
            // Inside the border, so erasing on a transparent image leaves the border whole; up to it where the note casts a
            // shadow, which falls from the two together. A bar may run behind a note.
            Vector2 inset = casts ? default : Vector2.One;
            Fill(scene, item.Min + inset, item.Max - inset, 0, new((_options.Theme?.NoteFill ?? PixelScene.Backdrop).Rgb), casts);
            scene.StrokeRectangle(item.Min, item.Max, 0, _options.Theme?.NoteStroke ?? PixelScene.Foreground, Thin);
        }
        for (int i = 0; i < _columns.Count; i++) {
            Vector2 half = _columns[i].Size / 2, head = new(_columns[i].X, _columns[i].HeadY);
            scene.Area(i, head - half, head + half);
            if (_mirrorActors && float.IsNaN(_columns[i].Bottom))
                scene.Area(i, new Vector2(_columns[i].X, state.Footer + half.Y) - half, new Vector2(_columns[i].X, state.Footer + half.Y) + half);
            DrawParticipant(scene, _columns[i], _columns[i].HeadY, i, false);
            if (_mirrorActors && float.IsNaN(_columns[i].Bottom)) {
                DrawParticipant(scene, _columns[i], state.Footer + (_columns[i].Size.Y / 2), i, true);
            }
            else if (!float.IsNaN(_columns[i].FootY)) {
                Vector2 foot = new(_columns[i].X, _columns[i].FootY);
                scene.Area(i, foot - half, foot + half);
                DrawParticipant(scene, _columns[i], _columns[i].FootY, i, true);
            }
            else if (!float.IsNaN(_columns[i].Bottom)) {
                DrawCross(scene, new(_columns[i].X, _columns[i].Bottom), 7, Thick);
            }
        }
    }

    /// <summary>All text: the title, group and participant names, fragment labels, messages, notes and numbers.</summary>
    private void DrawTexts(PixelSceneBuilder scene, in DrawState state) {
        const LabelDecoration heading = LabelDecoration.None;
        _title?.Draw(scene, new(state.Width / 2, MathF.Min(state.TitleHeight - (20 * _options.Font.Size / 16), state.TitleHeight + state.MarginY - (_title.Size.Y / 2))), _options.Theme!.Text.Rgb, heading);
        for (int g = 0; g < _groups.Count; g++) {
            (float left, float right) = GroupSpan(g);
            if (left <= right)
                _groups[g].Text?.Draw(scene, new((left + right) / 2, state.MarginY + state.TitleHeight + state.GroupTopOffset + (BoxMarginY / 2) + (_boxTextMargin ?? 5) + (_groups[g].Text!.Size.Y / 2)), PixelScene.Foreground, _fonts.SourceMessage ? MessageDecoration : heading);
        }
        foreach (Column column in _columns) {
            // A stack's name is on its front box, stackOffset left (render/symbols.ts drawSymbol).
            float x = column.X - (column.Kind == SequenceParticipantKind.Collections ? StackOffset : 0), half = column.Size.Y / 2;
            column.Text.Draw(scene, new(x, column.HeadY - half + LabelY(column, false)), Name(column), ActorDecoration);
            if (_mirrorActors && float.IsNaN(column.Bottom))
                column.Text.Draw(scene, new(x, state.Footer + LabelY(column, true)), Name(column), ActorDecoration);
            else if (!float.IsNaN(column.FootY))
                column.Text.Draw(scene, new(x, column.FootY - half + LabelY(column, true)), Name(column), ActorDecoration);
        }
        foreach (Frame frame in _frames) {
            if (frame.IsRect)
                continue;
            float middle = frame.Top + (frame.TagHeight / 2);
            int labelColor = (_options.Theme!.SequenceFragmentLabel ?? _options.Theme.ActorText).Rgb;
            new PixelText(frame.Keyword.AsMemory(), FrameFont, float.PositiveInfinity, _fonts.MessageBold, FrameLineHeight).Draw(scene, new(frame.Left + (frame.TagWidth / 2), middle), labelColor, MessageDecoration);
            if (frame.Label is { } label) {
                DrawBracketedCaption(scene, label, new((frame.Left + frame.Right + frame.TagWidth) / 2,
                    frame.Top + (_boxTextMargin ?? 5) + (label.Size.Y / 2)), (_options.Theme.SequenceFragmentText ?? _options.Theme.ActorText).Rgb);
            }
        }
        foreach (Item item in _items) {
            if (item.Kind == ItemKind.Branch && item.Text is { } branch) {
                DrawBracketedCaption(scene, branch, new((item.Frame!.Left + item.Frame.Right) / 2, item.Y + (_boxTextMargin ?? 5) + (branch.Size.Y / 2)), (_options.Theme!.SequenceFragmentText ?? _options.Theme.ActorText).Rgb);
            }
            else if (item.IsSelf && item.Kind == ItemKind.Message) {
                item.Text?.Draw(scene, new(item.Min.X + (item.Text.Size.X / 2), (item.Min.Y + item.Max.Y) / 2), SignalTextColor, MessageDecoration);
            }
            else {
                Vector2 center = (item.Min + item.Max) / 2;
                if (item.Kind == ItemKind.Note && item.Text is { } text) {
                    float pad = _noteMargin ?? _options.Padding;
                    center.X = _noteAlign switch {
                        "left" => item.Min.X + pad + (text.Size.X / 2),
                        "right" => item.Max.X - pad - (text.Size.X / 2),
                        _ => center.X,
                    };
                }
                item.Text?.Draw(scene, center, item.Kind == ItemKind.Note && _options.Theme is { } theme ? theme.NoteText.Rgb : item.Kind == ItemKind.Message ? SignalTextColor : PixelScene.Foreground,
                    item.Kind == ItemKind.Note ? NoteDecoration : MessageDecoration);
            }
            if (item.Number is { } number) {
                int ink = (_options.Theme?.SequenceSignal ?? _options.Theme?.Text ?? 0).Rgb;
                item.NumberText!.Draw(scene, new(NumberX(item), item.Y), (_options.Theme?.SequenceNumber ?? NumberInk(ink)).Rgb, MessageDecoration);
            }
        }
    }

    // Mermaid 13 writes a number in the line colour's inverse, in the classic family in black or white (core theme `lineTextColor`);
    // an inverse that does not read on the number's circle, a mid grey's, is black or white here too.
    private int NumberInk(int circle) {
        if (_options.Theme is { Tokens.Family: not ThemeFamily.Classic })
            // `lineTextColor`, the theme's line colour inverted, also where its messages have a colour of their own.
            return PixelChart.ReadableOn(_options.Theme.Line.Rgb ^ 0xffffff, circle);
        int brightness = (((circle >> 16) & 255) * 299) + (((circle >> 8) & 255) * 587) + ((circle & 255) * 114);
        return brightness >= 128000 ? 0x000000 : 0xffffff;
    }

    private (float Left, float Right) GroupSpan(int group) {
        float left = float.PositiveInfinity, right = float.NegativeInfinity;
        float padding = GroupPadding;
        foreach (Column column in _columns) {
            if (column.Group == group)
                (left, right) = (MathF.Min(left, column.X - (column.Size.X / 2) - padding), MathF.Max(right, column.X + (column.Size.X / 2) + padding));
        }
        if (left <= right && _groups[group].Text is { } text && text.Size.X + 16 > right - left) {
            float more = (text.Size.X + 16 - (right - left)) / 2;
            (left, right) = (left - more, right + more);
        }
        return (left, right);
    }

    private float GroupReach(int index) {
        Column column = _columns[index];
        float half = column.Size.X / 2;
        if (column.Group < 0)
            return half;
        float reach = half + GroupPadding;
        foreach (Column other in _columns) {
            if (!ReferenceEquals(other, column) && other.Group == column.Group)
                return reach;
        }

        return _groups[column.Group].Text is { } title ? MathF.Max(reach, (title.Size.X + 16) / 2) : reach;
    }

    private void DrawBracketedCaption(PixelSceneBuilder scene, PixelText text, Vector2 center, int color) {
        TextLines lines = text.Lines;
        LabelFont font = FrameFont;
        float y = center.Y - ((lines.Count - 1) * FrameLineHeight / 2);
        if (text.IsStyled) {
            // Styled lines draw themselves; the brackets stand at their ends.
            text.Draw(scene, center, color, MessageDecoration);
            Bracket("[", center.X - (lines[0].Width / 2), y, GeometryAnchor.End);
            Bracket("]", center.X + (lines[^1].Width / 2), y + ((lines.Count - 1) * FrameLineHeight), GeometryAnchor.Start);
            return;
        }
        for (int index = 0; index < lines.Count; index++) {
            // Only boundary lines need new owned text. Middle lines reuse their measured strings.
            string value = index == 0
                ? lines.Count == 1 ? string.Concat("[", lines[index].Text, "]") : string.Concat("[", lines[index].Text)
                : index == lines.Count - 1 ? string.Concat(lines[index].Text, "]") : lines[index].Text;
            if (value.Length > 0) {
                scene.Label(new GeometryLabel {
                    X = center.X,
                    Y = y,
                    Anchor = GeometryAnchor.Middle,
                    Width = index == 0 || index == lines.Count - 1 ? font.Measure(value, _fonts.MessageBold) : lines[index].Width,
                    FontSize = font.Size,
                    LineHeight = FrameLineHeight,
                    FontFamily = font.Family,
                    FontFace = font.Face,
                    Weight = font.Weight,
                    Value = value,
                    Color = color,
                    Decoration = MessageDecoration,
                });
            }
            y += FrameLineHeight;
        }

        void Bracket(string value, float x, float middle, GeometryAnchor anchor) {
            scene.Label(new GeometryLabel {
                X = x,
                Y = middle,
                Anchor = anchor,
                Width = font.Measure(value, _fonts.MessageBold),
                FontSize = font.Size,
                LineHeight = FrameLineHeight,
                FontFamily = font.Family,
                FontFace = font.Face,
                Weight = font.Weight,
                Value = value,
                Color = color,
                Decoration = MessageDecoration,
            });
        }
    }

    private void PlaceBars(float footer) {
        foreach (Bar bar in _bars)
            PlaceBar(bar, footer);
    }

    /// <summary>
    /// Runs a bar from where it starts to where it ends. Mermaid 13 draws one shorter than 18 px from 6 px above its end to
    /// 12 px below it (diagram-sequence layout/rows.ts deactivate).
    /// </summary>
    private void PlaceBar(Bar bar, float footer) {
        // Creation meets the header's middle; activation starts below its complete measured name and shape.
        bar.Top = MathF.Max(At(bar.StartItem, bar.AfterStart, bar.Column), Below(_columns[bar.Column]));
        bool open = bar.EndItem < 0 && !bar.AfterEnd;
        float end = open ? footer - Gap : At(bar.EndItem, bar.AfterEnd, bar.Column);
        if (!float.IsNaN(_columns[bar.Column].Bottom))
            end = MathF.Min(end, _columns[bar.Column].Bottom);
        if (open)
            bar.Bottom = MathF.Max(end, bar.Top + 8);
        else
            (bar.Top, bar.Bottom) = bar.Top + 18 > end ? (end - 6, end + 12) : (bar.Top, end);

        float At(int index, bool after, int column) {
            if (index < 0)
                return Below(_columns[column]);
            Item item = _items[index];
            return item.Kind != ItemKind.Message ? item.After : (item.IsSelf ? item.Y + SelfHeight : item.Y) + (after ? 4 : 0);
        }
    }

    private Vector2 BarMin(Bar bar) => new(_columns[bar.Column].X - (BarWidth / 2) + (bar.Depth * BarStep), bar.Top);

    private static void Line(PixelSceneBuilder scene, Vector2 from, Vector2 to, float width, bool dotted, int color = PixelScene.Foreground, StrokePattern? pattern = null) {
        if (dotted)
            scene.StrokeBezier([from, Between.Lerp(from, to, 1 / 3f), Between.Lerp(from, to, 2 / 3f), to], color, width, true, pattern);
        else
            scene.StrokeLine(from, to, color, width);
    }

    /// <summary>A rectangle's fill, with the theme's drop shadow under it when it casts one.</summary>
    private void Fill(PixelSceneBuilder scene, Vector2 min, Vector2 max, float radius, RgbaColor fill, bool casts) {
        if (casts)
            GraphDrawing.DropShadow(scene, min, max, radius, _options.Theme);
        scene.FillRectangle(min, max, radius, fill);
    }

    /// <summary>A lifeline, leaving out the frame titles it would run through.</summary>
    private void DrawLifeline(PixelSceneBuilder scene, float x, float at, float end) {
        int actorLine = (_options.Theme!.SequenceActorLine ?? (SlotsOverAuthored ? SignalColor
            : _options.Theme.ActorStroke == _options.Theme.ModernDefaults.ActorStroke ? SignalColor : _options.Theme.ActorStroke)).Rgb;
        foreach (Frame frame in _frames) {
            if (frame.IsRect || frame.Label is not { } label)
                continue;
            float center = (frame.Left + frame.Right + frame.TagWidth) / 2;
            float halfWidth = ((label.Size.X + FrameFont.Measure("[]", _fonts.MessageBold)) / 2) + 2;
            if (x <= center - halfWidth || x >= center + halfWidth)
                continue;
            float middle = frame.Top + (_boxTextMargin ?? 5) + (label.Size.Y / 2);
            float top = middle - (label.Size.Y / 2) - 2, bottom = middle + (label.Size.Y / 2) + 2;
            top = MathF.Min(top, end);
            if (top > at)
                scene.StrokeLine(new(x, at), new(x, top), actorLine, Thick);
            at = MathF.Max(at, bottom);
        }
        if (at < end)
            scene.StrokeLine(new(x, at), new(x, end), actorLine, Thick);
    }

    // Every name, a figure's below it included, takes actorTextColor.
    private int Name(Column column) => _options.Theme!.ActorText.Rgb;

    private void DrawFrame(PixelSceneBuilder scene, Frame frame) {
        if (frame.IsRect)
            return;
        int stroke = FragmentBorder;
        Line(scene, new(frame.Left, frame.Top), new(frame.Right, frame.Top), Thick, true, stroke, (2, 2));
        Line(scene, new(frame.Right, frame.Top), new(frame.Right, frame.Bottom), Thick, true, stroke, (2, 2));
        Line(scene, new(frame.Right, frame.Bottom), new(frame.Left, frame.Bottom), Thick, true, stroke, (2, 2));
        Line(scene, new(frame.Left, frame.Bottom), new(frame.Left, frame.Top), Thick, true, stroke, (2, 2));
        float right = frame.Left + frame.TagWidth, bottom = frame.Top + frame.TagHeight;
        ReadOnlySpan<Vector2> tag = [new(frame.Left, frame.Top), new(right, frame.Top), new(right, bottom - 7), new(right - 7, bottom), new(frame.Left, bottom)];
        if (_options.Theme!.CastsShadow)
            GraphDrawing.DropShadow(scene, tag, _options.Theme);
        scene.FillPolygon(tag, _options.Theme.SequenceFragmentFill ?? _options.Theme.ActorFill);
        scene.StrokeLine(new(right, frame.Top), new(right, bottom - 7), stroke, Thin);
        scene.StrokeLine(new(right, bottom - 7), new(right - 7, bottom), stroke, Thin);
        scene.StrokeLine(new(right - 7, bottom), new(frame.Left, bottom), stroke, Thin);
    }

    /// <summary>The kinds that stand on the glyph band; the others fill their box (Mermaid 13 layout/layout.ts GLYPHS).</summary>
    private static bool OnBand(SequenceParticipantKind kind) => kind is SequenceParticipantKind.Actor or SequenceParticipantKind.Boundary
        or SequenceParticipantKind.Control or SequenceParticipantKind.Entity or SequenceParticipantKind.Database;

    /// <summary>
    /// From the top of a participant's box to the center of its name, in the header or the mirrored footer (Mermaid 13
    /// layout/layout.ts labels): on the front box of a stack; under the band model below the glyph, the footer's under its glyph
    /// at the top; else in classic geometry below the symbol (symbolLabelTop and half the row, the stick figure's 65).
    /// </summary>
    private float LabelY(Column column, bool footer) {
        float height = column.Size.Y, text = column.Text.Size.Y;
        if (column.Kind == SequenceParticipantKind.Collections)
            return StackOffset + ((height - (GlyphBand > 0 ? StackOffset : 0)) / 2);
        if (GlyphBand <= 0) {
            float scale = _options.Font.Size / 16;
            return column.Kind switch {
                SequenceParticipantKind.Actor => (35 + 32.5f) * scale,
                SequenceParticipantKind.Database => (35 * scale) + (height / 2),
                SequenceParticipantKind.Control => (34 * scale) + (height / 2),
                SequenceParticipantKind.Entity or SequenceParticipantKind.Boundary => (36 * scale) + (height / 2),
                _ => height / 2,
            };
        }
        if (!OnBand(column.Kind))
            return height / 2;
        return footer ? GlyphGap + GlyphBand + GlyphGap + (text / 2) : height - GlyphGap - (text / 2);
    }

    /// <summary>
    /// The first y below a header, clear of its lifeline's start and of a name that hangs below a classic symbol: Mermaid 13 goes on
    /// below a created participant's lifeline start (layout/rows.ts).
    /// </summary>
    private float Below(Column column) {
        float top = column.HeadY - (column.Size.Y / 2);
        return top + MathF.Max(LifelineOffset(column), LabelY(column, false) + (column.Text.Size.Y / 2) + 2);
    }

    /// <summary>Where a participant's lifeline starts below its box's top (Mermaid 13 layout/rows.ts lifelineOffset).</summary>
    private float LifelineOffset(Column column) {
        float height = column.Size.Y;
        if (GlyphBand > 0)
            return height;
        float scale = _options.Font.Size / 16;
        return column.Kind switch {
            SequenceParticipantKind.Database => height + (2 * (_boxTextMargin ?? 5)),
            SequenceParticipantKind.Actor or SequenceParticipantKind.Boundary => MathF.Max(height, 80 * scale),
            SequenceParticipantKind.Control or SequenceParticipantKind.Entity => MathF.Max(height, 75 * scale),
            _ => height,
        };
    }

    /// <summary>
    /// A participant's symbol in its box, the box's center at <paramref name="y"/>, as Mermaid 13 draws it (render/symbols.ts): the
    /// box kinds fill the box; under the band model the figures and the cylinder stand on the glyph band, scaled to it, the
    /// header's band above the name and the footer's at the top; else in classic geometry from the box's top.
    /// </summary>
    private void DrawParticipant(PixelSceneBuilder scene, Column column, float y, int index, bool footer) {
        SceneStyle? slot = ParticipantSlots ? _options.Theme!.SlotStyle(index) : null;
        int stroke = (slot?.Stroke.Rgb ?? _options.Theme?.ActorStroke ?? PixelScene.Foreground).Rgb;
        // A dark theme's palette has borders and no fills: the box keeps `actorBkg` (diagram-sequence render/render.ts).
        int? fill = _options.Theme is { IsDark: true } night ? night.ActorFill.Rgb : slot?.Fill.Rgb ?? _options.Theme?.ActorFill.Rgb;
        bool casts = _options.Theme?.CastsShadow == true;
        float boxStroke = (_options.Theme?.Tokens ?? ThemeTokens.Classic).StrokeWidth * Thin;
        const float figureStroke = Thick;
        Vector2 half = column.Size / 2;
        float left = column.X - half.X, top = y - half.Y, width = column.Size.X, height = column.Size.Y;
        bool band = GlyphBand > 0 && OnBand(column.Kind);
        // The glyph band's bottom edge: above the name in the header, GlyphGap and the band down in the footer.
        float glyphBottom = !band ? float.NaN : footer ? top + GlyphGap + GlyphBand : top + height - GlyphGap - column.Text.Size.Y - GlyphGap;
        float cx = column.X;
        switch (column.Kind) {
            case SequenceParticipantKind.Participant:
                if (fill is { } ground)
                    Fill(scene, new(left, top), new(left + width, top + height), ActorRadius, new(ground), casts);
                scene.StrokeRectangle(new(left, top), new(left + width, top + height), ActorRadius, stroke, boxStroke);
                return;
            case SequenceParticipantKind.Collections: {
                // Two boxes, the front one stackOffset left and down; under the band model both that much shorter.
                Vector2 size = new(width, height - (GlyphBand > 0 ? StackOffset : 0));
                if (casts && fill is { } sheets) {
                    // One shadow falls from the two (13.0.0's filter is their group's): the back one is their outline together.
                    float right = left + width, foot = top + size.Y, step = StackOffset;
                    ReadOnlySpan<Vector2> both = [new(left, top), new(right, top), new(right, foot), new(right - step, foot), new(right - step, foot + step),
                        new(left - step, foot + step), new(left - step, top + step), new(left, top + step)];
                    GraphDrawing.DropShadow(scene, both, _options.Theme);
                    scene.FillPolygon(both, sheets);
                    scene.StrokePolygon(both, stroke, boxStroke);
                }
                for (int box = casts ? 1 : 0; box < 2; box++) {
                    Vector2 min = new(left - (box * StackOffset), top + (box * StackOffset));
                    if (fill is { } sheet)
                        scene.FillRectangle(min, min + size, 0, sheet);
                    scene.StrokeRectangle(min, min + size, 0, stroke, boxStroke);
                }
                return;
            }
            case SequenceParticipantKind.Queue: {
                // A cylinder on its side, its ends' rx ry / (2.5 + h / 50).
                PixelShapes.DrawSideCylinder(scene, new(cx, y), column.Size, QueueCap(height), fill, stroke, boxStroke, casts ? _options.Theme : null);
                return;
            }
            case SequenceParticipantKind.Database: {
                // The middle third of the box; as tall as the band, its bottom on the band's edge, or a third of the width.
                float third = width / 3, rx = third / 2, body = band ? GlyphBand : third;
                float ry = MathF.Min(rx / (2.5f + (third / 50)), body / 2);
                // Its top cap's crown ry below y0, its bottom cap's ry below y0 + body: a cylinder body tall, written as its caps' arcs.
                float y0 = band ? glyphBottom - body - ry : top;
                if (casts)
                    GraphDrawing.DropShadow(scene, ShapeKind.Cylinder, new(cx, y0 + ry + (body / 2)), new(third, body), _options.Theme);
                PixelShapes.Draw(scene, ShapeKind.Cylinder, new(cx, y0 + ry + (body / 2)), new(third, body), fill, stroke, boxStroke);
                return;
            }
            case SequenceParticipantKind.Actor: {
                // v12's stick figure from its classic top; on the band scaled to it, its feet (60) on the band's edge.
                float scale = _options.Font.Size / 16, k = band ? GlyphBand / 65 : scale;
                Vector2 At(float x, float down) {
                    return new(cx + (x * k), band ? glyphBottom - ((60 - down) * k) : top + (down * scale));
                }

                scene.StrokeLine(At(0, 25), At(0, 45), stroke, figureStroke);
                scene.StrokeLine(At(-18, 33), At(18, 33), stroke, figureStroke);
                scene.StrokeLine(At(-18, 60), At(0, 45), stroke, figureStroke);
                scene.StrokeLine(At(0, 45), At(16, 60), stroke, figureStroke);
                if (fill is { } face)
                    scene.FillEllipse(At(0, 10), new(15 * k), face);
                scene.StrokeEllipse(At(0, 10), new(15 * k), stroke, figureStroke);
                return;
            }
        }
        // The round symbols: on the band a circle filling it, touching its bottom edge, the rest scaled with it; else v12's 22 px
        // circle, its center 32 (control), 31 (entity) or 33 (boundary) below the box's top.
        float classic = 22 * _options.Font.Size / 16;
        float r = band ? GlyphBand / 2 : classic, scaleBy = r / 22;
        float cy = band ? glyphBottom - r : top + (_options.Font.Size / 16 * column.Kind switch {
            SequenceParticipantKind.Control => 32,
            SequenceParticipantKind.Entity => 31,
            _ => 33
        });
        Vector2 center = new(cx, cy);
        if (column.Kind == SequenceParticipantKind.Boundary) {
            float bar = cx - (2.5f * r), tick = 10 * scaleBy;
            scene.StrokeLine(new(bar, cy), new(cx - (15 * scaleBy), cy), stroke, figureStroke);
            scene.StrokeLine(new(bar, cy - tick), new(bar, cy + tick), stroke, figureStroke);
        }
        if (casts)
            GraphDrawing.DropShadow(scene, ShapeKind.Circle, center, new(2 * r), _options.Theme);
        if (fill is { } disc)
            scene.FillEllipse(center, new(r), disc);
        scene.StrokeEllipse(center, new(r), stroke, figureStroke);
        if (column.Kind == SequenceParticipantKind.Entity) {
            scene.StrokeLine(new(cx - r, cy + r), new(cx + r, cy + r), stroke, figureStroke);
        }
        else if (column.Kind == SequenceParticipantKind.Control) {
            // v12's -filled-head-control marker on the circle's top, turned 172.5°, never larger than v12's.
            float size = 2 * MathF.Min(scaleBy, 1);
            (float sin, float cos) = Angle.SinCos(172.5f * MathF.PI / 180);
            Vector2 Place(float x, float down) {
                float dx = (x - 11) * size, dy = (down - 5.8f) * size;
                return new(cx + (dx * cos) - (dy * sin), cy - r + (dx * sin) + (dy * cos));
            }
            ReadOnlySpan<Vector2> head = [Place(14.4f, 5.6f), Place(7.2f, 10.4f), Place(8.8f, 5.6f), Place(7.2f, 0.8f)];
            if (fill is { } tip)
                scene.FillPolygon(head, tip);
            scene.StrokePolygon(head, stroke, 1.2f * figureStroke);
        }
    }

    private static void DrawCross(PixelSceneBuilder scene, Vector2 center, float half, float width, int color = PixelScene.Foreground) {
        scene.StrokeLine(center - new Vector2(half), center + new Vector2(half), color, width);
        scene.StrokeLine(center + new Vector2(-half, half), center + new Vector2(half, -half), color, width);
    }

    /// <summary>Half of what a message ends at where it creates or destroys a participant: its box, or a narrow symbol, 36 px wide (layout/rows.ts halfSymbol).</summary>
    private float HalfSymbol(Column column) => column.Kind is SequenceParticipantKind.Actor or SequenceParticipantKind.Control
        or SequenceParticipantKind.Entity or SequenceParticipantKind.Database ? 18 * _options.Font.Size / 16 : column.Size.X / 2;

    /// <summary>Where a message meets a participant: the near edge of its bars, or the box of one created here.</summary>
    internal (Vector2 From, Vector2 To) Ends(Item item) {
        Column from = _columns[item.From], to = _columns[item.To];
        if (item.IsSelf)
            return (new(from.X + SelfEdge(item.FromBars) + SelfGap(item), item.Y), new(from.X + SelfEdge(item.ToBars) + SelfGap(item), item.Y + SelfHeight));
        float direction = MathF.Sign(to.X - from.X);
        bool foot = item.Destroys >= 0 && !float.IsNaN(_columns[item.Destroys].FootY);
        // 3 px short of a box drawn here (layout/metrics.ts createGap).
        float end = (to.CreatedBy >= 0 && ReferenceEquals(_items[to.CreatedBy], item)) || (foot && item.Destroys == item.To) ? HalfSymbol(to) + 3 : Near(item.ToBars, -direction);
        float start = foot && item.Destroys == item.From ? HalfSymbol(from) : Near(item.FromBars, direction);
        // An authored messageEndGap stops every message but `->` short of its target, and starts a two-headed one in (layout/geometry.ts).
        if (_options.Theme?.SequenceMessageEndGap is { } gap) {
            if (item.Head != SequenceArrowHead.None || item.Dotted)
                end += gap;
            if (item.Both)
                start += gap;
        }
        return (new(from.X + (direction * start), item.Y), new(to.X - (direction * end), item.Y));

        float Near(int bars, float side) {
            return side > 0 ? BarEdge(bars) : bars == 0 ? 0 : BarWidth / 2;
        }
    }

    /// <summary>
    /// The line of a message between two participants as Mermaid 13 measures it before a box moves its end (diagram-sequence
    /// layout/geometry.ts messageX): from the lifeline's or bar's edge, clear of a central circle, to messageEndGap and an arrowhead's
    /// room (arrowGap, 3 px) short of the other. Its label is centred on it and wraps to it, and a fragment reaches as far.
    /// </summary>
    private (float Start, float Stop) LineSpan(Item item) {
        float from = _columns[item.From].X, to = _columns[item.To].X, direction = MathF.Sign(to - from);
        bool stick = item.Head is SequenceArrowHead.StickTop or SequenceArrowHead.StickBottom, none = item.Head == SequenceArrowHead.None;
        float gap = _options.Theme?.SequenceMessageEndGap ?? ThemeEndGap;
        float start = item.FromBars == 0 ? 1 : direction > 0 ? BarEdge(item.FromBars) : BarWidth / 2;
        float stop = item.ToBars > 0 ? direction < 0 ? BarEdge(item.ToBars) : BarWidth / 2 : item.ToCentral ? BarWidth / 2 : 1;
        if (!none || item.Dotted)
            stop += gap;
        if (!none && !stick && (item.Both || !item.Reverse))
            stop += 3;
        if (item.Both)
            start += gap;
        if (!stick && (item.Both || item.Reverse))
            start += 3;
        from += direction * start;
        // centralOffset, to the right whichever way the line runs, and centralBidiOffset.
        if (item.FromCentral)
            from += item.Both && direction < 0 ? -2 : 4;
        return (from, to - (direction * stop));
    }

    // A square self message reaches half the participant width, or half its label, right of where it starts (Mermaid 13
    // diagram-sequence layout/rows.ts selfLoop).
    private float SquareRight(Item item, Vector2 from, Vector2 to) => MathF.Max(from.X, to.X) + MathF.Max(ParticipantWidth / 2, (item.Text?.Size.X ?? 0) / 2);

    private void DrawMessage(PixelSceneBuilder scene, Item item) {
        (Vector2 from, Vector2 to) = Ends(item);
        // A circle sits on the lifeline, and the line stops at its edge.
        float side = item.IsSelf ? 1 : MathF.Sign(to.X - from.X);
        Vector2 fromAt = from, toAt = to;
        string label = item.Number is { } number ? number + ". " + (item.Text?.Whole ?? string.Empty) : item.Text?.Whole ?? string.Empty;
        int part = scene.Part(ScenePartKind.Edge, string.Empty, label, item.Reverse && !item.Both ? item.To : item.From, item.Reverse && !item.Both ? item.From : item.To, !item.Both, item.SourceSpan, astReversed: item.Reverse && !item.Both);
        if (item.IsSelf && SquareSelf)
            scene.Line(part, from, new(SquareRight(item, from, to), from.Y), new(SquareRight(item, from, to), to.Y), to);
        else if (!item.IsSelf)
            scene.Line(part, from, to);
        if (item.Text is not null)
            scene.Area(part, item.Min, item.Max);
        if (item.FromCentral)
            from.X += side * CentralRadius;
        // A half head ends 4 px further back at a central connection than without one, where Mermaid 13 moves a line's end for the
        // bar the circle opens (layout/geometry.ts messageX: half the activation width less the lifeline's half).
        if (item.ToCentral)
            to.X += (item.IsSelf ? 1 : -side) * (HalfGap(item.Head, false) > 0 && !item.IsSelf ? 4 : CentralRadius);
        float inset = item.Head is SequenceArrowHead.Filled ? HeadLength * 0.8f : 0;
        if (item.IsSelf) {
            if (!SquareSelf) {
                Vector2[] curve = [from, from + new Vector2(60, -10), to + new Vector2(60, 10), to];
                scene.Curve(part, curve);
                scene.StrokeBezier(curve, SignalColor, EdgeWidth, item.Dotted, item.Dotted ? (3, 3) : null);
                if (!item.Reverse)
                    Head(scene, item.Head, to, Vector2.Normalize(curve[2] - to), SignalColor);
                if (item.Both || item.Reverse)
                    Head(scene, item.Head, from, Vector2.Normalize(curve[1] - from), SignalColor, reverse: true);
                Central();
                return;
            }
            float right = SquareRight(item, from, to);
            Vector2[] corners = [from, new(right, from.Y), new(right, to.Y), to + new Vector2(inset, 0)];
            for (int i = 0; i < 3; i++)
                Line(scene, corners[i] + new Vector2(i == 0 && item.Both ? inset : 0, 0), corners[i + 1], EdgeWidth, item.Dotted, SignalColor);
            if (!item.Reverse)
                Head(scene, item.Head, to, new(1, 0), SignalColor);
            if (item.Both || item.Reverse)
                Head(scene, item.Head, from, new(1, 0), SignalColor, reverse: true);
            Central();
            return;
        }
        Vector2 back = new(MathF.Sign(from.X - to.X), 0);
        // A line leaves and meets a bare lifeline at its 1 px half (layout/geometry.ts barBounds, lifelineHalf).
        float startHalf = item.FromBars == 0 && !item.FromCentral ? 1 : 0, endHalf = item.ToBars == 0 && !item.ToCentral ? 1 : 0;
        if (item.Head is SequenceArrowHead.Filled or SequenceArrowHead.Async or SequenceArrowHead.Cross) {
            // Mermaid 13 ends the line the lifeline's half (1), messageEndGap (3 in the redux family, 0 in the classic one, or the
            // author's, which Ends holds) and arrowGap (3) short of its target, a central circle's bar 4 more (the 5 above), and
            // places v12's marker on that end by its reference point; a two-headed line starts as far in (layout/geometry.ts
            // messageX, render/arrows.ts HEADS, drawMessageLine).
            float gap = ThemeEndGap + 3;
            Vector2 end = to + (back * (gap + endHalf));
            Vector2 begin = from - (back * ((item.Both ? gap : 0) + startHalf));
            Line(scene, begin, end, EdgeWidth, item.Dotted, SignalColor, (3, 3));
            if (!item.Reverse)
                MarkerHead(scene, item.Head, end, back, SignalColor);
            if (item.Both)
                MarkerHead(scene, item.Head, begin, -back, SignalColor);
            Central();
            return;
        }
        // Mermaid 13 ends the line short of a half head's lifeline (HalfGap: 7 px before a solid one and 4 before a stick in the redux
        // family, 4 and 1 in the classic one), and starts it 4 and 1 px in where a reversed one sits at the sender (render/arrows.ts).
        // A line with no head at its end (`->`, `-->`, a reversed half) ends at the lifeline's half, and but for `->`
        // messageEndGap short of it; one with no head at its start starts at the half (layout/geometry.ts messageX).
        float start = item.Reverse ? HalfGap(item.Head, true) : startHalf;
        float end0 = item.Reverse || item.Head == SequenceArrowHead.None
            ? endHalf + (item.Head == SequenceArrowHead.None && !item.Dotted ? 0 : ThemeEndGap) : HalfGap(item.Head, false);
        Line(scene, from - (back * start), to + (back * end0), EdgeWidth, item.Dotted, SignalColor, (3, 3));
        if (!item.Reverse)
            Head(scene, item.Head, to, back, SignalColor, HalfGap(item.Head, false));
        if (item.Both || item.Reverse)
            Head(scene, item.Head, from, -back, SignalColor, HalfGap(item.Head, true), reverse: true);
        Central();

        void Central() {
            // Mermaid 13 fills a central connection's circle with the signal colour (render/arrows.ts centralConnection).
            if (item.FromCentral)
                scene.FillEllipse(fromAt, new(CentralRadius), SignalColor);
            if (item.ToCentral)
                scene.FillEllipse(toAt, new(CentralRadius), SignalColor);
            if (item.Number is { } number) {
                float radius = NumberRadius;
                int ink = (_options.Theme?.SequenceSignal ?? _options.Theme?.Text ?? PixelScene.Foreground).Rgb;
                Vector2 center = new(NumberX(item), item.Y);
                if (number.Length > 5 && item.NumberText is { } text) {
                    Vector2 half = new(MathF.Max(radius, (text.Size.X / 2) + (_options.Font.Size * 0.375f)), radius);
                    scene.FillRectangle(center - half, center + half, radius, ink);
                    scene.Area(part, center - half, center + half);
                }
                else {
                    scene.FillEllipse(center, new(radius), ink);
                }
            }
        }
    }

    private float NumberRadius => 12 * _options.Font.Size / 16;

    /// <summary>
    /// Where a message's number stands: on its sender's lifeline, or, where the sender is destroyed by the message and its bottom box
    /// stands there, on the line beside the box, so that the box's name can be read.
    /// </summary>
    private float NumberX(Item item) {
        Column from = _columns[item.From];
        if (item.Destroys != item.From || item.IsSelf || float.IsNaN(from.FootY))
            return from.X;
        float half = HalfSymbol(from) + MathF.Max(NumberRadius, item.Number is { Length: > 5 } && item.NumberText is { } text ? (text.Size.X / 2) + (_options.Font.Size * 0.375f) : 0);
        return _columns[item.To].X < from.X ? from.X - half : from.X + half;
    }

    private const float CentralRadius = 5;

    /// <summary>
    /// A filled, async or cross head as Mermaid 13 draws it (render/arrows.ts HEADS): v12's <c>-arrowhead</c> 10 by 10 with its
    /// reference point 7.9 in, <c>-filled-head</c> and <c>-crosshead</c> at the line's 1.5 scale, placed by their reference point
    /// on <paramref name="at"/> and pointing away from <paramref name="back"/>.
    /// </summary>
    private static void MarkerHead(PixelSceneBuilder scene, SequenceArrowHead head, Vector2 at, Vector2 back, int color) {
        Vector2 forward = -back, side = new(-forward.Y, forward.X);
        switch (head) {
            case SequenceArrowHead.Filled: {
                ReadOnlySpan<Vector2> arrow = [At(0, 0, 7.9f, 5, 1), At(10, 5, 7.9f, 5, 1), At(0, 10, 7.9f, 5, 1)];
                scene.FillPolygon(arrow, color);
                scene.StrokePolygon(arrow, color, Thin);
                break;
            }
            case SequenceArrowHead.Async:
                scene.FillPolygon([At(18, 7, 15.5f, 7, 1.5f), At(9, 13, 15.5f, 7, 1.5f), At(14, 7, 15.5f, 7, 1.5f), At(9, 1, 15.5f, 7, 1.5f)], color);
                break;
            case SequenceArrowHead.Cross:
                scene.StrokeLine(At(1, 2, 4, 4.5f, 1.5f), At(6, 7, 4, 4.5f, 1.5f), color, Thick);
                scene.StrokeLine(At(6, 2, 4, 4.5f, 1.5f), At(1, 7, 4, 4.5f, 1.5f), color, Thick);
                break;
        }

        Vector2 At(float x, float y, float refX, float refY, float scale) {
            return at + (forward * ((x - refX) * scale)) + (side * ((y - refY) * scale));
        }
    }

    /// <summary>
    /// How far short of its lifeline the line ends at a half head (or starts, at a reversed one): the lifeline's half (1), arrowGap
    /// (3) before a solid head, none before a stick, and at the end messageEndGap (layout/geometry.ts messageX, env.ts NO_HEAD_GAP,
    /// START_GAP): 7 and 4 in the redux family, 4 and 1 in the classic one.
    /// </summary>
    private float HalfGap(SequenceArrowHead head, bool reverse) => head switch {
        SequenceArrowHead.FilledTop or SequenceArrowHead.FilledBottom => 4 + (reverse ? 0 : ThemeEndGap),
        SequenceArrowHead.StickTop or SequenceArrowHead.StickBottom => 1 + (reverse ? 0 : ThemeEndGap),
        _ => 0,
    };

    /// <summary>The theme's messageEndGap: 3 in the redux family, 0 in the classic one; an authored one is in <see cref="Ends"/>.</summary>
    private float ThemeEndGap => _options.Theme?.SequenceMessageEndGap is null ? Tokens.Sequence.MessageEndGap : 0;

    /// <summary>
    /// Draws a head pointing at <paramref name="tip"/>, away from <paramref name="back"/>. A half head is v12's marker as Mermaid 13
    /// places it (render/arrows.ts HEADS): its reference point on the line's end, <paramref name="gap"/> back from the tip, and its
    /// top on the left of the message's travel, so above a message drawn rightwards and below one drawn leftwards, a
    /// <paramref name="reverse"/>d head (which points against the travel) too.
    /// </summary>
    private static void Head(PixelSceneBuilder scene, SequenceArrowHead head, Vector2 tip, Vector2 back, int color, float gap = 0, bool reverse = false) {
        Vector2 side = new(-back.Y, back.X), foot = tip + (back * HeadLength);
        Vector2 end = tip + (back * gap), top = reverse ? -side : side;
        switch (head) {
            case SequenceArrowHead.Filled:
                scene.FillPolygon([tip, foot + (side * HeadWidth / 2), foot - (side * HeadWidth / 2)], color);
                break;
            case SequenceArrowHead.FilledTop:
                scene.FillPolygon([At(0, 0, 7.9f, 7.25f), At(10, 8, 7.9f, 7.25f), At(0, 8, 7.9f, 7.25f)], color);
                break;
            case SequenceArrowHead.FilledBottom:
                scene.FillPolygon([At(0, 0, 7.9f, 0.75f), At(10, 0, 7.9f, 0.75f), At(0, 8, 7.9f, 0.75f)], color);
                break;
            case SequenceArrowHead.StickTop:
                scene.StrokeLine(At(0, 0, 7.5f, 7), At(7, 7, 7.5f, 7), color, EdgeWidth);
                break;
            case SequenceArrowHead.StickBottom:
                scene.StrokeLine(At(0, 7, 7.5f, 0), At(7, 0, 7.5f, 0), color, EdgeWidth);
                break;
            case SequenceArrowHead.Async:
                scene.StrokeLine(tip, foot + (side * HeadWidth / 2), color, EdgeWidth);
                scene.StrokeLine(tip, foot - (side * HeadWidth / 2), color, EdgeWidth);
                break;
            case SequenceArrowHead.Cross:
                DrawCross(scene, tip + (back * 5), 4.5f, 1.4f, color);
                break;
        }

        // A point of the marker, in its units, about its reference point: x along the line, y down from the top.
        Vector2 At(float x, float y, float refX, float refY) {
            return end - (back * (x - refX)) + (top * (refY - y));
        }
    }
}
