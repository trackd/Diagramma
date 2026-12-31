using System.Numerics;
using PaintRole = Diagramma.Mermaid.Diagrams.ZenUml.ZenUmlThemeColors.Role;

namespace Diagramma.Mermaid.Diagrams.ZenUml;

/// <summary>Measured lifelines and source-ordered invocation events, without translating source syntax.</summary>
internal sealed partial class ZenUmlPixelLayout {
    private static readonly SearchValues<char> s_messageMarkup = SearchValues.Create("<&#\t");
    /// <summary>Mermaid 13's header (diagram-zenuml layout/metrics.ts): a box at least 80 by 40 px, its name 8 px from each side, a
    /// 24 px icon with 4 px beside it, a second card 5 px off, and 20 px between columns.</summary>
    private const float HeaderWidth = 80, HeaderHeight = 40, HeaderPad = 16, IconSize = 24, IconPad = 4, CardOffset = 5, ColumnGap = 20;
    /// <summary>The frame's title tab: 34 px down from the frame's top, its text 5 px in, its lower right corner cut by 10, and 28 px above the participants.</summary>
    private const float TabBottom = 34, TabTextLeft = 5, TabCut = 10, TabGap = 28;
    /// <summary>The widest name on one line: 13.0.0 lets a header be 250 px.</summary>
    private const float HeaderMost = 234;
    /// <summary>Mermaid's opacity of 0.06.</summary>
    private const byte NumberBadgeAlpha = 15;
    private enum ItemKind : byte { Message, EndCall, BeginFrame, Branch, EndFrame, Reference, Divider, Comment }
    private sealed class Column {
        internal int Row, Part;
        internal required string Id, Label;
        internal required PixelText Text;
        internal PixelText? Caption;
        internal float TextHeight => Text.Size.Y + (Caption?.Size.Y ?? 0);
        internal ZenUmlParticipantKind Kind;
        internal float Width, Height, X, Top;
        /// <summary>The room it takes among the columns, which its neighbours keep out of.</summary>
        internal float Slot;
        /// <summary>The side of the icon left of the name; 0 for a kind without one.</summary>
        internal float Icon;
        internal int Fill;
        internal int CreatedBy = -1;
        /// <summary>How many calls are open on it at the row being placed.</summary>
        internal int Active;
    }
    private class Item(int row, ItemKind kind, int depth) {
        internal readonly int Row = row, Depth = depth;
        internal readonly ItemKind Kind = kind;
        internal int From, To, Match = -1, FromDepth, ToDepth;
        /// <summary>A comment's statement's sender column, whose occurrence moves the comment right; -1 for a statement with none.</summary>
        internal int Sender = -1;
        internal string Label = string.Empty;
        internal ZenUmlStatementKind MessageKind;
        /// <summary>The sequence number such as `1.2.1`; null when the item shows none.</summary>
        internal string? Number;
        internal PixelText? Text, NumberText;
        /// <summary>A frame's or reference's word in its tab.</summary>
        internal PixelText? Heading;
        /// <summary>The result of an assigned call.</summary>
        internal bool Result;
        /// <summary>The innermost frame and block it stands in, as places in the items; -1 for none.</summary>
        internal int Outer = -1, Container = -1;
        /// <summary>The top of its row, its line, its bottom, the top of the occurrence it opens and <see cref="Rows.Debt"/> before it.</summary>
        internal float Y, Line, Bottom, Top, Debt;
    }
    /// <summary>A section of a fragment with its keyword (`ELSE IF`) and, in <see cref="Item.Text"/>, its condition.</summary>
    private class GuardItem(int row, ItemKind kind, int depth) : Item(row, kind, depth) {
        internal PixelText? Guard;
        /// <summary>A `catch` or `finally`, or another section that is not of an `alt`.</summary>
        internal bool Section;
    }
    private sealed class FrameItem(int row, int depth) : GuardItem(row, ItemKind.BeginFrame, depth) {
        internal ZenUmlFragmentKind Fragment;
        /// <summary>The outermost columns in it, and how many frames in it end at each.</summary>
        internal int LeftColumn = int.MaxValue, RightColumn = -1, LeftDepth, RightDepth, Nesting;
        internal float Left, Right, Tab, TabWidth, TabHeight;
        /// <summary>The width its tab and conditions need.</summary>
        internal float Need;
        /// <summary>The lines between the rows of a par.</summary>
        internal List<float>? Rules;
    }
    private sealed class StyledMessage(int row, int depth, List<PixelTextLine> runs) : Item(row, ItemKind.Message, depth) {
        internal readonly List<PixelTextLine> Runs = runs;
    }
    private readonly MermaidDocument _document;
    private readonly LayoutSettings _options;
    private readonly PixelChart _chart;
    private readonly List<Column> _columns = [];
    private readonly List<Item> _items = [];
    private readonly List<(ZenUmlGroup Group, float Left, float Right, string Label, PixelText Text, float CaptionTop)> _groups = [];
    private readonly int[] _columnOf;
    private readonly int _line, _fill, _border, _background, _actorText;
    /// <summary>Mermaid 13's ZenUML colours (theme/table.ts), every role resolved; the source's <c>zenuml*</c> variables go over them in <see cref="Paint"/>.</summary>
    private readonly ZenUmlThemeRoles _roles;
    private float _width, _bottom, _headerBottom, _iconGap, _tabBottom;
    private int _edges, _frameLevel, _frameLevels;
    /// <summary>The size of 13.0.0's message texts, sequence numbers, tab words, guard keywords and group names.</summary>
    private readonly LabelFont _messageFont, _numberFont, _tabFont, _guardFont, _groupFont;
    /// <summary>The widest a text may be: 13.0.0 wraps none, and an unset width is not a request to.</summary>
    private readonly float _wrapCap, _headerCap;
    /// <summary>A host's margin beyond the usual one.</summary>
    private readonly float _outerMargin;
    private bool _invalidText;
    private readonly ZenUmlConfiguration.ZenUmlSettings _settings;
    private readonly bool _markdown; // markdownAlwaysOn
    private readonly bool _showNumbers;
    private readonly ZenUmlThemeColors _colors;
    private readonly float _actorRadius, _icon;
    private readonly float? _actorStrokeWidth;

    private ZenUmlPixelLayout(MermaidDocument document, in LayoutSettings options, string? caption, int[] columnOf, float unit) {
        _document = document;
        // Without a theme, the default theme's colours.
        _options = options.Theme is null ? options with { Theme = DiagramTheme.Mermaid12 } : options;
        _chart = new(_options, caption);
        LabelFont font = _options.Font;
        _messageFont = font with { Size = font.Size + unit };
        _numberFont = font with { Size = 12 * unit };
        _tabFont = font with { Size = MathF.Max(1, font.Size * 0.7f) };
        _guardFont = font with { Size = MathF.Max(1, MathF.Round(font.Size * 0.85f) * 0.7f) };
        _groupFont = font with { Size = 13 * unit };
        _wrapCap = options.HasWrapWidth ? options.WrapWidth : float.PositiveInfinity;
        _headerCap = MathF.Min(_wrapCap, HeaderMost * unit);
        _outerMargin = MathF.Max(0, options.Margin - 8);
        _columnOf = columnOf;
        _colors = ZenUmlConfiguration.ZenUmlPaint(document, options);
        (float? Radius, float? GlyphBand, float? StrokeWidth) geometry = ZenUmlConfiguration.ZenUmlThemeGeometry(document, options);
        // Every family draws one participant geometry (diagram-zenuml theme/table.ts tokens).
        DiagramTheme theme = _options.Theme!;
        // Mermaid 13 rounds a participant 3.5 px and outlines it 1 px (theme/table.ts geometry tokens).
        _actorRadius = geometry.Radius ?? 3.5f;
        _icon = geometry.GlyphBand is > 0 and var band ? band : IconSize;
        _actorStrokeWidth = geometry.StrokeWidth;
        _roles = ZenUmlThemeRoles.Resolve(theme);
        _line = Paint(PaintRole.Message, _roles.Message.GetValueOrDefault());
        _fill = Paint(PaintRole.ActorFill, _roles.ActorFill.GetValueOrDefault());
        _border = Paint(PaintRole.ActorBorder, _roles.ActorBorder.GetValueOrDefault());
        _background = Paint(PaintRole.FrameFill, _roles.FrameFill.GetValueOrDefault());
        _actorText = Paint(PaintRole.ActorText, _roles.ActorText.GetValueOrDefault());
        _settings = ZenUmlConfiguration.ZenUmlGeometry(document);
        _markdown = ThemeReader.MarkdownAlwaysOn(document);
        _showNumbers = _settings.ShowNumbers ?? true;
    }

