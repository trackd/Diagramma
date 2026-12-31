using System.Numerics;
using static Diagramma.Mermaid.Parsing.Tokens.SyntaxReader;

namespace Diagramma.Mermaid.Diagrams.TreeView;

/// <summary>
/// Tree views in pixels, as Mermaid draws them: a line for each node below a root of their own, joined to what it is in, with
/// descriptions in a column of their own.
/// </summary>
internal static class TreeViewLayout {
    // A row's icon that no pack or host draws; 1 is a file and 2 a folder.
    private const int UnknownIcon = 3;
    private const int Icon = 0x546e7a, About = 0x6a9955, Highlight = 0xffc107;

    internal static bool Arrange(MermaidDocument document, in LayoutSettings options, string? caption, out PixelSceneBuilder scene, out Vector2 size) {
        TreeViewAppearance paint = TreeViewConfiguration.TreeViewPaint(document, options);
        var chart = new PixelChart(paint.FontSize is float fontSize && fontSize != options.Font.Size
            ? options with { Font = options.Font with { Size = fontSize } } : options, caption);
        TreeViewConfiguration.TreeViewMetrics geometry = TreeViewConfiguration.TreeViewGeometry(document);
        ReadOnlySpan<ThemeReader.TreeViewIconMapping> iconMappings = TreeViewConfiguration.TreeViewIconMappings(document);
        string? defaultIconPack = ThemeReader.TreeViewDefaultIconPack(document);
        (scene, size) = (chart.Scene, default);
        string? title = null;
        var rows = new List<(int Row, int Parent, int Depth, string Name, string About, bool Marked, bool Folder, int Icon)> { (0, -1, 0, "/", string.Empty, false, true, geometry.ShowIcons == true ? 2 : 0) };
        // Negative icon indices reference host answers; ordinary rows retain their existing storage.
        List<DiagramIcon>? hostIcons = null;
        List<SceneStyle>? labelStyles = null;
        int classCount = 0;
        var indexOf = new Dictionary<int, int>();
        for (int row = 1; row < document.NodeCount; row++) {
            switch (document.Row(row).Kind) {
                case SyntaxKind.Title: {
                    SourceSpan text = new Title(new SyntaxNode(document, row)).TextSpan;
                    LabelWarnings.CheckWritten(document, text, document.Text(text), MermaidLabelText.IsQuoted(document, text), icons: false);
                    title = LabelMarkup.Decode(document, chart, document.Text(text));
                    if (!ValidDiagramLabel(title))
                        return document.Fail(text, DiagnosticCode.InvalidLabelText);
                    break;
                }
                case SyntaxKind.TreeViewNode: {
                    var node = new TreeViewNode(new SyntaxNode(document, row));
                    if (rows.Count > options.MaxNodes)
                        return document.Fail(document.Row(row).Span, DiagnosticCode.TooManyNodes, Cap.Nodes(options.MaxNodes, "files and folders", host: true));
                    // Mermaid 13 draws an icon reference (`fa:fa-car`) in a name or description as written.
                    bool quoted = node.NameForm != TextForm.Plain;
                    LabelWarnings.CheckWritten(document, node.NameSpan, node.Name, quoted, icons: false);
                    // A plain name or description keeps its runs of blanks (diagram-treeview layout/layout.ts asWritten).
                    ReadOnlySpan<char> words = MermaidText.WithoutComments(node.Name);
                    // A file name keeps its underscores under markdownAlwaysOn: `init.py` is another file than `__init__.py`.
                    string name = !quoted && MermaidLabelText.IsUnderscoredName(words) ? words.Trim().ToString()
                        : LabelMarkup.Decode(document, chart, words, fold: false, quoted: quoted);
                    // A description is one line beside the name: a line break in it is a blank, so that it keeps off the rows around it.
                    string about = LabelMarkup.Decode(document, chart, MermaidText.WithoutComments(node.Description), fold: false).Replace('\n', ' ');
                    if (!ValidDiagramLabel(name, literal: true) || !ValidDiagramLabel(about, literal: true))
                        return document.Fail(document.Row(row).Span, DiagnosticCode.InvalidLabelText);
                    // Others come from packs. None is written as nothing, or so.
                    int icon = node.Icon switch { "file" or "mermaid-treeview:file" => 1, "folder" or "mermaid-treeview:folder" => 2, _ => 0 };
                    SourceSpan iconSpan = node.IconSpan;
                    ReadOnlySpan<char> reference = node.Icon;
                    if (!node.HasIcon && geometry.ShowIcons == true) {
                        SourceSpan mappedSpan = default;
                        string? decodedReference = null;
                        ThemeReader.TreeViewIcon mapped = node.IsFolder ? ThemeReader.TreeViewIcon.Missing : TreeViewConfiguration.DetectTreeViewIcon(iconMappings, name, out mappedSpan, out decodedReference);
                        icon = mapped switch {
                            ThemeReader.TreeViewIcon.None or ThemeReader.TreeViewIcon.Unsupported => 0,
                            ThemeReader.TreeViewIcon.File => 1,
                            ThemeReader.TreeViewIcon.Folder => 2,
                            _ => node.IsFolder ? 2 : 1
                        };
                        iconSpan = mappedSpan;
                        reference = decodedReference is not null ? decodedReference : TreeViewConfiguration.TreeViewIconReference(document, mappedSpan);
                    }
                    if (!reference.IsEmpty && reference is not "none") {
                        if (options.IconResolver is not null && ResolveIcon(reference, icon == 0 ? defaultIconPack : null, iconSpan, options.IconResolver, out DiagramIcon hostIcon)) {
                            (hostIcons ??= []).Add(hostIcon);
                            icon = -hostIcons.Count;
                        }
                        else if (icon == 0) {
                            ReportIcon(document, iconSpan);
                            icon = UnknownIcon;
                        }
                    }
                    int parent = indexOf.GetValueOrDefault(document.Row(row).Parent, 0);
                    // A node may sit as deep as the limit under a top node, and no deeper (Mermaid 13 limits.spec.ts); the
                    // hidden root is row 0, so a top node is at depth 1 here.
                    if (rows[parent].Depth > options.MaxDepth)
                        return document.Fail(document.Row(row).Span, DiagnosticCode.NestingTooDeep, Cap.Depth(options.MaxDepth, "Folders", host: true));
                    indexOf[row] = rows.Count;
                    rows.Add((row, parent, rows[parent].Depth + 1, name, about, false, node.IsFolder, icon));
                    break;
                }
                case SyntaxKind.StyleClassReference when indexOf.TryGetValue(document.Row(row).Parent, out int owner): {
                    SourceSpan span = document.Row(row).Span;
                    if (document.Text(span) is "highlight") {
                        if (++classCount > options.MaxStyleEntries)
                            return document.Fail(span, DiagnosticCode.StyleLimitExceeded, Cap.Styles(options.MaxStyleEntries, "classes on boxes", host: true));
                        rows[owner] = rows[owner] with { Marked = true };
                    }
                    else {
                        SceneStyle resolved = default;
                        if (!HostClassStyles.Apply(document, span, ref resolved, options.ClassResolver, ref classCount, options.MaxStyleEntries))
                            return false;
                        // TreeView attaches external classes to the name label, not the row or description.
                        if (!resolved.Fill.IsDefault || !resolved.Stroke.IsDefault || resolved.StrokeWidth.HasValue || resolved.StrokeDash.HasValue)
                            HostClassStyles.Unresolved(document, span);
                        var labelStyle = new SceneStyle { Color = resolved.Color, Decoration = resolved.Decoration };
                        if (!labelStyle.Color.IsDefault || (labelStyle.Decoration ?? LabelDecoration.None) != LabelDecoration.None) {
                            labelStyles ??= new(rows.Count);
                            while (labelStyles.Count <= owner)
                                labelStyles.Add(default);
                            labelStyles[owner] = labelStyles[owner].Merge(labelStyle);
                        }
                    }
                    break;
                }
            }
        }
        // Mermaid 13's one layout in every theme; without a theme, the default theme's colours.
        DiagramTheme theme = options.Theme ?? DiagramTheme.Mermaid12;
        // Mermaid 13 draws no tree view title (D484): it stays the scene's heading only.
        float top = chart.BeginUntitled(title, 0);
        // The rows start at the left edge of the connectors' stroke, half a line in (13.0.0 layout.ts boundsOf). A row is its
        // label and a padding on each side, so a name of several lines has a higher row and an empty one a row of padding only.
        float lineThickness = geometry.LineThickness ?? 1, shift = lineThickness / 2;
        float paddingX = geometry.PaddingX ?? 5, paddingY = geometry.PaddingY ?? 5;
        float step = (geometry.RowIndent ?? 10) + paddingX, margin = shift + paddingX;
        const float iconSide = 14, iconRoom = 18;
        float lineStroke = lineThickness * PixelScene.LinePixel;
        float[] tops = new float[rows.Count + 1];
        tops[0] = top;
        float names = 0, abouts = 0;
        // The colours of Mermaid 13's tree view table (diagram-treeview theme/table.ts): v12's black label and lines and
        // blue-grey icons, the dark entry's text and line colours and lighter icons on a dark page.
        int background = theme.Background.Rgb;
        bool dark = ((((background >> 16) & 255) * 299) + (((background >> 8) & 255) * 587) + ((background & 255) * 114)) < 128000;
        int labelColor = (dark ? theme.Text : 0).Rgb, lineColor = (dark ? theme.Line : 0).Rgb, iconColor = dark ? 0x90a4ae : Icon;
        int? directoryColor = null;
        if (theme.Tokens.Family == ThemeFamily.Indigo) {
            // Mermaid 13's indigo family: names in the text ink, guide lines in the node border colour, and
            // directory names in an indigo of their own unless the author sets the label colour.
            labelColor = theme.Text.Rgb;
            lineColor = theme.NodeStroke.Rgb;
            directoryColor = dark ? 0xb9bcff : 0x2f3391;
        }
        RgbaColor labelInk = paint[TreeViewAppearance.Role.Label] ?? new(labelColor);
        RgbaColor directoryInk = paint[TreeViewAppearance.Role.DirectoryLabel]
            ?? (directoryColor is int indigo && paint[TreeViewAppearance.Role.Label] is null ? new(indigo) : labelInk);
        RgbaColor lineInk = paint[TreeViewAppearance.Role.Line] ?? new(lineColor);
        RgbaColor iconInk = paint[TreeViewAppearance.Role.Icon] ?? new(iconColor);
        RgbaColor descriptionInk = paint[TreeViewAppearance.Role.Description] ?? new(About);
        RgbaColor highlightFill = paint[TreeViewAppearance.Role.HighlightBackground] ?? new(Highlight, 38);
        RgbaColor highlightStroke = paint[TreeViewAppearance.Role.HighlightStroke] ?? new(Highlight);
        for (int i = 0; i < rows.Count; i++) {
            (_, _, int depth, string name, string about, _, bool folder, int icon) = rows[i];
            SceneStyle style = labelStyles is not null && i < labelStyles.Count ? labelStyles[i] : default;
            bool bold = folder || ((style.Decoration ?? LabelDecoration.None) & LabelDecoration.Bold) != 0;
            names = MathF.Max(names, (depth * step) + (icon != 0 ? iconRoom : 0) + NameWidth(chart, name, bold));
            float height = NameHeight(chart, name, bold) + (2 * paddingY);
            if (rows[i].Marked)
                height = MathF.Max(height, 3);
            // An icon beside an empty name keeps clear of the rows above and below.
            if (icon != 0)
                height = MathF.Max(height, iconSide);
            tops[i + 1] = tops[i] + height;
            abouts = MathF.Max(abouts, about.Length == 0 ? 0 : chart.Width(about));
        }
        float descriptionGap = 16;
        float column = margin + names + descriptionGap;
        float ink = margin + names + (abouts > 0 ? descriptionGap + abouts : 0), right = ink - shift + paddingX;
        // Each highlight box runs 8 px past the width so far, which then grows to 2 px past the box, so each later box is
        // 10 px wider (13.0.0 layout.ts addHighlights).
        float canvasRight = right;
        // A node's part has its index.
        foreach ((int row, int parent, _, string name, string about, _, bool folder, _) in rows) {
            chart.Scene.Part(folder || new SyntaxNode(document, row).As<TreeViewNode>().Nodes.GetEnumerator().MoveNext() ? ScenePartKind.Group : ScenePartKind.Node, string.Empty, about.Length == 0 ? name : name + "\n" + about, parent, sourceSpan: row == 0 ? null : document.Row(row).Span,
                ast: !AstNames.On ? null : row == 0 ? AstName.None : about.Length == 0 && document.Text(document.Data<TreeViewNodeData>(row).Name).SequenceEqual(name) ? null
                    : new("node:", document.Text(document.Data<TreeViewNodeData>(row).Name).ToString()));
        }

        int[] last = new int[rows.Count];
        for (int i = 0; i < rows.Count; i++) {
            if (rows[i].Parent >= 0)
                last[rows[i].Parent] = i;
        }
        for (int i = 0; i < rows.Count; i++) {
            (_, int parent, int depth, string name, string about, bool marked, bool folder, int icon) = rows[i];
            RgbaColor nameInk = folder ? directoryInk : labelInk;
            SceneStyle style = labelStyles is not null && i < labelStyles.Count ? labelStyles[i] : default;
            LabelDecoration decoration = (style.Decoration ?? LabelDecoration.None) | (folder ? LabelDecoration.Bold : LabelDecoration.None);
            bool bold = (decoration & LabelDecoration.Bold) != 0;
            float x = margin + (depth * step), line = tops[i + 1] - tops[i], y = tops[i] + (line / 2);
            var corner = new Vector2(x - paddingX, tops[i]);
            float text = x + (icon != 0 ? iconRoom : 0);
            var end = new Vector2(text + NameWidth(chart, name, bold) + chart.Em(0.25f), tops[i + 1]);
            // To the end of the widest row.
            if (marked) {
                float boxRight = shift + canvasRight + 8;
                canvasRight = boxRight - shift + 2;
                ink = MathF.Max(ink, boxRight + 0.5f);
                chart.Fill(corner.X, corner.Y + 1, boxRight - corner.X, line - 2, highlightFill.Rgb, highlightFill.Alpha, 3);
                chart.Scene.StrokeRectangle(new(corner.X, corner.Y + 1), new(boxRight, corner.Y + line - 1), 3, highlightStroke, PixelScene.LinePixel);
            }
            float iconTop = tops[i] + MathF.Min(paddingY, line - iconSide);
            if (icon == UnknownIcon) {
                PixelIcons.Unknown(chart, new(x, iconTop), iconSide);
            }
            else if (icon > 0) {
                DrawIcon(chart, new(x, iconTop), iconSide, icon == 2, iconInk);
            }
            else if (icon < 0) {
                DiagramIcon hostIcon = hostIcons![-icon - 1];
                float side = iconSide;
                var font = new LabelFont { Size = side, Face = hostIcon.Face };
                float width = font.Measure(hostIcon.Glyph);
                if (width > side) {
                    font = font with { Size = side * side / width };
                    width = font.Measure(hostIcon.Glyph);
                }
                PixelIcons.Draw(chart.Scene, hostIcon.Glyph, font, new(x + (side / 2), iconTop + (side / 2)), iconInk.Rgb, width, iconInk.Alpha);
            }
            chart.Scene.Area(i, corner, end);
            if (about.Length > 0)
                chart.Scene.Area(i, new(column, y - (line / 2)), new(column + chart.Width(about), y + (line / 2)));
            if (parent >= 0)
                chart.Scene.StrokeLine(new(x - step, y), new(x - paddingX, y), lineInk, lineStroke);
            // From below its name to the last thing in it.
            if (last[i] > 0)
                chart.Scene.StrokeLine(new(x, tops[i + 1]), new(x, ((tops[last[i]] + tops[last[i] + 1]) / 2) + shift), lineInk, lineStroke);
            if (IsBlock(chart, name)) {
                PixelText block = chart.Wrap(name, float.PositiveInfinity, bold);
                chart.Block(block, text, y - (block.Size.Y / 2), color: style.Color.IsDefault ? nameInk.Rgb : style.Color.Paint, decoration: decoration,
                    alpha: style.Color.IsDefault ? nameInk.Alpha : (byte)255, leftAligned: true);
            }
            else if (style == default) {
                chart.Text(name, text, y, color: nameInk.Rgb, bold: folder, alpha: nameInk.Alpha);
            }
            else {
                chart.Put(name, chart.Font, text, y, chart.Width(name, bold), style.Color.IsDefault ? nameInk.Rgb : style.Color.Paint, decoration, alpha: style.Color.IsDefault ? nameInk.Alpha : (byte)255);
            }
            // The description is centred on its row, as the name is (13.0.0: dominant-baseline middle at the label's y).
            if (about.Length > 0) {
                PixelText description = chart.Wrap(about, float.PositiveInfinity);
                chart.Block(description, column, y - (description.Size.Y / 2), color: descriptionInk.Rgb, decoration: LabelDecoration.Italic, alpha: descriptionInk.Alpha);
            }
        }
        chart.Finish(MathF.Max(canvasRight, ink), tops[^1]);
        size = chart.Size;
        return true;
    }

