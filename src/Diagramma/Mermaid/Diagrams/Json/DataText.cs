namespace Diagramma.Mermaid.Diagrams.Json;

internal enum DataEncoding : byte { Json, Plain, SingleQuoted, Literal, Folded, YamlPlain, YamlSingle, YamlDouble, KeyNull, KeyTrue, KeyFalse, KeyNumber }

/// <summary>Source-backed data strings. Decode only when a caller requests displayed text.</summary>
internal static class DataText {
    internal static int Start(DataEncoding encoding) => encoding == DataEncoding.Plain ? 0 : 1;
    internal static int End(ReadOnlySpan<char> raw, DataEncoding encoding) => raw.Length - (encoding == DataEncoding.Plain ? 0 : 1);

    internal static char Unit(ReadOnlySpan<char> raw, DataEncoding encoding, ref int at) {
        if (encoding == DataEncoding.Json)
            return JsonText.Unit(raw, ref at);
        char unit = raw[at++];
        if (encoding == DataEncoding.SingleQuoted && unit == '\'')
            at++;
        return unit;
    }

    internal static int Length(ReadOnlySpan<char> raw, DataEncoding encoding) {
        if (encoding >= DataEncoding.YamlPlain) {
            var reader = new YamlFlowText(raw, encoding);
            int count = 0;
            while (reader.MoveNext(out _))
                count++;
            return count;
        }
        if (encoding == DataEncoding.Json)
            return JsonText.Length(raw);
        int length = 0;
        for (int at = Start(encoding), end = End(raw, encoding); at < end; length++)
            _ = Unit(raw, encoding, ref at);
        return length;
    }

    internal static uint Hash(ReadOnlySpan<char> raw, DataEncoding encoding) {
        uint hash = 2166136261;
        if (encoding >= DataEncoding.YamlPlain) {
            var reader = new YamlFlowText(raw, encoding);
            while (reader.MoveNext(out char unit))
                hash = unchecked((hash ^ unit) * 16777619);
            return hash;
        }
        for (int at = Start(encoding), end = End(raw, encoding); at < end;)
            hash = unchecked((hash ^ Unit(raw, encoding, ref at)) * 16777619);
        return hash;
    }

    internal static bool Equal(ReadOnlySpan<char> left, DataEncoding aKind, ReadOnlySpan<char> right, DataEncoding bKind) {
        if (aKind >= DataEncoding.YamlPlain || bKind >= DataEncoding.YamlPlain) {
            var aReader = new YamlFlowText(left, aKind);
            var bReader = new YamlFlowText(right, bKind);
            while (aReader.MoveNext(out char aUnit)) {
                if (!bReader.MoveNext(out char bUnit) || aUnit != bUnit)
                    return false;
            }

            return !bReader.MoveNext(out _);
        }
        int a = Start(aKind), b = Start(bKind), aEnd = End(left, aKind), bEnd = End(right, bKind);
        while (a < aEnd && b < bEnd) {
            if (Unit(left, aKind, ref a) != Unit(right, bKind, ref b))
                return false;
        }

        return a == aEnd && b == bEnd;
    }

    internal static string Decode(ReadOnlyMemory<char> raw, DataEncoding encoding) {
        if (encoding == DataEncoding.Json)
            return JsonText.Decode(raw);
        return string.Create(Length(raw.Span, encoding), (raw, encoding), static (target, state) => {
            if (state.encoding >= DataEncoding.YamlPlain) {
                var reader = new YamlFlowText(state.raw.Span, state.encoding);
                for (int i = 0; reader.MoveNext(out char unit); i++)
                    target[i] = unit;
                return;
            }
            int at = Start(state.encoding);
            for (int i = 0; i < target.Length; i++)
                target[i] = Unit(state.raw.Span, state.encoding, ref at);
        });
    }
}