    internal static bool Arrange(MermaidDocument document, in LayoutSettings options, string? caption, out PixelSceneBuilder scene, out Vector2 size) {
        int[] columns = ArrayPool<int>.Shared.Rent(document.NodeCount);
        try {
            columns.AsSpan(0, document.NodeCount).Fill(-1);
            // The theme's size for the host's font; a size that the document sets is its own.
            LayoutSettings sized = options with { Font = (options.Theme ?? DiagramTheme.Mermaid12).Tokens.Font(options.Font) };
            var renderer = new ZenUmlPixelLayout(document, ThemeReader.DiagramTypography(document, sized), caption, columns, options.Font.Size / 16);
            bool result = renderer.Run();
            scene = renderer._chart.Scene;
            size = renderer._chart.Size;
            return result;
        }
        finally {
            ArrayPool<int>.Shared.Return(columns);
        }
    }

    private ref ZenUmlStatementData Statement(int row) => ref _document.Table<ZenUmlStatementData>().Items[_document.Row(row).Payload];
    private int ColumnOf(int row) => row < 0 ? 0 : _columnOf[row];
    private SourceSpan ParticipantSource(int row) {
        PooledBuffer<ZenUmlParticipantData> items = _document.Table<ZenUmlParticipantData>().Items;
        ZenUmlParticipantData identity = items[_document.Row(row).Payload];
        ZenUmlParticipantData definition = items[_document.Row(identity.Definition).Payload];
        return _document.Row(definition.LabelOwner > 0 ? definition.LabelOwner : identity.Definition).Span;
    }
    private int Paint(PaintRole role, int fallback) => _colors.Get(role, fallback);

    private bool Fail(SourceSpan span, DiagnosticCode code, in Cap cap = default) {
        _document.Error(span, code, cap);
        return false;
    }
    private bool ValidateText(SourceSpan span) => SceneParser.IsXmlText(_document.Text(span)) || Fail(span, DiagnosticCode.InvalidLabelText);

    /// <summary>What <see cref="Run"/> reads before layout and hands between its stages.</summary>
    private struct RunState {
        internal int Root, Count, GroupCount;
        internal bool ImplicitStarter, CompactHeaders;
        internal string? Title;
        internal List<PixelTextLine>? TitleRuns;
        internal float Gap, HeaderPadding, Wrap;
    }

    private bool Run() {
        var state = new RunState { Root = -1 };
        if (!CountParts(ref state) || state.Root < 0 || !ReadTitle(ref state))
            return false;
        int total = state.Count + (state.ImplicitStarter ? 1 : 0);
        state.CompactHeaders = state.GroupCount == 0 && _options.Font.Face is null
            && !_settings.ActorMargin.HasValue && _options.NodeSpacing == 50 && _options.Padding == 10
            && _options.Width is float headerHost
            && (total * 56) + (Math.Max(0, total - 1) * 18) + ((_outerMargin + 29) * 2) > headerHost;
        if (state.Count == 0 && !HasStatements()) {
            _bottom = Begin(state.Title, state.TitleRuns);
            _width = MathF.Max(1, MathF.Max(_options.Margin * 2, TabRight));
            if (_tabBottom > 0)
                DrawFrame();
            return _chart.Finish(_width, MathF.Max(1, _bottom + _options.Margin));
        }
        state.Gap = _settings.ActorMargin is float margin ? MathF.Max(10, margin) : (_options.NodeSpacing == 50 ? ColumnGap : _options.NodeSpacing);
        state.HeaderPadding = state.CompactHeaders ? 8 : HeaderPad;
        _iconGap = state.CompactHeaders ? 4 : 8;
        state.Wrap = _headerCap;
        if (_options.Width is float available)
            state.Wrap = MathF.Min(state.Wrap, MathF.Max(_options.Font.Size * 5, ((available - (_options.Margin * 2) - (state.Gap * (total - 1))) / Math.Max(1, total)) - 24));
        int statements = 0;
        if (!AddColumns(in state) || _invalidText || !Walk(state.Root, 0, string.Empty, ref statements) || _invalidText)
            return false;
        FitHeaders(ref state);
        float titleTop = Begin(state.Title, state.TitleRuns);
        if (_tabBottom == 0 && state.GroupCount > 0) // the names of groups stand below the tab else
            titleTop += GroupRise - 0.5f;
        foreach (Item item in _items) {
            if (item.Kind == ItemKind.Message) {
                item.NumberText = Measured(item.Number);
                item.Text = Wrapped(item.Label, (item as StyledMessage)?.Runs, _messageFont, _wrapCap);
            }
        }

        PlaceColumns();
        float tallest = 0;
        foreach (Column column in _columns)
            tallest = MathF.Max(tallest, column.Height);
        _headerBottom = titleTop + PlaceGroups() + tallest;
        foreach (Column column in _columns)
            column.Top = _headerBottom - column.Height;
        LayoutItems();
        if (_invalidText)
            return false;
        LayoutEdges();
        _width = MathF.Max(_width, TabRight);
        float height = _bottom, lifelineBottom = height - 1, mirrorTop = height - Foot + 12;
        if (_settings.MirrorActors is true)
            height = mirrorTop + tallest + 12;
        _bottom = height + _outerMargin - _options.Margin; // Finish adds the margin
        const float integerPixelLimit = 2147483648f;
        if (!(_width >= 0 && _width < integerPixelLimit && _bottom >= 0 && _bottom + _options.Margin < integerPixelLimit))
            return MermaidLimits.FailSize(_document, _document.Row(state.Root).Span);
        DrawFrame();
        DrawGroups(groupTop: titleTop - GroupRise);
        foreach (Item item in _items) {
            if (item is FrameItem frame)
                Frame(frame);
        }

        DrawLifelines(state.Root, lifelineBottom, mirrorTop);
        DrawActivations();
        DrawItems();
        DrawHeaders(mirrorTop);
        return _chart.Finish(_width, _bottom + _options.Margin);
    }

    /// <summary>Finds the diagram row and counts canonical participants and groups against <see cref="PixelLayoutOptions.MaxNodes"/>.</summary>
    private bool CountParts(ref RunState state) {
        foreach (ZenUmlDiagram diagram in _document.Descendants<ZenUmlDiagram>()) {
            state.Root = diagram.Node.Index;
            state.ImplicitStarter = diagram.HasImplicitStarter;
        }
        foreach (ZenUmlParticipant participant in _document.Descendants<ZenUmlParticipant>()) {
            if (!participant.IsCanonical)
                continue;
            if (++state.Count > _options.MaxNodes)
                return Fail(participant.NameSpan, DiagnosticCode.TooManyNodes, Cap.Nodes(_options.MaxNodes, "participants and groups", host: true));
        }
        foreach (ZenUmlGroup group in _document.Descendants<ZenUmlGroup>()) {
            if (!ValidateText(group.LabelSpan))
                return false;
            ref ZenUmlGroupData data = ref group.Node.Data<ZenUmlGroupData>();
            if (ZenUmlText.GroupLabelLength(_document, data.LabelStart, data.LabelCount) > _options.MaxLabelLength)
                return Fail(group.LabelSpan, DiagnosticCode.TextTooLong, Cap.Length(_options.MaxLabelLength, "A label", host: true));
            else if (++state.GroupCount + state.Count > _options.MaxNodes)
                return Fail(group.Node.Span, DiagnosticCode.TooManyNodes, Cap.Nodes(_options.MaxNodes, "participants and groups", host: true));
        }
        // Someone enters a fragment that names nobody: Mermaid 13 draws its starter (diagram-zenuml/src/parser/builder.ts origin).
        if (state.Count == 0) {
            foreach (ZenUmlStatement statement in _document.Descendants<ZenUmlStatement>())
                state.ImplicitStarter |= statement.Kind == ZenUmlStatementKind.Fragment;
        }
        return true;
    }

