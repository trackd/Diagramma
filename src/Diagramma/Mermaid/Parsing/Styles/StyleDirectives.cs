using System.Buffers;
using System.Net;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Text;
using static Diagramma.Rendering.Scenes.SceneComposer;
using static Diagramma.Layout.Cells.GraphLayout;
using static Diagramma.Rendering.Palette;
using static Diagramma.Mermaid.Parsing.Styles.StyleDirectives;
using static Diagramma.Mermaid.Parsing.Tokens.SyntaxReader;
using Canvas = Diagramma.Rendering.Cells.CellCanvas;

namespace Diagramma.Mermaid.Parsing.Styles;

internal static class StyleDirectives {
    internal static bool StyleDirective(ReadOnlySpan<char> line) => line.StartsWith("classDef ") || line.StartsWith("class ") || line.StartsWith("style ") || line.StartsWith("cssClass ");
    internal sealed class StyleRegistry(bool lenient = false, bool readFillOpacity = false, int? hostEntries = null, bool decorationResets = false, bool flowIds = false) {
        private static readonly SearchValues<char> s_capitals = SearchValues.Create("ABCDEFGHIJKLMNOPQRSTUVWXYZ");
        private readonly Dictionary<string, SceneStyle> _definitions = new(StringComparer.Ordinal);
        private readonly Dictionary<string, SceneStyle> _direct = new(StringComparer.Ordinal);
        private readonly Dictionary<string, List<string>> _classes = new(StringComparer.Ordinal);
        // Mermaid 13 stops past 1,000,000 classes given to nodes in all, however short the lists that name them.
        private const int MaxAssignments = 1_000_000;
        /// <summary>The widest <c>stroke-width</c> drawn; a wider one is reported and left out.</summary>
        private const float MaxStrokeWidth = 1000;
        private int _assignments, _targets;
        private readonly int _maxEntries = hostEntries ?? Diagrams.MermaidLimits.MaxStyleEntries;
        internal bool LimitExceeded { get; private set; }
        /// <summary>The limit a statement was over, for its diagnostic, when <see cref="LimitExceeded"/> is set.</summary>
        internal Diagrams.Cap Over { get; private set; }
        /// <summary>The <see cref="Node.StyleKey"/> of the node a <c>style</c> or <c>class</c> target reaches where it is read, for a diagram in which two nodes share a name.</summary>
        internal Func<string, string>? Target { get; init; }
        private bool Limit(string what) {
            LimitExceeded = true;
            Over = Diagrams.Cap.Styles(_maxEntries, what, hostEntries.HasValue);
            return false;
        }
        /// <summary>One class more on a box: the box may have as many as the option says, and all of them together a fixed number.</summary>
        private bool Assigned(int count) {
            if (count >= _maxEntries)
                return Limit("classes on a box");
            if (_assignments++ < MaxAssignments)
                return true;
            LimitExceeded = true;
            Over = Diagrams.Cap.Styles(MaxAssignments, "classes on boxes", false);
            return false;
        }
        internal bool Parse(ReadOnlySpan<char> line) {
            LimitExceeded = false;
            int word = line.IndexOf(' ');
            if (word < 0)
                return false;
            ReadOnlySpan<char> directive = line[..word];
            line = line[(word + 1)..].Trim();
            bool classes = directive is "class" or "cssClass";
            // The ids may be quoted and spaced around their commas (`class a, b c`, `classDef a, b fill:red`), but not in a flowchart's styles.
            int separator = Separator(line, list: classes || !flowIds);
            if (separator < 1)
                return false;
            ReadOnlySpan<char> names = line[..separator];
            ReadOnlySpan<char> value = line[(separator + 1)..].Trim();
            SceneStyle style = default;
            // A flowchart's classDef keeps an escaped comma as a comma (shared/src/parser/flow-model.ts addClass).
            if (!classes && !Css(value, out style, lenient, readFillOpacity, decorationResets, escapedCommas: flowIds && directive is "classDef"))
                return false;
            foreach (Range range in names.Split(',')) {
                ReadOnlySpan<char> name = names[range].Trim();
                if (name.IsEmpty && classes)
                    continue;
                bool quoted = name.Length >= 2 && name[0] == '"' && name[^1] == '"';
                if (quoted)
                    name = name[1..^1];
                if (quoted ? name.IsEmpty || !ValidDiagramLabel(name) : !DiagramIdentifier(name) && !(flowIds && directive is not "classDef" && FlowIdentifier(name)))
                    return false;
                string key = name.ToString();
                if (directive is not "classDef" && Target is not null)
                    key = Target(key);
                if (directive is "classDef") {
                    if (_definitions.Count >= _maxEntries && !_definitions.ContainsKey(key))
                        return Limit("class definitions");
                    _definitions[key] = _definitions.GetValueOrDefault(key).Merge(style);
                }
                else if (directive is "style") {
                    if (_direct.Count >= _maxEntries && !_direct.ContainsKey(key))
                        return Limit("styled boxes");
                    _direct[key] = _direct.GetValueOrDefault(key).Merge(style);
                }
                else if (!AddClasses(key, value))
                    return false;
            }

            return true;
        }

