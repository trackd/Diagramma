using System.Collections.Concurrent;

namespace Diagramma.Mermaid.Diagrams.Gantt;

internal enum GanttDateEncoding : byte {
    Calendar,
    UnixSeconds,
    UnixMilliseconds,
}

/// <summary>Parts of a date its format does not read, which Mermaid's day.js takes from the clock.</summary>
[Flags]
internal enum GanttDateParts : byte {
    None = 0,
    Year = 1,
    Month = 2,
    Day = 4,
}

/// <summary>
/// Gantt's two format languages: day.js tokens for the dates in the source (<c>DD MMM YYYY</c>) and d3 tokens for the dates on
/// the axis (<c>%d %b</c>). Source dates are read in the invariant culture; axis dates are written in Mermaid 13's forms, or the
/// host's culture when it chose one.
/// </summary>
internal static class GanttFormats {
    /// <summary>
    /// A <c>tickInterval</c> as Mermaid 13 reads it (diagram-gantt layout/ticks.ts <c>RE_TICK_INTERVAL</c>): a count that does not
    /// start with 0, then <c>millisecond</c>, <c>second</c>, <c>minute</c>, <c>hour</c>, <c>day</c>, <c>week</c> or <c>month</c>.
    /// </summary>
    internal static bool TryTickInterval(ReadOnlySpan<char> value, out int every, out ScheduleUnit unit) {
        unit = ScheduleUnit.Day;
        int digits = value.IndexOfAnyExcept(MermaidText.Digits);
        if (digits < 1 || value[0] == '0' || !int.TryParse(value[..digits], NumberStyles.None, CultureInfo.InvariantCulture, out every)) {
            every = 0;
            return false;
        }
        switch (value[digits..]) {
            case "millisecond":
                unit = ScheduleUnit.Millisecond;
                return true;
            case "second":
                unit = ScheduleUnit.Second;
                return true;
            case "minute":
                unit = ScheduleUnit.Minute;
                return true;
            case "hour":
                unit = ScheduleUnit.Hour;
                return true;
            case "day":
                return true;
            case "week":
                unit = ScheduleUnit.Week;
                return true;
            case "month":
                unit = ScheduleUnit.Month;
                return true;
            default:
                every = 0;
                return false;
        }
    }

    /// <summary>The year, month and day a source date is read on when its format has no year, month or day.</summary>
    internal static readonly DateTime Reference = new(2000, 1, 1);

    internal static bool TryDate(ReadOnlySpan<char> value, string format, GanttDateEncoding encoding, out DateTime date) =>
        TryDate(value, format, encoding, out date, out _);

    /// <summary>
    /// A date in the format. Parts the format leaves out are read from <see cref="Reference"/>, never from the clock, and named
    /// in <paramref name="missing"/>: <see cref="Resolve"/> takes them from the chart's clock, as day.js takes them from now.
    /// </summary>
    internal static bool TryDate(ReadOnlySpan<char> value, string format, GanttDateEncoding encoding, out DateTime date, out GanttDateParts missing) {
        missing = GanttDateParts.None;
        if (encoding == GanttDateEncoding.Calendar)
            return TryExact(value, format, out date, out missing);
        date = default;
        if (!decimal.TryParse(value, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out decimal amount))
            return false;
        long scale = encoding == GanttDateEncoding.UnixSeconds ? TimeSpan.TicksPerSecond : TimeSpan.TicksPerMillisecond;
        long epoch = DateTime.UnixEpoch.Ticks;
        if (amount < -epoch / (decimal)scale || amount > (DateTime.MaxValue.Ticks - epoch) / (decimal)scale)
            return false;
        long ticks = (long)decimal.Truncate(amount * scale);
        date = new DateTime(epoch + ticks, DateTimeKind.Unspecified);
        return true;
    }