    /// <summary>Reads the caption: a body <c>title</c> line with its markup and entities, else the front-matter title.</summary>
    private bool ReadTitle(ref RunState state) {
        bool hasTitle = _document.TryGetTitle(out SourceSpan titleSpan);
        if (!ValidateText(titleSpan))
            return false;
        bool hasBodyTitle = false;
        foreach (Title body in _document.Descendants<Title>()) {
            hasBodyTitle = true;
            break;
        }
        state.Title = hasTitle && !hasBodyTitle ? _chart.Caption : null;
        if (state.Title is { } caption && _options.CaptionRuns(caption) is null)
            state.Title = Emoji(caption);
        if (hasBodyTitle) {
            ReadOnlySpan<char> raw = _document.Text(titleSpan);
            if (raw.Contains('['))
                raw = Emoji(raw.ToString());
            bool markdown = MermaidLabelText.TakeMarkdownString(ref raw, unquote: false) || _markdown;
            LabelWarnings.Check(_document, titleSpan, raw, markdown);
            if (markdown || raw.IndexOfAny('<', '\t') >= 0) { // reads written breaks itself
                state.TitleRuns = ReadMarkup(raw.ToString().AsMemory(), titleSpan, markdown, out string text);
                state.Title = text;
                if (_invalidText)
                    return false;
                if (state.TitleRuns is not null && !HasStyledRuns(state.TitleRuns))
                    state.TitleRuns = null;
            }
            else if (raw.IndexOfAny('&', '#') >= 0) {
                state.Title = SyntaxReader.Folded(MermaidText.Decode(raw));
                if (!SceneParser.IsXmlText(state.Title))
                    return Fail(titleSpan, DiagnosticCode.InvalidLabelText);
            }
            else {
                state.Title = SyntaxReader.Folded(MermaidText.ReadBreaks(raw.ToString()));
            }
        }
        return !(state.Title?.Length > _options.MaxLabelLength) || Fail(titleSpan, DiagnosticCode.TextTooLong, Cap.Length(_options.MaxLabelLength, "A title", host: true));
    }

    private bool HasStatements() {
        for (int row = 1; row < _document.NodeCount; row++) {
            if (_document.Row(row).Kind == SyntaxKind.ZenUmlStatement)
                return true;
        }
        return false;
    }

    /// <summary>Adds the external caller or placeholder column, then one measured column per canonical participant.</summary>
    private bool AddColumns(in RunState state) {
        if (state.ImplicitStarter)
            _columns.Add(new Column { Row = -1, Id = string.Empty, Label = string.Empty, Text = Text(string.Empty, state.Wrap), Kind = ZenUmlParticipantKind.Starter, Width = HeaderWidth, Height = HeaderHeight, Slot = HeaderWidth + state.Gap });
        else if (state.Count == 0)
            _columns.Add(new Column { Row = -2, Id = string.Empty, Label = string.Empty, Text = Text(string.Empty, state.Wrap), Width = 200, Slot = 200 });
        foreach (ZenUmlParticipant participant in _document.Descendants<ZenUmlParticipant>()) {
            if (participant.IsCanonical && !AddColumn(participant, in state))
                return false;
        }
        return true;
    }

    /// <summary>Measures a participant's label and caption, sizes its header for its kind, and adds its column.</summary>
    private bool AddColumn(ZenUmlParticipant participant, in RunState state) {
        if (!ValidateText(participant.NameSpan) || !ValidateText(participant.LabelSpan)
            || !ValidateText(participant.InstanceSpan) || !ValidateText(participant.LabelInstanceSpan)
            || !ValidateText(participant.StereotypeSpan) || !ValidateText(participant.ShortcodeSpan)) {
            return false;
        }

        if ((long)ZenUmlText.IdentityLength(_document, participant.LabelSpan, participant.LabelInstanceSpan) + participant.ShortcodeSpan.Length + (participant.ShortcodeSpan.IsEmpty ? 0 : 1) > _options.MaxLabelLength
            || (long)participant.AnnotatorSpan.Length + participant.StereotypeSpan.Length > _options.MaxLabelLength) {
            return Fail(participant.LabelSpan, DiagnosticCode.TextTooLong, Cap.Length(_options.MaxLabelLength, "A label", host: true));
        }
        // Naming a typed participant as the starter keeps its icon, not its other shapes (diagram-zenuml layout/columns.ts visualParticipant).
        ZenUmlParticipantKind kind = participant.Kind;
        if (kind == ZenUmlParticipantKind.Starter && !participant.AnnotatorSpan.IsEmpty
            && ZenUmlSyntaxParser.Kind(_document.Text(participant.AnnotatorSpan)) is var typed && HasIcon(typed)) {
            kind = typed;
        }

        string id = participant.GetNameText();
        string label = participant.Label.SequenceEqual(participant.Name)
            && participant.LabelInstanceSpan == participant.InstanceSpan
            && ZenUmlText.ShouldDecodeValue(_document, participant.LabelSpan) == ZenUmlText.ShouldDecodeValue(_document, participant.NameSpan)
            ? id : participant.GetLabelText();
        label = Emoji(MermaidText.ReadBreaks(label));
        if (!participant.ShortcodeSpan.IsEmpty)
            label = ZenUmlShortcodes.Head(_document.Text(participant.ShortcodeSpan), label, _options.ForPicture ? _options.Font : null);
        float participantWrap = HeaderWrapWidth(label, _options.Font,
            state.CompactHeaders && !participant.Width.HasValue ? MathF.Max(20, _options.Font.Size * 2.5f) : state.Wrap);
        PixelText text = Text(ref label, participantWrap, span: participant.LabelSpan, keepWords: true);
        string caption = participant.StereotypeSpan.IsEmpty ? string.Empty
            : string.Create(CultureInfo.InvariantCulture, $"«{_document.Text(participant.StereotypeSpan)}»");
        if (kind is ZenUmlParticipantKind.Participant or ZenUmlParticipantKind.Cloud && !participant.AnnotatorSpan.IsEmpty) {
            caption = caption.Length == 0 ? string.Create(CultureInfo.InvariantCulture, $"@{_document.Text(participant.AnnotatorSpan)}")
                : string.Create(CultureInfo.InvariantCulture, $"{caption}\n@{_document.Text(participant.AnnotatorSpan)}");
        }

        if (caption.Length > _options.MaxLabelLength)
            return Fail(participant.Node.Span, DiagnosticCode.TextTooLong, Cap.Length(_options.MaxLabelLength, "A label", host: true, caption.Length));
        caption = Emoji(MermaidText.ReadBreaks(caption));
        List<PixelTextLine>? captionRuns = ReadMarkup(ref caption, participant.StereotypeSpan);
        LabelFont captionFont = _options.Font;
        float captionWrap = HeaderWrapWidth(caption, captionFont,
            state.CompactHeaders && !participant.Width.HasValue ? MathF.Max(20, captionFont.Size * 2.5f) : state.Wrap);
        if (captionRuns is not null && captionWrap < _headerCap)
            captionWrap = MathF.Min(_headerCap, MathF.Max(captionWrap, StyledWordWidth(captionRuns, captionFont) + 1));
        PixelText? captionText = caption.Length == 0 ? null : captionRuns is null ? _chart.WrapBounded(caption, captionFont, captionWrap)
            : new PixelText(captionRuns, captionFont, captionWrap, false, breakLongWords: true);
        float textHeight = text.Size.Y + (captionText?.Size.Y ?? 0);
        float icon = HasIcon(kind) ? _icon : 0;
        float width = MathF.Max(MathF.Max(HeaderWidth, participant.Width ?? 0), LabelWidth(text, captionText, icon) + (participant.Width.HasValue ? HeaderPad : state.HeaderPadding));
        // An authored width, a shape or an icon of the host's size takes its own; a host's distance is between the boxes.
        float slot = participant.Width.HasValue || (icon != 0 && icon != IconSize) || _options.NodeSpacing != 50
            ? width : MathF.Max(HeaderWidth, MathF.Max(MathF.Round(text.Size.X, MidpointRounding.AwayFromZero) + (icon > 0 ? 40 : 0), MathF.Round(captionText?.Size.X ?? 0)));
        float height = MathF.Max(HeaderHeight, MathF.Max(icon, textHeight) + 4) + (kind == ZenUmlParticipantKind.Collections && textHeight > HeaderHeight - CardOffset ? CardOffset : 0);
        _columnOf[participant.Node.Index] = _columns.Count;
        _columns.Add(new Column {
            Row = participant.Node.Index,
            Id = id,
            Label = label,
            Text = text,
            Caption = captionText,
            Kind = kind,
            Width = width,
            Height = height,
            Slot = MathF.Max(slot + state.Gap, width + MathF.Min(state.Gap, 4)),
            Icon = icon,
            Fill = Color(participant.ColorSpan, _fill),
            CreatedBy = participant.TryGetCreation(out ZenUmlStatement creation) && Statement(creation.Node.Index).From != participant.Node.Index ? creation.Node.Index : -1,
        });
        return true;
    }