        /// <summary>
        /// A <c>class</c> target as the flow family's lexer reads an id (<c>@mermaid-js/shared</c> <c>flow-dialect.ts</c> <c>NODE</c>
        /// characters, and <c>-</c>, <c>:</c>, <c>&amp;</c>): <c>C*</c> names the node <c>C*</c>, never a pattern.
        /// </summary>
        private static bool FlowIdentifier(ReadOnlySpan<char> name) {
            if (name.IsEmpty || name.Length > 512)
                return false;
            foreach (char value in name) {
                if (!char.IsLetterOrDigit(value) && value is not ('!' or '#' or '$' or '%' or '&' or '\'' or '*' or '+' or '.' or '`' or '?' or '\\' or '_' or '/' or '-' or ':'))
                    return false;
            }

            return true;
        }

        /// <summary><c>classDef name value</c> from spans a token parser read: false when the value is not CSS it can read.</summary>
        internal bool Define(ReadOnlySpan<char> name, ReadOnlySpan<char> value) {
            LimitExceeded = false;
            if (!DiagramIdentifier(name) || !Css(value, out SceneStyle style, lenient, readFillOpacity, decorationResets))
                return false;
            string key = name.ToString();
            if (_definitions.Count >= _maxEntries && !_definitions.ContainsKey(key))
                return Limit("class definitions");
            _definitions[key] = _definitions.GetValueOrDefault(key).Merge(style);
            return true;
        }

        /// <summary><c>names:::classes</c>: each class of the comma list goes to each name of the other.</summary>
        internal bool Assign(ReadOnlySpan<char> names, ReadOnlySpan<char> classes) {
            LimitExceeded = false;
            foreach (Range range in names.Split(',')) {
                ReadOnlySpan<char> name = names[range].Trim();
                bool quoted = name.Length >= 2 && name[0] == '"' && name[^1] == '"';
                if (quoted)
                    name = name[1..^1];
                if (quoted ? name.IsEmpty || !ValidDiagramLabel(name) : !DiagramIdentifier(name))
                    return false;
                string key = name.ToString();
                if (!AddClasses(Target?.Invoke(key) ?? key, classes))
                    return false;
            }
            return true;
        }

        /// <summary>Gives the node <paramref name="key"/> each class of the comma list <paramref name="value"/>.</summary>
        internal bool AddClasses(string key, ReadOnlySpan<char> value) {
            LimitExceeded = false;
            if (!_classes.TryGetValue(key, out List<string>? assigned)) {
                if (_targets++ >= _maxEntries)
                    return Limit("boxes with classes");
                _classes[key] = assigned = [];
            }

            foreach (Range item in value.Split(',')) {
                ReadOnlySpan<char> className = value[item].Trim();
                if (!DiagramIdentifier(className)) {
                    // Mermaid keeps any class name; one no classDef can define styles nothing.
                    if (lenient && !className.IsEmpty)
                        continue;
                    return false;
                }
                if (!Assigned(assigned.Count))
                    return false;
                assigned.Add(className.ToString());
            }
            return true;
        }

