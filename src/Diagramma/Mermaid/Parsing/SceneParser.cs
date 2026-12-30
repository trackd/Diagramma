namespace Diagramma.Mermaid.Parsing;

/// <summary>
/// The scene path behind <see cref="MermaidDiagram.ArrangeText(string, Layout.TextLayoutOptions?, CancellationToken)"/>: parses with <see cref="MermaidPipeline.Default"/>, reads the
/// front matter title and the accessibility statements from the tree, and arranges the tree with the claiming parser's
/// <see cref="ITextLayout"/>. Pixel layout also reads theme and selected diagram configuration
/// (<see cref="ThemeReader"/>); other front matter keys and directives stay in the tree unread.
/// </summary>
internal static partial class SceneParser {
    internal const int MaxFrontMatterLines = 64;
    internal const int MaxMetadataLength = 4096;
    /// <summary>The longest source, in UTF-16 code units, that the cell scene path lays out; pixel layout has no such limit.</summary>
    internal const int MaxCellSourceLength = Diagrams.MermaidLimits.MaxSourceLength;

    [ThreadStatic] private static MermaidParserContext? t_context;

    internal static bool TryCreateScene(string source, int width, CultureInfo? culture, DateTime? now, SecurityProfile? security, out TextScene? scene) {
        scene = null;
        if (Refused(source.Length, security) is not null || width < 8)
            return false;
        return TryArrange(ParseCached(source, security), width, culture, now, security, out scene);
    }

    /// <summary>
    /// The limit a source of <paramref name="length"/> characters breaks before it is read for text, or null: the length that
    /// <paramref name="security"/> sets, which arrange checks first too, or that of every text drawing.
    /// </summary>
    internal static DiagnosticCode? Refused(int length, SecurityProfile? security) {
        security?.Validate();
        return security is { MaxSourceLength: > 0 } && length > security.MaxSourceLength ? DiagnosticCode.SourceOverSecurityLimit
            : length > MaxCellSourceLength ? DiagnosticCode.SourceTooLarge : null;
    }

    /// <summary>The error of a source that is <see cref="Refused"/>, as arrange or a drawing of the parsed document reports it.</summary>
    internal static Diagnostic Refusal(DiagnosticCode code, int length, SecurityProfile? security) => code == DiagnosticCode.SourceOverSecurityLimit
        ? new(DiagnosticSeverity.Error, default, code) { SpecificMessage = TooLong(security!, length).Message(code) }
        : new(DiagnosticSeverity.Error, new SourceSpan(0, length), code) { SpecificMessage = TooLarge(length).Message(code) };

    private static Diagrams.Cap TooLong(SecurityProfile security, int length) =>
        Diagrams.Cap.Length(security.MaxSourceLength, "A source", nameof(SecurityProfile) + "." + nameof(SecurityProfile.MaxSourceLength), length);

    private static Diagrams.Cap TooLarge(int length) => Diagrams.Cap.Length(MaxCellSourceLength, "A source drawn as text", host: false, length);

    /// <summary>Parses with this thread's cached <see cref="MermaidParserContext"/>.</summary>
    internal static MermaidDocument ParseCached(string source, SecurityProfile? security = null) {
        t_context ??= new MermaidParserContext();
        return security?.Types is { } types ? t_context.Parse(source, types) : t_context.Parse(source);
    }

    /// <summary>
    /// Arranges a document parsed by a built-in parser for text output, adding the caption and the accessibility metadata. Text
    /// output shows a tag as written without <see cref="DiagnosticCode.HtmlNotRendered"/>, as Mermaid 13's text output does.
    /// </summary>
    internal static bool TryArrange(MermaidDocument document, int width, CultureInfo? culture, DateTime? now, out TextScene? scene) {
        bool text = LabelWarnings.t_text;
        LabelWarnings.t_text = true;
        try {
            return TryArrangeCells(document, width, culture, now, out scene);
        }
        finally {
            LabelWarnings.t_text = text;
        }
    }

    /// <summary>The same under <paramref name="security"/>, when there is one: its limits hold for text as they do for arrange.</summary>
    internal static bool TryArrange(MermaidDocument document, int width, CultureInfo? culture, DateTime? now, SecurityProfile? security, out TextScene? scene) {
        bool started = document.StartDraw();
        int said = document.Diagnostics.Length;
        CellCanvas.Lease? open = CellCanvas.Begin();
        try {
            return security is null ? TryArrange(document, width, culture, now, out scene) : TryArrangeSecured(document, width, culture, now, security, out scene);
        }
        catch (OperationCanceledException) {
            document.RewindDiagnostics(said);
            throw;
        }
        finally {
            CellCanvas.End(open);
            MermaidDocument.EndDraw(started);
        }
    }

    private static bool TryArrangeSecured(MermaidDocument document, int width, CultureInfo? culture, DateTime? now, SecurityProfile security, out TextScene? scene) {
        scene = null;
        security.Validate();
        if (RefusedAsParsed(document, security))
            return false;
        bool drawn;
        int said = document.Diagnostics.Length;
        using (var limits = new ProfileScope(security)) {
            try {
                drawn = TryArrange(document, width, culture, now, out scene);
            }
            catch (WorkWatch.Late) {
                document.RewindDiagnostics(said);
                drawn = false;
            }
            if (limits.Expired) {
                document.ErrorOnce(default, DiagnosticCode.DeadlineExceeded);
                drawn = false;
            }
        }
        if (!drawn)
            scene = null;
        else
            scene!.Security = security;
        return drawn;
    }

