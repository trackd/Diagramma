using static Diagramma.Mermaid.Parsing.Configuration.ConfigurationNumbers;
using static Diagramma.Mermaid.Parsing.Configuration.ThemeReader;

namespace Diagramma.Mermaid.Diagrams.Packet;

/// <summary>Packet settings, geometry and paint.</summary>
internal static class PacketConfiguration {
    internal readonly record struct PacketSettings(float? RowHeight, float? BitWidth, int? BitsPerRow,
        float? PaddingX, float? PaddingY, bool? ShowBits, bool? Descending);
    internal static PacketSettings PacketGeometry(MermaidDocument document) {
        Found found = Read(document);
        float? bits = Length("bitsPerRow", 1, 4096);
        bool? show = null, descending = null;
        if (found.PacketOptions.TryGetValue("showBits", out (string Value, SourceSpan Span, bool IsString) flag)) {
            if (flag.IsString)
                show = flag.Value.Length > 0;
            else if (flag.Value is "false" or "null" || flag.Value.Length == 0)
                show = false;
            else if (double.TryParse(flag.Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double number) && !double.IsNaN(number))
                show = number != 0;
            else
                show = true;
        }
        if (found.PacketOptions.TryGetValue("bitOrder", out (string Value, SourceSpan Span, bool IsString) order))
            descending = order.Value == "descending";
        return new(Length("rowHeight", 1), Length("bitWidth", 1), bits is { } count ? (int)count : null,
            Length("paddingX", 0), Length("paddingY", 0), show, descending);

        float? Length(string key, float minimum, float maximum = 10000) {
            if (!found.PacketOptions.TryGetValue(key, out (string Value, SourceSpan Span, bool IsString) setting))
                return null;
            if (TryNonNegativeNumber(setting.Value, out float value) && value >= minimum && value <= maximum) {
                ReadOnlySpan<char> numeric = JavaScriptWhitespace.TrimEnd(JavaScriptWhitespace.TrimStart(setting.Value.AsSpan()));
                bool whole = double.TryParse(numeric, NumberStyles.Float, CultureInfo.InvariantCulture, out double precise)
                    ? precise == Math.Truncate(precise) : value == MathF.Truncate(value);
                if (key != "bitsPerRow" || whole)
                    return value;
            }
            SequenceWarning(document, setting.Span);
            return null;
        }
    }
    /// <summary>
    /// A Mermaid 13 packet's sizes and slot paints, from the theme's family and the packet's theme variables. Mermaid 13's default
    /// and dark themes tint each field in its palette slot; the other families, redux-color too, draw every field in the one fill and stroke. An
    /// unreadable value warns and leaves its entry to the theme.
    /// </summary>
    internal static PacketPaint PacketPaint(MermaidDocument document, in LayoutSettings options) {
        var paint = Packet.PacketPaint.For(options.Theme is { Tokens.Family: ThemeFamily.Indigo });
        if (!options.ReadsSourceTheme || !HasConfiguration(document))
            return paint;
        Found found = Read(document);
        int background = (options.Theme?.Background ?? 0xffffff).Rgb;
        float? stroke = null, bytes = null, labels = null, title = null;
        foreach ((string key, string value) in options.ResolvedThemeVariables ?? found.Variables) {
            bool read = key switch {
                "packetBlockStrokeWidth" => VariableSize(value, ref stroke),
                "packetByteFontSize" => VariableSize(value, ref bytes),
                "packetLabelFontSize" => VariableSize(value, ref labels),
                "packetTitleFontSize" => VariableSize(value, ref title),
                "packetSlotColors" => Flag(value, ref paint.SlotColored),
                _ => Slot(key, value, background, ref paint),
            };
            if (!read)
                VariableWarning(document, found, key);
        }
        // themeVariables.packet.* sets the same entries; the flat name wins.
        foreach ((string key, string value) in options.ResolvedThemeVariables ?? found.Variables) {
            if (!key.StartsWith("packet.", StringComparison.Ordinal))
                continue;
            bool read = key.AsSpan("packet.".Length) switch {
                "blockStrokeWidth" => stroke is not null || VariableSize(value, ref stroke),
                "byteFontSize" => bytes is not null || VariableSize(value, ref bytes),
                "labelFontSize" => labels is not null || VariableSize(value, ref labels),
                "titleFontSize" => title is not null || VariableSize(value, ref title),
                _ => true,
            };
            if (!read)
                VariableWarning(document, found, key);
        }
        paint.StrokeWidth = stroke ?? paint.StrokeWidth;
        paint.ByteFontSize = bytes is > 0 ? bytes.Value : paint.ByteFontSize;
        paint.LabelFontSize = labels is > 0 ? labels.Value : paint.LabelFontSize;
        paint.TitleFontSize = title is > 0 ? title.Value : paint.TitleFontSize;
        return paint;

        static bool Flag(string value, ref bool flag) {
            if (value is not ("true" or "false"))
                return false;
            flag = value is "true";
            return true;
        }

        static bool Slot(string key, string value, int background, ref PacketPaint paint) {
            int? color = null;
            if (VariableSlot(key, "packetBlockFill", out int slot)) {
                if (!VariableColor(value, background, ref color))
                    return false;
                paint.Fill[slot] = color!.Value;
                paint.FillSet |= (ushort)(1 << slot);
            }
            else if (VariableSlot(key, "packetBlockStroke", out slot)) {
                if (!VariableColor(value, background, ref color))
                    return false;
                paint.Stroke[slot] = color!.Value;
                paint.StrokeSet |= (ushort)(1 << slot);
            }
            return true;
        }
    }
}