        /// <summary>
        /// <c>key:::name</c> where the statement stands: a node's classes are one list in the order they were written, whichever form gave
        /// them, so the later one wins. A name no <c>classDef</c> can define styles nothing. False past the limit of classes on one node.
        /// </summary>
        internal bool AddClass(string key, ReadOnlySpan<char> name) {
            LimitExceeded = false;
            if (!DiagramIdentifier(name))
                return true;
            ref List<string>? assigned = ref CollectionsMarshal.GetValueRefOrAddDefault(_classes, key, out _);
            assigned ??= [];
            if (!Assigned(assigned.Count))
                return false;
            assigned.Add(name.ToString());
            return true;
        }

        /// <summary>
        /// The first blank outside double quotes; with <paramref name="list"/>, the first run of blanks with no comma
        /// on either side, so `class a, b c` and `class a c1, c2` both split after their id list, else the last run
        /// (`class a, c`). -1 when there is none.
        /// </summary>
        internal static int Separator(ReadOnlySpan<char> line, bool list) {
            bool quoted = false;
            int last = -1;
            for (int i = 0; i < line.Length; i++) {
                char c = line[i];
                if (c == '"') {
                    quoted = !quoted;
                    continue;
                }
                if (quoted || c is not (' ' or '\t'))
                    continue;
                if (!list)
                    return i;
                int end = i + 1;
                while (end < line.Length && line[end] is ' ' or '\t')
                    end++;
                if (i > 0 && line[i - 1] != ',' && end < line.Length && line[end] != ',')
                    return i;
                last = i;
                i = end - 1;
            }
            return last;
        }

        /// <summary>Whether no statement has given a style or a class.</summary>
        internal bool IsEmpty => _definitions.Count == 0 && _classes.Count == 0 && _direct.Count == 0;

        /// <summary>What every node starts from: the class <c>default</c>, and in a flowchart one named <c>node</c> over it (diagram-flowchart render/prepare.ts NODE_CLASSES).</summary>
        private SceneStyle Common() {
            SceneStyle style = _definitions.GetValueOrDefault("default");
            return flowIds ? style.Merge(_definitions.GetValueOrDefault("node")) : style;
        }

        /// <summary>Gives each node its styles. <c>classDef default</c> reaches the groups too only with <paramref name="groups"/>.</summary>
        internal void Apply(List<Node> nodes, bool includeDefault = true, bool groups = true) {
            foreach (Node node in nodes) {
                string key = node.StyleKey ?? node.Id;
                SceneStyle style = includeDefault && (groups || node.Shape != ShapeKind.Cluster) ? Common() : default;
                if (node.Classes is { } inline) {
                    foreach (string name in inline)
                        style = style.Merge(_definitions.GetValueOrDefault(name));
                }

                if (_classes.TryGetValue(key, out List<string>? classes)) {
                    foreach (string name in classes)
                        style = style.Merge(_definitions.GetValueOrDefault(name));
                }

                node.Style = node.Style.Merge(style).Merge(_direct.GetValueOrDefault(key));
            }
        }

        /// <summary>Resolves classes and direct style. Disable assignments when the supplied classes already include them in declaration order.</summary>
        internal SceneStyle Resolve(string id, List<string>? inline = null, bool includeAssignments = true, bool includeDefault = true, bool includeDirect = true) {
            if (IsEmpty)
                return default;
            SceneStyle style = includeDefault ? Common() : default;
            if (inline is not null) {
                foreach (string name in inline)
                    style = style.Merge(_definitions.GetValueOrDefault(name));
            }
            if (includeAssignments && _classes.TryGetValue(id, out List<string>? classes)) {
                foreach (string name in classes)
                    style = style.Merge(_definitions.GetValueOrDefault(name));
            }
            return includeDirect ? style.Merge(_direct.GetValueOrDefault(id)) : style;
        }