    /// <summary>Whether the profile refuses the document as it is, for its length or its type, which is then reported.</summary>
    internal static bool RefusedAsParsed(MermaidDocument document, SecurityProfile security) {
        if (TooLong(document, security))
            return true;
        if (security.Types is not { } types || document.Outside(types) is not { } outside)
            return false;
        // An embedded one is reported in its host, at the line that opens the outermost block around it.
        SourceSpan span = default;
        if (ReferenceEquals(outside, document))
            span = new SourceSpan(MermaidPipeline.HeaderStart(document.SourceText), 0);
        else
            foreach (EmbeddedDiagramData block in document.Table<EmbeddedDiagramData>().Items.Span)
                if (document.Embedded(block.Inner)?.Outside(types) is not null) {
                    span = block.Opener;
                    break;
                }
        foreach (Diagnostic said in document.Diagnostics)
            if (said.Code == DiagnosticCode.DiagramTypeNotAllowed && said.Span == span)
                return true;
        document.Report(DiagnosticSeverity.Error, span, DiagnosticCode.DiagramTypeNotAllowed,
            $"The security profile does not allow diagrams of the type {outside.Type} ({nameof(SecurityProfile)}.{nameof(SecurityProfile.AllowedTypes)}).", default);
        return true;
    }

    private static bool TooLong(MermaidDocument document, SecurityProfile security) {
        if (security.MaxSourceLength == 0 || document.SourceText.Length <= security.MaxSourceLength)
            return false;
        document.ErrorOnce(default, DiagnosticCode.SourceOverSecurityLimit, TooLong(security, document.SourceText.Length));
        return true;
    }

    /// <summary>What a profile changes on this thread while a diagram is laid out, for text and for pixels alike; put back when disposed.</summary>
    private readonly ref struct ProfileScope {
        private readonly long _start = System.Diagnostics.Stopwatch.GetTimestamp();
        private readonly TimeSpan? _deadline;
        private readonly bool _ignored = ThemeReader.t_ignoreConfiguration;
        private readonly long _steps = Layout.Cells.GraphLayout.Router.t_renderSteps;
        private readonly BidiPolicy _bidi = BidiText.t_cells;
        private readonly WorkWatch.Scope _watch;
        private readonly ReferencePolicy _references = LabelImages.t_references;

        public ProfileScope(SecurityProfile security) {
            _deadline = security.Deadline;
            _watch = WorkWatch.Begin(security.Deadline);
            ThemeReader.t_ignoreConfiguration = _ignored || !security.UseSourceConfig;
            if (security.Deadline is not null)
                Layout.Cells.GraphLayout.Router.t_renderSteps = Layout.Cells.GraphLayout.Router.StrictRenderSteps;
            BidiText.t_cells = security.Bidi;
            LabelImages.t_references = security.References;
        }

        public bool Expired => _deadline is { } deadline && System.Diagnostics.Stopwatch.GetElapsedTime(_start) > deadline;

        public void Dispose() {
            ThemeReader.t_ignoreConfiguration = _ignored;
            Layout.Cells.GraphLayout.Router.t_renderSteps = _steps;
            BidiText.t_cells = _bidi;
            _watch.Dispose();
            LabelImages.t_references = _references;
        }
    }

    /// <summary>Arranges a document to cells, adding the caption and the accessibility metadata: for text, or for a pixel scene drawn from cells.</summary>
    private static bool TryArrangeCells(MermaidDocument document, int width, CultureInfo? culture, DateTime? now, out TextScene? scene) {
        if (!LabelWarnings.t_text || Layout.Cells.GraphLayout.t_roomy || !ThemeReader.Roomy(document))
            return TryArrangeOnce(document, width, culture, now, out scene);
        // Room is only looks: a drawing that is refused with it, or does not fit the columns, is drawn without.
        int checkpoint = document.Diagnostics.Length;
        Layout.Cells.GraphLayout.t_roomy = true;
        try {
            if (TryArrangeOnce(document, width, culture, now, out scene) && scene!.Width <= ThemeReader.TextWidth(document, width))
                return true;
        }
        finally {
            Layout.Cells.GraphLayout.t_roomy = false;
        }
        document.RewindDiagnostics(checkpoint);
        return TryArrangeOnce(document, width, culture, now, out scene);
    }

