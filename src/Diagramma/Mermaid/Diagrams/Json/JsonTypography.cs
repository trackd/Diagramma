namespace Diagramma.Mermaid.Diagrams.Json;

/// <summary>Literal typography resolved before measurement, without retaining family tokens per row.</summary>
internal static class JsonTypography {
    internal static bool LineHeight(ReadOnlySpan<char> text, out JsonLineHeight height) {
        text = text.Trim();
        height = default;
        if (text.Equals("normal", StringComparison.OrdinalIgnoreCase))
            return true;
        JsonLineHeightKind kind = JsonLineHeightKind.Factor;
        if (text.EndsWith("px", StringComparison.OrdinalIgnoreCase)) {
            kind = JsonLineHeightKind.Pixels;
            text = text[..^2];
        }
        else if (text.EndsWith('%')) {
            kind = JsonLineHeightKind.Percent;
            text = text[..^1];
        }
        if (!float.TryParse(text, NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out float value) ||
            !float.IsFinite(value) || value < 0 || value > (kind == JsonLineHeightKind.Factor ? 16 : 4096)) {
            return false;
        }

        height = new(kind, value);
        return true;
    }
    internal static LabelFont Resolve(MermaidDocument document, in LayoutSettings options,
        IReadOnlyDictionary<string, string> variables, IReadOnlyDictionary<string, SourceSpan> spans,
        string? rootFamily, SourceSpan rootSpan) {
        LabelFont font = options.Theme?.Tokens.Font(options.Font) ?? options.Font;
        if (variables.TryGetValue("fontSize", out string? size)) {
            if (JsonAppearance.Metric(size, 1, 256, out float value))
                font = font with { Size = value };
            else
                JsonAppearance.Warn(document, spans["fontSize"]);
        }
        string? family = variables.GetValueOrDefault("fontFamily") ?? rootFamily;
        if (family is not null) {
            if (Family(family, font, options.FontResolver, out LabelFont resolved)) {
                font = resolved;
            }
            // A list with no table is named in the SVG and measured with the host face, as every type draws it.
            else if (ConfigurationFontFamily.Valid(family)) {
                font = ConfigurationFontFamily.Authored(family, font.Face is null && options.FontResolver is { } host
                    ? font with { Face = host.Resolve(LabelFont.KindFamily(font.Kind), font.Kind) } : font);
            }
            else {
                JsonAppearance.Warn(document, variables.ContainsKey("fontFamily") ? spans["fontFamily"] : rootSpan);
                font = ThemeReader.ThemeFont(options with { Font = font }).Font;
            }
        }
        else if ((font = ThemeReader.ThemeFont(options with { Font = font }).Font).Face is null && options.FontResolver is { } resolver) {
            font = font with { Face = resolver.Resolve(font.Family, font.Kind) };
        }

        font.Validate();
        return font;
    }

    internal static bool Family(ReadOnlySpan<char> families, LabelFont fallback, ILabelFontResolver? resolver, out LabelFont font) {
        font = fallback;
        if (resolver?.Resolve(families.ToString(), fallback.Kind) is { } face) {
            font = fallback with { Face = face, AuthoredFamily = null };
            return true;
        }
        ReadOnlySpan<char> whole = families;
        // CSS family lists can contain quoted commas. Keep each candidate source-backed until a host needs a string.
        while (!families.IsEmpty) {
            char quote = '\0';
            int end = 0;
            for (; end < families.Length; end++) {
                char c = families[end];
                if (quote != '\0') {
                    if (c == '\\')
                        end++;
                    else if (c == quote)
                        quote = '\0';
                }
                else if (c is '\'' or '"') {
                    quote = c;
                }
                else if (c == ',' || (c == '\\' && end + 1 < families.Length && families[end + 1] == ',')) {
                    break;
                }
            }
            if (quote != '\0' || end > families.Length)
                return false;
            ReadOnlySpan<char> name = families[..end].Trim();
            if (name.Length > 1 && name[0] is '\'' or '"' && name[^1] == name[0])
                name = name[1..^1];
            // The first family with a built-in table, as Mermaid 13 measures; a quoted generic name counts here too.
            if (!name.IsEmpty && ConfigurationFontFamily.TryName(name, quoted: false, out LabelFontKind kind)) {
                // A list of more than that family is named in the SVG ahead of the stack that measures it.
                font = fallback with {
                    Face = null,
                    Kind = kind,
                    AuthoredFamily = ConfigurationFontFamily.TrySingle(whole, out _) || !ConfigurationFontFamily.Valid(whole)
                    ? null : whole.Trim().ToString() + ", " + LabelFont.KindFamily(kind)
                };
                return true;
            }
            int separator = end < families.Length && families[end] == '\\' ? 2 : 1;
            families = end == families.Length ? [] : families[(end + separator)..];
        }
        return false;
    }
}

internal enum JsonLineHeightKind : byte { Normal, Factor, Pixels, Percent }

internal readonly record struct JsonLineHeight(JsonLineHeightKind Kind, float Value) {
    // Percentages compute at the declaring font size; unitless factors follow an inheriting row's size.
    internal JsonLineHeight Inherit(float fontSize) => Kind == JsonLineHeightKind.Percent ? new(JsonLineHeightKind.Pixels, fontSize * Value / 100) : this;
    internal float Resolve(float fontSize) => MathF.Max(fontSize, Kind switch {
        JsonLineHeightKind.Pixels => Value,
        JsonLineHeightKind.Factor => Value * fontSize,
        JsonLineHeightKind.Percent => Value * fontSize / 100,
        // "normal": the measured line, 1.15 em for Mermaid 13's faces (diagram-json layout/wrap.ts, core text/metrics.ts).
        _ => fontSize * 1.15f,
    });
}
