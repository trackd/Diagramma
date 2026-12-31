using System.Globalization;
using System.Text;
using Diagramma.Mermaid;
using Diagramma.Mermaid.Diagrams.Cartesian;
using Diagramma.Mermaid.Diagrams.Gantt;
using Diagramma.Mermaid.Diagrams.Git;
using Diagramma.Mermaid.Diagrams.Journey;
using Diagramma.Mermaid.Diagrams.Packet;
using Diagramma.Mermaid.Diagrams.Pie;
using Diagramma.Mermaid.Diagrams.Quadrant;
using Diagramma.Mermaid.Diagrams.Radar;
using Diagramma.Mermaid.Diagrams.Sankey;
using Diagramma.Mermaid.Diagrams.Treemap;
using Diagramma.Mermaid.Diagrams.Venn;
using Diagramma.Mermaid.Diagrams.Wardley;
using Diagramma.Mermaid.Syntax;

namespace Diagramma.Editor.Suggestions;

/// <summary>One value of a statement. <paramref name="Before"/> stands before it where the source leaves it out, which is at an empty <paramref name="Span"/>.</summary>
internal readonly record struct ItemValue(string Name, SourceSpan Span, double Number, DiagramValueKind Kind = DiagramValueKind.Number,
    double Minimum = double.NegativeInfinity, double Maximum = double.PositiveInfinity, string Before = "");

/// <summary>Which parts of a statement are values: the one table that the fields, the drags and the edits of every type go by.</summary>
internal static class Values {
    public const string Value = "Value", From = "From", To = "To", Across = "Across", Up = "Up", Start = "Start", End = "End", Length = "Length", Bits = "Bits",
        Size = "Size", Score = "Score", Evolution = "Evolution", Visibility = "Visibility", Tag = "Tag";

    public static List<ItemValue> Of(SyntaxNode node, string source) => node.Kind switch {
        SyntaxKind.PieSlice when node.As<PieSlice>() is var slice => [new(Value, slice.ValueSpan, slice.Value, Minimum: 0)],
        SyntaxKind.CartesianValue when node.As<CartesianValue>() is var value => [new(Value, value.ValueSpan, value.Value)],
        SyntaxKind.CartesianAxis when node.As<CartesianAxis>() is { MinimumSpan.IsEmpty: false } axis => [new(From, axis.MinimumSpan, axis.Minimum), new(To, axis.MaximumSpan, axis.Maximum)],
        SyntaxKind.QuadrantPoint when node.As<QuadrantPoint>() is var point => [new(Across, point.XSpan, point.X, Minimum: 0, Maximum: 1), new(Up, point.YSpan, point.Y, Minimum: 0, Maximum: 1)],
        SyntaxKind.RadarValue when node.As<RadarValue>() is var value => [new(Value, value.ValueSpan, value.Value, Minimum: 0)],
        SyntaxKind.SankeyLink when node.As<SankeyLink>() is var link => [new(Value, link.ValueSpan, link.Value, Minimum: 0)],
        SyntaxKind.PacketField when node.As<PacketField>() is var field => [new(Bits, field.BoundsSpan, field.Bits, Minimum: 1)],
        SyntaxKind.TreemapItem when node.As<TreemapItem>() is { IsLeaf: true } leaf => [new(Value, leaf.ValueSpan, leaf.Value, Minimum: 0)],
        SyntaxKind.VennArea when node.As<VennArea>() is var area => [area.Size is { } size ? new(Size, area.SizeSpan, size, Minimum: 0) : new(Size, new(node.Span.End, 0), double.NaN, Minimum: 0, Before: ": ")],
        SyntaxKind.JourneyTask when node.As<JourneyTask>() is var task => [new(Score, task.ScoreSpan, task.Score)],
        SyntaxKind.GanttTask => Task(node.As<GanttTask>()),
        SyntaxKind.GitCommit => [Text(node, node.As<GitCommit>().TagSpan)],
        SyntaxKind.GitMerge => [Text(node, node.As<GitMerge>().TagSpan)],
        SyntaxKind.GitCherryPick => [Text(node, node.As<GitCherryPick>().TagSpan)],
        SyntaxKind.WardleyComponent when node.As<WardleyComponent>() is var component => Place(source, component.NameSpan.End, node.Span.End),
        SyntaxKind.WardleyMark when node.As<WardleyMark>() is var mark => Place(source, mark.TextSpan.IsEmpty ? node.Span.Start : mark.TextSpan.End, node.Span.End),
        SyntaxKind.WardleyEvolve when node.As<WardleyEvolve>() is var evolve && Last(source, evolve.NameSpan.End, node.Span.End) is { IsEmpty: false } target => [Share(Evolution, source, target)],
        _ => [],
    };

