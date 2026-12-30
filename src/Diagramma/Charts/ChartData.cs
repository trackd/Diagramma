namespace Diagramma.Charts;

/// <summary>
/// Where a series' values come from. A chart copies them when it is arranged, so a live source can change at any time
/// without tearing a drawing.
/// </summary>
internal abstract class ChartData {
    /// <summary>How many points there are now.</summary>
    public abstract int Count { get; }

    /// <summary>Whether its X coordinates are times.</summary>
    internal virtual bool HasTimes => false;

    /// <summary>Copies the points into <paramref name="x"/> and <paramref name="y"/>, growing them when they are too short, and returns how many there are.</summary>
    /// <param name="x">X coordinates: positions, or seconds since year 1 UTC on a time axis.</param>
    /// <param name="y">Values; NaN is a gap.</param>
    public abstract int CopyTo(ref double[] x, ref double[] y);

    /// <summary>Values at 0, 1, 2, ….</summary>
    public static ChartData From(ReadOnlyMemory<double> values) => new Values(default, values, false);

    /// <summary>Values at the given coordinates, of which there must be as many.</summary>
    public static ChartData From(ReadOnlyMemory<double> x, ReadOnlyMemory<double> values) =>
        x.Length == values.Length ? new Values(x, values, true) : throw new ArgumentException("There must be as many coordinates as values.", nameof(x));

    /// <summary>Grows an array to hold <paramref name="count"/> values.</summary>
    protected static void Grow(ref double[] values, int count) {
        if (values is null || values.Length < count)
            values = new double[Math.Max(count, 16)];
    }

    private sealed class Values(ReadOnlyMemory<double> x, ReadOnlyMemory<double> y, bool positioned) : ChartData {
        public override int Count => y.Length;

        public override int CopyTo(ref double[] xs, ref double[] ys) {
            Grow(ref xs, y.Length);
            Grow(ref ys, y.Length);
            y.Span.CopyTo(ys);
            if (positioned) {
                x.Span.CopyTo(xs);
            }
            else {
                for (int i = 0; i < y.Length; i++)
                    xs[i] = i;
            }
            return y.Length;
        }
    }
}

/// <summary>A host's own arrays, read when the chart is arranged.</summary>
internal sealed class HostData : ChartData {
    private double[]? _x;
    private DateTimeOffset[]? _times;
    private double[] _values = [];

    /// <summary>Other arrays, whose lengths were compared.</summary>
    internal void Set(double[]? x, DateTimeOffset[]? times, double[] values) => (_x, _times, _values) = (x, times, values);

    internal override bool HasTimes => _times is not null;
    /// <summary>Whether the values are at coordinates of the host's.</summary>
    internal bool HasPlaces => _x is not null || _times is not null;

    public override int Count => _values.Length;

    public override int CopyTo(ref double[] x, ref double[] y) {
        Grow(ref x, _values.Length);
        Grow(ref y, _values.Length);
        _values.CopyTo(y.AsSpan());
        if (_x is not null) {
            _x.CopyTo(x.AsSpan());
        }
        else if (_times is not null) {
            for (int i = 0; i < _times.Length; i++)
                x[i] = TimeSeries.ToSeconds(_times[i]);
        }
        else {
            for (int i = 0; i < _values.Length; i++)
                x[i] = i;
        }
        return _values.Length;
    }
}

/// <summary>
/// A bounded history of timestamped values, for monitoring: it keeps the newest <see cref="Capacity"/> samples, and only those
/// within <see cref="Window"/> of the newest. Adding allocates nothing, and any thread may add while another draws.
/// </summary>
/// <example><code>
/// var load = new TimeSeries();
/// load.Add(new DateTimeOffset(2026, 3, 1, 12, 0, 0, TimeSpan.Zero), 40);
/// load.Add(new DateTimeOffset(2026, 3, 1, 12, 20, 0, TimeSpan.Zero), 70);
///
/// var recent = new ChartModel();
/// ChartSeries series = recent.Add(ChartKind.Line, null, load);
/// if (load.Latest is { } newest) {
///     recent.XAxis.Maximum = TimeSeries.ToSeconds(newest);
///     recent.XAxis.Minimum = TimeSeries.ToSeconds(newest.AddMinutes(-10));
/// }
/// </code></example>
public sealed class TimeSeries {
    private readonly Lock _gate = new();
    private readonly double[] _seconds, _values;
    private int _first, _count;

    /// <summary>Creates an empty history.</summary>
    /// <param name="capacity">How many samples to keep, at least 2.</param>
    /// <param name="window">How far back to keep them, or null for as many as fit.</param>
    public TimeSeries(int capacity = 2048, TimeSpan? window = null) {
        ArgumentOutOfRangeException.ThrowIfLessThan(capacity, 2);
        if (window is { } span)
            ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(span, TimeSpan.Zero, nameof(window));
        Window = window;
        _seconds = new double[capacity];
        _values = new double[capacity];
        Data = new Samples(this);
    }

