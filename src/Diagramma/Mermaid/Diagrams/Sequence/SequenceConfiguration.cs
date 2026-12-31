using static Diagramma.Mermaid.Parsing.Configuration.ConfigurationNumbers;
using static Diagramma.Mermaid.Parsing.Configuration.ThemeReader;

namespace Diagramma.Mermaid.Diagrams.Sequence;

/// <summary>Sequence settings: wrapping, mirroring, numbering, typography and geometry.</summary>
internal static class SequenceConfiguration {
    internal static (bool? Value, SourceSpan Span) SequenceWrap(MermaidDocument document) {
        Found found = Read(document);
        (bool? Value, SourceSpan Span) global = Boolean(document, found.Wrap, found.WrapSpan, found.WrapIsString);
        (bool? Value, SourceSpan Span) scoped = Boolean(document, found.SequenceWrap, found.SequenceWrapSpan, found.SequenceWrapIsString);
        return global.Value == true ? global : scoped.Value == true ? scoped : scoped.Value.HasValue ? scoped : global;
    }

    /// <summary>
    /// Under <c>sequence.hideUnusedParticipants</c>, which participant rows are drawn: those a message, a note or an
    /// activation names (Mermaid 13 diagram-sequence layout/columns.ts <c>usedParticipants</c>). Null when every participant is drawn.
    /// </summary>
    internal static bool[]? UsedParticipants(MermaidDocument document) {
        Found found = Read(document);
        if (!found.SequenceSizes.TryGetValue("hideUnusedParticipants", out (string Value, SourceSpan Span, bool IsString) flag)
            || Boolean(document, flag.Value, flag.Span, flag.IsString).Value != true) {
            return null;
        }

        bool[] used = new bool[document.NodeCount];
        for (int row = 1; row < document.NodeCount; row++) {
            ref SyntaxRow node = ref document.Row(row);
            switch (node.Kind) {
                case SyntaxKind.SequenceMessage: {
                    ref SequenceMessageData message = ref document.Table<SequenceMessageData>().Items[node.Payload];
                    Mark(used, message.From);
                    Mark(used, message.To);
                    break;
                }
                case SyntaxKind.SequenceNote: {
                    ref SequenceNoteData note = ref document.Table<SequenceNoteData>().Items[node.Payload];
                    Mark(used, note.First);
                    Mark(used, note.Second);
                    break;
                }
                case SyntaxKind.SequenceActivation:
                    Mark(used, document.Table<SequenceTargetData>().Items[node.Payload].Participant);
                    break;
            }
        }
        return used;

        static void Mark(bool[] used, int row) {
            if ((uint)row < (uint)used.Length)
                used[row] = true;
        }
    }

    internal static bool? SequenceMirrorActors(MermaidDocument document) {
        Found found = Read(document);
        return Boolean(document, found.MirrorActors, found.MirrorActorsSpan, found.MirrorActorsIsString).Value;
    }

    internal static bool? SequenceShowNumbers(MermaidDocument document) {
        Found found = Read(document);
        return Boolean(document, found.ShowNumbers, found.ShowNumbersSpan, found.ShowNumbersIsString).Value;
    }

    internal static (float? ActivationWidth, float? NoteMargin, float? BoxMargin, float? BoxTextMargin,
        float? LabelWidth, float? LabelHeight, bool? RightAngles) SequenceDetails(MermaidDocument document) {
        Found found = Read(document);
        bool? rightAngles = found.SequenceSizes.TryGetValue("rightAngles", out (string Value, SourceSpan Span, bool IsString) flag)
            ? Boolean(document, flag.Value, flag.Span, flag.IsString).Value : null;
        return (Length("activationWidth", 1), Length("noteMargin"), Length("boxMargin"), Length("boxTextMargin"),
            Length("labelBoxWidth"), Length("labelBoxHeight"), rightAngles);

        float? Length(string key, float minimum = 0) {
            if (!found.SequenceSizes.TryGetValue(key, out (string Value, SourceSpan Span, bool IsString) setting))
                return null;
            return SequenceLength(document, setting.Value, setting.IsString, setting.Span) is { } value ? MathF.Max(minimum, value) : null;
        }
    }

