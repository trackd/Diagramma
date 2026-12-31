namespace Diagramma.Charts.Drawing;

/// <summary>
/// Parsed numeric presentation for Mermaid treemaps. Formatting uses caller-owned buffers. <c>Dollar</c> is Mermaid's own
/// <c>$</c> in front of a d3 specifier, written before everything d3 formats, sign included; <c>Currency</c> is d3's symbol.
/// </summary>
internal readonly record struct TreemapValueFormat(char Type, byte Precision, ushort Width, char Fill, char Align,
    char Sign, bool Group, bool Currency, bool Alternate, bool Trim, bool Zero, bool Dollar = false) {
    internal static TreemapValueFormat Default => new('g', 12, 0, ' ', '>', '-', true, false, false, true, false);

    internal static bool TryParse(ReadOnlySpan<char> source, out TreemapValueFormat result) {
        result = Default;
        if (source.IsEmpty)
            return true;
        // Mermaid's original currency shorthand predates its d3 format strings.
        if (source is "$0,0") {
            result = Default with { Dollar = true };
            return true;
        }
        // Mermaid 13 strips a leading `$`, formats with the d3 specifier after it and puts the `$` back in front.
        if (source[0] == '$') {
            if (!TryParseSpecifier(source[1..], out result)) {
                result = Default;
                return false;
            }
            result = result with { Dollar = true };
            return true;
        }
        return TryParseSpecifier(source, out result);
    }

    /// <summary>A d3-format specifier, as Mermaid 13's bundled d3-format reads it (type letters are case-insensitive).</summary>
    private static bool TryParseSpecifier(ReadOnlySpan<char> source, out TreemapValueFormat result) {
        result = Default with { Group = false };
        if (source.IsEmpty)
            return true;
        int i = 0;
        char fill = ' ', align = '>', sign = '-', type = 'g';
        bool currency = false, alternate = false, group = false, trim = false, zero = false;
        if (source.Length > 1 && IsAlign(source[1])) {
            fill = source[0];
            align = source[1];
            i = 2;
        }
        else if (IsAlign(source[0])) {
            align = source[i++];
        }

        if (i < source.Length && source[i] is '+' or '-' or '(' or ' ')
            sign = source[i++];
        if (i < source.Length && source[i] is '$' or '#') {
            currency = source[i] == '$';
            alternate = !currency;
            i++;
        }
        if (i < source.Length && source[i] == '0') {
            zero = true;
            i++;
        }
        int width = 0;
        while (i < source.Length && char.IsAsciiDigit(source[i])) {
            width = (width * 10) + source[i++] - '0';
            if (width > 512)
                return false;
        }
        if (i < source.Length && source[i] == ',') {
            group = true;
            i++;
        }
        int precision = -1;
        if (i < source.Length && source[i] == '.') {
            i++;
            if (i == source.Length || !char.IsAsciiDigit(source[i]))
                return false;
            precision = 0;
            while (i < source.Length && char.IsAsciiDigit(source[i]))
                precision = Math.Min(100, (precision * 10) + source[i++] - '0');
        }
        if (i < source.Length && source[i] == '~') {
            trim = true;
            i++;
        }
        int precisionEnd = i;
        if (i < source.Length)
            type = source[i++];
        if (i != source.Length || (type != '%' && !char.IsAsciiLetter(type)))
            return false;
        if (i == precisionEnd || type is not ('b' or 'c' or 'd' or 'e' or 'f' or 'g' or 'n' or 'o' or 'p' or 'r' or 's' or 'x' or 'X' or '%')) {
            // No type, or one d3 does not know: twelve significant digits, trailing zeros trimmed.
            type = 'g';
            trim = true;
            if (precision < 0)
                precision = 12;
        }
        if (type == 'n') {
            type = 'g';
            group = true;
        }
        bool significant = type is 'g' or 'p' or 'r' or 's';
        precision = precision < 0 ? 6 : Math.Clamp(precision, significant ? 1 : 0, significant ? 21 : 20);
        if (zero || (fill == '0' && align == '=')) {
            zero = true;
            fill = '0';
            align = '=';
        }
        result = new(type, (byte)precision, (ushort)width, fill, align, sign, group, currency, alternate, trim, zero);
        return true;
    }

    private static bool IsAlign(char value) => value is '<' or '>' or '=' or '^';

    /// <summary>The value as d3 formats it, with <paramref name="culture"/>'s grouping and decimal marks when there is one.</summary>
    internal string Format(double value, CultureInfo? culture) {
        // Wide enough for every binary digit of double.MaxValue with its prefix and the widest padding.
        Span<char> buffer = stackalloc char[2048];
        return TryFormat(value, buffer, out int written) ? DisplayCulture.Marks(new string(buffer[..written]), culture) : (value == 0 ? 0 : value).ToString("G6", DisplayCulture.OrInvariant(culture));
    }

    // The scratch is taken here, apart from the loops below, which then stay quick-jitted on a cold start: a method with a loop and
    // a stackalloc is fully optimised on its first call.
    internal bool TryFormat(double value, Span<char> destination, out int written) =>
        TryFormat(value, destination, out written, stackalloc char[1100], stackalloc char[40], stackalloc char[24], stackalloc char[4]);

    private bool TryFormat(double value, Span<char> destination, out int written, Span<char> digits, Span<char> scientific, Span<char> significant, Span<char> prefix) {
        written = 0;
        if (Dollar) {
            if (destination.IsEmpty || !(this with { Dollar = false }).TryFormat(value, destination[1..], out written))
                return false;
            destination[0] = '$';
            written++;
            return true;
        }
        // d3 writes `c` with JavaScript's String(value): its own hyphen, no sign handling.
        bool negative = Type != 'c' && double.IsNegative(value) && !double.IsNaN(value);
        if (Type != 'c')
            value = Math.Abs(value);
        char suffix = '\0';
        if (Type is '%' or 'p') {
            value *= 100;
            suffix = '%';
        }
        int count;
        if (Type is 'b' or 'o' or 'x' or 'X' && double.IsFinite(value)) {
            double integer = Math.Round(value, MidpointRounding.AwayFromZero);
            int radix = Type == 'b' ? 2 : Type == 'o' ? 8 : 16;
            count = 0;
            do {
                int digit = (int)(integer % radix);
                digits[count++] = digit < 10 ? (char)('0' + digit) : (char)((Type == 'X' ? 'A' : 'a') + digit - 10);
                integer = Math.Floor(integer / radix);
            } while (integer > 0 && count < digits.Length);
            if (integer > 0)
                return false;
            digits[..count].Reverse();
        }
        else if (Type is 'r' or 'p' && value == 0) {
            digits[0] = '0';
            count = 1;
        }
        else if (Type == 'c' || (Type == 'd' && double.IsFinite(value))) {
            if (!JavaScriptNumber(Type == 'd' ? Math.Round(value, MidpointRounding.AwayFromZero) : value, Type == 'd', digits, out count))
                return false;
        }
        else if (Type == 'd' && double.IsInfinity(value)) {
            // d3 writes integers from 1e21 up with toLocaleString, which spells infinity as ∞.
            digits[0] = '∞';
            count = 1;
        }
        else if (Type is 'g' or 'r' or 'p' or 's' && double.IsFinite(value)) {
            if (!Number(value, 'E', Precision - 1, scientific, out int length))
                return false;
            int marker = scientific[..length].IndexOf('E');
            int exponent = int.Parse(scientific[(marker + 1)..length], NumberStyles.Integer, CultureInfo.InvariantCulture);
            if (Type == 's') {
                int scale = value == 0 ? 0 : Math.Clamp((int)Math.Floor(exponent / 3d), -8, 8);
                exponent -= scale * 3;
                suffix = "yzafpnµm\0kMGTPEZY"[scale + 8];
            }
            if (Type == 'g' && (exponent < -6 || exponent >= Precision)) {
                scientific[..length].CopyTo(digits);
                count = NormalizeExponent(digits, length);
            }
            else {
                int significantCount = 0;
                for (int j = 0; j < marker; j++) {
                    if (scientific[j] != '.')
                        significant[significantCount++] = scientific[j];
                }

                count = 0;
                int decimalPosition = exponent + 1;
                if (decimalPosition <= 0) {
                    if (Type == 's')
                        significantCount = Math.Max(1, significantCount + decimalPosition - 1);
                    digits[count++] = '0';
                    digits[count++] = '.';
                    digits.Slice(count, -decimalPosition).Fill('0');
                    count -= decimalPosition;
                }
                for (int j = 0; j < significantCount; j++) {
                    if (j > 0 && j == decimalPosition)
                        digits[count++] = '.';
                    digits[count++] = significant[j];
                }
                if (decimalPosition > significantCount) {
                    digits.Slice(count, decimalPosition - significantCount).Fill('0');
                    count += decimalPosition - significantCount;
                }
            }
        }
        else {
            char format = Type switch { 'e' => 'E', 'f' or '%' => 'F', _ => 'G' };
            int precision = Precision;
            if (value >= 1e21 && Type is 'f' or '%') {
                format = 'G';
                precision = -1;
            }
            if (!Number(value, format, precision, digits, out count))
                return false;
            count = NormalizeExponent(digits, count);
            if (Type == 'X' && double.IsInfinity(value)) {
                for (int j = 0; j < count; j++)
                    digits[j] = char.ToUpperInvariant(digits[j]);
            }
        }
        if (Trim && Type != 'c') {
            int exponent = digits[..count].IndexOf('e');
            int end = exponent >= 0 ? exponent : count;
            int point = digits[..end].IndexOf('.');
            if (point >= 0) {
                int trim = end;
                while (trim > point && digits[trim - 1] == '0')
                    trim--;
                if (trim > 0 && digits[trim - 1] == '.')
                    trim--;
                digits[end..count].CopyTo(digits[trim..]);
                count -= end - trim;
            }
        }
        if (negative && Sign != '+' && double.TryParse(digits[..count], NumberStyles.Float, CultureInfo.InvariantCulture, out double rounded) && rounded == 0)
            negative = false;
        int prefixCount = 0;
        if (negative)
            prefix[prefixCount++] = Sign == '(' ? '(' : '−';
        else if (Sign is '+' or ' ' && Type != 'c')
            prefix[prefixCount++] = Sign;
        if (Currency) {
            prefix[prefixCount++] = '$';
        }
        else if (Alternate && Type is 'b' or 'o' or 'x' or 'X') {
            prefix[prefixCount++] = '0';
            prefix[prefixCount++] = char.ToLowerInvariant(Type);
        }
        int integerLength = 0;
        while (integerLength < count && char.IsAsciiDigit(digits[integerLength]))
            integerLength++;
        int separators = Group && integerLength > 0 ? (integerLength - 1) / 3 : 0;
        int suffixCount = (suffix == '\0' ? 0 : 1) + (negative && Sign == '(' ? 1 : 0);
        if (Group && Zero && Width > prefixCount + count + suffixCount) {
            // d3 sizes the zero padding before grouping, then groups padding and integer together within the width
            // left after the fraction and suffix: the result can run past the width or drop leading digits.
            int zeros = Width - prefixCount - count - suffixCount;
            int limit = Width - (count - integerLength) - suffixCount;
            int available = zeros + integerLength, kept = 0, used = 0;
            while (kept < available) {
                int take = used + 4 > limit ? Math.Max(1, limit - used) : 3;
                kept += Math.Min(take, available - kept);
                used += take + 1;
                if (used > limit)
                    break;
            }
            int shift = zeros - (available - kept);
            if (count + shift > digits.Length)
                return false;
            if (shift >= 0) {
                digits[..count].CopyTo(digits[shift..]);
                digits[..shift].Fill('0');
            }
            else {
                digits[-shift..count].CopyTo(digits);
            }

            count += shift;
            integerLength = kept;
            separators = kept > 0 ? (kept - 1) / 3 : 0;
        }
        int padding = Math.Max(0, Width - prefixCount - count - separators - suffixCount);
        int total = prefixCount + count + separators + suffixCount + padding;
        if (destination.Length < total)
            return false;
        int position = 0;
        int left = Align == '^' ? padding / 2 : Align == '>' ? padding : 0;
        destination[..left].Fill(Fill);
        position += left;
        prefix[..prefixCount].CopyTo(destination[position..]);
        position += prefixCount;
        if (Align == '=') {
            destination.Slice(position, padding).Fill(Fill);
            position += padding;
        }
        for (int j = 0; j < count; j++) {
            if (Group && j > 0 && j < integerLength && (integerLength - j) % 3 == 0)
                destination[position++] = ',';
            destination[position++] = digits[j];
        }
        if (suffix != '\0')
            destination[position++] = suffix;
        if (negative && Sign == '(')
            destination[position++] = ')';
        int right = Align == '<' ? padding : Align == '^' ? padding - left : 0;
        destination.Slice(position, right).Fill(Fill);
        written = position + right;
        return true;
    }

    private static bool Number(double value, char type, int precision, Span<char> destination, out int written) {
        // JavaScript's toFixed, toExponential and toPrecision round an exact tie up; .NET rounds it to even.
        if (precision >= 0 && type is 'E' or 'F' && double.IsFinite(value) && value > 0 && IsTie(value, type, precision))
            value = Math.BitIncrement(value);
        Span<char> format = stackalloc char[3];
        format[0] = type;
        int length = 1;
        if (precision >= 0) {
            if (precision >= 10)
                format[length++] = (char)('0' + (precision / 10));
            format[length++] = (char)('0' + (precision % 10));
        }
        return value.TryFormat(destination, out written, format[..length], CultureInfo.InvariantCulture);
    }

    /// <summary>Whether <paramref name="value"/>'s exact decimal expansion is exactly halfway at the rounding digit.</summary>
    private static bool IsTie(double value, char type, int precision) {
        Span<char> exact = stackalloc char[800];
        if (!value.TryFormat(exact, out int length, "E780", CultureInfo.InvariantCulture))
            return false;
        int marker = exact[..length].IndexOf('E');
        int exponent = int.Parse(exact[(marker + 1)..length], NumberStyles.Integer, CultureInfo.InvariantCulture);
        // Significant digits sit at 0 and 2..marker; the rounding digit is the first one dropped.
        int kept = type == 'E' ? precision + 1 : exponent + 1 + precision;
        if (kept < 0 || kept >= marker - 1)
            return false;
        int index = kept == 0 ? 0 : kept + 1;
        return exact[index] == '5' && exact[(kept == 0 ? 2 : index + 1)..marker].IndexOfAnyExcept('0') < 0;
    }

    /// <summary>
    /// JavaScript's <c>Number.prototype.toString()</c>: the shortest round-trip digits, positional from 1e-6 up to 1e21 and
    /// exponential (<c>1e+21</c>, <c>1.5e-7</c>) outside that range. <paramref name="integer"/> keeps integers from 1e21
    /// up positional, as d3's <c>d</c> does through <c>toLocaleString</c>.
    /// </summary>
    private static bool JavaScriptNumber(double value, bool integer, Span<char> destination, out int written) {
        written = 0;
        if (!double.IsFinite(value)) {
            ReadOnlySpan<char> text = double.IsNaN(value) ? "NaN" : value > 0 ? "Infinity" : "-Infinity";
            if (!text.TryCopyTo(destination))
                return false;
            written = text.Length;
            return true;
        }
        // Inline buffers, not stackallocs: this method loops, and would be fully optimised on its first call.
        Buffer32<char> shortestBuffer = default, significantBuffer = default;
        Span<char> shortest = shortestBuffer;
        if (!Math.Abs(value).TryFormat(shortest, out int length, "R", CultureInfo.InvariantCulture))
            return false;
        int marker = shortest[..length].IndexOf('E');
        int exponent = marker < 0 ? 0 : int.Parse(shortest[(marker + 1)..length], NumberStyles.Integer, CultureInfo.InvariantCulture);
        int end = marker < 0 ? length : marker;
        // Significant digits and the position n of the decimal point after the first of them: value = 0.d1d2… × 10^n.
        Span<char> significant = significantBuffer[..24];
        int count = 0, point = -1, n = 0;
        for (int j = 0; j < end; j++) {
            if (shortest[j] == '.') {
                point = count;
                continue;
            }
            if (count == 0 && shortest[j] == '0') {
                if (point >= 0)
                    n--;
                continue;
            }
            significant[count++] = shortest[j];
        }
        if (count == 0)
            significant[count++] = '0';
        n += (point < 0 ? count : point) + exponent;
        while (count > 1 && significant[count - 1] == '0')
            count--;
        if (value == 0)
            n = 1;
        int position = 0;
        if (destination.Length < count + Math.Abs(n) + 8)
            return false;
        if (value < 0)
            destination[position++] = '-';
        if (count <= n && (n <= 21 || integer)) {
            significant[..count].CopyTo(destination[position..]);
            destination.Slice(position + count, n - count).Fill('0');
            position += n;
        }
        else if (n is > 0 and <= 21) {
            significant[..n].CopyTo(destination[position..]);
            destination[position + n] = '.';
            significant[n..count].CopyTo(destination[(position + n + 1)..]);
            position += count + 1;
        }
        else if (n is > (-6) and <= 0) {
            destination[position++] = '0';
            destination[position++] = '.';
            destination.Slice(position, -n).Fill('0');
            position -= n;
            significant[..count].CopyTo(destination[position..]);
            position += count;
        }
        else {
            destination[position++] = significant[0];
            if (count > 1) {
                destination[position++] = '.';
                significant[1..count].CopyTo(destination[position..]);
                position += count - 1;
            }
            destination[position++] = 'e';
            destination[position++] = n - 1 < 0 ? '-' : '+';
            if (!Math.Abs(n - 1).TryFormat(destination[position..], out int exponentLength, default, CultureInfo.InvariantCulture))
                return false;
            position += exponentLength;
        }
        written = position;
        return true;
    }

    private static int NormalizeExponent(Span<char> value, int count) {
        int marker = value[..count].IndexOf('E');
        if (marker < 0)
            return count;
        value[marker] = 'e';
        int start = marker + 2;
        while (start + 1 < count && value[start] == '0')
            start++;
        value[start..count].CopyTo(value[(marker + 2)..]);
        return marker + 2 + count - start;
    }
}