    private static bool HasIcon(ZenUmlParticipantKind kind) => kind is ZenUmlParticipantKind.Actor or ZenUmlParticipantKind.Boundary
        or ZenUmlParticipantKind.Control or ZenUmlParticipantKind.Entity or ZenUmlParticipantKind.Database;

    /// <summary>The icon with its room, and the wider of the name and the caption.</summary>
    private static float LabelWidth(PixelText text, PixelText? caption, float icon) =>
        MathF.Max(text.Size.X, caption?.Size.X ?? 0) + (icon > 0 ? icon + IconPad : 0);

    /// <summary>Narrows headers without an authored width, and the gap between them, when they overflow the host width.</summary>
    private void FitHeaders(ref RunState state) {
        if (_options.Width is not float hostWidth)
            return;
        float headers = 0;
        foreach (Column column in _columns)
            headers += column.Width;
        float room = Room(hostWidth);
        if (!(headers + (state.Gap * (_columns.Count - 1)) > room))
            return;
        float least = state.CompactHeaders ? LeastHeader(in state, room) : 56;
        foreach (ZenUmlParticipant participant in _document.Descendants<ZenUmlParticipant>()) {
            if (!participant.IsCanonical || participant.Width.HasValue)
                continue;
            Column column = _columns[ColumnOf(participant.Node.Index)];
            float measured = MathF.Max(least, LabelWidth(column.Text, column.Caption, column.Icon) + state.HeaderPadding);
            float compact = MathF.Min(column.Width, measured);
            headers -= column.Width - compact;
            column.Width = compact;
        }
        if (!_settings.ActorMargin.HasValue && _options.NodeSpacing == 50 && _columns.Count > 1)
            state.Gap = state.CompactHeaders ? 4 : Math.Clamp((room - headers) / (_columns.Count - 1), MathF.Min(18, state.Gap), state.Gap);
        foreach (Column column in _columns)
            column.Slot = column.Width + state.Gap;
    }

    /// <summary>The width that headers of short names keep where many share a narrow host: 50, or down to 30 where that makes the drawing narrower, and so its text larger.</summary>
    private float LeastHeader(in RunState state, float room) {
        const float most = 50, step = 4;
        float least = most;
        for (; least > 30; least -= step) {
            float width = 4 * (_columns.Count - 1);
            foreach (Column column in _columns)
                width += MathF.Max(least, LabelWidth(column.Text, column.Caption, column.Icon) + state.HeaderPadding);
            if (width <= room)
                break;
        }
        return least;
    }

    /// <summary>Spans each group across its members' columns and stacks overlapping captions; returns the room that captions need beyond one line.</summary>
    private const float GroupPad = 2.5f, GroupRise = 20.5f, GroupCaption = 8.5f;
    /// <summary>What <see cref="GroupRise"/> has room for: a line of the caption at the default size, or a smaller one.</summary>
    private float GroupLine => MathF.Min(_groupFont.LineHeight, 15);
    private float PlaceGroups() {
        float groupHeight = 0;
        foreach (ZenUmlGroup group in _document.Descendants<ZenUmlGroup>()) {
            float left = float.PositiveInfinity, right = 0;
            // Membership belongs to each declaration. A later declaration in
            // another group changes the effective participant, not this group.
            foreach (ZenUmlParticipant participant in group.Node.Children<ZenUmlParticipant>()) {
                Column column = _columns[ColumnOf(participant.Canonical.Node.Index)];
                left = MathF.Min(left, column.X - (column.Width / 2) - GroupPad);
                right = MathF.Max(right, column.X + (column.Width / 2) + GroupPad);
            }
            if (!float.IsFinite(left))
                continue;
            string label = Emoji(group.GetLabelText());
            List<PixelTextLine>? runs = ReadMarkup(ref label, group.LabelSpan);
            PixelText text = Wrapped(label, runs, _groupFont, right - left - 16);
            float captionTop = 0;
            float captionLeft = (left + right - text.Size.X) / 2;
            foreach ((ZenUmlGroup Group, float Left, float Right, string Label, PixelText Text, float CaptionTop) previous in _groups) {
                float previousLeft = (previous.Left + previous.Right - previous.Text.Size.X) / 2;
                if (captionLeft < previousLeft + previous.Text.Size.X + 8
                    && captionLeft + text.Size.X + 8 > previousLeft) {
                    captionTop = MathF.Max(captionTop, previous.CaptionTop + previous.Text.Size.Y + 8);
                }
            }
            _groups.Add((group, left, right, label, text, captionTop));
            groupHeight = MathF.Max(groupHeight, captionTop + text.Size.Y - GroupLine);
        }
        return groupHeight;
    }

    /// <summary>
    /// Mermaid 13 draws every ZenUML diagram in a frame (render/frame-tab.ts): its background in zenumlFrameBkg, outlined 1 px in
    /// zenumlFrameBorder with 4 px corners, under everything else.
    /// </summary>
    private void DrawFrame() {
        float width = MathF.Max(_width, _chart.TitleWidth + (_options.Margin * 2)), height = _bottom + _options.Margin;
        _chart.Fill(0, 0, width, height, _background, radius: 4);
        int border = Paint(PaintRole.FrameBorder, _roles.FrameBorder.GetValueOrDefault());
        _chart.Outline(0.5f, 0.5f, width - 1, height - 1, border, PixelScene.LinePixel, 4);
        if (_tabBottom > 0) { // the frame draws the tab's top and left edges
            float right = _chart.TitleWidth + 8 + TabCut + 0.5f, bottom = _tabBottom - 0.5f;
            _chart.Scene.StrokePolyline([new(right, 1), new(right, bottom - TabCut), new(right - TabCut, bottom), new(1, bottom)], border, PixelScene.LinePixel, false);
        }
    }

    /// <summary>The colour of the last group that holds all of the stretch, or -1.</summary>
    private int GroupUnder(float left, float right) {
        for (int i = _groups.Count - 1; i >= 0; i--) {
            (ZenUmlGroup group, float groupLeft, float groupRight, string _, PixelText _, float _) = _groups[i];
            if (left >= groupLeft + _left - 0.5f && right <= groupRight + _left + 0.5f && Color(group.ColorSpan, -1) is >= 0 and int fill)
                return fill;
        }
        return -1;
    }

    /// <summary>The ground of a message's words: the colour of the group they are wholly in, else the frame's, painted behind them.</summary>
    private int Under(float left, float right) => GroupUnder(left, right) is >= 0 and int fill ? fill : _background;

    /// <summary>
    /// The colour of words or of a lifeline on this stretch: <paramref name="ink"/>, or the one of black and white that reads better where
    /// a group's colour would hide it (13.0.0 render/group-ink.ts).
    /// </summary>
    private int InkOn(int ink, float left, float right) => GroupUnder(left, right) is >= 0 and int fill ? PixelChart.ReadableOn(ink, fill) : ink;

    /// <summary>
    /// The colour of an arrow on this stretch, as <see cref="InkOn"/>; where it leaves a group that would hide it, it keeps its colour and
    /// <paramref name="edge"/> is that of the 1 px edge it gets above and below, else -1.
    /// </summary>
    private int ArrowInk(float left, float right, out int edge) {
        edge = -1;
        for (int i = _groups.Count - 1; i >= 0; i--) {
            (ZenUmlGroup group, float groupLeft, float groupRight, string _, PixelText _, float _) = _groups[i];
            (groupLeft, groupRight) = (groupLeft + _left - 0.5f, groupRight + _left + 0.5f);
            if (left >= groupRight || right <= groupLeft || Color(group.ColorSpan, -1) is not (>= 0 and int fill))
                continue;
            bool inside = left >= groupLeft && right <= groupRight;
            if (PixelChart.ReadableOn(_line, fill, 3) is int ink && ink != _line) {
                if (inside)
                    return ink;
                edge = ink;
                return _line;
            }
            if (inside)
                break;
        }
        return _line;
    }

