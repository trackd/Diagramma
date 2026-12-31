using System.Collections;
using System.Globalization;
using Diagramma.Charts;

namespace Diagramma.PowerShell;

/// <summary>How New-DiagramChart draws the values.</summary>
public enum DiagramChartKind {
    /// <summary>A line through the values.</summary>
    Line,
    /// <summary>A line with the area below it filled.</summary>
    Area,
    /// <summary>Bars.</summary>
    Bar,
    /// <summary>A line that goes in steps.</summary>
    Step,
    /// <summary>Points.</summary>
    Scatter,
    /// <summary>How many values are in each range.</summary>
    Histogram,
    /// <summary>Slices of a whole.</summary>
    Pie,
}

/// <summary>Makes a chart of objects; Show-Diagram, Export-Diagram and Convert-Diagram draw it as a picture.</summary>
[Cmdlet(VerbsCommon.New, "DiagramChart", HelpUri = "https://x64.se/Diagramma/cmdlets/new-diagramchart/")]
[OutputType(typeof(ChartModel))]
public sealed class NewDiagramChartCommand : DiagramCommand {
    private sealed record Row(string Series, object? X, double Y);

    private readonly List<Row> _rows = [];
    private Selector _x = null!, _group = null!;
    private Selector[] _y = [];
    private int _taken, _leftOut;

    /// <summary>The objects, or the values themselves.</summary>
    [Parameter(Mandatory = true, ValueFromPipeline = true)]
    [AllowNull]
    public PSObject? InputObject { get; set; }

    /// <summary>How the values are drawn. Without it, bars for names and a line for numbers and times.</summary>
    [Parameter(Position = 0)]
    public DiagramChartKind Kind { get; set; }

    /// <summary>The names, numbers or times along the chart: a property's name or a script block.</summary>
    [Parameter]
    [ValidateNotNull]
    public object? X { get; set; }

    /// <summary>The values: a property's name or a script block; several make a series each.</summary>
    [Parameter]
    [ValidateNotNullOrEmpty]
    public object[]? Y { get; set; }

    /// <summary>What tells the series apart: a property's name or a script block.</summary>
    [Parameter]
    [ValidateNotNull]
    public object? Group { get; set; }

    /// <summary>How many objects to draw at most.</summary>
    [Parameter]
    [ValidateRange(1, int.MaxValue)]
    public int First { get; set; } = int.MaxValue;

    /// <summary>The heading.</summary>
    [Parameter]
    [ValidateNotNullOrEmpty]
    public string? Title { get; set; }

    /// <summary>Whether bars and areas stand on each other.</summary>
    [Parameter]
    public ChartStacking Stacking { get; set; }

    /// <summary>How the values are placed: evenly or by their logarithm.</summary>
    [Parameter]
    [ValidateSet(nameof(ChartScale.Linear), nameof(ChartScale.Logarithmic))]
    public ChartScale Scale { get; set; }

    /// <summary>The unit behind the values.</summary>
    [Parameter]
    [ValidateNotNullOrEmpty]
    public string? Unit { get; set; }

    /// <summary>Draws the values to the right and the names down the side.</summary>
    [Parameter]
    public SwitchParameter Horizontal { get; set; }

    private bool Has(string name) => MyInvocation.BoundParameters.ContainsKey(name);

    /// <inheritdoc/>
    protected override void BeginProcessing() => Prepare(() => {
        _x = Selector.From(nameof(X), X, "Name");
        _y = Y is null ? [Selector.From(nameof(Y), null, "Value", "Count")] : Array.ConvertAll(Y, y => Selector.From(nameof(Y), y));
        _group = Selector.From(nameof(Group), Group);
        if (Has(nameof(Kind)) && Kind == DiagramChartKind.Pie) {
            foreach (string name in (string[])[nameof(Group), nameof(Stacking), nameof(Scale), nameof(Unit), nameof(Horizontal)]) {
                if (Has(name))
                    throw new SettingException("ParameterNotUsed", $"-{name} means nothing for a pie.", name);
            }
            if (_y.Length > 1)
                throw new SettingException("ParameterNotUsed", "A pie has one -Y.");
        }
        if (Has(nameof(Kind)) && Kind == DiagramChartKind.Histogram && X is not null)
            throw new SettingException("ParameterNotUsed", "-X means nothing for a histogram: it sorts the values into ranges by itself.", nameof(X));
    });