    /// <summary>
    /// <see cref="DateTime.TryParseExact(ReadOnlySpan{char}, ReadOnlySpan{char}, IFormatProvider?, DateTimeStyles, out DateTime)"/>
    /// in the invariant culture, with the year, month and day the .NET <paramref name="format"/> leaves out taken from
    /// <see cref="Reference"/> rather than today.
    /// </summary>
    internal static bool TryExact(ReadOnlySpan<char> value, string format, out DateTime date, out GanttDateParts missing) {
        missing = Missing(format);
        if (missing == GanttDateParts.None)
            return DateTime.TryParseExact(value, format, CultureInfo.InvariantCulture, DateTimeStyles.None, out date);
        // The missing parts are read from a suffix, so .NET never fills them from the clock.
        Span<char> text = stackalloc char[Math.Min(value.Length, 256) + 12];
        date = default;
        if (value.Length > 256 || value.Contains('\u0001'))
            return false;
        value.CopyTo(text);
        int length = value.Length;
        // A year, then a month, then a day: the suffix and the pattern name them in that order.
        if ((missing & GanttDateParts.Year) != 0) {
            "\u00012000".CopyTo(text[length..]);
            length += 5;
        }
        if ((missing & GanttDateParts.Month) != 0) {
            "\u000101".CopyTo(text[length..]);
            length += 3;
        }
        if ((missing & GanttDateParts.Day) != 0) {
            "\u000101".CopyTo(text[length..]);
            length += 3;
        }
        if (!s_suffixed.TryGetValue(format, out string? pattern)) {
            pattern = format + ((missing & GanttDateParts.Year) != 0 ? "'\u0001'yyyy" : "") + ((missing & GanttDateParts.Month) != 0 ? "'\u0001'MM" : "")
                + ((missing & GanttDateParts.Day) != 0 ? "'\u0001'dd" : "");
            if (s_suffixed.Count < MaxFormats)
                s_suffixed[format] = pattern;
        }
        return DateTime.TryParseExact(text[..length], pattern, CultureInfo.InvariantCulture, DateTimeStyles.None, out date);
    }

    private static readonly ConcurrentDictionary<string, string> s_suffixed = new(StringComparer.Ordinal);

    /// <summary>The year, month and day a .NET date format does not read (a weekday name is not a day).</summary>
    internal static GanttDateParts Missing(string format) {
        GanttDateParts found = GanttDateParts.None;
        for (int i = 0; i < format.Length; i++) {
            char value = format[i];
            if (value is '\'' or '"') {
                int close = format.IndexOf(value, i + 1);
                i = close < 0 ? format.Length : close;
                continue;
            }
            if (value == '\\') {
                i++;
                continue;
            }
            int run = 1;
            while (i + run < format.Length && format[i + run] == value)
                run++;
            found |= value switch {
                'y' => GanttDateParts.Year,
                'M' => GanttDateParts.Month,
                'd' when run <= 2 => GanttDateParts.Day,
                _ => GanttDateParts.None,
            };
            i += run - 1;
        }
        return ~found & (GanttDateParts.Year | GanttDateParts.Month | GanttDateParts.Day);
    }

    /// <summary>
    /// <paramref name="date"/> with the parts its format left out taken from <paramref name="now"/>, as day.js resolves a parse:
    /// the year from now; the month January when only a year was read, else now's; the day now's when neither a year nor a
    /// month was read, else the first. A day the month does not have becomes its last.
    /// </summary>
    internal static DateTime Resolve(DateTime date, GanttDateParts missing, DateTime now) {
        if (missing == GanttDateParts.None)
            return date;
        bool year = (missing & GanttDateParts.Year) == 0, month = (missing & GanttDateParts.Month) == 0, day = (missing & GanttDateParts.Day) == 0;
        int y = year ? date.Year : now.Year;
        int m = month ? date.Month : year ? 1 : now.Month;
        int d = day ? date.Day : !year && !month ? now.Day : 1;
        return new DateTime(y, m, Math.Min(d, DateTime.DaysInMonth(y, m))).Add(date.TimeOfDay);
    }

    // .NET formats by day.js format, so parsing a chart again does not build them again. A source cannot grow it without end.
    private const int MaxFormats = 64;
    private static readonly ConcurrentDictionary<string, string> s_formats = new(StringComparer.Ordinal);