    /// <summary>Paints participant groups behind everything else, then their captions above later backgrounds.</summary>
    private void DrawGroups(float groupTop) {
        int groupPartStart = _chart.Scene.PartCount;
        float bottom = _bottom + _options.Margin - 0.5f;
        foreach ((ZenUmlGroup group, float groupLeft, float groupRight, string? label, PixelText _, float _) in _groups) {
            float left = groupLeft + _left, right = groupRight + _left;
            // Mermaid 13 fills a group only in its own colour and outlines it in the frame border, dashed and with square corners (render/core-group.ts).
            int fill = Color(group.ColorSpan, -1);
            if (fill >= 0)
                _chart.Fill(left, groupTop, right - left, bottom - groupTop, fill);
            _chart.Outline(left, groupTop, right - left, bottom - groupTop, Paint(PaintRole.FrameBorder, _roles.FrameBorder.GetValueOrDefault()), PixelScene.LinePixel, pattern: s_group);
            int part = _chart.Scene.Part(ScenePartKind.Group, string.Empty, label, sourceSpan: group.Node.Span, ast: Nth("g:"));
            _chart.Scene.Area(part, new(left, groupTop), new(right, bottom));
        }
        // Later overlapping backgrounds must not paint over a caption or steal
        // its source-navigation target.
        int groupPart = groupPartStart;
        foreach ((ZenUmlGroup group, float left, float right, string _, PixelText? text, float captionTop) in _groups) {
            float center = ((left + right) / 2) + _left, top = groupTop + GroupRise - GroupCaption - (GroupLine / 2) + captionTop;
            Draw(text, center, top, Color(group.ColorSpan, -1) is >= 0 and int fill ? PixelChart.ReadableContrast(fill) : _actorText, GeometryAnchor.Middle);
            if (text.Size.X > 0 && text.Size.Y > 0)
                _chart.Scene.Area(groupPart, new(center - (text.Size.X / 2), top), new(center + (text.Size.X / 2), top + text.Size.Y));
            groupPart++;
        }
    }

    /// <summary>Adds each column's scene part and dashed lifeline; a created participant's starts at the box its message makes.</summary>
    private void DrawLifelines(int root, float lifelineBottom, float mirrorTop) {
        for (int i = 0; i < _columns.Count; i++) {
            Column column = _columns[i];
            if (column.Row == -2)
                continue;
            SourceSpan span = column.Row >= 0
                ? ParticipantSource(column.Row)
                : _document.Table<ZenUmlDiagramData>().Items[_document.Row(root).Payload].Keyword;
            column.Part = _chart.Scene.Part(column.Row < 0 ? ScenePartKind.Group : ScenePartKind.Node, column.Id,
                column.Row < 0 ? "External caller" : column.Label, sourceSpan: span, authoredId: column.Row >= 0,
                ast: AstNames.On && column.Row < 0 ? new(null, "_STARTER_") : null);
            _chart.Scene.Area(column.Part, new(column.X - (column.Width / 2), column.Top), new(column.X + (column.Width / 2), column.Top + column.Height));
            float end = _settings.MirrorActors is true && column.Row >= 0 ? mirrorTop : lifelineBottom;
            _chart.Scene.StrokeLine(new(column.X + 0.5f, column.Top + column.Height + 5), new(column.X + 0.5f, end),
                InkOn(Paint(PaintRole.Lifeline, _roles.Lifeline.GetValueOrDefault()), column.X + 0.5f, column.X + 0.5f), PixelScene.LinePixel, (5, 5));
        }
    }

    /// <summary>The frames round the item that is drawn.</summary>
    private readonly List<FrameItem> _open = [];

    /// <summary>Draws messages, frame captions, branches, references, dividers and comments in source order.</summary>
    private void DrawItems() {
        foreach (Item item in _items) {
            switch (item.Kind) {
                case ItemKind.Message:
                    Message(item);
                    break;
                case ItemKind.BeginFrame:
                    FrameCaption((FrameItem)item);
                    _open.Add((FrameItem)item);
                    break;
                case ItemKind.EndFrame:
                    _open.RemoveAt(_open.Count - 1);
                    break;
                case ItemKind.Branch:
                    Branch((GuardItem)item);
                    break;
                case ItemKind.Reference:
                    Reference(item);
                    break;
                case ItemKind.Divider:
                    Divider(item);
                    break;
                case ItemKind.Comment:
                    Comment(item);
                    break;
            }
        }
    }

    /// <summary>Draws each participant header on top, and again at the bottom when actors are mirrored.</summary>
    private void DrawHeaders(float mirrorTop) {
        foreach (Column column in _columns) {
            if (column.Row != -2) {
                Header(column);
                if (_settings.MirrorActors is true && column.Row >= 0) {
                    float originalTop = column.Top;
                    column.Top = mirrorTop;
                    Header(column);
                    _chart.Scene.Area(column.Part, new(column.X - (column.Width / 2), column.Top), new(column.X + (column.Width / 2), column.Top + column.Height));
                    column.Top = originalTop;
                }
            }
        }
    }

    /// <summary>
    /// A label with its shortcodes as emoji, which every label but a comment and a reference's title has (Mermaid 13 draws those two
    /// as written). It comes before the markup is read, as there.
    /// </summary>
    private string Emoji(string text) => ZenUmlShortcodes.Resolve(text, _options.ForPicture ? _options.Font : null);

    private PixelText Text(string text, float width) => Text(ref text, width);
    private PixelText Text(ref string text, float width, SourceSpan span = default, bool keepWords = false) {
        List<PixelTextLine>? runs = ReadMarkup(ref text, span);
        if (keepWords && runs is not null && width < _headerCap)
            width = MathF.Min(_headerCap, MathF.Max(width, StyledWordWidth(runs, _options.Font) + 1));
        return Wrapped(text, runs, _options.Font, width);
    }
    private PixelText Wrapped(string text, List<PixelTextLine>? runs, in LabelFont font, float width) =>
        runs is null ? _chart.WrapBounded(text, font, MathF.Max(20, width))
            : new PixelText(runs, font, MathF.Max(20, width), false, breakLongWords: true);
    /// <summary>Draws a text on lines of its own font's height.</summary>
    private void Draw(PixelText text, float x, float top, int color, GeometryAnchor anchor = GeometryAnchor.Start) =>
        _chart.Block(text, x, top, anchor, color, lineHeight: text.Font.LineHeight);
    /// <summary>Draws a text whose last line stands on <paramref name="baseline"/>; returns its top.</summary>
    private float DrawOn(PixelText text, float x, float baseline, int color, GeometryAnchor anchor = GeometryAnchor.Start) {
        float top = baseline - text.Font.Ascent - ((text.Lines.Count - 1) * text.Font.LineHeight);
        Draw(text, x, top, color, anchor);
        return top;
    }
    private List<PixelTextLine>? ReadMarkup(ref string text, SourceSpan span, bool plain = false) {
        ReadOnlySpan<char> inner = text;
        bool markdown = _markdown && !plain;
        if (!plain && MermaidLabelText.TakeMarkdownString(ref inner, unquote: false)) {
            text = inner.ToString();
            markdown = true;
        }
        LabelWarnings.Check(_document, span.IsEmpty ? _document.Root.Span : span, text, markdown || plain);
        bool markup = markdown || text.AsSpan().IndexOfAny('<', '&', '\t') >= 0;
        if (!markup) {
            for (int at = text.IndexOf('#'); at >= 0 && at < text.Length;) {
                if (MermaidText.HashEntityLength(text.AsSpan(at)) > 0) {
                    markup = true;
                    break;
                }
                int next = text.AsSpan(at + 1).IndexOf('#');
                at = next < 0 ? -1 : at + next + 1;
            }
        }

        if (!markup)
            return null;
        List<PixelTextLine>? runs = ReadMarkup(text.AsMemory(), span, markdown, out string drawn);
        text = drawn;
        return runs;
    }
    private List<PixelTextLine>? ReadMarkup(ReadOnlyMemory<char> memory, SourceSpan span, bool markdown, out string plain) =>
        (markdown ? RichLabel.TryReadZenUmlMarkdown(memory, out List<PixelTextLine>? runs, out plain) : RichLabel.TryReadZenUml(memory, out runs, out plain)) ? Checked(runs, span, ref plain) : Checked(null, span, ref plain);
    /// <summary>Reads a comment, which may hold Markdown.</summary>
    private List<PixelTextLine>? ReadMarkdown(ref string text, SourceSpan span) {
        LabelWarnings.Check(_document, span.IsEmpty ? _document.Root.Span : span, text, markdown: true);
        List<PixelTextLine>? runs = RichLabel.TryReadZenUmlMarkdown(text.AsMemory(), out List<PixelTextLine>? lines, out string plain) ? lines : null;
        text = plain;
        return Checked(runs, span, ref text);
    }
    private List<PixelTextLine>? Checked(List<PixelTextLine>? runs, SourceSpan span, ref string plain) {
        if (!SceneParser.IsXmlText(plain)) {
            _invalidText = true;
            _document.Error(span.IsEmpty ? _document.Root.Span : span, DiagnosticCode.InvalidLabelText);
            plain = string.Empty;
            return null;
        }
        return runs;
    }
    /// <summary>
    /// Sets the title in the tab at the frame's top left (Mermaid 13 layout/frame-tab.ts diagramTitleTab), a taller one for several
    /// lines or a larger font, and returns where the participants start. Without a title no room is kept for the tab.
    /// </summary>
    private float Begin(string? title, List<PixelTextLine>? runs) {
        float top = _chart.Begin(title, bold: false, color: _actorText, runs: runs,
            wrapWidth: _options.Width is float host ? MathF.Max(40, host - MathF.Max(_options.Margin * 2, (TabTextLeft * 2) + TabCut)) : float.PositiveInfinity);
        if (_chart.TitleWidth <= 0)
            return top;
        float height = top - (_options.Margin * 2);
        _tabBottom = MathF.Max(TabBottom, height + 1);
        _chart.PlaceTitle(TabTextLeft, (_tabBottom - 0.5f) / 2);
        return _tabBottom + TabGap;
    }
    /// <summary>The narrowest frame that holds the title tab; 0 without a title.</summary>
    private float TabRight => _tabBottom > 0 ? MathF.Ceiling(_chart.TitleWidth + 8 + TabCut) + 2 : 0;
    private static bool HasStyledRuns(List<PixelTextLine> lines) {
        foreach (PixelTextLine line in lines) {
            foreach (PixelTextRun run in line.Runs) {
                if (run.Styled)
                    return true;
            }
        }

        return false;
    }
    private string Source(SourceSpan span) => _document.Text(span).ToString();