    private static bool TryArrangeOnce(MermaidDocument document, int width, CultureInfo? culture, DateTime? now, out TextScene? scene) {
        int checkpoint = document.Diagnostics.Length;
        Layout.Cells.GraphLayout.Router.StartRender();
        try {
            bool drawn = ArrangeCells(document, width, culture, now, out scene);
            if (!drawn && Layout.Cells.GraphLayout.Router.OutOfScopes)
                Reword(document, checkpoint, string.Create(CultureInfo.InvariantCulture, $"The subgraphs are nested in too many ways: laying them out in the widths they leave each other takes more than {Layout.Cells.GraphLayout.Router.ScopeLimit:N0} cells, the most one render takes."));
            // A size it was refused for with plain links too is the reason, not the steps before.
            else if (!drawn && Layout.Cells.GraphLayout.Router.Spent >= Layout.Cells.GraphLayout.Router.StepLimit && Diagrams.MermaidLimits.t_refusedText.Columns == 0)
                NameStepLimit(document, checkpoint);
            return drawn;
        }
        catch (InsufficientExecutionStackException) {
            document.NestsTooDeeply();
            Layout.Cells.GraphLayout.t_straightRoutes = 0;
            Diagrams.Class.ClassKey.t_drawn = null;
            scene = null;
            return false;
        }
        finally {
            Layout.Cells.GraphLayout.Router.EndRender();
        }
    }

    /// <summary>Says in the <see cref="DiagnosticCode.DrawingTooLarge"/> of a render that used up its search steps that it did, and how many they are.</summary>
    private static void NameStepLimit(MermaidDocument document, int checkpoint) {
        Reword(document, checkpoint, string.Create(CultureInfo.InvariantCulture, $"No layout of the drawing was found within {Layout.Cells.GraphLayout.Router.RenderLimit:N0} search steps, the most one render takes."));
    }

    /// <summary>Gives each <see cref="DiagnosticCode.DrawingTooLarge"/> since <paramref name="checkpoint"/> the message <paramref name="reason"/>, and <paramref name="code"/>.</summary>
    private static void Reword(MermaidDocument document, int checkpoint, string reason, DiagnosticCode code = DiagnosticCode.DrawingTooLarge) {
        Diagnostic[] said = document.Diagnostics[checkpoint..].ToArray();
        document.RewindDiagnostics(checkpoint);
        foreach (Diagnostic diagnostic in said) {
            if (diagnostic.Code == DiagnosticCode.DrawingTooLarge)
                document.Report(diagnostic.Severity, diagnostic.Span, code, reason, default);
            else
                document.Restore([diagnostic]);
        }
    }

    private static bool ArrangeCells(MermaidDocument document, int width, CultureInfo? culture, DateTime? now, out TextScene? scene) {
        scene = null;
        if (width < 8)
            return false;
        if (document.SourceText.Length > MaxCellSourceLength) {
            document.ErrorOnce(new SourceSpan(0, document.SourceText.Length), DiagnosticCode.SourceTooLarge, TooLarge(document.SourceText.Length));
            return false;
        }
        if (document.Parser is not ITextLayout layout || !Metadata(document, out MermaidLabelText heading, out string? title, out string? description, out bool preamble))
            return false;
        string? caption = heading.Text;
        if (LabelWarnings.t_text)
            width = ThemeReader.TextWidth(document, width);
        LayoutEngines.WarnText(document);
        int checkpoint = document.Diagnostics.Length;
        // A render inside another keeps the limits and the refused size of that one.
        bool outermost = Layout.Cells.GraphLayout.Router.Outermost;
        if (outermost)
            (Diagrams.MermaidLimits.t_refusedSize, Diagrams.MermaidLimits.t_refusedText, Diagrams.MermaidLimits.t_unrouted) = (false, default, false);
        bool result = ArrangeWithWords(document, layout, width, checkpoint, caption, culture, now, out scene);
        if (!result && outermost && Diagrams.MermaidLimits.t_refusedSize && TooLarge(document, checkpoint)
            && Layout.Cells.GraphLayout.Router.Spent < Layout.Cells.GraphLayout.Router.StepLimit)
            result = ArrangeLarge(document, layout, width, checkpoint, caption, culture, now, out scene);
        if (!result && outermost && (Diagrams.MermaidLimits.t_unrouted || Layout.Cells.GraphLayout.Router.Spent >= Layout.Cells.GraphLayout.Router.StepLimit) && TooLarge(document, checkpoint))
            result = ArrangePlain(document, layout, width, checkpoint, caption, culture, now, out scene);
        // No layout was past a size: a link had no way in any of them. A render out of search steps says that instead.
        if (!result && outermost && Layout.Cells.GraphLayout.Router.Spent < Layout.Cells.GraphLayout.Router.StepLimit && Diagrams.MermaidLimits.t_unrouted && Diagrams.MermaidLimits.t_refusedText.Columns == 0 && TooLarge(document, checkpoint))
            Reword(document, checkpoint, "A link between subgraphs finds no way past the boxes and the other links in any text layout tried, so nothing is drawn.", DiagnosticCode.LayoutFailed);
        // Mermaid 13's text writes the front matter title of a diagram with nothing in it, and nothing else.
        if (!result && caption is not null && TitledWhenEmpty(document.Parser) && document.Diagnostics[checkpoint..] is [{ Code: DiagnosticCode.EmptyDiagram } empty] && LabelWarnings.t_text) {
            document.RewindDiagnostics(checkpoint);
            result = SceneComposer.TitleAlone(document, caption, empty.Span, Math.Min(width, MaxCellColumns), out scene);
            caption = null;
        }
        if (result && Layout.Cells.GraphLayout.t_straightRoutes > 0)
            Diagrams.MermaidLimits.ReportPlainLinks(document, Layout.Cells.GraphLayout.t_straightRoutes,
                Layout.Cells.GraphLayout.Router.t_cutShort || Layout.Cells.GraphLayout.Router.Spent >= Layout.Cells.GraphLayout.Router.StepLimit ? Layout.Cells.GraphLayout.Router.RenderLimit : 0);
        Layout.Cells.GraphLayout.t_straightRoutes = 0;
        if (result)
            StyleValues.WarnLargeFontSizes(document, null);
        TextScene? drawn = scene;
        Diagrams.Class.ClassKey? key = Diagrams.Class.ClassKey.t_drawn;
        Diagrams.Class.ClassKey.t_drawn = null;
        // A title in the diagram stands for the front matter's, as in Mermaid 13.
        if (result && caption is not null && layout is not ICaptionedTextLayout && !scene!.Titled)
            result = SceneComposer.Caption(scene!, caption, Math.Max(width, scene!.Width), out scene,
                longText: document.Parser is Diagrams.Sequence.SequenceParser or Diagrams.ZenUml.ZenUmlParser);
        if (result && key is not null)
            scene = Diagrams.Class.ClassKey.Append(drawn!, key, scene!);
        title ??= caption;
        if (result && (title is not null || description is not null || preamble))
            scene = scene!.WithMetadata(document.SourceMemory, title is null ? null : BidiText.ForCells(title), description is null ? null : BidiText.ForCells(description));
        if (result)
            scene = scene!.WithCharset(ThemeReader.Charset(document));
        return result;
    }