    /// <summary>
    /// A length as Mermaid 13's <c>configNumber</c> reads it (shared/src/config/readers.ts): a number of 0 or more, quoted or not and
    /// a blank string as 0, capped at 10000. Any other value warns and leaves the default.
    /// </summary>
    private static float? SequenceLength(MermaidDocument document, string text, bool isString, SourceSpan span) {
        if (isString && string.IsNullOrWhiteSpace(text))
            return 0;
        if (TryNonNegativeNumber(text, out float value))
            return MathF.Min(value, 10000);
        SequenceWarning(document, span);
        return null;
    }

    internal static (string? Message, string? Note) SequenceAlignment(MermaidDocument document) {
        Found found = Read(document);
        return (ReadAlignment("messageAlign"), ReadAlignment("noteAlign"));

        string? ReadAlignment(string key) {
            if (!found.SequenceSizes.TryGetValue(key, out (string Value, SourceSpan Span, bool IsString) setting))
                return null;
            if (setting.Value is "left" or "right" or "center")
                return setting.Value;
            SequenceWarning(document, setting.Span);
            return null;
        }
    }

    internal readonly record struct SequenceFonts(LabelFont Actor, LabelFont Message, LabelFont Note, LabelFont Title,
        bool ActorBold, bool MessageBold, bool NoteBold, bool SourceMessage);

    internal static SequenceFonts SequenceTypography(MermaidDocument document, in LayoutSettings options, LabelFont fallback) {
        LayoutSettings settings = options;
        if (!settings.ReadsSourceTheme) {
            bool resolved = false;
            if (fallback.Face is null && settings.FontResolver is { } hostResolver) {
                fallback = fallback with { Face = hostResolver.Resolve(fallback.Family, fallback.Kind) };
                fallback.Validate();
                resolved = fallback.Face is not null;
            }
            return new(fallback, fallback, fallback, settings.Font with { Face = fallback.Face }, false, false, false, resolved);
        }
        Found found = Read(document);
        IReadOnlyDictionary<string, string> variables = settings.ResolvedThemeVariables ?? found.Variables;
        var faces = new Dictionary<string, ILabelFontFace?>(StringComparer.Ordinal);
        LabelFont common = fallback;
        float themeSize = fallback.Size;
        bool sourceSize = false, sourceFamily = false;
        if (variables.TryGetValue("fontSize", out string? size)) {
            if (TryFontSize(size, themeSize, out float parsed)) {
                themeSize = parsed;
                common = common with { Size = parsed };
                sourceSize = true;
            }
            else {
                SequenceWarning(document, found.VariableSpans["fontSize"]);
            }
        }
        string? family = variables.GetValueOrDefault("fontFamily")
            ?? (settings.ThemeValueResolver is null ? found.FontFamily : settings.ResolvedFontFamily);
        // The options already draw the document's fontFamily, or warned of it (ThemeReader.SourceFamily).
        if (family is not null && settings.SourceFamilyApplied) {
            sourceFamily = ConfigurationFontFamily.Valid(family);
        }
        else if (family is not null) {
            common = Family(family, variables.ContainsKey("fontFamily") ? found.VariableSpans["fontFamily"] : found.FontFamilySpan, common, out sourceFamily);
        }
        else if (common.Face is null && settings.FontResolver is { } resolver) {
            common = common with { Face = resolver.Resolve(common.Family, common.Kind) };
            common.Validate();
            sourceFamily = common.Face is not null;
        }
        LabelFont title = common with { Size = sourceSize ? themeSize : fallback.Size };
        bool rootSize = false;
        if (found.SequenceSizes.TryGetValue("$fontSize", out (string Value, SourceSpan Span, bool IsString) root)) {
            if (TryFontSize(root.Value, themeSize, out float parsed)) {
                common = common with { Size = parsed };
                rootSize = true;
            }
            else {
                SequenceWarning(document, root.Span);
            }
        }
        (LabelFont Font, bool Bold, bool Explicit) actor = Role("actor");
        (LabelFont Font, bool Bold, bool Explicit) message = Role("message");
        (LabelFont Font, bool Bold, bool Explicit) note = Role("note");
        return new(actor.Font, message.Font, note.Font, title, actor.Bold, message.Bold, note.Bold, message.Explicit);

        (LabelFont Font, bool Bold, bool Explicit) Role(string prefix) {
            LabelFont font = common;
            bool bold = false, explicitStyle = sourceSize || sourceFamily || rootSize;
            if (found.SequenceSizes.TryGetValue(prefix + "FontSize", out (string Value, SourceSpan Span, bool IsString) roleSize)) {
                if (TryFontSize(roleSize.Value, themeSize, out float parsed)) {
                    font = font with { Size = parsed };
                    explicitStyle = true;
                }
                else {
                    SequenceWarning(document, roleSize.Span);
                }
            }
            if (found.SequenceSizes.TryGetValue(prefix + "FontFamily", out (string Value, SourceSpan Span, bool IsString) roleFamily)) {
                font = Family(roleFamily.Value, roleFamily.Span, font, out bool applied, roleFamily.IsString);
                explicitStyle |= applied;
            }
            if (found.SequenceSizes.TryGetValue(prefix + "FontWeight", out (string Value, SourceSpan Span, bool IsString) weight)) {
                if (weight.Value is "normal" or "lighter" or "bold" or "bolder") {
                    bold = weight.Value is "bold" or "bolder";
                    explicitStyle = true;
                }
                else if (float.TryParse(weight.Value, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out float value)
                    && value is >= 1 and <= 1000) {
                    bold = value >= 600;
                    explicitStyle = true;
                    if (value is not (400 or 700)) {
                        font = font with { Weight = (ushort)value };
                        SequenceWarning(document, weight.Span);
                    }
                }
                else {
                    SequenceWarning(document, weight.Span);
                }
            }
            font.Validate();
            return (font, bold, explicitStyle);
        }

        LabelFont Family(string value, SourceSpan span, LabelFont font, out bool applied, bool text = true) {
            applied = true;
            if (!faces.TryGetValue(value, out ILabelFontFace? face)) {
                face = settings.FontResolver?.Resolve(value, font.Kind);
                faces[value] = face;
            }
            if (face is not null) {
                font = font with { Face = face, AuthoredFamily = null };
            }
            else if (ConfigurationFontFamily.TrySingle(value, out LabelFontKind kind)) {
                font = font with { Face = null, Kind = kind, AuthoredFamily = null };
            }
            else if (text && ConfigurationFontFamily.Valid(value)) {
                // Mermaid 13 writes the family it is given (diagram-sequence render: `font-family` on the participants,
                // notes and messages) and measures with the first family in the list that has a table, else the default.
                // A list with no table is measured by the host face, where there is one.
                font = ConfigurationFontFamily.Authored(value, font);
            }
            else {
                applied = false;
                SequenceWarning(document, span);
            }
            font.Validate();
            return font;
        }
    }

