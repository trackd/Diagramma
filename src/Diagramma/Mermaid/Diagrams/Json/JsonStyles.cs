using static Diagramma.Mermaid.Parsing.Styles.StyleDirectives;

namespace Diagramma.Mermaid.Diagrams.Json;

/// <summary>Styles keyed by syntax identity, with source-spanned class names and separate direct precedence.</summary>
internal sealed class JsonStyles(MermaidDocument document, int limit, LayoutSettings options) {
    internal readonly record struct StrokeStyle(float? Width = null, byte? Opacity = null) {
        internal StrokeStyle Merge(StrokeStyle other) => new(other.Width ?? Width, other.Opacity ?? Opacity);
    }
    private readonly LabelFont _font = options.Font;
    private readonly ILabelFontResolver? _fontResolver = options.FontResolver;
    private readonly record struct StyleDetails(float? Size = null, LabelFont? Family = null,
        LabelDecoration Set = LabelDecoration.None, LabelDecoration Mask = LabelDecoration.None, JsonLineHeight? Leading = null, StrokeStyle Stroke = default) {
        internal StyleDetails Merge(StyleDetails other) => new(other.Size ?? Size, other.Family ?? Family,
            (Set & ~other.Mask) | other.Set, Mask | other.Mask, other.Leading ?? Leading, Stroke.Merge(other.Stroke));
        internal LabelFont Apply(LabelFont fallback) => (Family ?? fallback) with { Size = Size ?? fallback.Size };
        internal LabelDecoration Decorate(LabelDecoration fallback) => (fallback & ~Mask) | Set;
    }
    private readonly List<(SceneStyle Style, int Font)> _definitions = [];
    private readonly Dictionary<string, int> _names = new(StringComparer.Ordinal);
    /// <summary>The row each path of a <c>style</c> and of a <c>class</c> leads to, by the path as written; -1 where it leads nowhere.</summary>
    private readonly Dictionary<string, int> _styled = new(StringComparer.Ordinal), _classed = new(StringComparer.Ordinal);
    private readonly Dictionary<int, (SceneStyle Classes, SceneStyle Direct, int ClassFont, int DirectFont)> _values = [];
    private List<StyleDetails>? _details;

    internal bool Read(JsonDiagram diagram, JsonDatum root) {
        foreach (JsonStatement statement in diagram.Statements) {
            if (statement.Kind != JsonStatementKind.ClassDefinition)
                continue;
            SceneStyle style = Declarations(statement, out int font);
            SourceSpan names = statement.Data.Path;
            foreach (Range range in document.Text(names).Split(',')) {
                ReadOnlySpan<char> name = document.Text(names)[range];
                int index = Definition(name);
                if (index < 0) {
                    if (_definitions.Count >= limit)
                        return Over(names, "class definitions");
                    _names.Add(name.ToString(), _definitions.Count);
                    _definitions.Add((style, font));
                }
                else {
                    _definitions[index] = (_definitions[index].Style.Merge(style), MergeDetails(_definitions[index].Font, font));
                }
            }
        }
        foreach (JsonStatement statement in diagram.Statements) {
            if (statement.Kind is not (JsonStatementKind.Style or JsonStatementKind.ClassAssignment))
                continue;
            int font;
            SceneStyle style;
            if (statement.Kind == JsonStatementKind.Style) {
                style = Declarations(statement, out font);
            }
            else {
                style = Defined(document.Text(statement.Data.Body));
                font = DefinedDetails(document.Text(statement.Data.Body));
            }
            SourceSpan targets = statement.Data.Path;
            Dictionary<string, int> given = statement.Kind == JsonStatementKind.Style ? _styled : _classed;
            Dictionary<string, int>.AlternateLookup<ReadOnlySpan<char>> paths = given.GetAlternateLookup<ReadOnlySpan<char>>();
            int at = 0;
            while (at < targets.Length) {
                int length = JsonStyleSyntax.Boundary(document.Text(targets)[at..], true);
                SourceSpan path = new(targets.Start + at, length);
                if (!paths.TryGetValue(document.Text(path), out int row)) {
                    if (given.Count >= limit)
                        return Over(path, statement.Kind == JsonStatementKind.Style ? "styled paths" : "paths with a class");
                    row = JsonPath.Resolve(root, document.Text(path), out JsonDatum value) ? value.Node.Index : -1;
                    paths[document.Text(path)] = row;
                }
                if (row < 0) {
                    document.Report(DiagnosticSeverity.Warning, path, DiagnosticCode.InvalidDataPath);
                }
                else {
                    (SceneStyle Classes, SceneStyle Direct, int ClassFont, int DirectFont) current = _values.GetValueOrDefault(row);
                    _values[row] = statement.Kind == JsonStatementKind.Style
                        ? (current.Classes, current.Direct.Merge(style), current.ClassFont, MergeDetails(current.DirectFont, font))
                        : (current.Classes.Merge(style), current.Direct, MergeDetails(current.ClassFont, font), current.DirectFont);
                }
                at += length + 1;
            }
        }
        return true;
    }

