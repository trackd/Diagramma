using Diagramma.Layout.Pixels;
using Diagramma.Mermaid.Parsing;
using static Diagramma.Mermaid.Parsing.Configuration.ConfigurationNumbers;
using static Diagramma.Mermaid.Parsing.Configuration.ThemeReader;
using Setting = Diagramma.Mermaid.Parsing.Configuration.ConfigurationNumbers.Setting;

namespace Diagramma.Mermaid.Diagrams.Journey;

/// <summary>Journey geometry and palettes.</summary>
internal static class JourneyConfiguration {
    internal readonly record struct JourneyMetrics(float? Width, float? Height, float? TaskMargin, float? MarginX, float? MarginY,
        float? LeftMargin = null, float? MaxLabelWidth = null, float? BoxTextMargin = null, float? TitleFontSize = null, RgbaColor? TitleColor = null, float? TaskFontSize = null,
        LabelFont? TaskFamily = null, LabelFont? TitleFamily = null, int ActorColours = 0, int SectionColours = 0);
    internal static JourneyMetrics JourneyGeometry(MermaidDocument document, float fontBasis = 16, in LayoutSettings fontOptions = default,
        Span<RgbaColor?> actorColours = default, Span<RgbaColor?> sectionColours = default) {
        if (!HasConfiguration(document))
            return default;
        Span<Setting> values = stackalloc Setting[(int)Key.Count];
        values.Clear();
        Found found = Read(document, values);
        LabelFont inherited = fontOptions.Font with { Size = fontBasis };
        FamilyCache cache = default;
        return new(Length(document, values, Key.JourneyWidth), Length(document, values, Key.JourneyHeight),
            Length(document, values, Key.TaskMargin), Length(document, values, Key.MarginX), Length(document, values, Key.MarginY),
            Length(document, values, Key.LeftMargin), Length(document, values, Key.MaxLabelWidth), Length(document, values, Key.BoxTextMargin),
            FontSize(document, values[(int)Key.JourneyTitleFontSize], fontBasis), Color(document, values[(int)Key.JourneyTitleColor]),
            FontSize(document, values[(int)Key.JourneyTaskFontSize], fontBasis),
            Family(document, values[(int)Key.JourneyTaskFontFamily], inherited, fontOptions.FontResolver, ref cache),
            Family(document, values[(int)Key.JourneyTitleFontFamily], inherited, fontOptions.FontResolver, ref cache),
            JourneyPalette(document, values[(int)Key.JourneyActorColours], found.JourneyActorPalettes, actorColours),
            JourneyPalette(document, values[(int)Key.JourneySectionColours], found.JourneySectionPalettes, sectionColours));
    }
    internal const int JourneyPaletteLimit = 64;
    private static int JourneyPalette(MermaidDocument document, Setting setting, List<SourceSpan>? lists, Span<RgbaColor?> colors) {
        colors.Clear();
        if (setting.Kind == Kind.Missing)
            return 0;
        if (setting.Kind != Kind.Palette || lists is null) {
            SequenceWarning(document, setting.Span);
            return 0;
        }
        Span<SourceSpan> origins = stackalloc SourceSpan[JourneyPaletteLimit];
        int count = 0;
        for (int part = 0; part < lists.Count; part++) {
            SourceSpan list = lists[part];
            ReadOnlySpan<char> text = document.Text(list);
            bool yaml = IsYamlValue(document, list);
            var reader = new ConfigurationColorList(text, yaml);
            while (reader.MoveNext(out SourceSpan item, out bool balanced)) {
                ReadOnlySpan<char> token = text.Slice(item.Start, item.Length);
                var origin = new SourceSpan(list.Start + item.Start, Math.Max(1, token.Length));
                bool duplicate = false;
                if (part > 0)
                    for (int i = 0; i < count; i++)
                        duplicate |= PaletteTokensEqual(document, origins[i], origin);
                if (duplicate)
                    continue;
                if (count == JourneyPaletteLimit) {
                    colors.Clear();
                    SequenceWarning(document, setting.Span);
                    return 0;
                }
                origins[count] = origin;
                ReadOnlySpan<char> value = token;
                bool valid = balanced && !token.IsEmpty;
                if (valid && token[0] is '\'' or '"') {
                    valid = token.Length >= 2 && token[^1] == token[0];
                    if (valid && PlainQuoted(token, yaml))
                        value = token[1..^1];
                    else if (valid && Quoted(token, yaml, out string decoded))
                        value = decoded;
                    else
                        valid = false;
                }
                else
                    valid = valid && yaml && IsString(token) && token[0] is not ('{' or '[');
                if (valid && CssColor.TryRead(value, out RgbaColor color)) {
                    if (count < colors.Length)
                        colors[count] = color;
                }
                else
                    SequenceWarning(document, origin);
                count++;
            }
        }
        return count;
    }
}
