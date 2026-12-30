using Diagramma.Layout.Pixels;

namespace Diagramma.Charts.Scales;

/// <summary>An axis with its range decided: values to fractions of its length and back, and its ticks.</summary>
internal sealed class AxisScale {
    private ChartAxis _axis;
    private int _categories;
    private ChartScale _scale;
    // The ends, transformed: logarithms on a logarithmic axis.
    private double _low, _high;
    private double _outer;
    private bool _pointCategories;

    // Labels of these ticks and of the ones before: an axis that is drawn again mostly has the same.
    private Dictionary<(double Value, double Step), string> _labels = [], _oldLabels = [];
    private (string? Format, string? Unit, TimeZoneInfo Zone, CultureInfo Culture, ChartScale Scale) _labeled;
    // What values are called, for as long as the axis writes them the same way.
    private readonly Dictionary<double, string> _names = [];
    private (string? Format, string? Unit, TimeZoneInfo Zone, CultureInfo Culture, ChartScale Scale, bool Short) _named;
    private readonly List<double> _ticks = [];
    // The culture of the labels being written: the host's, or null for the invariant one.
    private CultureInfo? _culture;

    internal AxisScale(ChartAxis axis, int categories = 0) => (_axis, _categories, _scale) = (axis, categories, axis.Scale ?? ChartScale.Linear);

    /// <summary>Becomes that of an axis as it is now, on <paramref name="scale"/> when the axis leaves that open.</summary>
    internal void Reset(ChartAxis axis, int categories = 0, ChartScale scale = ChartScale.Linear) =>
        (_axis, _categories, _scale, _low, _high, _outer, _pointCategories) = (axis, categories, axis.Scale ?? scale, 0, 0, 0, false);

    /// <summary>The zone times are read in.</summary>
    internal TimeZoneInfo Zone { get; set; } = TimeZoneInfo.Utc;

    internal ChartScale Scale => _scale;
    internal bool IsCategory => _scale == ChartScale.Category;
    internal int Slots => _categories;
    internal double Minimum => Inverse(_low);
    internal double Maximum => Inverse(_high);
    /// <summary>The range as it is drawn, so differences are distances.</summary>
    internal double Span => _high - _low;

    internal double Transform(double value) => _scale != ChartScale.Logarithmic ? value : value > 0 ? Math.Log10(value) : double.NaN;

    private double Inverse(double value) => _scale == ChartScale.Logarithmic ? Math.Pow(10, value) : value;

    /// <summary>
    /// Decides the range from the data's, widened by <paramref name="pad"/> (transformed) at ends the axis does not set. A
    /// <paramref name="reversible"/> axis whose set ends run the other way round runs downwards, as Mermaid draws a reversed range.
    /// </summary>
    internal void Fit(double low, double high, double pad, int ticks, bool nice = true, bool reversible = false) {
        if (IsCategory) {
            (_low, _high) = (-0.5, Math.Max(1, _categories) - 0.5);
            return;
        }
        double? setLow = Set(_axis.Minimum, "minimum"), setHigh = Set(_axis.Maximum, "maximum");
        (_low, _high) = (Transform(low), Transform(high));
        if (!double.IsFinite(_low) || !double.IsFinite(_high))
            (_low, _high) = _scale == ChartScale.Logarithmic ? (0, 1) : (0, setLow ?? 1);
        if (_axis.Minimum is null)
            _low = Finite(_low - pad, _low);
        if (_axis.Maximum is null)
            _high = Finite(_high + pad, _high);
        // Where round ticks would widen an axis, a host's own do.
        for (int i = 0; nice && i < _axis.Ticks?.Count; i++) {
            double tick = Transform(_axis.Ticks[i].Value);
            if (double.IsFinite(tick))
                (_low, _high) = (Math.Min(_low, tick), Math.Max(_high, tick));
        }
        (_low, _high) = (setLow ?? _low, setHigh ?? _high);
        if (_low == _high || (_low > _high && (setLow is null || setHigh is null))) {
            // One value, or a set end beyond the data.
            double room = _scale == ChartScale.Logarithmic ? 1 : Math.Max(1, Math.Abs(_low) * 0.1);
            if (setHigh is null)
                _high = Finite(Math.Max(_low, _high) + room, double.MaxValue);
            if (setLow is null)
                _low = Finite(Math.Min(_low, _high - room) - (setHigh is null && _low == low ? room : 0), double.MinValue);
        }
        bool reversed = reversible && setLow is not null && setHigh is not null && _low > _high;
        if (!(_low < _high) && !reversed)
            throw new InvalidOperationException($"An axis's minimum must be less than its maximum, not {Minimum:R} and {Maximum:R}.");
        if (nice && _axis.Nice && _axis.Ticks is null && _scale is ChartScale.Linear or ChartScale.Logarithmic) {
            double step = _scale == ChartScale.Logarithmic ? 1 : Step(_high - _low, ticks);
            if (step > 0 && double.IsFinite(step)) {
                if (setLow is null)
                    _low = Finite(Math.Floor((_low / step) + 1e-9) * step, _low);
                if (setHigh is null)
                    _high = Finite(Math.Ceiling((_high / step) - 1e-9) * step, _high);
            }
        }
    }

