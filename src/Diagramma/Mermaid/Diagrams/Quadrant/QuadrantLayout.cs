using System.Linq;
using System.Numerics;
using static Diagramma.Mermaid.Parsing.Tokens.SyntaxReader;

namespace Diagramma.Mermaid.Diagrams.Quadrant;

/// <summary>
/// Quadrant scene path: parse into a <see cref="MermaidDocument"/>, then write Mermaid 13's text drawing (the frame of four named
/// boxes, the axis ends outside it, each point a number with a key below). A styled or classed point's number and key take its
/// color; its radius and stroke, which text cannot draw, warn <see cref="DiagnosticCode.AsciiDropped"/> as Mermaid 13's text does.
/// Renderer limits are 3xx diagnostics.
/// </summary>
internal static partial class QuadrantLayout {
    internal const int MinWidth = 20;

    internal static bool Arrange(MermaidDocument document, int width, string? caption, CultureInfo? culture, out TextScene? scene) => Read(document, width, culture, null, out scene, caption);

    /// <summary>Draws a parsed diagram in pixels, from the same rows and with the same limits.</summary>
    internal static bool Arrange(MermaidDocument document, in LayoutSettings options, string? caption, out PixelSceneBuilder scene, out Vector2 size) {
        var chart = new PixelChart(options, caption);
        bool drawn = Read(document, 80, options.Culture, chart, out _);
        (scene, size) = (chart.Scene, chart.Size);
        return drawn;
    }

