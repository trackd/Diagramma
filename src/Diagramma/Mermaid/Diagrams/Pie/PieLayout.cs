using Diagramma.Charts;
using System.Linq;
using System.Numerics;
using Diagramma.Layout.Pixels;
using Diagramma.Mermaid.Parsing;
using static Diagramma.Mermaid.Parsing.Tokens.SyntaxReader;
using static Diagramma.Rendering.Palette;
using static Diagramma.Rendering.Scenes.SceneComposer;

namespace Diagramma.Mermaid.Diagrams.Pie;

/// <summary>
/// Pie scene path: parse into a <see cref="MermaidDocument"/>, then draw the slices as <see cref="Sector"/>s with a legend beside
/// (40 columns or more) or below the plot. Renderer limits are 3xx diagnostics.
/// </summary>
internal static partial class PieLayout {
    internal const int MaxSlices = 32;

    internal static bool Arrange(MermaidDocument document, int available, CultureInfo? culture, out TextScene? scene) => Read(document, available, culture, null, out scene);

    /// <summary>Draws the parsed rows in pixels, using the host's item and decoded-label budgets.</summary>
    internal static bool Arrange(MermaidDocument document, in LayoutSettings options, string? caption, out PixelSceneBuilder scene, out Vector2 size) {
        var chart = new PixelChart(PieConfiguration.FamilyPalette(document, options), caption);
        bool drawn = Read(document, 80, options.Culture, chart, out _);
        (scene, size) = (chart.Scene, chart.Size);
        return drawn;
    }

    private static bool Read(MermaidDocument document, int available, CultureInfo? culture, PixelChart? chart, out TextScene? scene) {
        scene = null;
        if (chart is null && document.HasErrors)
            return false;
        // Room for a slice a row, up to what a pie usually has, rather than growing from four by doubling.
        int room = Math.Min(document.NodeCount, 64);
        var slices = new List<(string Label, double Value, SourceSpan Span)>(room);
        var labels = new HashSet<string>(room, StringComparer.Ordinal);
        List<List<PixelTextLine>?>? styled = null; // the slices' names that draw styled runs
        List<PixelTextLine>? titleRuns = null;
        string? title = null;
        bool showData = false;
        SourceSpan keyword = default;
        for (int row = 1; row < document.NodeCount; row++) {
            ref SyntaxRow current = ref document.Row(row);
            switch (current.Kind) {
                case SyntaxKind.PieDiagram:
                    keyword = document.Data<PieDiagramData>(row).Keyword;
                    showData = !document.Data<PieDiagramData>(row).ShowData.IsEmpty;
                    break;
                case SyntaxKind.Title: {
                    SourceSpan text = document.Data<PreambleData>(row).Value;
                    title = Decode(document.Text(text));
                    if (!Label(document, title, text, chart))
                        return false;
                    titleRuns = Styled(document, text, document.Text(text), ref title);
                    break;
                }
                case SyntaxKind.PieSlice: {
                    ref PieSliceData data = ref document.Data<PieSliceData>(row);
                    if (!double.IsFinite(data.Number))
                        break;
                    // Mermaid keys and draws a slice by its label after `="x"` in a tag reads as `='x'`.
                    string key = PieLabels.Decode(MermaidLabelText.TagQuotes(MermaidLabelText.LineFeeds(MermaidText.WithoutComments(document.Text(data.Label)), dropBlankLines: true)));
                    if (!labels.Add(key))
                        break;
                    string label = MermaidText.Decode(key);
                    // The text writes what a styled or tagged label reads as, as Mermaid 13's text does and as the SVG draws it.
                    List<PixelTextLine>? runs = Styled(document, data.Label, key, ref label);
                    if (chart is null && runs is null && label.Contains('<'))
                        label = MermaidLabelText.ReadText(document, data.Label, label, false).Text;
                    if (slices.Count >= (chart?.Options.MaxNodes ?? MaxSlices))
                        return document.Fail(current.Span, DiagnosticCode.TooManyNodes, Cap.Nodes(chart?.Options.MaxNodes ?? MaxSlices, "slices", chart is not null));
                    if (!Label(document, label, data.Label, chart))
                        return false;
                    if (chart is not null && runs is not null) {
                        styled ??= [];
                        while (styled.Count < slices.Count)
                            styled.Add(null);
                        styled.Add(runs);
                    }
                    slices.Add((label, data.Number, current.Span));
                    AstNames.Tell(current.Span, key);
                    break;
                }
            }
        }

        if (chart is not null)
            // Mermaid 13 draws a pie with no slices as its empty circle, outlined in pieEmptyStrokeColor (diagram-pie render.ts).
            return Draw(document, chart, slices, showData, title, styled, titleRuns);
        if (slices.Count == 0 || (slices.Max(static slice => slice.Value) <= 0 && !LabelWarnings.t_text))
            return TitleAlone(document, title, keyword, available, out scene);
        return Draw(document, slices, showData, title, available, DisplayCulture.OrInvariant(culture), out scene) || document.Fail(keyword, DiagnosticCode.LayoutFailed);
    }