    internal SceneStyle For(JsonDatum value, bool box) {
        SceneStyle style = box ? Defined("default") : default;
        if (_values.TryGetValue(value.Node.Index, out (SceneStyle Classes, SceneStyle Direct, int ClassFont, int DirectFont) own))
            style = style.Merge(own.Classes).Merge(own.Direct);
        return style;
    }

    internal LabelFont Font(JsonDatum value, bool box, LabelFont fallback) {
        if (_details is null)
            return fallback;
        StyleDetails style = GetDetails(box ? DefinedDetails("default") : 0);
        if (_values.TryGetValue(value.Node.Index, out (SceneStyle Classes, SceneStyle Direct, int ClassFont, int DirectFont) own))
            style = style.Merge(GetDetails(own.ClassFont)).Merge(GetDetails(own.DirectFont));
        return style.Apply(fallback);
    }

    internal LabelDecoration Decoration(JsonDatum value, bool box, LabelDecoration fallback) {
        if (_details is null)
            return fallback;
        StyleDetails style = GetDetails(box ? DefinedDetails("default") : 0);
        if (_values.TryGetValue(value.Node.Index, out (SceneStyle Classes, SceneStyle Direct, int ClassFont, int DirectFont) own))
            style = style.Merge(GetDetails(own.ClassFont)).Merge(GetDetails(own.DirectFont));
        return style.Decorate(fallback);
    }

    internal JsonLineHeight? LineHeight(JsonDatum value, bool box, float fontSize, JsonLineHeight? fallback = null) {
        if (_details is null)
            return fallback;
        StyleDetails style = GetDetails(box ? DefinedDetails("default") : 0);
        if (_values.TryGetValue(value.Node.Index, out (SceneStyle Classes, SceneStyle Direct, int ClassFont, int DirectFont) own))
            style = style.Merge(GetDetails(own.ClassFont)).Merge(GetDetails(own.DirectFont));
        return style.Leading is { } leading ? leading.Inherit(fontSize) : fallback;
    }

    internal StrokeStyle Stroke(JsonDatum value, bool box) {
        if (_details is null)
            return default;
        StyleDetails style = GetDetails(box ? DefinedDetails("default") : 0);
        if (_values.TryGetValue(value.Node.Index, out (SceneStyle Classes, SceneStyle Direct, int ClassFont, int DirectFont) own))
            style = style.Merge(GetDetails(own.ClassFont)).Merge(GetDetails(own.DirectFont));
        return style.Stroke;
    }

    private int DefinedDetails(ReadOnlySpan<char> name) {
        int index = Definition(name);
        return index >= 0 ? _definitions[index].Font : default;
    }

    private StyleDetails GetDetails(int id) => id == 0 ? default : _details![id - 1];

    private int AddDetails(StyleDetails font) {
        if (font == default)
            return 0;
        (_details ??= []).Add(font);
        return _details.Count;
    }

    private int MergeDetails(int previous, int next) {
        if (previous == 0 || next == 0)
            return next == 0 ? previous : next;
        StyleDetails merged = GetDetails(previous).Merge(GetDetails(next));
        return merged == GetDetails(previous) ? previous : merged == GetDetails(next) ? next : AddDetails(merged);
    }

    private int Definition(ReadOnlySpan<char> name) => _names.GetAlternateLookup<ReadOnlySpan<char>>().TryGetValue(name, out int index) ? index : -1;

    private SceneStyle Defined(ReadOnlySpan<char> name) {
        int index = Definition(name);
        return index >= 0 ? _definitions[index].Style : default;
    }

    private bool Over(SourceSpan span, string what) {
        document.Error(span, DiagnosticCode.StyleLimitExceeded, Cap.Styles(limit, what, host: true));
        return false;
    }