    private static bool Read(MermaidDocument document, int width, CultureInfo? culture, PixelChart? chart, out TextScene? scene, string? caption = null) {
        // A label's scratch, one label at a time: a stackalloc in the loop would have this method fully optimised on a cold start.
        Buffer128<char> gapBuffer = default, quoteBuffer = default;
        scene = null;
        if (chart is null && document.HasErrors)
            return false;
        string? title = null;
        string[] quadrants = ["", "", "", ""];
        string xLow = string.Empty, xHigh = string.Empty, yLow = string.Empty, yHigh = string.Empty;
        bool xArrow = false, yArrow = false;
        var points = new List<(string Label, double X, double Y)>();
        var pointRows = new List<int>();
        SourceSpan keyword = default;
        // Mermaid 13 counts the points against maxNodes and reports the first over it (diagram-quadrant limits.spec.ts).
        int budget = chart?.Options.MaxNodes ?? MermaidLimits.MaxNodes;
        for (int row = 1; row < document.NodeCount; row++) {
            ref SyntaxRow current = ref document.Row(row);
            switch (current.Kind) {
                case SyntaxKind.QuadrantDiagram:
                    keyword = document.Data<QuadrantDiagramData>(row).Keyword;
                    break;
                case SyntaxKind.Title: {
                    SourceSpan text = document.Data<PreambleData>(row).Value;
                    LabelWarnings.CheckWritten(document, text);
                    title = LabelMarkup.Decode(document, chart, document.Text(text));
                    if (!ValidDiagramLabel(title))
                        return document.Fail(text, DiagnosticCode.InvalidLabelText);
                    break;
                }
                case SyntaxKind.QuadrantAxis: {
                    ref QuadrantAxisData data = ref document.Data<QuadrantAxisData>(row);
                    LabelWarnings.CheckWritten(document, data.Low);
                    if (!data.High.IsEmpty)
                        LabelWarnings.CheckWritten(document, data.High);
                    string low = Text(document, chart, data.Low, gapBuffer, quoteBuffer);
                    string high = data.Arrow.IsEmpty ? string.Empty : Text(document, chart, data.High, gapBuffer, quoteBuffer);
                    if (!ValidDiagramLabel(low) || !ValidDiagramLabel(high))
                        return document.Fail(current.Span, DiagnosticCode.InvalidLabelText);
                    // Mermaid draws the last start label and the last end label written: an axis without one keeps the
                    // earlier end, and an arrow with nothing after it is drawn on the start label.
                    bool arrow = !data.Arrow.IsEmpty && high.Length == 0;
                    if (data.Axis == QuadrantAxisKind.X)
                        xArrow = arrow;
                    else
                        yArrow = arrow;
                    // The text writes the arrow for its charset; the pixels draw it on the label.
                    if (arrow && chart is not null)
                        low = chart.Join("", low, " ⟶");
                    ref string axisLow = ref data.Axis == QuadrantAxisKind.X ? ref xLow : ref yLow;
                    ref string axisHigh = ref data.Axis == QuadrantAxisKind.X ? ref xHigh : ref yHigh;
                    axisLow = low;
                    if (high.Length > 0)
                        axisHigh = high;
                    break;
                }
                case SyntaxKind.QuadrantLabel: {
                    ref QuadrantLabelData data = ref document.Data<QuadrantLabelData>(row);
                    LabelWarnings.CheckWritten(document, data.Text);
                    string label = Text(document, chart, data.Text, gapBuffer, quoteBuffer);
                    if (!ValidDiagramLabel(label))
                        return document.Fail(data.Text, DiagnosticCode.InvalidLabelText);
                    quadrants[data.Index - 1] = label;
                    break;
                }
                case SyntaxKind.QuadrantPoint: {
                    if (points.Count >= budget)
                        return document.Fail(current.Span, DiagnosticCode.TooManyNodes, Cap.Nodes(budget, "points", chart is not null));
                    ref QuadrantPointData data = ref document.Data<QuadrantPointData>(row);
                    LabelWarnings.CheckWritten(document, data.Name);
                    string name = LabelMarkup.Decode(document, chart, TextGaps.Text(document, data.Name, gapBuffer));
                    if (!ValidDiagramLabel(name))
                        return document.Fail(data.Name, DiagnosticCode.InvalidLabelText);
                    // Mermaid 13 leaves out, with a warning, a point whose coordinates are not numbers from 0 to 1 (D226).
                    if (!(data.X is >= 0 and <= 1 && data.Y is >= 0 and <= 1)) {
                        document.Report(DiagnosticSeverity.Warning, current.Span, DiagnosticCode.ValueOutOfRange);
                        break;
                    }
                    pointRows.Add(row);
                    points.Add((name, data.X, data.Y));
                    break;
                }
            }
        }

        Point[] styles = [.. pointRows.Select(row => PointStyle(document, row))];
        if (chart is not null)
            return Draw(document, chart, title, quadrants, xLow, xHigh, yLow, yHigh, points, pointRows, styles, QuadrantConfiguration.QuadrantGeometry(document));
        DroppedStyles(document, pointRows, styles);
        // The chart's own title, else the front matter's.
        return (width >= MinWidth && Draw(document, string.IsNullOrWhiteSpace(title) ? caption : title, quadrants, xLow, xHigh, yLow, yHigh, xArrow, yArrow, points, pointRows, styles, width, culture, out scene))
            || document.FailOnce(keyword, DiagnosticCode.LayoutFailed);
    }

    /// <summary>How a point is drawn, where its style or class says so.</summary>
    private struct Point {
        internal int? Color, Stroke;
        internal float? Radius, Width;
    }

    /// <summary>The class's style, then the point's own.</summary>
    private static Point PointStyle(MermaidDocument document, int row) {
        var style = new Point();
        ReadOnlySpan<char> name = document.Text(document.Data<QuadrantPointData>(row).Class);
        // The last classDef of a name is the class (diagram-quadrant parser.ts).
        for (int i = document.NodeCount - 1; !name.IsEmpty && i > 0; i--) {
            if (document.Row(i).Kind == SyntaxKind.StyleClassDefinition && document.Text(document.Data<StyleStatementData>(i).Targets).SequenceEqual(name)) {
                Apply(i);
                break;
            }
        }

        Apply(row);
        return style;

        void Apply(int owner) {
            for (int child = document.Row(owner).FirstChild; child >= 0; child = document.Row(child).NextSibling) {
                if (document.Row(child).Kind != SyntaxKind.StyleDeclaration)
                    continue;
                var declaration = new StyleDeclaration(new SyntaxNode(document, child));
                ReadOnlySpan<char> value = declaration.Value;
                ReadOnlySpan<char> number = value.EndsWith("px") ? value[..^2] : value;
                switch (declaration.Property) {
                    case "color" when Rgb(value) is { } color:
                        style.Color = color;
                        break;
                    case "stroke-color" when Rgb(value) is { } color:
                        style.Stroke = color;
                        break;
                    case "radius" when float.TryParse(number, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out float radius):
                        style.Radius = Math.Clamp(radius, 0, 64);
                        break;
                    case "stroke-width" when float.TryParse(number, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out float width):
                        style.Width = Math.Clamp(width, 0, 32);
                        break;
                    default:
                        document.Report(DiagnosticSeverity.Info, document.Row(child).Span, DiagnosticCode.NotRendered);
                        break;
                }
            }
        }
    }