    /// <summary>
    /// The types whose front matter title Mermaid 13's text writes over an empty diagram; the others write nothing (kanban, tree view,
    /// railroad, architecture, <c>c4-beta</c>) or do not accept an empty one.
    /// </summary>
    private static bool TitledWhenEmpty(IDiagramParser parser) => parser is Diagrams.Agentflow.AgentflowParser or Diagrams.Entity.EntityParser
        or Diagrams.EventModeling.EventModelingParser or Diagrams.Flowchart.FlowchartParser or Diagrams.Packet.PacketParser or Diagrams.Pie.PieParser
        or Diagrams.Radar.RadarParser or Diagrams.Requirement.RequirementParser or Diagrams.Sequence.SequenceParser or Diagrams.State.StateParser
        or Diagrams.Treemap.TreemapParser or Diagrams.Usecase.UsecaseParser or Diagrams.ZenUml.ZenUmlParser;

    /// <summary>Arranges at <paramref name="width"/>; a layout that draws the front matter title itself gets <paramref name="caption"/>.</summary>
    private static bool Arrange(ITextLayout layout, MermaidDocument document, int width, string? caption, CultureInfo? culture, DateTime? now, out TextScene? scene) =>
        layout is ICaptionedTextLayout captioned ? captioned.Arrange(document, width, caption, culture, now, out scene) : layout.Arrange(document, width, culture, now, out scene);

    /// <summary>Arranges at <paramref name="width"/>, breaking words only when the drawing fits no other way.</summary>
    private static bool ArrangeWithWords(MermaidDocument document, ITextLayout layout, int width, int checkpoint, string? caption, CultureInfo? culture, DateTime? now, out TextScene? scene) {
        Layout.Cells.GraphLayout.t_wordsWidened = false;
        Diagrams.Class.ClassKey.t_drawn = null;
        if (ArrangeAtWidth(document, layout, width, checkpoint, caption, culture, now, out scene))
            return true;
        if (!Layout.Cells.GraphLayout.t_wordsWidened)
            return false;
        // Boxes as wide as their longest words fit no width: the labels wrap inside words, as a last resort.
        document.RewindDiagnostics(checkpoint);
        Layout.Cells.GraphLayout.t_breakWords = true;
        try {
            return ArrangeAtWidth(document, layout, width, checkpoint, caption, culture, now, out scene);
        }
        finally {
            Layout.Cells.GraphLayout.t_breakWords = false;
        }
    }

    /// <summary>Whether the size limit is the only error since <paramref name="checkpoint"/>.</summary>
    private static bool TooLarge(MermaidDocument document, int checkpoint) {
        bool large = false;
        foreach (Diagnostic diagnostic in document.Diagnostics[checkpoint..]) {
            if (diagnostic.Severity != DiagnosticSeverity.Error)
                continue;
            if (diagnostic.Code != DiagnosticCode.DrawingTooLarge)
                return false;
            large = true;
        }
        return large;
    }