    private double? Set(double? value, string name) {
        if (value is not { } number)
            return null;
        double transformed = Transform(number);
        return double.IsFinite(transformed) ? transformed : throw new InvalidOperationException($"An axis's {name} cannot be {number:R} on this scale.");
    }

    private static double Finite(double value, double otherwise) => double.IsFinite(value) ? value : otherwise;

    /// <summary>1, 2 or 5 times a power of ten, so that about <paramref name="count"/> fit.</summary>
    private static double Step(double range, int count) {
        double power = Math.Pow(10, Math.Floor(Math.Log10(range / count))), ratio = range / count / power;
        return power * (ratio <= 1 + 1e-9 ? 1 : ratio <= 2 + 1e-9 ? 2 : ratio <= 5 + 1e-9 ? 5 : 10);
    }

    /// <summary>Where a value is along the axis: 0 at its start and 1 at its end. NaN for a value it cannot show.</summary>
    internal double Fraction(double value) {
        double fraction = _pointCategories && IsCategory
            ? _categories <= 1 ? 0.5 : value / (_categories - 1)
            : CartesianPlot.Ratio(_low, _high, Transform(value));
        return _outer + (fraction * (1 - (2 * _outer)));
    }

    /// <summary>The value at a fraction of the axis.</summary>
    internal double At(double fraction) {
        double inner = (fraction - _outer) / (1 - (2 * _outer));
        return _pointCategories && IsCategory
            ? _categories <= 1 ? 0 : inner * (_categories - 1)
            : Inverse(CartesianPlot.Lerp(_low, _high, inner));
    }

    /// <summary>The part of the axis at each end that is kept free of values.</summary>
    internal double OuterPadding => _outer;

    internal void SetOuterPadding(double fraction, bool pointCategories = false) =>
        (_outer, _pointCategories) = (Math.Clamp(fraction, 0, 0.49), pointCategories);

    // ----- ticks

    /// <summary>Replaces what is in the list; labels are in <paramref name="culture"/>, or else the invariant one.</summary>
    internal void Ticks(int count, List<(double Value, string Label)> ticks, CultureInfo? culture) {
        _culture = culture;
        ticks.Clear();
        if (_axis.Ticks is { } set) {
            for (int i = 0; i < set.Count; i++)
                ticks.Add(set[i]);
            return;
        }
        if (IsCategory) {
            for (int i = 0; i < _categories; i++)
                ticks.Add((i, _axis.Names is { } categories && i < categories.Count ? categories[i] : (i + 1).ToString(CultureInfo.InvariantCulture)));
            return;
        }
        (_labels, _oldLabels) = (_oldLabels, _labels);
        _labels.Clear();
        _tickFormat = _axis.Format ?? (_scale == ChartScale.Time ? null : TickFormat(count));
        (string?, string?, TimeZoneInfo, CultureInfo, ChartScale) labeled = (_tickFormat, _axis.Unit, Zone, Culture, _scale);
        if (_labeled != labeled)
            _oldLabels.Clear();
        _labeled = labeled;
        if (_scale == ChartScale.Time) {
            Times(count, ticks);
        }
        else if (_scale == ChartScale.Logarithmic) {
            Powers(count, ticks);
        }
        else {
            PixelChart.Ticks(Math.Min(_low, _high), Math.Max(_low, _high), count, _ticks);
            foreach (double tick in _ticks)
                ticks.Add((tick, Kept(tick, -1)));
        }
    }

    /// <summary>A tick's label; a step of -1 is for a number.</summary>
    private string Kept(double value, double step) {
        if (!_labels.TryGetValue((value, step), out string? label)) {
            if (!_oldLabels.TryGetValue((value, step), out label))
                label = step < 0 ? Suffixed(Formatted(value, _tickFormat!)) : Label(value, step);
            _labels.Add((value, step), label);
        }
        return label;
    }