    /// <summary>
    /// Mermaid 13's text drops (diagram-quadrant ascii.ts <c>droppedStyle</c>): a point's radius, stroke color or stroke width, and a
    /// class no point uses, which text cannot draw; one <see cref="DiagnosticCode.AsciiDropped"/> warning, at the first.
    /// </summary>
    private static void DroppedStyles(MermaidDocument document, List<int> pointRows, Point[] styles) {
        for (int i = 0; i < styles.Length; i++) {
            if (styles[i].Radius is not null || styles[i].Stroke is not null || styles[i].Width > 0) {
                TextDrops.Warn(document, document.Row(pointRows[i]).Span, "support for some visual styling");
                return;
            }
        }
        for (int row = 1; row < document.NodeCount; row++) {
            if (document.Row(row).Kind != SyntaxKind.StyleClassDefinition)
                continue;
            ReadOnlySpan<char> name = document.Text(document.Data<StyleStatementData>(row).Targets);
            bool used = false;
            for (int point = 1; !used && point < document.NodeCount; point++)
                used = document.Row(point).Kind == SyntaxKind.QuadrantPoint && document.Text(document.Data<QuadrantPointData>(point).Class).SequenceEqual(name);
            if (!used) {
                TextDrops.Warn(document, document.Row(row).Span, "support for some visual styling");
                return;
            }
        }
    }

    /// <summary>A point's color or stroke color: Mermaid takes hex colors with and without the #.</summary>
    internal static int? Rgb(ReadOnlySpan<char> value) => CssColor.TryOpaqueHex(value, bareHex: true, out int rgb) ? rgb : null;

    /// <summary>An axis end or a quadrant's name. One that starts with a markdown string is markdown, the words after the string too.</summary>
    private static string Text(MermaidDocument document, PixelChart? chart, SourceSpan span, Span<char> gaps, Span<char> quotes) {
        ReadOnlySpan<char> written = MermaidLabelText.TagQuotes(TextGaps.Text(document, span, gaps));
        ReadOnlySpan<char> text = Unquoted(written, quotes);
        return LabelMarkup.Decode(document, chart, text, markdown: text != written && written.TrimStart().StartsWith("\"`"));
    }

    /// <summary>
    /// Text that mixes strings and words (<c>"a" b</c>, <c>"`md`" tail</c>) is one run of tokens in Mermaid: the
    /// string and markdown delimiters are dropped and the rest is kept. A text that is one string is left whole: the caller reads
    /// <c>="x"</c> in a tag as <c>='x'</c> first, as Mermaid's source view does, so <c>"&lt;span class="c"&gt;y&lt;/span&gt;"</c> is one.
    /// </summary>
    private static ReadOnlySpan<char> Unquoted(ReadOnlySpan<char> text, Span<char> scratch) {
        int quote = text.IndexOf('"');
        if (quote < 0 || (text.Length >= 2 && text[0] == '"' && text[^1] == '"' && !text[1..^1].Contains('"')))
            return text;
        Span<char> buffer = text.Length <= scratch.Length ? scratch : new char[text.Length];
        text[..quote].CopyTo(buffer);
        int length = quote;
        for (int at = quote; at < text.Length; at++) {
            if (text[at] == '"') {
                if (at + 1 < text.Length && text[at + 1] == '`')
                    at++;
                continue;
            }
            if (text[at] == '`' && at + 1 < text.Length && text[at + 1] == '"') {
                at++;
                continue;
            }
            buffer[length++] = text[at];
        }
        return buffer[..length];
    }
}