        /// <summary>Reads declarations; properties and values there is no way to draw are skipped when <paramref name="lenient"/>, else they make it false, as does one that has no colon or an unbalanced parenthesis.</summary>
        internal static bool Css(ReadOnlySpan<char> text, out SceneStyle style, bool lenient = true, bool readFillOpacity = false, bool decorationResets = false,
            bool escapedCommas = false) {
            style = default;
            bool skipped = false;
            decorationResets |= lenient;
            if (text.IsEmpty)
                return false;
            Buffer32<char> buffer = default;
            Span<char> names = buffer;
            while (!text.IsEmpty) {
                int depth = 0;
                int end = 0;
                for (; end < text.Length; end++) {
                    if (text[end] == '(')
                        depth++;
                    if (text[end] == ')')
                        depth--;
                    if (text[end] == ',' && depth == 0 && (end == 0 || text[end - 1] != '\\'))
                        break;
                }

                if (depth != 0)
                    return false;
                ReadOnlySpan<char> declaration = text[..end].Trim();
                int colon = declaration.IndexOf(':');
                if (colon < 1) {
                    // A browser ignores a declaration it cannot read, and so does Mermaid's output.
                    if (!lenient)
                        return false;
                    text = end < text.Length ? text[(end + 1)..].TrimStart() : [];
                    continue;
                }
                scoped ReadOnlySpan<char> key = declaration[..colon].Trim();
                if (lenient && key.Length <= 32 && key.ContainsAny(s_capitals)) {
                    key.ToLowerInvariant(names);
                    key = names[..key.Length];
                }
                // The names of a family list are apart by commas, as the declarations are (core/src/svg/declarations.ts joinStyle).
                while (lenient && key is "font-family" && end < text.Length) {
                    int next = text[(end + 1)..].IndexOf(',');
                    next = next < 0 ? text.Length : end + 1 + next;
                    if (text[(end + 1)..next].Contains(':') || text[(end + 1)..next].IsWhiteSpace())
                        break;
                    declaration = text[..(end = next)].Trim();
                }
                ReadOnlySpan<char> value = declaration[(colon + 1)..].Trim();
                if (lenient && value.EndsWith("!important", StringComparison.OrdinalIgnoreCase))
                    value = value[..^10].TrimEnd();
                if (key is "fill" or "stroke" or "color") {
                    // Words that paint nothing would be lost: they keep the ink they had.
                    if (!Color(value, out TextColor color) || key is "color" && color.Alpha == 0) {
                        skipped = true;
                    }
                    else {
                        style = key switch {
                        "fill" => style with {
                            Fill = color
                        },
                        "stroke" => style with {
                            Stroke = color
                        },
                        _ => style with {
                            Color = color
                        }
                    };
                    }
                }
                else if (lenient && key is "font-weight" && FontWeight(value) is { } weight) {
                    // Text is measured and drawn bold from 600, and written as 700 (shared/src/svg/graph.ts emphasisBits).
                    LabelDecoration kept = (style.Decoration ?? LabelDecoration.None) & ~LabelDecoration.Bold;
                    style = style with {
                        Decoration = weight >= 600 ? kept | LabelDecoration.Bold : kept,
                        DecorationReset = weight >= 600 ? style.DecorationReset & ~LabelDecoration.Bold : style.DecorationReset | LabelDecoration.Bold,
                        More = weight is < 600 and not 400 ? (style.More ?? new()) with { Weight = weight } : style.More is { Weight: not null } named ? named with { Weight = null } : style.More,
                    };
                }
                else if (key is "font-weight" && value is "bold" or "700") {
                    style = style with {
                        Decoration = (style.Decoration ?? LabelDecoration.None) | LabelDecoration.Bold,
                        DecorationReset = style.DecorationReset & ~LabelDecoration.Bold,
                    };
                }
                else if (decorationResets && key is "font-weight" && value is "normal" or "400" or "initial") {
                    style = style with {
                        Decoration = (style.Decoration ?? LabelDecoration.None) & ~LabelDecoration.Bold,
                        DecorationReset = style.DecorationReset | LabelDecoration.Bold,
                    };
                }
                else if (key is "font-style" && (value is "italic" || lenient && value is "oblique")) {
                    style = style with {
                        Decoration = (style.Decoration ?? LabelDecoration.None) | LabelDecoration.Italic,
                        DecorationReset = style.DecorationReset & ~LabelDecoration.Italic,
                    };
                }
                else if (decorationResets && key is "font-style" && value is "normal" or "initial") {
                    style = style with {
                        Decoration = (style.Decoration ?? LabelDecoration.None) & ~LabelDecoration.Italic,
                        DecorationReset = style.DecorationReset | LabelDecoration.Italic,
                    };
                }
                else if (lenient && key is "text-decoration" && StyleValues.Dropped(key, value) is null) {
                    const LabelDecoration lines = LabelDecoration.Underline | LabelDecoration.Strikethrough | LabelDecoration.Overline;
                    LabelDecoration selected = StyleValues.Lines(value);
                    style = style with {
                        Decoration = ((style.Decoration ?? LabelDecoration.None) & ~lines) | selected,
                        DecorationReset = (style.DecorationReset | lines) & ~selected,
                    };
                }
                else if (key is "text-decoration" && value is "underline" or "line-through") {
                    const LabelDecoration lines = LabelDecoration.Underline | LabelDecoration.Strikethrough;
                    LabelDecoration selected = value is "underline" ? LabelDecoration.Underline : LabelDecoration.Strikethrough;
                    style = style with {
                        Decoration = ((style.Decoration ?? LabelDecoration.None) & ~(decorationResets ? lines : LabelDecoration.None)) | selected,
                        DecorationReset = (style.DecorationReset | (decorationResets ? lines : LabelDecoration.None)) & ~selected,
                    };
                }
                else if (decorationResets && key is "text-decoration" && value is "underline line-through" or "line-through underline") {
                    const LabelDecoration lines = LabelDecoration.Underline | LabelDecoration.Strikethrough;
                    style = style with {
                        Decoration = (style.Decoration ?? LabelDecoration.None) | lines,
                        DecorationReset = style.DecorationReset & ~lines,
                    };
                }
                else if (decorationResets && key is "text-decoration" && value is "none" or "initial" or "unset") {
                    const LabelDecoration lines = LabelDecoration.Underline | LabelDecoration.Strikethrough;
                    style = style with {
                        Decoration = (style.Decoration ?? LabelDecoration.None) & ~lines,
                        DecorationReset = style.DecorationReset | lines,
                    };
                }
                else if (key is "fill-opacity" && (readFillOpacity || lenient)) {
                    if (TryFillOpacity(value, out byte opacity))
                        style = style with { FillOpacity = opacity };
                    else
                        skipped = true;
                }
                else if (key is "opacity" && lenient && StyleValues.Dropped(key, value) is null && TryFillOpacity(value, out byte whole)) {
                    style = style with { Opacity = whole };
                }
                else if (lenient && key is "stroke-opacity" && StyleValues.Dropped(key, value) is null && TryFillOpacity(value, out byte line)) {
                    style = style with { More = (style.More ?? new()) with { StrokeOpacity = line } };
                }
                else if (lenient && key is "rx" or "ry" && StyleValues.Dropped(key, value) is null) {
                    if (Radius(value) is { } radius)
                        style = style with { More = key is "rx" ? (style.More ?? new()) with { RadiusX = radius } : (style.More ?? new()) with { RadiusY = radius } };
                }
                else if (lenient && key is "letter-spacing" && LetterSpacing(value) is { } spacing) {
                    style = style with { More = (style.More ?? new()) with { LetterSpacing = spacing } };
                }
                else if (lenient && key is "font-family" && StyleValues.Dropped(key, value) is null) {
                    style = style with { More = Family(style.More, value) };
                }
                else if (key is "stroke-width") {
                    // A share of the picture is no width of a line, and one below nothing is not drawn as one either.
                    if (lenient) {
                        if (DashLength(value, out float measured) && measured is >= 0 and <= MaxStrokeWidth && !StrokePattern.IsRelative(measured, out _, out _))
                            style = style.WithWidth(measured);
                    }
                    else {
                        if (value.EndsWith("px"))
                            value = value[..^2].TrimEnd();
                        if (float.TryParse(value, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out float width) && width <= MaxStrokeWidth)
                            style = style.WithWidth(width);
                        else
                            skipped = true;
                    }
                }
                else if (key is "stroke-dasharray" && lenient && Dash(value, out StrokePattern pattern, escapedCommas)) {
                    style = style with { StrokeDash = style.DashOffset is { } offset ? pattern.WithOffset(offset) : pattern };
                }
                else if (key is "stroke-dashoffset" && lenient && DashLength(value, out float offset)) {
                    style = style with { More = (style.More ?? new()) with { DashOffset = offset }, StrokeDash = style.StrokeDash?.WithOffset(offset) };
                }
                else if (key is "stroke-linecap" && lenient && LineCap(value) is { } cap) {
                    style = style with { LineCap = cap };
                }
                else if (lenient && key is "stroke-linejoin" && LineJoin(value) is { } join) {
                    style = style with { More = (style.More ?? new()) with { Join = join } };
                }
                else if (key is "font-size" && lenient && StyleValues.TryFontSize(value, out float size)) {
                    style = style with { FontSize = size };
                }
                else {
                    skipped = true;
                }

                if (skipped && !lenient)
                    return false;
                text = end < text.Length ? text[(end + 1)..].TrimStart() : [];
            }

            return true;
        }