    /// <summary>A name with markup or of several lines, which the chart lays out as a block.</summary>
    private static bool IsBlock(PixelChart chart, string name) => name.Contains('\n') || chart.IsStyled(name);

    private static float NameWidth(PixelChart chart, string name, bool bold) =>
        IsBlock(chart, name) ? chart.Wrap(name, float.PositiveInfinity, bold).Size.X : chart.Width(name, bold);

    /// <summary>The first line is as high as the font's ascent and descent, each line after it a line height (13.0.0 layout.ts <c>runsText</c>).</summary>
    private static float NameHeight(PixelChart chart, string name, bool bold) =>
        name.Length == 0 ? 0 : (chart.Options.Font is { Face: null, Kind: not LabelFontKind.Sans } font ? font.LineHeight : chart.Em(1.1169f)) + (IsBlock(chart, name) ? chart.Wrap(name, float.PositiveInfinity, bold).Size.Y - chart.Line : 0);

    /// <summary>Missing host glyphs retain their original source location across retries.</summary>
    /// <summary>
    /// Asks the host for an icon. A name without a pack that is not Mermaid's own <c>file</c> or <c>folder</c> is asked for in
    /// <paramref name="defaultPack"/> when there is one, as <c>pack:name</c> (diagram-treeview icons.ts <c>qualify</c>); the
    /// portable glyphs are still found by the name as written.
    /// </summary>
    private static bool ResolveIcon(ReadOnlySpan<char> reference, string? defaultPack, SourceSpan span, IDiagramIconResolver resolver, out DiagramIcon icon) {
        if (defaultPack is null || reference.Contains(':'))
            return PixelIcons.Resolve(reference, span, resolver, out icon);
        int length = defaultPack.Length + 1 + reference.Length;
        Span<char> qualified = length <= 128 ? stackalloc char[length] : new char[length];
        defaultPack.CopyTo(qualified);
        qualified[defaultPack.Length] = ':';
        reference.CopyTo(qualified[(defaultPack.Length + 1)..]);
        return PixelIcons.Resolve(qualified, span, resolver, out icon) || PixelIcons.Resolve(reference, span, null, out icon);
    }