    /// <summary>
    /// Lays a graph refused for its size out once more, within the size limit of the graphs and with room for the plan past it
    /// (<see cref="Diagrams.MermaidLimits.t_largeText"/>). Last, so that a drawing within the limit of the other types stays as it is.
    /// One that is refused here too says how large it is.
    /// </summary>
    private static bool ArrangeLarge(MermaidDocument document, ITextLayout layout, int width, int checkpoint, string? caption, CultureInfo? culture, DateTime? now, out TextScene? scene) {
        Diagnostic[] first = document.Diagnostics[checkpoint..].ToArray();
        document.RewindDiagnostics(checkpoint);
        Diagrams.MermaidLimits.t_largeText = true;
        Diagrams.MermaidLimits.t_refusedText = default;
        try {
            if (ArrangeWithWords(document, layout, width, checkpoint, caption, culture, now, out scene))
                return true;
            document.RewindDiagnostics(checkpoint);
            string? message = Diagrams.MermaidLimits.TextRefusal();
            foreach (Diagnostic diagnostic in first) {
                if (message is not null && diagnostic.Code == DiagnosticCode.DrawingTooLarge)
                    document.Report(diagnostic.Severity, diagnostic.Span, diagnostic.Code, message, default);
                else
                    document.Restore([diagnostic]);
            }
            return false;
        }
        finally {
            Diagrams.MermaidLimits.t_largeText = false;
        }
    }

    /// <summary>
    /// Lays a graph out once more whose links found no way, or had no search steps left: one without a way takes a plain route
    /// (<see cref="Layout.Cells.GraphLayout.Router.TryPlain"/>), which a <see cref="DiagnosticCode.StraightRoutes"/> warning tells of. A drawing
    /// is refused for its size alone.
    /// </summary>
    private static bool ArrangePlain(MermaidDocument document, ITextLayout layout, int width, int checkpoint, string? caption, CultureInfo? culture, DateTime? now, out TextScene? scene) {
        document.RewindDiagnostics(checkpoint);
        Diagrams.MermaidLimits.t_refusedText = default;
        Layout.Cells.GraphLayout.Router.StartPlain();
        try {
            return ArrangeWithWords(document, layout, width, checkpoint, caption, culture, now, out scene)
                || (TooLarge(document, checkpoint) && ArrangeLarge(document, layout, width, checkpoint, caption, culture, now, out scene));
        }
        finally {
            Layout.Cells.GraphLayout.Router.t_plain = false;
        }
    }

    /// <summary>Arranges at <paramref name="width"/>, and wider when the drawing fails only for its width (<see cref="DrawWider"/>).</summary>
    private static bool ArrangeAtWidth(MermaidDocument document, ITextLayout layout, int width, int checkpoint, string? caption, CultureInfo? culture, DateTime? now, out TextScene? scene) {
        Layout.Cells.GraphLayout.t_straightRoutes = 0;
        // Only the outermost render's own widths: a diagram inside another takes its steps from that one's.
        bool narrow = width < Diagrams.MermaidLimits.TextLimits.Columns && Layout.Cells.GraphLayout.Router.Outermost;
        if (narrow)
            Layout.Cells.GraphLayout.Router.StartNarrow();
        bool result;
        try {
            result = Arrange(layout, document, width, caption, culture, now, out scene);
        }
        finally {
            if (narrow)
                Layout.Cells.GraphLayout.Router.EndNarrow();
        }
        if (result && layout is ICaptionedTextLayout && scene!.Width > width) {
            // A text-only drawing (an outline, rows, columns) is drawn as Mermaid 13 writes it, wider than asked when a label or a column
            // is; Mermaid warns ASCII_TOO_WIDE, and the cell path says so, up to the size limit.
            if (scene.Width > Math.Max(width, Diagrams.MermaidLimits.TextLimits.Columns)) {
                document.Report(DiagnosticSeverity.Error, new(0, document.SourceText.Length), DiagnosticCode.DrawingTooLarge);
                scene = null;
                return false;
            }
            document.Report(DiagnosticSeverity.Warning, new(0, document.SourceText.Length), DiagnosticCode.CellsTooWide,
                string.Create(CultureInfo.InvariantCulture, $"The drawing is {scene.Width} columns wide; the width asked for is {width}."), default);
        }
        if (!result && FailedOnWidth(document, checkpoint, out SourceSpan span)) {
            Layout.Cells.GraphLayout.t_straightRoutes = 0;
            result = DrawWider(document, layout, width, checkpoint, span, caption, culture, now, out scene);
        }
        return result;
    }

    /// <summary>
    /// The most columns the cell path draws, whatever width was asked for: the size limit for untrusted input. Most layouts
    /// already stop at it. A graph may take more (<see cref="Diagrams.MermaidLimits.MaxGraphColumns"/>).
    /// </summary>
    internal const int MaxCellColumns = 240;

    /// <summary>Whether the layout since <paramref name="checkpoint"/> failed only because the drawing was too wide.</summary>
    private static bool FailedOnWidth(MermaidDocument document, int checkpoint, out SourceSpan span) {
        span = default;
        bool width = false;
        foreach (Diagnostic diagnostic in document.Diagnostics[checkpoint..]) {
            if (diagnostic.Severity != DiagnosticSeverity.Error)
                continue;
            if (diagnostic.Code != DiagnosticCode.LayoutFailed)
                return false;
            span = diagnostic.Span;
            width = true;
        }
        return width;
    }