        /// <summary>A <c>font-weight</c> as a number, or null for a value that is none; <c>bolder</c> and <c>lighter</c> are of regular text.</summary>
        private static ushort? FontWeight(ReadOnlySpan<char> value) => value switch {
            _ when StyleValues.Dropped("font-weight", value) is not null => null,
            [var hundreds, '0', '0'] => (ushort)((hundreds - '0') * 100),
            _ when value.StartsWith("bold", StringComparison.OrdinalIgnoreCase) => 700,
            _ when value.StartsWith("light", StringComparison.OrdinalIgnoreCase) => 100,
            _ => 400,
        };

        /// <summary>
        /// An <c>rx</c> or <c>ry</c> as <see cref="StyleExtras.RadiusX"/> holds it; null for one below nothing or of the window's size. A share
        /// is of the box itself; 13.0.0 leaves it to the browser, which takes it of the whole picture.
        /// </summary>
        private static float? Radius(ReadOnlySpan<char> value) => !DashLength(value, out float length) ? null
            : !StrokePattern.IsRelative(length, out DashUnit unit, out float number) ? length >= 0 ? length : null
            : unit == DashUnit.Percent && number > 0 ? -MathF.Min(number, 100) / 100 : null;

        /// <summary>A <c>letter-spacing</c> as <see cref="StyleExtras.LetterSpacing"/> holds it; a browser takes no share of the window or the picture.</summary>
        private static Vector2? LetterSpacing(ReadOnlySpan<char> value) {
            if (value.Equals("normal", StringComparison.OrdinalIgnoreCase))
                return Vector2.Zero;
            if (!DashLength(value, out float length))
                return null;
            // A share is of the font size (CSS Text 4).
            if (StrokePattern.IsRelative(length, out DashUnit unit, out float number))
                return unit == DashUnit.Percent ? new(0, number / 100) : null;
            bool half = value.EndsWith("ex", StringComparison.OrdinalIgnoreCase) || value.EndsWith("ch", StringComparison.OrdinalIgnoreCase);
            // `em` is of the label's own font, not the root's, which `rem` is.
            return half || value.EndsWith("em", StringComparison.OrdinalIgnoreCase) && !value.EndsWith("rem", StringComparison.OrdinalIgnoreCase) ? new(0, length / EmPixels) : new(length, 0);
        }

