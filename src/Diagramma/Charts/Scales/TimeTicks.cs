namespace Diagramma.Charts.Scales;

/// <summary>
/// The time ticks Mermaid's gantt axis draws: d3's automatic time-scale ticks, or a <c>tickInterval</c> with d3's
/// <c>every</c> rule. A port of Mermaid 13's <c>diagram-gantt/src/dates/axis.ts</c> (<c>autoTicks</c>, <c>intervalTicks</c>)
/// and the <c>ticksOf</c> choice in <c>layout/ticks.ts</c>. Times are as a clock shows them, without a zone, so a day is
/// always 24 hours; the epoch d3 counts milliseconds and week numbers from is 1970-01-01.
/// </summary>
internal static class TimeTicks {
    /// <summary>A calendar unit; <see cref="Year"/> is only chosen automatically.</summary>
    internal enum Unit : byte { Millisecond, Second, Minute, Hour, Day, Week, Month, Year }

    /// <summary>d3's default tick count, <c>axis.ticks()</c> with no argument.</summary>
    internal const int AutoCount = 10;
    /// <summary>v12 <c>MAX_TICK_COUNT</c>: a <c>tickInterval</c> asking for more falls back to automatic ticks.</summary>
    internal const int MaxTicks = 10000;

    private const long Ms = TimeSpan.TicksPerMillisecond;
    private const double Second = 1000, Minute = 60 * Second, Hour = 60 * Minute, Day = 24 * Hour, Week = 7 * Day, Month = 30 * Day, Year = 365 * Day;
    // v12's tick estimate (dayjs.duration({ month: 1 })): 365 / 12 days.
    private const double MonthEstimate = 365.0 / 12 * Day;
    private static readonly long s_epoch = new DateTime(1970, 1, 1).Ticks;

    /// <summary>d3's automatic choice: its unit and step, and the step's length in milliseconds.</summary>
    private static ReadOnlySpan<byte> AutoUnits => [
        (byte)Unit.Second, (byte)Unit.Second, (byte)Unit.Second, (byte)Unit.Second, (byte)Unit.Minute, (byte)Unit.Minute, (byte)Unit.Minute, (byte)Unit.Minute,
        (byte)Unit.Hour, (byte)Unit.Hour, (byte)Unit.Hour, (byte)Unit.Hour, (byte)Unit.Day, (byte)Unit.Day, (byte)Unit.Week, (byte)Unit.Month, (byte)Unit.Month, (byte)Unit.Year,
    ];
    private static ReadOnlySpan<byte> AutoSteps => [1, 5, 15, 30, 1, 5, 15, 30, 1, 3, 6, 12, 1, 2, 1, 1, 3, 1];
    private static ReadOnlySpan<double> AutoLengths => [
        Second, 5 * Second, 15 * Second, 30 * Second, Minute, 5 * Minute, 15 * Minute, 30 * Minute,
        Hour, 3 * Hour, 6 * Hour, 12 * Hour, Day, 2 * Day, Week, Month, 3 * Month, Year,
    ];

    /// <summary>A unit counted in steps (d3's <c>unit.every(step)</c>), weeks starting on <see cref="WeekStart"/>.</summary>
    private readonly record struct Calendar(Unit Unit, long Step, DayOfWeek WeekStart);

    /// <summary>
    /// Mermaid's ticks: <paramref name="every"/> <paramref name="unit"/>s when set (0 for none) and not more than
    /// <see cref="MaxTicks"/>, else about <see cref="AutoCount"/> at round times.
    /// </summary>
    internal static void Add(List<DateTime> ticks, DateTime start, DateTime stop, int every, Unit unit, DayOfWeek weekStart) {
        if (stop < start)
            return;
        if (every > 0) {
            double span = Milliseconds(stop.Ticks - start.Ticks);
            double length = unit switch {
                Unit.Millisecond => 1,
                Unit.Second => Second,
                Unit.Minute => Minute,
                Unit.Hour => Hour,
                Unit.Day => Day,
                Unit.Week => Week,
                _ => 2.628e9,
            };
            if (Math.Ceiling(span / (length * every)) <= MaxTicks && Interval(ticks, start, stop, every, unit, weekStart))
                return;
        }
        Auto(ticks, start, stop, AutoCount);
    }