    private SceneStyle Declarations(JsonStatement statement, out int fontId) {
        SceneStyle result = default;
        StyleDetails font = default;
        foreach (StyleDeclaration declaration in statement.Declarations) {
            // What this reader has no word for is read as in the other types: units, `!important`, weights of no face of their own.
            if (Shared(declaration.Property, declaration.Value, declaration.Node.Text.TrimEnd().EndsWith("!important", StringComparison.OrdinalIgnoreCase)) && StyleRegistry.Css(Plain(declaration.Node.Text), out SceneStyle style)) {
                if (style.Width is { } line)
                    font = font with { Stroke = font.Stroke with { Width = line } };
                if (style.Decoration is not null || style.DecorationReset != 0)
                    font = font.Merge(new(Set: style.Decoration ?? LabelDecoration.None, Mask: style.DecorationReset | (style.Decoration ?? LabelDecoration.None)));
                result = result.Merge(style with { StrokeWidth = null, ExactWidth = 0, Decoration = null, DecorationReset = LabelDecoration.None });
                continue;
            }
            if (declaration.Property is "stroke-width") {
                if (JsonAppearance.Metric(declaration.Value, 0, 64, out float width))
                    font = font with { Stroke = font.Stroke with { Width = width } };
                else
                    JsonAppearance.Warn(document, declaration.Node.Span);
                continue;
            }
            if (declaration.Property is "stroke-opacity") {
                if (StyleValues.Dropped(declaration.Property, declaration.Value) is null && StyleRegistry.TryFillOpacity(declaration.Value, out byte alpha))
                    font = font with { Stroke = font.Stroke with { Opacity = alpha } };
                else
                    JsonAppearance.Warn(document, declaration.Node.Span);
                continue;
            }
            if (declaration.Property is "line-height") {
                if (JsonTypography.LineHeight(declaration.Value, out JsonLineHeight leading))
                    font = font with { Leading = leading };
                else
                    JsonAppearance.Warn(document, declaration.Node.Span);
                continue;
            }
            if (declaration.Property is "font") {
                if (TryFont(declaration.Value, out StyleDetails shorthand))
                    font = font.Merge(shorthand);
                else
                    JsonAppearance.Warn(document, declaration.Node.Span);
                continue;
            }
            if (declaration.Property is "font-weight" or "font-style" or "text-decoration") {
                if (TryDecoration(declaration.Property, declaration.Value, out LabelDecoration set, out LabelDecoration mask))
                    font = font.Merge(new(Set: set, Mask: mask));
                else
                    JsonAppearance.Warn(document, declaration.Node.Span);
                continue;
            }
            if (declaration.Property.SequenceEqual("font-size")) {
                if (JsonAppearance.Metric(declaration.Value, 1, 256, out float size))
                    font = font with { Size = size };
                else
                    JsonAppearance.Warn(document, declaration.Node.Span);
                continue;
            }
            if (declaration.Property.SequenceEqual("font-family")) {
                if (JsonTypography.Family(declaration.Value, _font, _fontResolver, out LabelFont resolved))
                    // A family that only another one measures is named in the SVG, as in the other types.
                    font = font with { Family = resolved is { Kind: LabelFontKind.Monospace, Face: null, AuthoredFamily: null } && !declaration.Value.Trim().Equals("monospace", StringComparison.OrdinalIgnoreCase) ? ConfigurationFontFamily.Authored(declaration.Value.ToString(), resolved) : resolved };
                else
                    JsonAppearance.Warn(document, declaration.Node.Span);
                continue;
            }
            if (declaration.Property.SequenceEqual("stroke-dasharray") && StyleRegistry.Dash(declaration.Value, out StrokePattern dash)) {
                style = new() { StrokeDash = dash };
            }
            else if (declaration.Property.SequenceEqual("stroke-dashoffset") && StyleRegistry.DashLength(declaration.Value, out float offset)) {
                style = new() { More = new() { DashOffset = offset } };
            }
            else if (declaration.Property is "opacity" or "rx" or "ry" or "letter-spacing" or "stroke-linecap" or "stroke-linejoin"
                && StyleValues.Dropped(declaration.Property, declaration.Value) is null) {
                StyleRegistry.Css(declaration.Node.Text, out style);
            }
            else if (!StyleRegistry.Css(declaration.Node.Text, out style, lenient: false, readFillOpacity: true)) {
                document.Report(DiagnosticSeverity.Info, declaration.Node.Span, DiagnosticCode.NotRendered);
                continue;
            }
            result = result.Merge(style);
        }
        fontId = AddDetails(font);
        return result;
    }

    private static ReadOnlySpan<char> Plain(ReadOnlySpan<char> text) {
        text = text.Trim();
        return text.EndsWith("!important", StringComparison.OrdinalIgnoreCase) ? text[..^10].TrimEnd() : text;
    }