    private void Powers(int count, List<(double, string)> ticks) {
        double step = Math.Max(1, Math.Ceiling((_high - _low) / Math.Max(1, count)));
        for (double power = Math.Ceiling(_low - 1e-9); power <= _high + 1e-9; power += step)
            ticks.Add((Math.Pow(10, power), Kept(Math.Pow(10, power), -1)));
        // Less than a decade has no more than one power of ten in it.
        if (ticks.Count > 1)
            return;
        ticks.Clear();
        PixelChart.Ticks(Minimum, Maximum, count, _ticks);
        foreach (double tick in _ticks) {
            if (tick > 0)
                ticks.Add((tick, Kept(tick, -1)));
        }
    }

    private static readonly double[] s_steps = [1, 2, 5, 10, 15, 30, 60, 120, 300, 600, 900, 1800, 3600, 7200, 10800, 21600, 43200, 86400, 172800, 604800, 1209600];

    private void Times(int count, List<(double, string)> ticks) {
        double range = _high - _low;
        if (range < 2) {
            PixelChart.Ticks(0, range, count, _ticks);
            foreach (double tick in _ticks)
                ticks.Add((_low + tick, Kept(_low + tick, range)));
            return;
        }
        double step = 0;
        foreach (double candidate in s_steps) {
            if (range / candidate <= count) {
                step = candidate;
                break;
            }
        }
        // Round times are round where they are read.
        DateTime first = Local(_low);
        if (step > 0) {
            // 0001-01-01 was a Monday, so weeks start on Mondays.
            long size = (long)(step * TimeSpan.TicksPerSecond), start = (first.Ticks + size - 1) / size * size;
            for (long tick = start; tick <= DateTime.MaxValue.Ticks && ticks.Count <= count * 2; tick += size) {
                double value = Seconds(new DateTime(tick));
                if (value > _high)
                    break;
                // Clocks that go back or forward make a local time come twice or not at all.
                if (value >= _low && (ticks.Count == 0 || value > ticks[^1].Item1))
                    ticks.Add((value, Kept(value, step)));
            }
            return;
        }
        double months = range / (86400 * 30.4375);
        int every = months <= count ? 1 : months <= count * 2 ? 2 : months <= count * 3 ? 3 : months <= count * 6 ? 6 : 12;
        for (; months / every > count && every < 12 * 5000; every *= every % 5 == 0 ? 2 : 5) {
        }
        for (int month = (int)Math.Ceiling(((first.Year * 12) + first.Month - 1) / (double)every) * every; month < 12 * 9999; month += every) {
            double value = Seconds(new DateTime(month / 12, (month % 12) + 1, 1));
            if (value > _high)
                break;
            if (value >= _low)
                ticks.Add((value, Kept(value, every * 86400 * 28.0)));
        }
    }

    private DateTime Local(double seconds) => TimeZoneInfo.ConvertTime(TimeSeries.ToTime(seconds), Zone).DateTime;

    private double Seconds(DateTime local) => TimeSeries.ToSeconds(new DateTimeOffset(Math.Clamp(local.Ticks - Zone.GetUtcOffset(local).Ticks, 0, DateTime.MaxValue.Ticks), TimeSpan.Zero));

    /// <summary>A time with as much detail as steps of that many seconds need.</summary>
    private string Label(double seconds, double step) {
        DateTime local = Local(seconds);
        CultureInfo culture = Culture;
        string text = Formatted(local, _axis.Format ?? (step >= 86400 * 365 ? "yyyy" : step >= 86400 * 28 ? "MMM yyyy" : step >= 86400 ? DayAndMonth(culture) : step >= 60 ? "t" : "T"));
        if (_axis.Format is null && step < 1)
            text += local.ToString("." + (step >= 0.1 ? "f" : step >= 0.01 ? "ff" : "fff"), CultureInfo.InvariantCulture).Replace(".", culture.NumberFormat.NumberDecimalSeparator, StringComparison.Ordinal);
        return Suffixed(text);
    }

    /// <summary>The culture's short date without its year.</summary>
    private static string DayAndMonth(CultureInfo culture) {
        string pattern = culture.DateTimeFormat.ShortDatePattern;
        int year = pattern.IndexOf('y', StringComparison.Ordinal), end = pattern.LastIndexOf('y') + 1;
        if (year < 0)
            return "m";
        string rest = year == 0 ? pattern[end..] : pattern[..year];
        rest = rest.Trim(' ', '/', '.', '-', ',');
        return rest.Length > 1 ? rest : "m";
    }