    private static bool Draw(MermaidDocument document, List<(string Label, double Value, SourceSpan Span)> slices, bool showData, string? title, int available, CultureInfo culture, out TextScene? scene) {
        scene = null;
        double maximum = slices.Max(static slice => slice.Value);
        // Slices that are all 0 have no circle: Mermaid 13's text lists them, each at 0%.
        bool flat = maximum <= 0;
        double total = 0;
        foreach ((string? Label, double Value, _) in slices)
            total += flat ? 0 : Value / maximum;
        int width = Math.Min(available, 80);
        bool side = width >= 40 && !flat;
        int plotWidth = side ? Math.Min(32, (width / 2) - 3) : width - 2;
        int plotHeight = (plotWidth + 1) / 2;
        if (plotWidth < 6 || plotHeight < 3)
            return false;
        int legendX = side ? plotWidth + 3 : 0;
        int legendWidth = width - legendX - 2;
        if (legendWidth < 1)
            return false;
        var legends = new List<List<string>>();
        int legendRows = 0;
        // The shares are written as Mermaid 13 writes them: each alone, over the plain sum, as a whole percent.
        Span<double> values = stackalloc double[slices.Count];
        for (int i = 0; i < slices.Count; i++)
            values[i] = slices[i].Value;
        (double unit, double sum) = PieShares.Total(values);
        Span<char> percentage = stackalloc char[16];
        foreach ((string label, double value, _) in slices) {
            ReadOnlySpan<char> share = percentage[..PieShares.Format(PieShares.Share(value, unit, sum), percentage)];
            string text = showData ? string.Create(culture, $"{label}: {value:G} ({share})") : string.Create(CultureInfo.InvariantCulture, $"{label} ({share})");
            var lines = new List<string>();
            if (!Wrap(text, legendWidth, lines))
                return false;
            legends.Add(lines);
            legendRows += lines.Count + 1;
        }

        int legendY = side || flat ? 0 : plotHeight + 1;
        int height = flat ? legendRows : Math.Max(plotHeight, legendY + legendRows);
        if (!MermaidLimits.FitsText(width, height))
            return false;
        var canvas = new CellCanvas(width, height);
        double angle = -Math.PI / 2;
        int row = legendY;
        for (int i = 0; i < slices.Count; i++) {
            (string? Label, double Value, _) = slices[i];
            double sweep = flat ? 0 : Value / maximum / total * Math.Tau;
            var color = TextColor.Of(ChartColors[i % ChartColors.Length]);
            var sector = new Sector(1, 0, plotWidth, plotHeight, angle, sweep, color, Label, Value);
            if (!flat)
                canvas.Sector(sector);
            var geometry = new SectorGeometry(sector);
            for (int y = 0; y < plotHeight && !flat; y++) {
                for (int x = 1; x <= plotWidth; x++) {
                    if (geometry.Contains(x, y))
                        canvas.Put(x, y, '█');
                }
            }

            canvas.Label(legendX, row, "■", new() { Color = color });
            foreach (string line in legends[i])
                canvas.Label(legendX + 2, row++, line);
            row++;
            angle += sweep;
        }

        return canvas.TryBuild(out string cells) && Caption(canvas.Scene(document.Source, cells), title, width, out scene);
    }

    /// <summary>
    /// The runs of a name or title that draws styled ones (a markdown string, markdown under <c>markdownAlwaysOn</c>, or tags), whose
    /// plain text goes to <paramref name="label"/>; null when it is drawn as text. <see cref="Label"/> has given its warnings.
    /// </summary>
    private static List<PixelTextLine>? Styled(MermaidDocument document, SourceSpan span, ReadOnlySpan<char> written, ref string label) {
        // A slice's label comes without its quotes; a title keeps them.
        bool markdown = MermaidLabelText.TakeMarkdownString(ref written, unquote: false, MermaidLabelText.IsQuoted(document, span, single: true));
        if (!markdown) {
            markdown = ThemeReader.MarkdownAlwaysOn(document);
            if (!markdown && !written.Contains('<') || MermaidLabelText.HasMath(written))
                return null;
        }
        if (!MermaidLabelText.NeedsMarkup(written, markdown) || !RichLabel.TryRead(written.ToString(), markdown, out List<PixelTextLine> lines, out string plain))
            return null;
        MermaidLabelText.SpaceTabs(lines);
        label = plain;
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

    private static bool Label(MermaidDocument document, string text, SourceSpan span, PixelChart? chart) {
        LabelWarnings.CheckWritten(document, span, document.Text(span), MermaidLabelText.IsQuoted(document, span, single: true));
        int limit = chart?.Options.MaxLabelLength ?? 512;
        if (chart is not null && text.Length > limit)
            return document.Fail(span, DiagnosticCode.TextTooLong, Cap.Length(limit, "A label", host: true, text.Length));
        return ValidDiagramLabel(text, maxLength: limit) || document.Fail(span, DiagnosticCode.InvalidLabelText);
    }
}