    /// <summary>
    /// Draws a diagram that does not fit <paramref name="width"/> at its own width, as Mermaid 13 does: it is never cropped, and a
    /// <see cref="DiagnosticCode.CellsTooWide"/> warning says so. A graph still turns from LR to TB by the width asked for. A
    /// drawing that does not fit the most columns (<see cref="Diagrams.MermaidLimits.TextLimits"/>) either reports <see cref="DiagnosticCode.DrawingTooLarge"/>.
    /// </summary>
    private static bool DrawWider(MermaidDocument document, ITextLayout layout, int width, int checkpoint, SourceSpan span, string? caption, CultureInfo? culture, DateTime? now, out TextScene? scene) {
        // What the first attempt said stays when the wider one fails too, with the size limit for the width failure.
        Diagnostic[] first = document.Diagnostics[checkpoint..].ToArray();
        for (int i = 0; i < first.Length; i++)
            if (first[i].Code == DiagnosticCode.LayoutFailed)
                first[i] = new Diagnostic(DiagnosticSeverity.Error, first[i].Span, DiagnosticCode.DrawingTooLarge);
        document.RewindDiagnostics(checkpoint);
        scene = null;
        int most = Diagrams.MermaidLimits.TextLimits.Columns;
        if (width >= most) {
            document.Restore(first);
            return false;
        }
        int previous = Layout.Cells.GraphLayout.t_requestedWidth;
        Layout.Cells.GraphLayout.t_requestedWidth = width;
        bool drawn;
        try {
            drawn = Arrange(layout, document, most, caption, culture, now, out scene);
        }
        finally {
            Layout.Cells.GraphLayout.t_requestedWidth = previous;
        }
        if (!drawn) {
            document.RewindDiagnostics(checkpoint);
            document.Restore(first);
            return false;
        }
        // The wider attempt may find a layout that fits the width asked for after all.
        if (scene!.Width <= width)
            return true;
        foreach (Diagnostic diagnostic in document.Diagnostics)
            if (diagnostic.Code == DiagnosticCode.CellsTooWide && diagnostic.Span == span)
                return true;
        document.Report(DiagnosticSeverity.Warning, span, DiagnosticCode.CellsTooWide,
            string.Create(CultureInfo.InvariantCulture, $"The drawing is {scene.Width} columns wide; the width asked for is {width}."), default);
        return true;
    }

    internal static PixelScene? Arrange(string source, in LayoutSettings options) {
        // No document comes back, so a source that is too long need not be read.
        return RefusedForPixels(source.Length, options.Security) ? null : Arrange(ParseCached(source, options.Security), options);
    }

    /// <summary>Whether <paramref name="security"/> refuses a source of <paramref name="length"/> characters; pixels have no limit of their own.</summary>
    internal static bool RefusedForPixels(int length, SecurityProfile? security) {
        security?.Validate();
        return security is { MaxSourceLength: > 0 } && length > security.MaxSourceLength;
    }

    /// <summary>
    /// Arranges a document for pixel outputs: pixel layout when the type has one and the options ask for it, else the
    /// cell scene.
    /// </summary>
    internal static PixelScene? Arrange(MermaidDocument document, in LayoutSettings options) {
        bool started = document.StartDraw();
        int said = document.Diagnostics.Length;
        CellCanvas.Lease? open = CellCanvas.Begin();
        try {
            PixelScene? scene = options.Security is { } security ? ArrangeSecured(document, options, security) : ArrangeOpen(document, options);
            if (options.Background is { } page && scene?.Look is { } look) {
                if (page.IsOpaque)
                    scene.Look = look with { Background = page.Rgb };
                else
                    scene.IsPageless = true;
            }
            // A diagram inside a label is a part of the source around it.
            if (options.IncludeSource && options.Embedding is null && scene is not null && !Imaging.PictureSource.IsLeftOut)
                scene.Source = document.Source;
            if (options.IdPrefix is { } id && scene is not null)
                scene.IdPrefix = id;
            return scene;
        }
        catch (OperationCanceledException) {
            document.RewindDiagnostics(said); // the next drawing of the document says them again
            throw;
        }
        finally {
            CellCanvas.End(open);
            MermaidDocument.EndDraw(started);
        }
    }

    private static PixelScene? ArrangeOpen(MermaidDocument document, in LayoutSettings options) {
        bool images = LabelWarnings.t_imageLabels, cells = LabelImages.t_cells;
        IDiagramImageResolver? resolver = LabelImages.t_resolver;
        LabelWarnings.t_imageLabels = options.ImageLabels;
        LabelImages.t_cells = options.Mode == LayoutMode.Cells;
        LabelImages.t_resolver = options.ImageLabels ? options.ImageResolver : null;
        AstNames? names = AstNames.Begin(options.DataAst);
        try {
            return ArrangeWithOptions(document, options);
        }
        catch (InsufficientExecutionStackException) {
            document.NestsTooDeeply();
            return null;
        }
        finally {
            LabelWarnings.t_imageLabels = images;
            LabelImages.t_cells = cells;
            LabelImages.t_resolver = resolver;
            AstNames.End(names);
        }
    }