    private float HeaderWrapWidth(ReadOnlySpan<char> text, LabelFont font, float preferred) {
        if (preferred >= _headerCap || text.IndexOfAny(s_messageMarkup) >= 0)
            return MathF.Min(_headerCap, preferred);
        float width = preferred;
        while (!text.IsEmpty) {
            int end = text.IndexOfAny(' ', '\r', '\n');
            ReadOnlySpan<char> word = end < 0 ? text : text[..end];
            width = MathF.Max(width, font.Measure(word) + 1);
            if (end < 0)
                break;
            text = text[(end + 1)..];
        }
        return MathF.Min(_headerCap, width);
    }

    /// <summary>
    /// Adds the items of a block. As in Mermaid, every statement counts in <paramref name="count"/>, also a divider, which shows
    /// no number; the statements of a call are numbered below its number, and those of a fragment's sections count on.
    /// </summary>
    private bool Walk(int parent, int depth, string path, ref int count) {
        if (depth > _options.MaxDepth)
            return Fail(_document.Row(parent).Span, DiagnosticCode.NestingTooDeep, Cap.Depth(_options.MaxDepth, "Blocks", host: true));
        for (int row = _document.Row(parent).FirstChild; row >= 0; row = _document.Row(row).NextSibling) {
            if (_document.Row(row).Kind != SyntaxKind.ZenUmlStatement)
                continue;
            ref ZenUmlStatementData statement = ref Statement(row);
            string? number = Number(path, ++count);
            if (!ValidateText(statement.Label) || !ValidateText(ZenUmlShortcodes.Before(_document, statement.Label))
                || !ValidateText(statement.Method) || !ValidateText(ZenUmlShortcodes.Before(_document, statement.Method)) || !ValidateText(statement.Arguments)
                || !ValidateText(statement.Assignee) || !ValidateText(statement.AssigneeType) || !ValidateText(statement.Comment)
                || !ValidateText(statement.AdditionalComment)) {
                return false;
            }

            int commentLength = ZenUmlText.CommentLength(_document.Text(statement.Comment));
            if (commentLength > _options.MaxLabelLength)
                return Fail(statement.Comment, DiagnosticCode.TextTooLong, Cap.Length(_options.MaxLabelLength, "A comment", host: true, commentLength));
            if (!statement.AdditionalComment.IsEmpty
                && (long)commentLength + 1 + ZenUmlText.CommentLength(_document.Text(statement.AdditionalComment)) > _options.MaxLabelLength) {
                return Fail(statement.AdditionalComment, DiagnosticCode.TextTooLong, Cap.Length(_options.MaxLabelLength, "A comment", host: true));
            }

            int labelLength = statement.Kind is ZenUmlStatementKind.Fragment or ZenUmlStatementKind.Reference
                ? ZenUmlText.LabelLength(_document, statement.Label) : statement.Label.Length;
            if (labelLength + (statement.Kind == ZenUmlStatementKind.Fragment ? (long)ZenUmlText.PrefixLength(_document, statement.Label) : 0) > _options.MaxLabelLength)
                return Fail(statement.Label, DiagnosticCode.TextTooLong, Cap.Length(_options.MaxLabelLength, "A label", host: true));
            if (!statement.Comment.IsEmpty) {
                int anchor = CommentColumn(row, statement);
                _items.Add(new(row, ItemKind.Comment, depth) {
                    Label = MermaidText.ReadBreaks(ZenUmlText.Comment(_document, statement.Comment, statement.AdditionalComment)),
                    From = anchor,
                    To = anchor,
                    Sender = statement.Kind is ZenUmlStatementKind.Reference or ZenUmlStatementKind.Fragment or ZenUmlStatementKind.Divider ? -1 : ColumnOf(statement.From),
                });
            }
            if (statement.Kind == ZenUmlStatementKind.Fragment) {
                int begin = _items.Count;
                _frameLevels = Math.Max(_frameLevels, ++_frameLevel);
                _items.Add(new FrameItem(row, depth) { From = begin, To = FrameCaller(row), Number = number, Fragment = statement.Fragment });
                bool first = true;
                int inner = 0;
                for (int section = _document.Row(row).FirstChild; section >= 0; section = _document.Row(section).NextSibling) {
                    if (_document.Row(section).Kind != SyntaxKind.ZenUmlSection)
                        continue;
                    ref ZenUmlSectionData data = ref _document.Table<ZenUmlSectionData>().Items[_document.Row(section).Payload];
                    if (!ValidateText(data.Label) || !ValidateText(ZenUmlShortcodes.Before(_document, data.Label)))
                        return false;
                    if ((long)ZenUmlText.LabelLength(_document, data.Label) + ZenUmlText.PrefixLength(_document, data.Label) > _options.MaxLabelLength)
                        return Fail(data.Label, DiagnosticCode.TextTooLong, Cap.Length(_options.MaxLabelLength, "A label", host: true));
                    if (!first) {
                        string keyword = data.Kind switch {
                            ZenUmlSectionKind.ElseIf => "else if",
                            ZenUmlSectionKind.Else => "else",
                            ZenUmlSectionKind.Catch => "catch",
                            ZenUmlSectionKind.Finally => "finally",
                            _ => Source(data.Keyword),
                        };
                        string label = ZenUmlText.GuardLabel(_document, keyword, data.Label);
                        _items.Add(new GuardItem(section, ItemKind.Branch, depth) { Label = label, Match = begin });
                    }
                    if (!Walk(section, depth + 1, number ?? string.Empty, ref inner))
                        return false;
                    first = false;
                }
                _frameLevel--;
                _items[begin].Match = _items.Count;
                _items.Add(new(row, ItemKind.EndFrame, depth) { Match = begin });
            }
            else if (statement.Kind is ZenUmlStatementKind.Reference or ZenUmlStatementKind.Divider) {
                if (statement.Kind == ZenUmlStatementKind.Reference)
                    _frameLevels = Math.Max(_frameLevels, _frameLevel + 1);
                _items.Add(new(row, statement.Kind == ZenUmlStatementKind.Reference ? ItemKind.Reference : ItemKind.Divider, depth) {
                    Number = statement.Kind == ZenUmlStatementKind.Reference ? number : null,
                    Label = statement.Kind == ZenUmlStatementKind.Reference ? MermaidText.ReadBreaks(ZenUmlText.Label(_document, statement.Label)) : Source(statement.Label)
                });
            }
            else {
                if (++_edges > _options.MaxEdges)
                    return Fail(_document.Row(row).Span, DiagnosticCode.TooManyEdges, Cap.Edges(_options.MaxEdges, "messages", host: true));
                if ((statement.From >= 0 && _columnOf[statement.From] < 0) || (statement.To >= 0 && _columnOf[statement.To] < 0))
                    return Fail(_document.Row(row).Span, DiagnosticCode.LayoutFailed);
                int begin = _items.Count;
                string label;
                if (statement.Kind is ZenUmlStatementKind.Sync or ZenUmlStatementKind.Create) {
                    bool creation = statement.Kind == ZenUmlStatementKind.Create;
                    long length = statement.ChainCount > 0
                        ? ZenUmlText.ChainLength(_document, statement.ChainStart, statement.ChainCount) + ZenUmlText.ArgumentsLength(_document, statement.Arguments)
                        : ZenUmlText.InvocationLength(_document, statement.Method, statement.Arguments, statement.Kind,
                            ZenUmlText.ShouldDecodeValue(_document, statement.Method))
                            + (creation ? 0 : ZenUmlText.PrefixLength(_document, statement.Method, false));
                    if (length > _options.MaxLabelLength)
                        return Fail(_document.Row(row).Span, DiagnosticCode.TextTooLong, Cap.Length(_options.MaxLabelLength, "A label", host: true, length));
                    label = statement.ChainCount > 0
                        ? ZenUmlText.ChainInvocation(_document, statement.ChainStart, statement.ChainCount, statement.Arguments, (int)length)
                        : ZenUmlText.Invocation(_document, statement.Method, statement.Arguments, creation, (int)length);
                }
                else {
                    label = statement.Kind == ZenUmlStatementKind.Return ? ZenUmlText.DecoratedLabel(_document, statement.Label) : Source(statement.Label);
                }

                if (label.Length > _options.MaxLabelLength)
                    return Fail(_document.Row(row).Span, DiagnosticCode.TextTooLong, Cap.Length(_options.MaxLabelLength, "A label", host: true, label.Length));
                int from = ColumnOf(statement.From), to = ColumnOf(statement.To);
                // A call to the same participant has no return to show its result, so it reads `a = read()`.
                bool assigned = !statement.Assignee.IsEmpty;
                if (assigned && from == to) {
                    if (ZenUmlText.AssignmentLength(_document, statement.AssigneeType, statement.Assignee) is var length && length + label.Length + 3 > _options.MaxLabelLength)
                        return Fail(AssignmentSpan(statement), DiagnosticCode.TextTooLong, Cap.Length(_options.MaxLabelLength, "A label", host: true, length + label.Length + 3));
                    label = string.Create(CultureInfo.InvariantCulture, $"{ZenUmlText.Assignment(_document, statement.AssigneeType, statement.Assignee, (int)length)} = {label}");
                }
                // Mermaid shows a written break as is in a creation and in a message to the same participant.
                if (from != to && statement.Kind != ZenUmlStatementKind.Create)
                    label = MermaidText.ReadBreaks(label);
                AddMessage(row, depth, from, to, label, statement.Kind, number);
                if (statement.Kind is ZenUmlStatementKind.Sync or ZenUmlStatementKind.Create) {
                    int inner = 0;
                    if (!Walk(row, depth + 1, number ?? string.Empty, ref inner))
                        return false;
                    if (assigned && from != to) {
                        if (++_edges > _options.MaxEdges)
                            return Fail(_document.Row(row).Span, DiagnosticCode.TooManyEdges, Cap.Edges(_options.MaxEdges, "messages", host: true));
                        long length = ZenUmlText.AssignmentLength(_document, statement.AssigneeType, statement.Assignee);
                        if (length > _options.MaxLabelLength)
                            return Fail(AssignmentSpan(statement), DiagnosticCode.TextTooLong, Cap.Length(_options.MaxLabelLength, "A label", host: true, length));
                        string result = MermaidText.ReadBreaks(ZenUmlText.Assignment(_document, statement.AssigneeType, statement.Assignee, (int)length));
                        AddMessage(row, depth, to, from, result, ZenUmlStatementKind.Return, Number(number ?? string.Empty, inner + 1));
                    }
                    _items[begin].Match = _items.Count;
                    _items.Add(new(row, ItemKind.EndCall, depth) { Match = begin });
                }
            }
            if (_items.Count > ((long)_options.MaxEdges * 4) + (_options.MaxNodes * 2L))
                return Fail(_document.Row(row).Span, DiagnosticCode.TooManyStatements, new Cap((_options.MaxEdges * 4L) + (_options.MaxNodes * 2L), "drawing steps", "MaxEdges and MaxNodes"));
        }
        return true;
    }