        /// <summary>
        /// A checked <c>font-family</c>, read here once so that no label works on it: a built-in face, or the list as written before the stack
        /// that measures it (<see cref="ConfigurationFontFamily.Authored"/>).
        /// </summary>
        private static StyleExtras? Family(StyleExtras? more, ReadOnlySpan<char> value) {
            string family = value.Contains('\\') ? value.ToString().Replace("\\", string.Empty) : value.ToString();
            if (!ConfigurationFontFamily.TryResolve(family, new LabelFont(), null, out LabelFont font))
                return more;
            bool known = font.AuthoredFamily is null || ConfigurationFontFamily.TryBuiltin(family, out _);
            // The stack that stands in for a monospace family starts with the reader's own, so the author's name comes before it.
            string? authored = font.AuthoredFamily ?? (font.Kind == LabelFontKind.Monospace ? ConfigurationFontFamily.Authored(family, font).AuthoredFamily : null);
            return (more ?? new()) with { Family = authored, FontKind = known ? font.Kind : null };
        }

        /// <summary>A <c>stroke-linecap</c>, or null for a value that is none.</summary>
        internal static StrokeCap? LineCap(ReadOnlySpan<char> value) => value.Trim() is var word && word.Equals("butt", StringComparison.OrdinalIgnoreCase) ? StrokeCap.Butt
            : word.Equals("round", StringComparison.OrdinalIgnoreCase) ? StrokeCap.Round : word.Equals("square", StringComparison.OrdinalIgnoreCase) ? StrokeCap.Square : null;