    /// <summary>d3's automatic time ticks: about <paramref name="count"/> at round times.</summary>
    internal static void Auto(List<DateTime> ticks, DateTime start, DateTime stop, int count) {
        // d3 gives a one-instant domain a 1 ms step, so its one tick is the instant.
        if (stop <= start) {
            ticks.Add(start);
            return;
        }
        double from = Milliseconds(start.Ticks - s_epoch), to = Milliseconds(stop.Ticks - s_epoch);
        double target = (to - from) / count;
        ReadOnlySpan<double> lengths = AutoLengths;
        int i = 0;
        while (i < lengths.Length && lengths[i] <= target)
            i++;
        Calendar calendar;
        if (i == lengths.Length) {
            calendar = new(Unit.Year, (long)Math.Max(1, TickStep(from / Year, to / Year, count)), DayOfWeek.Sunday);
        }
        else if (i == 0) {
            calendar = new(Unit.Millisecond, (long)Math.Max(TickStep(from, to, count), 1), DayOfWeek.Sunday);
        }
        else {
            int pick = target / lengths[i - 1] < lengths[i] / target ? i - 1 : i;
            calendar = new((Unit)AutoUnits[pick], AutoSteps[pick], DayOfWeek.Sunday);
        }
        int before = ticks.Count;
        if (!Range(ticks, calendar, start, stop, (4 * count) + 8))
            ticks.RemoveRange(before, ticks.Count - before);
    }

    /// <summary>Ticks every <paramref name="step"/> <paramref name="unit"/>s, or false when there would be more than <see cref="MaxTicks"/>.</summary>
    internal static bool Interval(List<DateTime> ticks, DateTime start, DateTime stop, int step, Unit unit, DayOfWeek weekStart) {
        var calendar = new Calendar(unit, Math.Max(1, step), weekStart);
        (int cycle, double length) = unit switch {
            Unit.Second => (60, Second),
            Unit.Minute => (60, Minute),
            Unit.Hour => (24, Hour),
            Unit.Day => (31, Day),
            Unit.Month => (12, MonthEstimate),
            Unit.Week => (int.MaxValue, Week),
            Unit.Year => (int.MaxValue, Year),
            _ => (int.MaxValue, 1),
        };
        if (Milliseconds(stop.Ticks - start.Ticks) / (Math.Min(calendar.Step, cycle) * length) > MaxTicks)
            return false;
        int before = ticks.Count;
        if (Range(ticks, calendar, start, stop, MaxTicks))
            return true;
        ticks.RemoveRange(before, ticks.Count - before);
        return false;
    }

    private static double Milliseconds(long ticks) => (double)ticks / Ms;

    /// <summary>d3's <c>tickStep</c>: a round step that gives about <paramref name="count"/> ticks.</summary>
    private static double TickStep(double start, double stop, int count) {
        double step = (stop - start) / Math.Max(0, count);
        if (!(step > 0))
            return 0;
        double power = Math.Floor(Math.Log10(step));
        double error = step / Math.Pow(10, power);
        double factor = error >= Math.Sqrt(50) ? 10 : error >= Math.Sqrt(10) ? 5 : error >= Math.Sqrt(2) ? 2 : 1;
        return Math.Pow(10, power) * factor;
    }

    /// <summary>Ticks from start to stop inclusive; false when there would be more than <paramref name="limit"/>.</summary>
    private static bool Range(List<DateTime> ticks, Calendar calendar, DateTime start, DateTime stop, int limit) {
        DateTime d = Floor(calendar, new DateTime(Math.Max(0, start.Ticks - 1)));
        if (!Offset(calendar, ref d, 1))
            return true;
        d = Floor(calendar, d);
        int count = 0;
        long previous = long.MinValue;
        while (d <= stop && d.Ticks > previous) {
            if (count++ >= limit)
                return false;
            previous = d.Ticks;
            ticks.Add(d);
            if (!Offset(calendar, ref d, 1))
                break;
            d = Floor(calendar, d);
        }
        return true;
    }

    private static DateTime BaseFloor(Unit unit, DayOfWeek weekStart, DateTime d) => unit switch {
        Unit.Millisecond => d,
        Unit.Second => new DateTime(d.Ticks - (d.Ticks % TimeSpan.TicksPerSecond)),
        Unit.Minute => new DateTime(d.Ticks - (d.Ticks % TimeSpan.TicksPerMinute)),
        Unit.Hour => new DateTime(d.Ticks - (d.Ticks % TimeSpan.TicksPerHour)),
        Unit.Day => d.Date,
        Unit.Week => WeekFloor(d, weekStart),
        Unit.Month => new DateTime(d.Year, d.Month, 1),
        _ => new DateTime(d.Year, 1, 1),
    };