    private string? _tickFormat;

    /// <summary>The largest number on the axis, without its sign.</summary>
    private double Largest => Math.Max(Math.Abs(Minimum), Math.Abs(Maximum));

    /// <summary>
    /// The format all numbers of the axis share: that of its largest, with the decimals its steps need to have a label each.
    /// </summary>
    private string TickFormat(int count) {
        double largest = Largest;
        string format = PixelChart.NumberFormat(largest);
        if (_scale == ChartScale.Logarithmic && Math.Abs(_high - _low) >= 1)
            return format[0] == '#' && Minimum < 1e-6 ? PixelChart.NumberFormat(double.MaxValue) : format;
        double step = Step(Math.Abs(Maximum - Minimum), count);
        if (!(step > 0) || !double.IsFinite(step))
            return format;
        int decimals = Math.Max(0, -(int)Math.Floor(Math.Log10(step) + 1e-9)), digits = (int)Math.Floor(Math.Log10(largest)) + 1;
        // Beyond 15 digits two steps can have the same number whatever the format, and exponents hold no more than that.
        if (largest >= 1e15)
            return digits - (int)Math.Floor(Math.Log10(step) + 1e-9) > 15 ? "N0" : format;
        return largest >= 999_999.5 ? s_grouped[Math.Min(decimals, s_grouped.Length - 1)]
            : decimals > 0 && digits + decimals > 6 && decimals < s_plain.Length && largest >= 1 ? s_plain[decimals] : format;
    }

    private static readonly string[] s_grouped = ["N0", "N1", "N2", "N3", "N4", "N5", "N6", "N7", "N8", "N9"];
    private static readonly string[] s_plain = ["F0", "F1", "F2", "F3", "F4", "F5", "F6", "F7", "F8", "F9", "F10", "F11", "F12", "F13", "F14", "F15"];

    /// <summary>The format of the values that are written in the plot.</summary>
    internal string ValueFormat => _axis.Format ?? PixelChart.NumberFormat(Largest);

    private string Number(double value) => Suffixed(_axis.Format is null ? PixelChart.Number(value, _culture, Largest) : Formatted(value, _axis.Format));

    private string Formatted<T>(T value, string format) where T : IFormattable {
        try {
            return value.ToString(format, Culture);
        }
        catch (FormatException error) {
            throw new InvalidOperationException($"\"{format}\" is not a format for an axis of {(_scale == ChartScale.Time ? "times" : "numbers")}.", error);
        }
    }

    private CultureInfo Culture => DisplayCulture.OrInvariant(_culture);

    private string Suffixed(string text) => string.IsNullOrEmpty(_axis.Unit) ? text : text + " " + _axis.Unit;

    /// <summary><see cref="Describe"/>, with the text of the last drawing when it has the same.</summary>
    internal string Named(double value, CultureInfo? culture) {
        if (IsCategory || _axis.Ticks is not null)
            return Describe(value, culture);
        (string?, string?, TimeZoneInfo, CultureInfo, ChartScale, bool) named = (_axis.Format ?? (_scale == ChartScale.Time ? null : PixelChart.NumberFormat(Largest)), _axis.Unit, Zone, DisplayCulture.OrInvariant(culture), _scale, Span < 86400);
        if (_named != named || _names.Count >= 4096)
            _names.Clear();
        _named = named;
        if (!_names.TryGetValue(value, out string? name))
            _names.Add(value, name = Describe(value, culture));
        return name;
    }

    /// <summary>A value as the axis would label it, with all the detail a tooltip wants.</summary>
    internal string Describe(double value, CultureInfo? culture) {
        _culture = culture;
        if (IsCategory) {
            int index = (int)Math.Round(value);
            return _axis.Names is { } categories && (uint)index < (uint)categories.Count ? categories[index] : (index + 1).ToString(CultureInfo.InvariantCulture);
        }
        if (_axis.Ticks is { } ticks) {
            for (int at = 0; at < ticks.Count; at++) {
                (double tick, string label) = ticks[at];
                if (tick == value)
                    return label;
            }
        }
        return _scale == ChartScale.Time ? Suffixed(Formatted(Local(value), _axis.Format ?? (Span < 86400 ? "T" : "G"))) : Number(value);
    }
}