        /// <summary>A <c>stroke-linejoin</c>, or null for a value that is none.</summary>
        private static StrokeJoin? LineJoin(ReadOnlySpan<char> value) => value.Equals("miter", StringComparison.OrdinalIgnoreCase) ? StrokeJoin.Miter
            : value.Equals("round", StringComparison.OrdinalIgnoreCase) ? StrokeJoin.Round : value.Equals("bevel", StringComparison.OrdinalIgnoreCase) ? StrokeJoin.Bevel : null;

        internal static bool TryFillOpacity(ReadOnlySpan<char> value, out byte alpha) {
            alpha = 0;
            bool percent = value.EndsWith('%');
            ReadOnlySpan<char> number = percent ? value[..^1] : value;
            if (!double.TryParse(number, NumberStyles.Float, CultureInfo.InvariantCulture, out double opacity) || !double.IsFinite(opacity))
                return false;
            alpha = (byte)Math.Round(Math.Clamp(percent ? opacity / 100 : opacity, 0, 1) * 255, MidpointRounding.AwayFromZero);
            return true;
        }

        /// <summary>
        /// A <c>stroke-dasharray</c> as Mermaid 13 keeps it and a browser draws it (core/src/svg/declarations.ts <c>dash</c>):
        /// <c>none</c>, or one to 32 lengths (style.ts <c>RE_LENGTH</c>) apart by spaces or commas, and by escaped commas
        /// (<c>\,</c>) where <paramref name="escapedCommas"/> (elsewhere a backslash is no length's). A browser repeats an odd number of them, and draws a solid line where they add up to nothing or
        /// one is negative, which is not a dash array (13.0.0 writes it, and the line has none). False for a value it drops.
        /// </summary>
        internal static bool Dash(ReadOnlySpan<char> value, out StrokePattern pattern, bool escapedCommas = false) {
            pattern = new(0, 0);
            if (value.Equals("none", StringComparison.OrdinalIgnoreCase))
                return true;
            Buffer32<float> buffer = default;
            Span<float> lengths = buffer;
            int count = 0, at = 0;
            bool negative = false;
            while (at < value.Length) {
                int start = at;
                while (at < value.Length && !char.IsWhiteSpace(value[at]) && value[at] is not (',' or '\\'))
                    at++;
                if (at > start) {
                    if (count == lengths.Length || !DashLength(value[start..at], out float length))
                        return false;
                    negative |= StrokePattern.IsRelative(length, out _, out float number) ? number < 0 : length < 0;
                    lengths[count++] = length;
                }
                if (at < value.Length && value[at] == '\\') {
                    if (!escapedCommas || at + 1 >= value.Length || value[at + 1] != ',')
                        return false;
                    at++;
                }
                if (at < value.Length)
                    at++;
            }
            if (count == 0)
                return false;
            if (!negative)
                pattern = new(lengths[..count]);
            return true;
        }