    // An empty tag is written too.
    private static ItemValue Text(SyntaxNode node, SourceSpan tag) =>
        new(Tag, tag.Start > 0 ? tag : new(node.Span.End, 0), double.NaN, DiagramValueKind.Text, Before: tag.Start > 0 ? "" : " tag: ");

    private static List<ItemValue> Task(GanttTask task) {
        var values = new List<ItemValue>();
        // Another start follows a task, and is written as its name.
        if (task.StartKind == GanttStartKind.Date)
            values.Add(new(Start, task.StartSpan, Seconds(task.StartDate), DiagramValueKind.Date));
        if (task.EndKind == GanttEndKind.Date)
            values.Add(new(End, task.EndSpan, Seconds(task.EndDate), DiagramValueKind.Date));
        else if (task.EndKind == GanttEndKind.Duration && task.DurationMonths == 0)
            values.Add(new(Length, task.EndSpan, task.Duration.TotalSeconds, DiagramValueKind.Duration, Minimum: 0));
        else if (task.EndKind == GanttEndKind.Duration)
            values.Add(new(Length, task.EndSpan, double.NaN, DiagramValueKind.Duration, Minimum: 0)); // a month is no number of seconds
        return values;
    }

    /// <summary><c>[visibility, evolution]</c>, the first brackets behind a name.</summary>
    private static List<ItemValue> Place(string source, int from, int end) {
        int open = source.IndexOf('[', from, end - from), close = open < 0 ? -1 : source.IndexOf(']', open, end - open), comma = close < 0 ? -1 : source.IndexOf(',', open, close - open);
        return comma < 0 ? [] : [
            Share(Evolution, source, Trimmed(source, comma + 1, close)),
            Share(Visibility, source, Trimmed(source, open + 1, comma)),
        ];
    }

    // Mermaid reads a number up to 1 as a share, and a larger one as a percentage.
    private static ItemValue Share(string name, string source, SourceSpan span) =>
        double.TryParse(span.Of(source), NumberStyles.Float, CultureInfo.InvariantCulture, out double number) ? new(name, span, number, Minimum: 0, Maximum: number > 1 ? 100 : 1) : new(name, span, double.NaN, Minimum: 0, Maximum: 1);

    private static SourceSpan Last(string source, int from, int end) {
        SourceSpan rest = Trimmed(source, from, end);
        int blank = rest.Of(source).LastIndexOfAny(' ', '\t');
        return SourceSpan.FromBounds(rest.Start + blank + 1, rest.End);
    }

    private static SourceSpan Trimmed(string source, int start, int end) {
        while (start < end && char.IsWhiteSpace(source[start]))
            start++;
        while (end > start && char.IsWhiteSpace(source[end - 1]))
            end--;
        return SourceSpan.FromBounds(start, end);
    }

    private static double Seconds(DateTime date) => (date - DateTime.UnixEpoch).TotalSeconds;

    // ---- Writing ----