    private static SourceSpan AssignmentSpan(in ZenUmlStatementData statement) =>
        SourceSpan.FromBounds(statement.AssigneeType.IsEmpty ? statement.Assignee.Start : statement.AssigneeType.Start, statement.Assignee.End);

    private int FrameCaller(int row) {
        for (int parent = _document.Row(row).Parent; parent >= 0; parent = _document.Row(parent).Parent) {
            if (_document.Row(parent).Kind != SyntaxKind.ZenUmlStatement)
                continue;
            ref ZenUmlStatementData statement = ref Statement(parent);
            if (statement.Kind is ZenUmlStatementKind.Sync or ZenUmlStatementKind.Create)
                return ColumnOf(statement.To);
        }
        return -1;
    }

    /// <summary>The column a comment stands at: the sender's, or the left end of a creation.</summary>
    private int CommentColumn(int row, in ZenUmlStatementData statement) {
        if (statement.Kind == ZenUmlStatementKind.Reference) {
            for (int child = _document.Row(row).FirstChild; child >= 0; child = _document.Row(child).NextSibling) {
                if (_document.Row(child).Kind == SyntaxKind.ZenUmlReference)
                    return ColumnOf(_document.Table<ZenUmlReferenceData>().Items[_document.Row(child).Payload].Participant);
            }

            return 0;
        }
        if (statement.Kind is ZenUmlStatementKind.Fragment or ZenUmlStatementKind.Divider)
            return 0;
        int from = ColumnOf(statement.From), to = ColumnOf(statement.To);
        return statement.Kind == ZenUmlStatementKind.Create && to < from ? to : from;
    }

    private string? Number(string path, int count) {
        if (!_showNumbers)
            return null;
        if (path.Length == 0)
            return count.ToString(CultureInfo.InvariantCulture);
        // Not interpolated: once the JIT has optimised it, an interpolated string can box the number for a while.
        Span<char> digits = stackalloc char[11];
        count.TryFormat(digits, out int length, provider: CultureInfo.InvariantCulture);
        return string.Concat(path, ".", digits[..length]);
    }

    private void AddMessage(int row, int depth, int from, int to, string label, ZenUmlStatementKind kind, string? number) {
        label = Emoji(label);
        List<PixelTextLine>? runs = ReadMarkup(ref label, _document.Row(row).Span);
        Item item = runs is null ? new Item(row, ItemKind.Message, depth) : new StyledMessage(row, depth, runs);
        item.From = from;
        item.To = to;
        item.Label = label;
        item.MessageKind = kind;
        item.Number = number;
        _items.Add(item);
    }

    /// <summary>The numbers of messages, their badges and the keywords of guards; a message's text unless the author says otherwise.</summary>
    private int SequenceColor => Paint(PaintRole.Sequence, _roles.Sequence.GetValueOrDefault());

    private static float WordWidth(string label, List<PixelTextLine>? runs, in LabelFont font) {
        if (runs is not null)
            return StyledWordWidth(runs, font);
        float widest = 0, word = 0;
        MeasureWords(label, null, ref word, ref widest, font);
        return MathF.Max(widest, word);
    }

    private static float StyledWordWidth(List<PixelTextLine> runs, in LabelFont font, bool bold = false) {
        float widest = 0, word = 0;
        foreach (PixelTextLine line in runs) {
            foreach (PixelTextRun run in line.Runs)
                MeasureWords(run.Text, run, ref word, ref widest, font, bold);
            widest = MathF.Max(widest, word);
            word = 0;
        }
        return widest;
    }

    private static void MeasureWords(ReadOnlySpan<char> text, PixelTextRun? style, ref float word, ref float widest, in LabelFont font, bool bold = false) {
        int start = 0;
        for (int at = 0; at <= text.Length; at++) {
            if (at < text.Length && !(style.HasValue ? JavaScriptWhitespace.IsSpace(text[at]) : char.IsWhiteSpace(text[at])))
                continue;
            if (at > start) {
                word += style is { } run ? PixelText.MeasureFragment(run, text[start..at], font, bold)
                    : font.Measure(text[start..at], bold);
            }

            if (at < text.Length) {
                widest = MathF.Max(widest, word);
                word = 0;
            }
            start = at + 1;
        }
    }