    /// <inheritdoc/>
    protected override void ProcessRecord() {
        if (InputObject is null) {
            Fail("NoInput", ErrorCategory.InvalidData, "The object is empty ($null).", null);
            return;
        }
        if (InputObject.BaseObject is IEnumerable list and not string and not IDictionary && !MyInvocation.ExpectingInput) {
            foreach (object? item in list) {
                if (item is not null)
                    Take(PSObject.AsPSObject(item));
            }
        }
        else {
            Take(InputObject);
        }
    }

    /// <summary>The property to draw when nobody named one: what a process takes of the memory, or else the first number that is no key.</summary>
    private string? Numeric(PSObject item) {
        if (item.BaseObject is System.Diagnostics.Process || ObjectReader.Is(item, "System.Diagnostics.Process"))
            return "WorkingSet64";
        var reader = new ObjectReader((script, argument) => SessionState.InvokeCommand.InvokeScript(SessionState, ScriptBlock.Create(script), argument), null, isAll: false);
        var every = new ObjectReader((_, _) => [], null, isAll: false);
        foreach (ObjectMember member in reader.Members(item).Concat(every.Members(item))) {
            string name = member.Name;
            bool isKey = name.Equals("Id", StringComparison.OrdinalIgnoreCase) || name.EndsWith("Id", StringComparison.Ordinal) || name.EndsWith("ID", StringComparison.Ordinal);
            if (!isKey && !name.Equals(_x.Asked, StringComparison.OrdinalIgnoreCase) && !name.Equals(_group.Asked, StringComparison.OrdinalIgnoreCase) && IsNumber(member))
                return name;
        }
        return null;
    }

    private static bool IsNumber(ObjectMember member) {
        Type? type = member.Property is null ? member.Read(out _) is { } value ? Records.Unwrap(value).GetType() : null
            : LanguagePrimitives.TryConvertTo(member.Property.TypeNameOfValue, out Type said) ? said : null;
        type = type is null ? null : Nullable.GetUnderlyingType(type) ?? type;
        return type is { IsEnum: false } && Type.GetTypeCode(type) is >= TypeCode.SByte and <= TypeCode.Decimal;
    }

    private void Take(PSObject item) {
        if (_taken == First) {
            _leftOut++;
            return;
        }
        // The first object decides for all.
        if (_taken == 0 && Y is null && !ObjectReader.IsPlain(item) && _y[0].Of(item) is null && !_y[0].IsFound && Numeric(item) is { } number) {
            _y = [Selector.From(nameof(Y), number)];
            WriteVerbose($"The values are from {number}. -Y takes another property.");
        }
        _taken++;
        try {
            Try(item, () => {
                // A number is its own value.
                bool isValue = Y is null && item.BaseObject is IConvertible and not string and not bool and not DateTime and not PSCustomObject;
                object? x = isValue && X is null ? null : _x.Of(item);
                string? group = _group.Text(item);
                double[] values = isValue ? [Convert.ToDouble(item.BaseObject, CultureInfo.InvariantCulture)] : Array.ConvertAll(_y, y => ValueOf(y, item));
                for (int i = 0; i < values.Length; i++) {
                    string series = values.Length == 1 ? "" : NameOf(i);
                    _rows.Add(new(group is null ? series : series.Length == 0 ? group : $"{group} {series}", x, values[i]));
                }
            });
        }
        catch (RuntimeException exception) when (exception is not PipelineStoppedException) {
            WriteError(new ErrorRecord(exception.ErrorRecord, exception));
        }
    }

    // Nothing where a value should be is a gap, unless the object cannot have one.
    private static double ValueOf(Selector y, PSObject item) => y.Of(item) is null && y.IsFound ? double.NaN : y.Number(item);

    private string NameOf(int i) => _y[i].Caption.Length > 0 ? _y[i].Caption : _y[i].Asked.Length > 0 ? _y[i].Asked : string.Create(CultureInfo.InvariantCulture, $"{i + 1}");