    private static void ReportIcon(MermaidDocument document, SourceSpan span) {
        foreach (Diagnostic diagnostic in document.Diagnostics) {
            if (diagnostic.Code == DiagnosticCode.NotRendered && diagnostic.Span == span)
                return;
        }

        document.Report(DiagnosticSeverity.Info, span, DiagnosticCode.NotRendered);
    }

    // Mermaid's two glyphs in their 24-unit box (diagram-treeview render/glyphs.ts), their corners' arcs as two or three
    // points. The file's folded corner is cut out: its outline goes in to the hole and back along the same line.
    private static readonly Vector2[] s_folder = [
        new(10.59f, 4.59f), new(9.94f, 4.15f), new(9.17f, 4), new(4, 4), new(3, 4.27f), new(2.27f, 5), new(2, 6), new(2, 18),
        new(2.27f, 19), new(3, 19.73f), new(4, 20), new(20, 20), new(21, 19.73f), new(21.73f, 19), new(22, 18), new(22, 8),
        new(21.73f, 7), new(21, 6.27f), new(20, 6), new(12.83f, 6),
    ];
    private static readonly Vector2[] s_file = [
        new(6, 2), new(5, 2.27f), new(4.27f, 3), new(4, 4), new(4, 20), new(4.27f, 21), new(5, 21.73f), new(6, 22), new(18, 22),
        new(19, 21.73f), new(19.73f, 21), new(20, 20), new(20, 8.83f), new(19.85f, 8.06f), new(19.41f, 7.41f), new(14.59f, 2.59f),
        new(13.94f, 2.15f), new(13.17f, 2), new(13.5f, 3.9f), new(18.1f, 8.5f), new(14.5f, 8.5f), new(13.79f, 8.21f),
        new(13.5f, 7.5f), new(13.5f, 3.9f), new(13.17f, 2),
    ];

    /// <summary>Mermaid's folder, or its sheet with a folded corner, in a square of <paramref name="size"/> from <paramref name="at"/>.</summary>
    private static void DrawIcon(PixelChart chart, Vector2 at, float size, bool folder, RgbaColor color) {
        ReadOnlySpan<Vector2> glyph = folder ? s_folder : s_file;
        Buffer32<Vector2> room = default;
        Span<Vector2> points = ((Span<Vector2>)room)[..glyph.Length];
        for (int i = 0; i < points.Length; i++)
            points[i] = at + (glyph[i] * (size / 24));
        chart.Scene.FillPolygon(points, color);
    }
}