    internal static (float? Width, float? Height, float? Margin, float? WrapPadding, SourceSpan Span) SequenceGeometry(MermaidDocument document) {
        Found found = Read(document);
        SourceSpan span = default;
        return (Length("width"), Length("height"), Length("actorMargin"), Length("wrapPadding"), span);

        float? Length(string key) {
            if (!found.SequenceSizes.TryGetValue(key, out (string Value, SourceSpan Span, bool IsString) setting))
                return null;
            span = setting.Span;
            return SequenceLength(document, setting.Value, setting.IsString, setting.Span);
        }
    }

    internal static (float? MarginX, float? MarginY, float? BottomMargin, bool? UseMaxWidth) SequencePresentation(MermaidDocument document) {
        Found found = Read(document);
        bool? useMaxWidth = null;
        if (found.SequenceUseMaxWidth is { } responsive)
            useMaxWidth = Responsive(document, responsive.Value, responsive.Span, responsive.IsString);
        return (Length("diagramMarginX"), Length("diagramMarginY"), Length("bottomMarginAdj"), useMaxWidth);

        float? Length(string key) {
            if (!found.SequenceSizes.TryGetValue(key, out (string Value, SourceSpan Span, bool IsString) setting))
                return null;
            return SequenceLength(document, setting.Value, setting.IsString, setting.Span);
        }
    }
}