    /// <summary>The written `while`, `for` or `forEach` of a loop, which Mermaid shows before the condition; empty for `loop`.</summary>
    private ReadOnlySpan<char> LoopKeyword(int row) {
        int section = _document.Row(row).FirstChild;
        while (section >= 0 && _document.Row(section).Kind != SyntaxKind.ZenUmlSection)
            section = _document.Row(section).NextSibling;
        ReadOnlySpan<char> keyword = section < 0 ? default : _document.Text(_document.Table<ZenUmlSectionData>().Items[_document.Row(section).Payload].Keyword);
        return keyword is "loop" ? default : keyword;
    }

    /// <summary>Draws a participant as Mermaid 13 does (render/symbols.ts): a box, two cards or a queue, the icon left of the name.</summary>
    private void Header(Column column) {
        float left = column.X - (column.Width / 2), top = column.Top, stroke = (_actorStrokeWidth ?? 1) * PixelScene.LinePixel;
        Vector2 center = new(column.X, top + (column.Height / 2));
        int color = column.Fill == _fill || column.Fill < 0 ? _actorText : PixelChart.ReadableContrast(column.Fill);
        if (column.Row < 0) { // the external caller is an unnamed actor
            Box(left, top, column.Width, column.Height, _fill, stroke);
            Icon(ZenUmlParticipantKind.Actor, center, IconSize, Paint(PaintRole.Starter, _roles.Starter.GetValueOrDefault()));
        }
        else if (column.Kind == ZenUmlParticipantKind.Collections) {
            float width = column.Width - CardOffset, height = column.Height - CardOffset;
            Box(left + CardOffset, top, width, height, column.Fill, stroke);
            Box(left, top + CardOffset, width, height, column.Fill, stroke);
            HeaderText(column, center + (new Vector2(-CardOffset, CardOffset) / 2), color);
        }
        else if (column.Kind == ZenUmlParticipantKind.Queue) {
            Queue(center, new(column.Width, column.Height), column.Fill, stroke);
            HeaderText(column, center, color);
        }
        else {
            Box(left, top, column.Width, column.Height, column.Fill, stroke);
            if (column.Icon > 0) {
                // Mermaid 13 centres its own 24 px icon with the name; another band stays at the box's left.
                float text = LabelWidth(column.Text, column.Caption, 0);
                float start = column.Icon == IconSize ? column.X - ((column.Icon + text + _iconGap + (_iconGap > IconPad ? IconPad : 0)) / 2) : left + IconPad;
                Icon(column.Kind, new(start + (column.Icon / 2), center.Y), column.Icon, color);
                center.X = column.Icon == IconSize ? start + column.Icon + _iconGap + (text / 2) : column.X + ((column.Icon + IconPad) / 2);
            }
            HeaderText(column, center, color);
        }
    }

    /// <summary>A tube lying on its side, open at the right: both ends bulge, and the right one is a whole ellipse (render/icons/participants.ts <c>drawQueue</c>).</summary>
    private void Queue(Vector2 center, Vector2 size, int fill, float stroke) {
        Vector2 radii = new(MathF.Min(10, size.X / 6), size.Y / 2), right = new(center.X + (size.X / 2) - radii.X, center.Y);
        float left = center.X - (size.X / 2) + radii.X;
        Buffer64<Vector2> buffer = default;
        Span<Vector2> points = buffer;
        int first = PixelPainter.Arc(points[..32], right.X, center.Y, radii.X, radii.Y, -Math.PI / 2, Math.PI, false);
        int second = PixelPainter.Arc(points.Slice(first, 32), left, center.Y, radii.X, radii.Y, Math.PI / 2, Math.PI, false);
        ArcRuns ends = new(radii, first, second);
        _chart.Scene.FillPolygon(points[..(first + second)], ends, new RgbaColor(fill));
        _chart.Scene.StrokePolygon(points[..(first + second)], ends, new RgbaColor(_border), stroke, null);
        _chart.Scene.StrokeArc(right, radii, MathF.PI / 2, MathF.PI, _border, stroke, null);
    }

    private void Box(float left, float top, float width, float height, int fill, float stroke) {
        _chart.Fill(left + 0.5f, top + 0.5f, width - 1, height - 1, fill, radius: _actorRadius);
        _chart.Outline(left + 0.5f, top + 0.5f, width - 1, height - 1, _border, stroke, _actorRadius);
    }

    /// <summary>The caption above the name, both centred on <paramref name="center"/>.</summary>
    private void HeaderText(Column column, Vector2 center, int color) {
        float top = center.Y - (column.TextHeight / 2);
        if (column.Caption is { } caption) {
            Draw(caption, center.X, top, color, GeometryAnchor.Middle);
            top += caption.Size.Y;
        }
        if (column.Label.Length > 0)
            Draw(column.Text, center.X, top, color, GeometryAnchor.Middle);
    }

    /// <summary>Mermaid 13's participant icons (render/icons/participants.ts and robustness.ts), authored in a 24 px square.</summary>
    private void Icon(ZenUmlParticipantKind kind, Vector2 center, float size, int color) {
        float scale = size / IconSize;
        Vector2 origin = center - new Vector2(size / 2);
        switch (kind) {
            case ZenUmlParticipantKind.Actor:
                Circle(11.75f, 4.2f, 3.73f);
                Line(6.55f, 11.21f, 17.2f, 11.21f);
                Line(11.75f, 8.07f, 11.75f, 19.44f);
                _chart.Scene.StrokePolyline([At(6.8f, 23.57f), At(11.75f, 19.44f), At(17.19f, 23.31f)], color, PixelScene.LinePixel, false);
                break;
            case ZenUmlParticipantKind.Boundary:
                Circle(14.6f, 12, 8.3f);
                Line(0.94f, 12, 6.3f, 12);
                Line(1.17f, 3.77f, 1.17f, 20.44f);
                break;
            case ZenUmlParticipantKind.Control:
                Circle(11.95f, 13.09f, 9.96f);
                _chart.Scene.StrokePolyline([At(14.52f, 0.64f), At(11.73f, 3.21f), At(14.52f, 5.78f)], color, PixelScene.LinePixel, false);
                break;
            case ZenUmlParticipantKind.Entity:
                Circle(11.95f, 11.67f, 10.7f);
                Line(1.26f, 22.65f, 23.16f, 22.65f);
                break;
            case ZenUmlParticipantKind.Database:
                _chart.Scene.StrokeEllipse(At(12, 4.5f), new Vector2(9.75f, 2.75f) * scale, color, PixelScene.LinePixel);
                Line(2.25f, 4.5f, 2.25f, 19.5f);
                Line(21.75f, 4.5f, 21.75f, 19.5f);
                Rim(9.5f);
                Rim(14.5f);
                Rim(19.5f);
                break;
        }

        Vector2 At(float x, float y) {
            return origin + (new Vector2(x, y) * scale);
        }

        void Circle(float x, float y, float radius) {
            _chart.Scene.StrokeEllipse(At(x, y), new(radius * scale), color, PixelScene.LinePixel);
        }

        void Line(float x1, float y1, float x2, float y2) {
            _chart.Scene.StrokeLine(At(x1, y1), At(x2, y2), color, PixelScene.LinePixel);
        }

        void Rim(float y) {
            Buffer128<Vector2> buffer = default;
            Span<Vector2> points = buffer;
            int count = PixelPainter.Arc(points, At(12, y).X, At(12, y).Y, 9.75f * scale, 2.75f * scale, 0, Math.PI, false);
            _chart.Scene.StrokePolyline(points[..count], color, PixelScene.LinePixel, false);
        }
    }

    private int Color(SourceSpan span, int fallback) {
        ReadOnlySpan<char> text = _document.Text(span);
        if (text.IsEmpty)
            return fallback;
        if (ZenUmlSyntaxParser.IsHexColor(text) && CssColor.TryRead(text, out RgbaColor ink) && ink.Alpha == 255)
            return ink.Rgb;
        foreach (Diagnostic diagnostic in _document.Diagnostics) {
            if (diagnostic.Code == DiagnosticCode.NotRendered && diagnostic.Span == span)
                return fallback;
        }

        _document.Report(DiagnosticSeverity.Warning, span, DiagnosticCode.NotRendered,
            "This color is not drawn; ZenUML colors are opaque hex colors such as #f0f0f0.", default);
        return fallback;
    }
}