        /// <summary>
        /// One length of a dash array or offset in pixels: a number, or one in absolute units or the font's (13.0.0's
        /// 14 px <c>em</c>, half that for <c>ex</c> and <c>ch</c>, and the page's 16 px <c>rem</c>). One in <c>%</c>, <c>vw</c> or
        /// <c>vh</c> is <see cref="StrokePattern.Relative"/> until the drawing has its size. False for one Mermaid 13 drops.
        /// </summary>
        internal static bool DashLength(ReadOnlySpan<char> value, out float length) {
            length = 0;
            if (StyleValues.Dropped("stroke-dashoffset", value) is not null)
                return false;
            int unit = value.Length;
            while (unit > 0 && char.IsAsciiLetter(value[unit - 1]) || unit > 0 && value[unit - 1] == '%')
                unit--;
            ReadOnlySpan<char> name = value[unit..];
            float scale = name.IsEmpty || name.Equals("px", StringComparison.OrdinalIgnoreCase) ? 1
                : name.Equals("pt", StringComparison.OrdinalIgnoreCase) ? 4f / 3
                : name.Equals("pc", StringComparison.OrdinalIgnoreCase) ? 16
                : name.Equals("in", StringComparison.OrdinalIgnoreCase) ? 96
                : name.Equals("cm", StringComparison.OrdinalIgnoreCase) ? 96 / 2.54f
                : name.Equals("mm", StringComparison.OrdinalIgnoreCase) ? 96 / 25.4f
                : name.Equals("em", StringComparison.OrdinalIgnoreCase) ? EmPixels
                : name.Equals("ex", StringComparison.OrdinalIgnoreCase) || name.Equals("ch", StringComparison.OrdinalIgnoreCase) ? EmPixels / 2
                : name.Equals("rem", StringComparison.OrdinalIgnoreCase) ? 16
                : 0;
            DashUnit relative = name is "%" ? DashUnit.Percent : name.Equals("vw", StringComparison.OrdinalIgnoreCase) ? DashUnit.Width
                : name.Equals("vh", StringComparison.OrdinalIgnoreCase) ? DashUnit.Height : default;
            if (scale == 0 && relative == default || !float.TryParse(value[..unit], NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out float number))
                return false;
            length = MathF.Max(number * scale, StrokePattern.MinOffset);
            if (relative != default)
                length = number == 0 ? 0 : StrokePattern.Relative(relative, number);
            return float.IsFinite(length);
        }

        /// <summary>The font size a dash length in <c>em</c> is of: 13.0.0's own, 14 px, as a browser computes it on a shape.</summary>
        private const float EmPixels = 14;

        /// <summary><c>default</c>, <c>none</c>, which paints nothing, <c>currentColor</c>, which is black in an SVG that stands alone, or a color as <see cref="CssColor.TryRead"/> reads it.</summary>
        internal static bool Color(ReadOnlySpan<char> value, out TextColor color) {
            color = default;
            if (value.Equals("default", StringComparison.OrdinalIgnoreCase))
                return true;
            if (value.Equals("none", StringComparison.OrdinalIgnoreCase))
                color = TextColor.FromInk(new(0, 0));
            else if (value.Equals("currentColor", StringComparison.OrdinalIgnoreCase))
                color = TextColor.Black;
            else if (value.Length <= 200 && (CssColor.TryRead(value, out RgbaColor ink) || Unescaped(value, out ink)))
                color = TextColor.FromInk(ink);
            else
                return false;
            return true;

            // `rgb(1\,2\,3)`, whose commas are escaped so that they end no declaration.
            static bool Unescaped(ReadOnlySpan<char> value, out RgbaColor ink) {
                ink = default;
                if (!value.Contains('\\'))
                    return false;
                Buffer256<char> buffer = default;
                Span<char> plain = buffer;
                int length = 0;
                for (int i = 0; i < value.Length; i++) {
                    if (value[i] != '\\' || i + 1 == value.Length || value[i + 1] != ',')
                        plain[length++] = value[i];
                }
                return CssColor.TryRead(plain[..length], out ink);
            }
        }
    }
}