    /// <summary>How a value is written that a person or a drag gave: a date in the chart's own form, and a duration in the unit it has.</summary>
    /// <exception cref="EditException">It is none.</exception>
    public static string Write(SourceModel model, in ItemValue value, string given) {
        given = given.Trim();
        if (value.Kind == DiagramValueKind.Text) {
            return given.AsSpan().ContainsAny('"', '\r', '\n') ? throw new EditException("A tag is one line without the sign \".")
                : value.Before.Length == 0 || given.Length == 0 ? given : $"{value.Before}\"{given}\"";
        }
        if (value.Kind == DiagramValueKind.Number) {
            if (!double.TryParse(given, NumberStyles.Float, CultureInfo.InvariantCulture, out double number) || !double.IsFinite(number))
                throw new EditException("This needs a number.");
            if (number < value.Minimum || number > value.Maximum) {
                throw new EditException(value.Maximum == double.PositiveInfinity
                    ? string.Create(CultureInfo.InvariantCulture, $"This needs a number from {value.Minimum} up.") : string.Create(CultureInfo.InvariantCulture, $"This needs a number from {value.Minimum} to {value.Maximum}."));
            }
            // A Wardley map reads no number without a point.
            if (value.Name is Evolution or Visibility && !given.Contains('.', StringComparison.Ordinal))
                given += ".0";
            // In a percentage, 1 and less would be read as a share.
            return value.Maximum == 100 && number is > 0 and <= 1 ? (number / 100).ToString(CultureInfo.InvariantCulture) : value.Before + given;
        }
        if (value.Kind == DiagramValueKind.Duration) {
            if (given is not [.., 's'] || !long.TryParse(given.AsSpan(0, given.Length - 1), NumberStyles.None, CultureInfo.InvariantCulture, out long seconds))
                return given.Length == 0 ? throw new EditException("This needs a length, such as 3d, 2w or 4h.") : given;
            string old = value.Span.Of(model.Document.Source).ToString();
            (char Unit, int Seconds)[] units = [('w', 604800), ('d', 86400), ('h', 3600), ('m', 60), ('s', 1)];
            // The unit that it has, or a smaller one in which it is whole.
            int at = Math.Max(0, Array.FindIndex(units, unit => old.EndsWith(unit.Unit)));
            while (seconds % units[at].Seconds != 0)
                at++;
            return string.Create(CultureInfo.InvariantCulture, $"{seconds / units[at].Seconds}{units[at].Unit}");
        }
        if (!DateTime.TryParseExact(given, ["yyyy-MM-dd", "yyyy-MM-dd'T'HH:mm", "yyyy-MM-dd'T'HH:mm:ss"], CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime date))
            return given.Length == 0 ? throw new EditException("This needs a date.") : given;
        string format = "YYYY-MM-DD";
        foreach (SyntaxNode node in model.Nodes) {
            if (node.Kind == SyntaxKind.GanttSetting && node.As<GanttSetting>().Kind == GanttSettingKind.DateFormat)
                format = node.As<GanttSetting>().Value.ToString();
        }
        return Date(date, format) ?? given;
    }

    /// <summary>A date in a format of Mermaid's; null for one with names or other parts.</summary>
    private static string? Date(DateTime date, string format) {
        if (format is "X" or "x")
            return ((long)Seconds(date) * (format is "x" ? 1000 : 1)).ToString(CultureInfo.InvariantCulture);
        var text = new StringBuilder();
        for (int i = 0; i < format.Length;) {
            int run = i;
            while (run < format.Length && format[run] == format[i])
                run++;
            string? part = format[i..run] switch {
                "YYYY" => date.ToString("yyyy", CultureInfo.InvariantCulture),
                "YY" => date.ToString("yy", CultureInfo.InvariantCulture),
                "MM" => date.ToString("MM", CultureInfo.InvariantCulture),
                "DD" => date.ToString("dd", CultureInfo.InvariantCulture),
                "HH" => date.ToString("HH", CultureInfo.InvariantCulture),
                "mm" => date.ToString("mm", CultureInfo.InvariantCulture),
                "ss" => date.ToString("ss", CultureInfo.InvariantCulture),
                var other => char.IsAsciiLetter(other[0]) && other != "T" ? null : other,
            };
            if (part is null)
                return null;
            _ = text.Append(part);
            i = run;
        }
        return text.ToString();
    }
}