    private static DateTime WeekFloor(DateTime d, DayOfWeek weekStart) {
        int back = ((int)d.DayOfWeek + 7 - (int)weekStart) % 7;
        // Before the first day there is no week start: the first day stands for it.
        return d.Date.Ticks < back * TimeSpan.TicksPerDay ? DateTime.MinValue : d.Date.AddDays(-back);
    }

    /// <summary>Moves <paramref name="d"/> <paramref name="n"/> units on; false when it would pass the last day.</summary>
    private static bool BaseOffset(Unit unit, ref DateTime d, long n) {
        if (unit is Unit.Month or Unit.Year) {
            long months = ((d.Year - 1) * 12L) + d.Month - 1 + (unit == Unit.Month ? n : n * 12);
            if (months is < 0 or >= 9999 * 12)
                return false;
            int day = Math.Min(d.Day, DateTime.DaysInMonth((int)(months / 12) + 1, (int)(months % 12) + 1));
            d = new DateTime((int)(months / 12) + 1, (int)(months % 12) + 1, day) + d.TimeOfDay;
            return true;
        }
        long size = unit switch {
            Unit.Millisecond => Ms,
            Unit.Second => TimeSpan.TicksPerSecond,
            Unit.Minute => TimeSpan.TicksPerMinute,
            Unit.Hour => TimeSpan.TicksPerHour,
            Unit.Day => TimeSpan.TicksPerDay,
            _ => 7 * TimeSpan.TicksPerDay,
        };
        if (n > (DateTime.MaxValue.Ticks - d.Ticks) / size || (n < 0 && -n > d.Ticks / size))
            return false;
        d = new DateTime(d.Ticks + (n * size));
        return true;
    }

    /// <summary>The value d3 tests against a step: a tick falls where it is a multiple of the step.</summary>
    private static int Field(Unit unit, DateTime d) => unit switch {
        Unit.Second => d.Second,
        Unit.Minute => d.Minute,
        Unit.Hour => d.Hour,
        Unit.Day => d.Day - 1,
        _ => d.Month - 1,
    };

    private static DateTime Floor(Calendar calendar, DateTime d) {
        if (calendar.Step <= 1)
            return BaseFloor(calendar.Unit, calendar.WeekStart, d);
        switch (calendar.Unit) {
            case Unit.Millisecond: {
                long size = calendar.Step * Ms, since = d.Ticks - s_epoch;
                long floored = since >= 0 ? since / size * size : -((-since + size - 1) / size * size);
                return floored + s_epoch < 0 ? DateTime.MinValue : new DateTime(floored + s_epoch);
            }
            case Unit.Year:
                return new DateTime((int)Math.Max(1, d.Year / calendar.Step * calendar.Step), 1, 1);
            case Unit.Week: {
                DateTime week = WeekFloor(d, calendar.WeekStart);
                long epoch = WeekFloor(new DateTime(s_epoch), calendar.WeekStart).Ticks;
                long weeks = (week.Ticks - epoch) / (7 * TimeSpan.TicksPerDay);
                long back = ((weeks % calendar.Step) + calendar.Step) % calendar.Step;
                return BaseOffset(Unit.Week, ref week, -back) ? week : DateTime.MinValue;
            }
            default: {
                DateTime floored = BaseFloor(calendar.Unit, calendar.WeekStart, d);
                while (Field(calendar.Unit, floored) % calendar.Step != 0 && floored.Ticks > 0)
                    floored = BaseFloor(calendar.Unit, calendar.WeekStart, new DateTime(floored.Ticks - 1));
                return floored;
            }
        }
    }

    private static bool Offset(Calendar calendar, ref DateTime d, long n) {
        if (calendar.Step <= 1 || calendar.Unit is Unit.Millisecond or Unit.Year or Unit.Week)
            return BaseOffset(calendar.Unit, ref d, n * calendar.Step);
        for (long i = 0; i < n; i++) {
            do {
                if (!BaseOffset(calendar.Unit, ref d, 1))
                    return false;
            }
            while (Field(calendar.Unit, d) % calendar.Step != 0);
        }
        return true;
    }
}