    /// <summary>
    /// Arranges under a <see cref="SecurityProfile"/>: a source over its length is refused, the resolvers are narrowed, the source's
    /// configuration is left unread when the profile says so, a layout past its deadline fails, and the parts are filtered.
    /// </summary>
    private static PixelScene? ArrangeSecured(MermaidDocument document, in LayoutSettings options, SecurityProfile security) {
        security.Validate();
        if (RefusedAsParsed(document, security))
            return null;
        PixelScene? scene;
        int said = document.Diagnostics.Length;
        using (var limits = new ProfileScope(security)) {
            try {
                scene = ArrangeOpen(document, SecurityInputs.Narrow(options, security));
            }
            catch (WorkWatch.Late) {
                document.RewindDiagnostics(said);
                scene = null;
            }
            if (limits.Expired) {
                document.ErrorOnce(default, DiagnosticCode.DeadlineExceeded);
                return null;
            }
        }
        if (scene is not null)
            SecurityInputs.Filter(scene, security);
        return scene;
    }

    private static PixelScene? ArrangeWithOptions(MermaidDocument document, in LayoutSettings options) {
        options.Validate();
        if (options.Mode == LayoutMode.Cells || document.Parser is not IPixelLayout layout)
            return TryArrangeCells(document, options.CellColumns, options.Culture, options.Now, out TextScene? cells) ? new PixelScene(cells!) { AuthoredTitle = cells!.AuthoredTitle, AuthoredDescription = cells.AuthoredDescription } : null;
        if (document.Unread)
            return null;
        foreach (Diagnostic diagnostic in document.Diagnostics) {
            // 3xx errors are the cell path's own limits; they do not apply here.
            if (diagnostic.Severity == DiagnosticSeverity.Error && (int)diagnostic.Code < 300)
                return null;
        }
        if (!Metadata(document, out MermaidLabelText heading, out string? title, out string? description, out _, pixelLayout: true))
            return null;
        string? caption = heading.Text;
        // The type's own budgets for the engine just chosen, where the host set none.
        LayoutSettings themed = Diagrams.MermaidLimits.TypeDefaults(document, LayoutEngines.Choose(document, ThemeReader.Apply(document, options))) with { Caption = heading };
        if (document.HasEmbeddedDiagrams && options.Embedding is null)
            themed = themed with { Embedding = new EmbeddingContext(options) };
        StyleValues.WarnLargeFontSizes(document, themed.Theme?.Tokens ?? Layout.Themes.ThemeTokens.Classic);
        // A layout in lanes has a work budget besides its size budgets: reported as too many edges when it runs out.
        var saved = Layout.Pixels.Swimlanes.LaneWork.Begin(themed.Engine == Layout.Pixels.GraphEngine.Swimlane || Diagrams.MermaidLimits.IsSwimlaneType(document));
        var compass = Layout.Pixels.Compass.CompassWork.Begin();
        PixelSceneBuilder builder;
        System.Numerics.Vector2 size;
        try {
            if (!layout.Arrange(document, themed, caption, out builder, out size))
                return null;
            Diagrams.MermaidLimits.WarnPlainLanes(document, Layout.Pixels.Swimlanes.LaneWork.Left);
            if (Layout.Pixels.Compass.CompassWork.t_straight > 0)
                Diagrams.MermaidLimits.ReportStraightRoutes(document, Layout.Pixels.Compass.CompassWork.t_straight);
        }
        catch (Layout.Pixels.Swimlanes.LaneWork.Exhausted) {
            Diagrams.MermaidLimits.OverLaneWork(document);
            return null;
        }
        finally {
            Layout.Pixels.Swimlanes.LaneWork.End(saved);
            Layout.Pixels.Compass.CompassWork.End(compass);
        }
        // A size no raster or SVG can hold (an empty usecase under layout: grid measured −∞) fails here, once for every type,
        // rather than throwing from GetSize or writing a NaN viewBox later.
        if (!(float.IsFinite(size.X) && float.IsFinite(size.Y) && size.X >= 0 && size.Y >= 0)) {
            Diagrams.MermaidLimits.FailSize(document, default);
            return null;
        }
        if (ThemeReader.SvgUseMaxWidth(document) is { } useMaxWidth)
            builder.UseMaxWidth = useMaxWidth;
        PixelScene scene = builder.Build(size.X, size.Y, title ?? caption, description, themed.Theme);
        // The SVG is drawn whatever its size; a PNG at 1x would be over the cap, so a host learns before RenderPng throws.
        if (!scene.CanRasterize(new RasterSettings(), out _, out _))
            document.WarnOnce(default, DiagnosticCode.RasterTooLarge);
        scene.ClassNames = SvgClassNames.Of(document.Parser);
        if (AstNames.On && scene.ClassNames is { } classes)
            scene.ClassNames = classes.With(Imaging.Svg.SvgAstIds.Of(scene.Parts, classes.Ast));
        scene.FlattenNestedLinks(document);
        scene.Chart?.Attach(scene);
        return scene;
    }

    /// <summary>The front matter title of an embedded diagram, which it draws as its caption.</summary>
    internal static MermaidLabelText Caption(MermaidDocument document) =>
        Metadata(document, out MermaidLabelText caption, out _, out _, out _, pixelLayout: true) ? caption : default;