    /// <inheritdoc/>
    protected override void EndProcessing() {
        if (_leftOut > 0)
            WriteWarning($"{_leftOut} more were left out. -First sets how many are drawn.");
        if (_x.IsMistyped)
            WriteWarning($"No object has the property '{Names.Clean(_x.Asked)}' that -X names.");
        if (_group.IsMistyped)
            WriteWarning($"No object has the property '{Names.Clean(_group.Asked)}' that -Group names.");
        if (_rows.Count == 0) {
            WriteVerbose("There was no value to draw.");
            return;
        }
        Try(null, () => WriteObject(Chart()));
    }

    private ChartModel Chart() {
        // One kind of place for all: times if every one is a time, numbers if every one is a number, and else names.
        bool isPlain = _rows.TrueForAll(row => row.X is null);
        bool areTimes = !isPlain && _rows.TrueForAll(row => row.X is DateTime or DateTimeOffset or DateOnly);
        bool areNumbers = !isPlain && !areTimes && _rows.TrueForAll(row => row.X is IConvertible and not string and not bool and not Enum and not DateTime);
        bool areNames = !isPlain && !areTimes && !areNumbers;
        DiagramChartKind kind = Has(nameof(Kind)) ? Kind : areNames ? DiagramChartKind.Bar : DiagramChartKind.Line;
        if (kind == DiagramChartKind.Pie)
            return ChartModel.Pie([.. _rows.Select((row, i) => Selector.ToText(row.X) ?? string.Create(CultureInfo.InvariantCulture, $"{i + 1}"))], [.. _rows.Select(row => row.Y)], Title);

        var chart = new ChartModel { Title = Title, Stacking = Stacking, Horizontal = Horizontal };
        chart.YAxis.Unit = Unit;
        if (Has(nameof(Scale)))
            chart.YAxis.Scale = Scale;
        ChartKind drawn = Enum.Parse<ChartKind>(kind.ToString());
        List<IGrouping<string, Row>> series = [.. _rows.GroupBy(row => row.Series, StringComparer.Ordinal)];
        string[] names = areNames && kind != DiagramChartKind.Histogram ? [.. _rows.Select(row => Selector.ToText(row.X) ?? "").Distinct(StringComparer.Ordinal)] : [];
        // One series can have a name twice, as two files in two folders have; several are matched by theirs.
        bool isRepeated = names.Length > 0 && series.Exists(one => one.DistinctBy(row => Selector.ToText(row.X) ?? "", StringComparer.Ordinal).Count() < one.Count());
        if (isRepeated && series.Count > 1)
            throw new SettingException("NameTwice", "A series has two values for one name of -X. Add them up first, for example with Group-Object and Measure-Object.");
        if (names.Length > 0)
            chart.XAxis.Categories = isRepeated ? [.. _rows.Select(row => Selector.ToText(row.X) ?? "")] : names;

        foreach (IGrouping<string, Row> one in series) {
            string? name = one.Key.Length == 0 ? null : one.Key;
            if (kind == DiagramChartKind.Histogram || isPlain || isRepeated) {
                chart.Add(drawn, name, [.. one.Select(row => row.Y)]);
            }
            else if (areTimes) {
                Row[] rows = InOrder(one, row => TimeOf(row.X!), kind);
                chart.Add(drawn, name, Array.ConvertAll(rows, row => TimeOf(row.X!)), Array.ConvertAll(rows, row => row.Y));
            }
            else if (areNumbers) {
                Row[] rows = InOrder(one, row => Convert.ToDouble(row.X, CultureInfo.InvariantCulture), kind);
                chart.Add(drawn, name, Array.ConvertAll(rows, row => Convert.ToDouble(row.X, CultureInfo.InvariantCulture)), Array.ConvertAll(rows, row => row.Y));
            }
            else {
                var values = one.ToDictionary(row => Selector.ToText(row.X) ?? "", row => row.Y, StringComparer.Ordinal);
                chart.Add(drawn, name, Array.ConvertAll(names, x => values.TryGetValue(x, out double value) ? value : double.NaN));
            }
        }
        return chart;
    }

    // A line goes from left to right, in whatever order its objects came.
    private static Row[] InOrder<T>(IEnumerable<Row> rows, Func<Row, T> place, DiagramChartKind kind) => kind == DiagramChartKind.Scatter ? [.. rows] : [.. rows.OrderBy(place)];

    private static DateTimeOffset TimeOf(object value) => value is DateTimeOffset time ? time : new DateTimeOffset(Selector.ToTime(value)!.Value);
}
