namespace Diagramma.Imaging.Svg;

/// <summary>What a colour paints, which decides the variable a colour that several variables hold is written as.</summary>
internal enum SvgPaint : byte { Fill, Stroke, Text }

/// <summary>
/// The theme's colours by Mermaid 13's theme variable names, for <see cref="SvgOptions.CssVariables"/>: a colour the SVG writes
/// that is one of them is written <c>var(--mermaid-&lt;name&gt;,#rrggbb)</c>, so a host page that sets the variable re-colours
/// it and one that does not sees the same colour. The SVG writer sees colours, not their roles: a colour that several
/// variables hold is written as the first one for what it paints (a text, a stroke, a fill), then the first in this order.
/// </summary>
internal sealed class SvgThemeVariables {
    // Where a theme slot reads a Mermaid variable (core/src/theme/vocabulary.ts), with what it paints.
    private static readonly (string Name, SvgPaint Paint)[] s_names = [
        ("background", SvgPaint.Fill), ("mainBkg", SvgPaint.Fill), ("nodeBorder", SvgPaint.Stroke), ("lineColor", SvgPaint.Stroke),
        ("nodeTextColor", SvgPaint.Text), ("textColor", SvgPaint.Text), ("titleColor", SvgPaint.Text), ("clusterBkg", SvgPaint.Fill),
        ("clusterBorder", SvgPaint.Stroke), ("edgeLabelBackground", SvgPaint.Fill), ("noteBkgColor", SvgPaint.Fill),
        ("noteBorderColor", SvgPaint.Stroke), ("noteTextColor", SvgPaint.Text), ("actorBkg", SvgPaint.Fill),
        ("actorBorder", SvgPaint.Stroke), ("actorTextColor", SvgPaint.Text), ("activationBkgColor", SvgPaint.Fill),
        ("activationBorderColor", SvgPaint.Stroke), ("taskBkgColor", SvgPaint.Fill), ("doneTaskBkgColor", SvgPaint.Fill),
        ("activeTaskBkgColor", SvgPaint.Fill), ("critBkgColor", SvgPaint.Fill), ("pie", SvgPaint.Fill), ("git", SvgPaint.Fill),
        ("cScale", SvgPaint.Fill),
    ];
    private const byte Pie = 22, Git = 23, Scale = 24;

    private readonly int[] _rgb;
    private readonly byte[] _name, _number;
    private int _count;

    private SvgThemeVariables(DiagramTheme theme, SvgPalettes palettes) {
        int pies = palettes.HasFlag(SvgPalettes.Pie) ? Math.Min(theme.Pie.Count, 12) : 0;
        int gits = palettes.HasFlag(SvgPalettes.Git) ? Math.Min(theme.Git.Count, 8) : 0;
        int scales = palettes.HasFlag(SvgPalettes.Scale) ? Math.Min(theme.Scale.Count, 12) : 0;
        int capacity = Pie + pies + gits + scales;
        (_rgb, _name, _number) = (new int[capacity], new byte[capacity], new byte[capacity]);
        Add(0, theme.Background.Rgb);
        Add(1, theme.NodeFill.Rgb);
        Add(2, theme.NodeStroke.Rgb);
        Add(3, theme.Line.Rgb);
        Add(4, theme.NodeText.Rgb);
        Add(5, theme.Text.Rgb);
        Add(6, theme.Title.Rgb);
        Add(7, theme.ClusterFill.Rgb);
        Add(8, theme.ClusterStroke.Rgb);
        if (theme.EdgeLabelBackground is { } edgeLabel)
            Add(9, edgeLabel.Rgb);
        Add(10, theme.NoteFill.Rgb);
        Add(11, theme.NoteStroke.Rgb);
        Add(12, theme.NoteText.Rgb);
        Add(13, theme.ActorFill.Rgb);
        Add(14, theme.ActorStroke.Rgb);
        Add(15, theme.ActorText.Rgb);
        Add(16, theme.ActivationFill.Rgb);
        Add(17, theme.ActivationStroke.Rgb);
        Add(18, theme.Task.Rgb);
        Add(19, theme.TaskDone.Rgb);
        Add(20, theme.TaskActive.Rgb);
        Add(21, theme.TaskCritical.Rgb);
        // pie1..pie12, git0..git7, cScale0..cScale11: only for the types that draw with them.
        for (int i = 0; i < pies; i++)
            Add(Pie, theme.Pie[i].Rgb, i + 1);
        for (int i = 0; i < gits; i++)
            Add(Git, theme.Git[i].Rgb, i);
        for (int i = 0; i < scales; i++)
            Add(Scale, theme.Scale[i].Rgb, i);
    }

    /// <summary>The variables of <paramref name="theme"/> for a diagram drawn with <paramref name="palettes"/>, or null without a theme.</summary>
    internal static SvgThemeVariables? Of(DiagramTheme? theme, SvgPalettes palettes) => theme is null ? null : new(theme, palettes);

    private void Add(byte name, int rgb, int number = -1) {
        _rgb[_count] = rgb & 0xffffff;
        _name[_count] = name;
        _number[_count] = (byte)(number + 1);
        _count++;
    }

    /// <summary>The name of the variable that holds <paramref name="rgb"/> and its number (-1 for none); false when none does.</summary>
    internal bool TryGet(int rgb, SvgPaint paint, out string name, out int number) {
        rgb &= 0xffffff;
        int first = -1;
        for (int i = 0; i < _count; i++) {
            if (_rgb[i] != rgb)
                continue;
            if (s_names[_name[i]].Paint == paint) {
                first = i;
                break;
            }
            if (first < 0)
                first = i;
        }
        if (first < 0) {
            (name, number) = (string.Empty, -1);
            return false;
        }
        (name, number) = (s_names[_name[first]].Name, _number[first] - 1);
        return true;
    }
}