    /// <summary>The .NET format for a day.js format, or null when it has tokens that are not dates or times of day, or none.</summary>
    internal static string? Date(ReadOnlySpan<char> format) {
        if (s_formats.GetAlternateLookup<ReadOnlySpan<char>>().TryGetValue(format, out string? known))
            return known;
        if (format.IsEmpty || format.Length > 64)
            return null;
        var builder = new StringBuilder();
        bool timed = false;
        for (int i = 0; i < format.Length;) {
            char value = format[i];
            if (value == '[') {
                int close = format[i..].IndexOf(']');
                if (close < 0)
                    return null;
                Literal(builder, format.Slice(i + 1, close - 1));
                i += close + 1;
                continue;
            }
            int run = 1;
            while (i + run < format.Length && format[i + run] == value)
                run++;
            string? token = (value, run) switch {
                ('Y', 4) => "yyyy",
                ('Y', 2) => "yy",
                ('M', 1) => "M",
                ('M', 2) => "MM",
                ('M', 3) => "MMM",
                ('M', 4) => "MMMM",
                ('D', 1) => "d",
                ('D', 2) => "dd",
                ('d', 3) => "ddd",
                ('d', 4) => "dddd",
                ('H', 1) => "H",
                ('H', 2) => "HH",
                ('h', 1) => "h",
                ('h', 2) => "hh",
                ('m', 1) => "m",
                ('m', 2) => "mm",
                ('s', 1) => "s",
                ('s', 2) => "ss",
                ('S', 1) => "f",
                ('S', 2) => "ff",
                ('S', 3) => "fff",
                ('A' or 'a', 1) => "tt",
                ('T', 1) => "'T'",
                _ => char.IsAsciiLetter(value) ? null : string.Empty,
            };
            if (token is null)
                return null;
            if (token.Length == 0)
                Literal(builder, format.Slice(i, run));
            else
                builder.Append(token);
            // A format of times alone (`ss`, `mm:ss`) is read on the current date, as day.js reads it (Mermaid 13 e2e
            // gantt `tick-is-2-seconds`, `vert-tag`); one with no token at all reads nothing.
            timed |= token.Length > 0;
            i += run;
        }
        if (!timed)
            return null;
        // A single letter would be one of .NET's standard formats.
        string result = builder.Length == 1 ? "%" + builder : builder.ToString();
        if (s_formats.Count < MaxFormats)
            s_formats[format.ToString()] = result;
        return result;
    }

    private static readonly ConcurrentDictionary<string, string> s_loose = new(StringComparer.Ordinal);

    /// <summary>
    /// <paramref name="format"/> (a .NET format from <see cref="Date"/>) with each two-digit number read as one or two digits, as
    /// day.js matches it before its strict check. Mermaid 13 then falls back to V8's <c>Date</c>, which reads a bare <c>0</c> as the
    /// year 2000 (e2e gantt <c>seconds-only-format-with-tickinterval</c>, a 26-year bar): Diagramma reads the number the format
    /// names instead.
    /// </summary>
    internal static string Loose(string format) {
        if (s_loose.TryGetValue(format, out string? known))
            return known;
        var builder = new StringBuilder(format.Length);
        for (int i = 0; i < format.Length; i++) {
            char value = format[i];
            if (value is '\\' or '%') {
                builder.Append(value);
                if (value == '\\' && i + 1 < format.Length)
                    builder.Append(format[++i]);
                continue;
            }
            int run = 1;
            while (i + run < format.Length && format[i + run] == value)
                run++;
            builder.Append(value, run == 2 && value is 's' or 'm' or 'H' or 'h' or 'd' or 'M' ? 1 : run);
            i += run - 1;
        }
        string result = builder.Length == 1 ? "%" + builder : builder.ToString();
        if (s_loose.Count < MaxFormats)
            s_loose[format] = result;
        return result;
    }

    private static void Literal(StringBuilder builder, ReadOnlySpan<char> text) {
        // Quoted, so `/` and `:` are themselves.
        foreach (char value in text)
            builder.Append('\\').Append(value);
    }

    /// <summary>Whether every <c>%</c> of an axis format starts a token d3 has.</summary>
    internal static bool IsAxis(ReadOnlySpan<char> format) {
        for (int i = 0; i < format.Length; i++) {
            if (format[i] != '%')
                continue;
            i++;
            if (i < format.Length && format[i] is '-' or '_' or '0')
                i++;
            if (i >= format.Length || !"aAbBcdefgGHIjLmMpqQsSuUVwWxXyYZ%".Contains(format[i], StringComparison.Ordinal))
                return false;
        }
        return !format.IsEmpty;
    }