    /// <summary>
    /// Reads the caption (front matter <c>title</c>) and the last accessible title and description, and reports the scene
    /// limits on them: front matter over <see cref="MaxFrontMatterLines"/> lines, text over <see cref="MaxMetadataLength"/>
    /// characters, or text the renderer cannot show. Pixel configuration lines use their own reader's limits and do not
    /// count as display metadata. Pixel Architecture titles are metadata-only; the last body title fills an absent accessible title.
    /// </summary>
    private static bool Metadata(MermaidDocument document, out MermaidLabelText caption, out string? title, out string? description, out bool preamble, bool pixelLayout = false) {
        caption = default;
        title = description = null;
        preamble = false;
        if (document.TryGetFrontMatter(out FrontMatter frontMatter)) {
            preamble = true;
            int lines = 1;
            SourceSpan config = pixelLayout && frontMatter.TryGetEntry("config", out FrontMatterEntry configuration) ? configuration.ValueSpan : default;
            foreach (Range range in frontMatter.Content.Split('\n')) {
                // Pixel configuration has its own typed limits; its lines are not display metadata.
                int begin = frontMatter.ContentSpan.Start + range.Start.GetOffset(frontMatter.Content.Length);
                int end = frontMatter.ContentSpan.Start + range.End.GetOffset(frontMatter.Content.Length);
                if (!config.IsEmpty && begin >= config.Start && end <= config.End)
                    continue;
                if (!frontMatter.Content[range].IsWhiteSpace())
                    lines++;
            }

            if (lines > MaxFrontMatterLines)
                return document.FailOnce(frontMatter.Node.Span, DiagnosticCode.MetadataTooLong, Diagrams.Cap.Length(MaxFrontMatterLines, "The front matter", host: false, lines, "lines"));
            if (frontMatter.TryGetEntry("title", out FrontMatterEntry entry)) {
                caption = FrontMatterTitle.Read(document, entry);
                if (!SyntaxReader.ValidDiagramLabel(caption.Text))
                    return document.FailOnce(entry.ValueSpan, DiagnosticCode.InvalidLabelText);
            }
        }

        AccessibleTitle lastAccessibleTitle = default;
        bool hasAccessibleTitle = false;
        foreach (AccessibleTitle node in document.Descendants<AccessibleTitle>()) {
            preamble = true;
            if (!Valid(document, node.TextSpan, node.NormalizedText))
                return false;
            lastAccessibleTitle = node;
            hasAccessibleTitle = true;
        }
        if (hasAccessibleTitle)
            title = lastAccessibleTitle.NormalizedText.ToString();

        if (pixelLayout && title is null && DiagramProfile.Of(document).Family == DiagramFamily.Architecture) {
            Title bodyTitle = default;
            bool found = false;
            foreach (Title node in document.Descendants<Title>()) {
                bodyTitle = node;
                found = true;
            }
            if (found) {
                preamble = true;
                title = MermaidText.Decode(bodyTitle.NormalizedText);
                if (!Valid(document, bodyTitle.TextSpan, title.AsSpan()))
                    return false;
            }
        }

        foreach (AccessibleDescription node in document.Descendants<AccessibleDescription>()) {
            preamble = true;
            description = node.IsMultiline && DiagramProfile.Of(document).Family != DiagramFamily.EventModeling
                ? JoinLines(node.NormalizedText) : node.NormalizedText.ToString();
            if (!Valid(document, node.TextSpan, description.AsSpan()))
                return false;
        }

        return true;
    }

    /// <summary>The non-blank lines of a brace description, each trimmed, joined with <c>\n</c>.</summary>
    private static string JoinLines(ReadOnlySpan<char> text) {
        var builder = new StringBuilder(text.Length);
        foreach (Range range in text.Split('\n')) {
            ReadOnlySpan<char> line = text[range].Trim();
            if (line.IsEmpty)
                continue;
            if (builder.Length > 0)
                builder.Append('\n');
            builder.Append(line);
        }

        return builder.ToString();
    }

    private static bool Valid(MermaidDocument document, SourceSpan span, ReadOnlySpan<char> value) {
        if (value.Length > MaxMetadataLength)
            return document.FailOnce(span, DiagnosticCode.MetadataTooLong, Diagrams.Cap.Length(MaxMetadataLength, "A title or accessibility text", host: false, value.Length));
        bool eventModeling = DiagramProfile.Of(document).Family == DiagramFamily.EventModeling;
        if (eventModeling && !IsXmlText(value))
            return document.FailOnce(span, DiagnosticCode.InvalidLabelText);
        foreach (char c in value) {
            if (char.IsControl(c) && c is not ('\r' or '\n' or '\t') &&
                !(eventModeling && c is >= '\u007f' and <= '\u009f'))
                return document.FailOnce(span, DiagnosticCode.InvalidLabelText);
        }

        return true;
    }

    internal static bool IsXmlText(ReadOnlySpan<char> text) {
        for (int i = 0; i < text.Length; i++) {
            char current = text[i];
            if (char.IsHighSurrogate(current) && i + 1 < text.Length && char.IsLowSurrogate(text[i + 1])) {
                i++;
                continue;
            }
            if (!System.Xml.XmlConvert.IsXmlChar(current))
                return false;
        }
        return true;
    }
}