    /// <summary>The samples, as a chart reads them.</summary>
    internal ChartData Data { get; }

    private sealed class Samples(TimeSeries history) : ChartData {
        internal override bool HasTimes => true;

        public override int Count => history.Count;

        public override int CopyTo(ref double[] x, ref double[] y) => history.CopyTo(ref x, ref y);

        internal static void Fit(ref double[] values, int count) => Grow(ref values, count);
    }

    /// <summary>The most samples kept.</summary>
    public int Capacity => _values.Length;
    /// <summary>How far back samples are kept, or null for as many as fit.</summary>
    public TimeSpan? Window { get; }

    /// <summary>Changes with every sample, so a host can skip drawing what it has drawn.</summary>
    public long Version {
        get {
            lock (_gate)
                return field;
        }
        private set;
    }

    /// <summary>How many samples there are now.</summary>
    public int Count {
        get {
            lock (_gate)
                return _count;
        }
    }

    /// <summary>When the newest sample was taken, or null when there is none.</summary>
    /// <remarks>To show the last ten minutes, set the X axis's <see cref="ChartAxis.Maximum"/> to <see cref="ToSeconds"/> of it and its minimum to 600 less.</remarks>
    public DateTimeOffset? Latest {
        get {
            lock (_gate)
                return _count == 0 ? null : ToTime(_seconds[Slot(_count - 1)]);
        }
    }

    /// <summary>
    /// Adds a sample. Null and values that are not finite are gaps. One as old as the newest replaces it, and older ones are
    /// ignored.
    /// </summary>
    /// <returns>False for a sample that was ignored.</returns>
    public bool Add(DateTimeOffset time, double? value) {
        double seconds = ToSeconds(time);
        lock (_gate) {
            if (_count > 0) {
                double newest = _seconds[Slot(_count - 1)];
                if (seconds < newest)
                    return false;
                if (seconds == newest)
                    _count--;
            }
            if (_count == _values.Length) {
                _first = (_first + 1) % _values.Length;
                _count--;
            }
            int slot = Slot(_count++);
            _seconds[slot] = seconds;
            _values[slot] = value is { } number && double.IsFinite(number) ? number : double.NaN;
            while (Window is { } window && _count > 1 && seconds - _seconds[_first] > window.TotalSeconds) {
                _first = (_first + 1) % _values.Length;
                _count--;
            }
            Version++;
            return true;
        }
    }

    /// <summary>The sample at an index, 0 being the oldest. A gap is null.</summary>
    internal (DateTimeOffset Time, double? Value) this[int index] {
        get {
            lock (_gate) {
                ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual((uint)index, (uint)_count, nameof(index));
                double value = _values[Slot(index)];
                return (ToTime(_seconds[Slot(index)]), double.IsNaN(value) ? null : value);
            }
        }
    }

    /// <summary>The index of the sample nearest a time, or -1 when there is none. The earlier of two equally near.</summary>
    internal int Nearest(DateTimeOffset time) {
        double seconds = ToSeconds(time);
        lock (_gate) {
            int low = 0, high = _count;
            while (low < high) {
                int middle = (low + high) / 2;
                if (_seconds[Slot(middle)] < seconds)
                    low = middle + 1;
                else
                    high = middle;
            }
            if (low == _count)
                return _count - 1;
            return low > 0 && seconds - _seconds[Slot(low - 1)] <= _seconds[Slot(low)] - seconds ? low - 1 : low;
        }
    }

    /// <summary>Forgets every sample.</summary>
    public void Clear() {
        lock (_gate) {
            _first = _count = 0;
            Version++;
        }
    }

    /// <summary>Copies the samples as one, so none is torn.</summary>
    internal int CopyTo(ref double[] x, ref double[] y) {
        lock (_gate) {
            Samples.Fit(ref x, _count);
            Samples.Fit(ref y, _count);
            int head = Math.Min(_count, _values.Length - _first);
            _seconds.AsSpan(_first, head).CopyTo(x);
            _seconds.AsSpan(0, _count - head).CopyTo(x.AsSpan(head));
            _values.AsSpan(_first, head).CopyTo(y);
            _values.AsSpan(0, _count - head).CopyTo(y.AsSpan(head));
            return _count;
        }
    }

    private int Slot(int index) => (_first + index) % _values.Length;

    /// <summary>A time as a coordinate of a time axis: seconds since year 1, UTC.</summary>
    public static double ToSeconds(DateTimeOffset time) => time.UtcTicks / (double)TimeSpan.TicksPerSecond;

    /// <summary>A coordinate of a time axis as a time, in UTC.</summary>
    public static DateTimeOffset ToTime(double seconds) =>
        new(Math.Min((long)Math.Clamp(Math.Round(seconds * 1_000_000) * 10, 0, 4e18), DateTime.MaxValue.Ticks), TimeSpan.Zero);
}