    private bool Shared(ReadOnlySpan<char> property, ReadOnlySpan<char> value, bool important) {
        ReadOnlySpan<char> plain = Plain(value);
        // This reader's names are in small letters.
        if (property.Length > 32)
            return false;
        Buffer32<char> buffer = default;
        Span<char> name = ((Span<char>)buffer)[..property.Length];
        property.ToLowerInvariant(name);
        important |= !property.SequenceEqual(name);
        if (StyleValues.Dropped(name, plain) is not null)
            return false;
        bool unit = !plain.IsEmpty && (plain[^1] == '%' || char.IsAsciiLetter(plain[^1])) && !plain.EndsWith("px", StringComparison.OrdinalIgnoreCase);
        return name switch {
            "fill" or "stroke" or "color" or "opacity" or "fill-opacity" or "rx" or "ry" => important,
            "stroke-width" => important || unit,
            "font-size" => important || unit || (!plain.IsEmpty && char.IsAsciiLetter(plain[0])),
            "font-weight" => important || (!plain.Equals("bold", StringComparison.OrdinalIgnoreCase) && !plain.Equals("normal", StringComparison.OrdinalIgnoreCase)),
            "font-style" or "text-decoration" => important,
            "font-family" => important || !JsonTypography.Family(plain, _font, _fontResolver, out _),
            _ => false,
        };
    }

    private static bool TryDecoration(ReadOnlySpan<char> property, ReadOnlySpan<char> value, out LabelDecoration set, out LabelDecoration mask) {
        value = value.Trim();
        set = mask = LabelDecoration.None;
        if (property is "font-weight") {
            mask = LabelDecoration.Bold;
            if (value.Equals("bold", StringComparison.OrdinalIgnoreCase)) {
                set = mask;
            }
            else if (!value.Equals("normal", StringComparison.OrdinalIgnoreCase)) {
                if (!int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out int weight) || weight is < 1 or > 1000)
                    return false;
                if (weight >= 600)
                    set = mask;
            }
            return true;
        }
        if (property is "font-style") {
            mask = LabelDecoration.Italic;
            if (value.Equals("italic", StringComparison.OrdinalIgnoreCase) || value.Equals("oblique", StringComparison.OrdinalIgnoreCase))
                set = mask;
            else if (!value.Equals("normal", StringComparison.OrdinalIgnoreCase))
                return false;
            return true;
        }
        mask = LabelDecoration.Underline | LabelDecoration.Strikethrough | LabelDecoration.Overline;
        if (value.Equals("none", StringComparison.OrdinalIgnoreCase))
            return true;
        if (StyleValues.Dropped(property, value) is not null)
            return false;
        set = StyleValues.Lines(value);
        return set != LabelDecoration.None;
    }

    private bool TryFont(ReadOnlySpan<char> value, out StyleDetails font) {
        font = default;
        LabelDecoration set = LabelDecoration.None;
        bool weight = false, slope = false;
        while (!(value = value.TrimStart()).IsEmpty) {
            int end = value.IndexOfAny(' ', '\t');
            if (end < 0)
                return false;
            ReadOnlySpan<char> token = value[..end];
            value = value[end..].TrimStart();
            int slash = token.IndexOf('/');
            ReadOnlySpan<char> sizeToken = slash < 0 ? token : token[..slash];
            if (sizeToken.EndsWith("px", StringComparison.OrdinalIgnoreCase)) {
                JsonLineHeight leading = default;
                if (slash >= 0 || value.StartsWith('/')) {
                    ReadOnlySpan<char> height = slash >= 0 ? token[(slash + 1)..] : [];
                    if (slash < 0)
                        value = value[1..].TrimStart();
                    if (height.IsEmpty) {
                        int heightEnd = value.IndexOfAny(' ', '\t');
                        if (heightEnd < 0)
                            return false;
                        height = value[..heightEnd];
                        value = value[heightEnd..].TrimStart();
                    }
                    if (!JsonTypography.LineHeight(height, out leading))
                        return false;
                }
                if (!JsonAppearance.Metric(sizeToken, 1, 256, out float size) || !JsonTypography.Family(value, _font, _fontResolver, out LabelFont family))
                    return false;
                font = new(size, family, set, LabelDecoration.Bold | LabelDecoration.Italic, leading);
                return true;
            }
            if (token.Equals("normal", StringComparison.OrdinalIgnoreCase))
                continue;
            if (!weight && TryDecoration("font-weight", token, out LabelDecoration bold, out _)) {
                set |= bold;
                weight = true;
            }
            else if (!slope && TryDecoration("font-style", token, out LabelDecoration italic, out _)) {
                set |= italic;
                slope = true;
            }
            else {
                return false;
            }
        }
        return false;
    }
}