    /// <summary>
    /// A date as the axis shows it. With no <paramref name="culture"/>, as Mermaid 13's d3 formatter writes it on every
    /// machine: English month and day names, d3's en-US <c>%x</c>, <c>%X</c>, <c>%c</c> and <c>%p</c>, and every other
    /// character as typed. With one, the names and those forms are the culture's, and a typed <c>/</c> or <c>:</c> is its
    /// date or time separator.
    /// </summary>
    internal static string Axis(DateTime date, string format, CultureInfo? culture = null) {
        var builder = new StringBuilder();
        CultureInfo names = DisplayCulture.OrInvariant(culture);
        for (int i = 0; i < format.Length; i++) {
            char value = format[i];
            if (value != '%') {
                if (culture is not null && value == '/')
                    builder.Append(culture.DateTimeFormat.DateSeparator);
                else if (culture is not null && value == ':')
                    builder.Append(culture.DateTimeFormat.TimeSeparator);
                else
                    builder.Append(value);
                continue;
            }
            i++;
            char pad = '\0';
            if (format[i] is '-' or '_' or '0')
                pad = format[i++];
            switch (format[i]) {
                case 'a':
                    builder.Append(date.ToString("ddd", names));
                    break;
                case 'A':
                    builder.Append(date.ToString("dddd", names));
                    break;
                case 'b':
                    builder.Append(date.ToString("MMM", names));
                    break;
                case 'B':
                    builder.Append(date.ToString("MMMM", names));
                    break;
                // d3's en-US locale: %x is %-m/%-d/%Y, %X is %-I:%M:%S %p and %c is "%x, %X".
                case 'c':
                    builder.Append(culture is null ? Axis(date, "%-m/%-d/%Y, %-I:%M:%S %p") : date.ToString("G", culture));
                    break;
                case 'x':
                    builder.Append(culture is null ? Axis(date, "%-m/%-d/%Y") : date.ToString("d", culture));
                    break;
                case 'X':
                    builder.Append(culture is null ? Axis(date, "%-I:%M:%S %p") : date.ToString("T", culture));
                    break;
                case 'p':
                    builder.Append(culture is null ? date.Hour >= 12 ? "PM" : "AM" : date.ToString("tt", culture));
                    break;
                case 'd':
                    Number(date.Day, 2, '0');
                    break;
                case 'e':
                    Number(date.Day, 2, ' ');
                    break;
                case 'H':
                    Number(date.Hour, 2, '0');
                    break;
                case 'I':
                    Number(((date.Hour + 11) % 12) + 1, 2, '0');
                    break;
                case 'j':
                    Number(date.DayOfYear, 3, '0');
                    break;
                case 'm':
                    Number(date.Month, 2, '0');
                    break;
                case 'M':
                    Number(date.Minute, 2, '0');
                    break;
                case 'S':
                    Number(date.Second, 2, '0');
                    break;
                case 'L':
                    Number(date.Millisecond, 3, '0');
                    break;
                case 'f':
                    Number((int)(date.Ticks % TimeSpan.TicksPerSecond / 10), 6, '0');
                    break;
                case 'q':
                    Number(((date.Month - 1) / 3) + 1, 1, '0');
                    break;
                case 'y':
                    Number(date.Year % 100, 2, '0');
                    break;
                case 'Y':
                    Number(date.Year, 4, '0');
                    break;
                case 'g':
                    Number(ISOWeek.GetYear(date) % 100, 2, '0');
                    break;
                case 'G':
                    Number(ISOWeek.GetYear(date), 4, '0');
                    break;
                case 'V':
                    Number(ISOWeek.GetWeekOfYear(date), 2, '0');
                    break;
                // Weeks from the first Sunday or Monday; the days before it are week 0.
                case 'U':
                    Number((date.DayOfYear + 6 - (int)date.DayOfWeek) / 7, 2, '0');
                    break;
                case 'W':
                    Number((date.DayOfYear + 6 - (((int)date.DayOfWeek + 6) % 7)) / 7, 2, '0');
                    break;
                case 'u':
                    Number((((int)date.DayOfWeek + 6) % 7) + 1, 1, '0');
                    break;
                case 'w':
                    Number((int)date.DayOfWeek, 1, '0');
                    break;
                // Seconds and milliseconds since 1970: negative before it, so the sign is the culture's and never the machine's.
                case 's':
                    builder.Append(names, $"{(date.Ticks - DateTime.UnixEpoch.Ticks) / TimeSpan.TicksPerSecond}");
                    break;
                case 'Q':
                    builder.Append(names, $"{(date.Ticks - DateTime.UnixEpoch.Ticks) / TimeSpan.TicksPerMillisecond}");
                    break;
                case 'Z':
                    builder.Append("+0000");
                    break;
                default:
                    builder.Append('%');
                    break;
            }

            void Number(int number, int width, char fill) {
                string digits = number.ToString(CultureInfo.InvariantCulture);
                builder.Append(pad switch { '-' => digits, '_' => digits.PadLeft(width), '0' => digits.PadLeft(width, '0'), _ => digits.PadLeft(width, fill) });
            }
        }
        return builder.ToString();
    }
}
