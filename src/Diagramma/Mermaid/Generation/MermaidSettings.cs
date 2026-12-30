using System.Buffers;
using System.Globalization;
using Diagramma.Text;

namespace Diagramma.Mermaid;

/// <summary>Mermaid 13's themes, as the <c>theme</c> setting names them.</summary>
public enum MermaidTheme : byte {
    /// <summary>Mermaid 13's default look: <c>default</c>.</summary>
    Default,
    /// <summary>Greys, for print, on classic geometry: <c>neutral</c>.</summary>
    Neutral,
    /// <summary>Mermaid 13's dark look, on a navy page: <c>dark</c>.</summary>
    Dark,
    /// <summary>Greens, on classic geometry: <c>forest</c>.</summary>
    Forest,
    /// <summary>The theme to change with <see cref="MermaidSettings.ThemeVariables"/>: <c>base</c>.</summary>
    Base,
    /// <summary>What Mermaid 12 called <c>default</c>: <c>classic</c>.</summary>
    Classic,
    /// <summary>What Mermaid 12 called <c>dark</c>: <c>classic-dark</c>.</summary>
    ClassicDark,
    /// <summary>
    /// <see cref="Default"/> on a light page and <see cref="Dark"/> on a dark one: <c>auto</c>. mermaid.js follows the page's
    /// <c>prefers-color-scheme</c>; Diagramma follows whether the theme an output is drawn on is dark.
    /// </summary>
    Auto,
    /// <summary>Monochrome, with redux geometry: <c>redux</c>.</summary>
    Redux,
    /// <summary>Rounded geometry with a categorical palette, which <see cref="Default"/> is built on: <c>redux-color</c>.</summary>
    ReduxColor,
    /// <summary><see cref="Redux"/> on a dark page: <c>redux-dark</c>.</summary>
    ReduxDark,
    /// <summary><see cref="ReduxColor"/> on a dark page: <c>redux-dark-color</c>.</summary>
    ReduxDarkColor,
    /// <summary>A flat modern palette: <c>neo</c>.</summary>
    Neo,
    /// <summary><see cref="Neo"/> on a dark page: <c>neo-dark</c>.</summary>
    NeoDark,
}

/// <summary>How the lines between elements of a flowchart or a state diagram bend, as the <c>curve</c> setting names it.</summary>
public enum MermaidCurve : byte {
    /// <summary>Smooth bends: <c>basis</c>.</summary>
    Basis,
    /// <summary>Straight lines: <c>linear</c>.</summary>
    Linear,
    /// <summary>Right angles: <c>step</c>.</summary>
    Step,
    /// <summary>Right angles with rounded corners: <c>rounded</c>, Mermaid 13's flowchart default.</summary>
    Rounded,
}

/// <summary>
/// Mermaid settings for a diagram, written as the <c>config</c> of its front matter, so that the source looks the same in
/// mermaid.js. Every one is optional; a diagram without settings has no <c>config</c>. mermaid.js honours them all; each
/// property says where Diagramma draws it. Values are written as YAML strings, so no value can add a setting or end the front matter.
/// </summary>
/// <remarks>
/// A theme in the settings wins over the Mermaid look that <see cref="MermaidBuilder.ToSvg"/> and the other outputs use by
/// default; a theme given to an output wins over both.
/// </remarks>
/// <example><code>
/// var settings = new MermaidSettings {
///     Theme = MermaidTheme.Base,
///     ThemeVariables = new Dictionary&lt;string, string&gt; { ["primaryColor"] = "#ffe0b2" },
/// };
/// var flow = MermaidDiagram.Flowchart(settings: settings).Node("Cart");
/// Console.WriteLine(flow.ToMermaid());
/// </code></example>
public sealed record MermaidSettings {
    /// <summary>The theme: <c>theme</c>. Mermaid's default when null. Diagramma draws it in every type.</summary>
    public MermaidTheme? Theme { get; init; }

    /// <summary>
    /// The fonts, as a CSS font list such as <c>"Segoe UI", sans-serif</c>: <c>fontFamily</c>. Diagramma draws it in sequence and
    /// class diagrams, for <c>monospace</c> and <c>sans-serif</c>, or any family a font resolver of the layout knows. mermaid.js
    /// ignores a value with <c>&lt;</c> or <c>&gt;</c>.
    /// </summary>
    public string? FontFamily { get; init; }

    /// <summary>The size of text in pixels: <c>themeVariables.fontSize</c>. Diagramma draws it in sequence and class diagrams; a Gantt chart, as Mermaid 13's, sizes its text by <c>gantt.fontSize</c>.</summary>
    public float? FontSize { get; init; }

    /// <summary>
    /// How lines bend in a flowchart (<c>flowchart.curve</c>, <c>swimlane.curve</c>) or a state diagram (<c>state.curve</c>). Other types do not have it, and
    /// it is not written for them. Diagramma draws it in both.
    /// </summary>
    public MermaidCurve? Curve { get; init; }

    /// <summary>
    /// Mermaid's theme variables, such as <c>primaryColor</c>, <c>primaryTextColor</c>, <c>primaryBorderColor</c>, <c>lineColor</c>,
    /// <c>secondaryColor</c>, <c>tertiaryColor</c> and <c>background</c>: <c>themeVariables</c>. Mermaid changes most of them only in
    /// the <see cref="MermaidTheme.Base"/> theme, and takes colours as <c>#rrggbb</c>; it drops a value with other characters than
    /// letters, digits, blanks and <c>#%(),.;"</c>. Diagramma draws the colours in every type. A name is letters, digits and <c>_</c>.
    /// <see cref="FontFamily"/> and <see cref="FontSize"/> win over the same names here.
    /// </summary>
    public IReadOnlyDictionary<string, string>? ThemeVariables { get; init; }
}

/// <summary>Writes the front matter: the title and the settings.</summary>
internal static class SourceSettings {
    // What a plain YAML scalar in double quotes may hold as written.
    private static readonly SearchValues<char> s_plain = SearchValues.Create(
        " !#$%&'()*+,-./0123456789:;<=>?@ABCDEFGHIJKLMNOPQRSTUVWXYZ[]^_`abcdefghijklmnopqrstuvwxyz{|}~");
    private static readonly SearchValues<char> s_name = SearchValues.Create("0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz_");

    /// <summary>Writes the front matter, or nothing when there is neither a title nor a setting this diagram type has.</summary>
    internal static void Write(TextBufferWriter output, string keyword, string? title, MermaidSettings? settings) {
        string? section = keyword.StartsWith("flowchart", StringComparison.Ordinal) ? "flowchart"
            : keyword.StartsWith("swimlane", StringComparison.Ordinal) ? "swimlane"
            : keyword.StartsWith("stateDiagram", StringComparison.Ordinal) ? "state" : null;
        bool curve = settings?.Curve is not null && section is not null;
        bool variables = settings is not null && (settings.FontSize is not null || settings.ThemeVariables is { Count: > 0 });
        bool config = settings is not null && (settings.Theme is not null || settings.FontFamily is not null || curve || variables);
        if (title is null && !config)
            return;
        output.Write("---\n");
        if (title is not null)
            SourceWriter.FrontMatterTitle(output, title);
        if (config)
            Config(output, settings!, section, curve, variables);
        output.Write("---\n");
    }

    /// <summary>What Mermaid calls the theme.</summary>
    internal static string NameOf(MermaidTheme theme) => theme switch {
        MermaidTheme.Default => "default",
        MermaidTheme.Neutral => "neutral",
        MermaidTheme.Dark => "dark",
        MermaidTheme.Forest => "forest",
        MermaidTheme.Base => "base",
        MermaidTheme.Classic => "classic",
        MermaidTheme.ClassicDark => "classic-dark",
        MermaidTheme.Auto => "auto",
        MermaidTheme.Redux => "redux",
        MermaidTheme.ReduxColor => "redux-color",
        MermaidTheme.ReduxDark => "redux-dark",
        MermaidTheme.ReduxDarkColor => "redux-dark-color",
        MermaidTheme.Neo => "neo",
        MermaidTheme.NeoDark => "neo-dark",
        _ => throw new InvalidOperationException($"The theme {theme} is not one of Mermaid's."),
    };

    private static void Config(TextBufferWriter output, MermaidSettings settings, string? section, bool curve, bool variables) {
        output.Write("config:\n");
        if (settings.Theme is { } theme) {
            output.Write("  theme: ");
            output.Write(NameOf(theme));
            output.Write('\n');
        }
        if (settings.FontFamily is { } family) {
            output.Write("  fontFamily: ");
            Quoted(output, family);
            output.Write('\n');
        }
        if (variables) {
            output.Write("  themeVariables:\n");
            if (settings.ThemeVariables is Dictionary<string, string> dictionary) { // its enumerator is not boxed
                foreach (var (name, value) in dictionary)
                    Variable(output, settings, name, value);
            }
            else if (settings.ThemeVariables is { } map) {
                foreach (var (name, value) in map)
                    Variable(output, settings, name, value);
            }
            if (settings.FontSize is { } size) {
                if (!float.IsFinite(size) || size <= 0)
                    throw new InvalidOperationException($"The font size {size} is not a size.");
                output.Write("    fontSize: \"");
                Span<char> number = stackalloc char[32];
                _ = size.TryFormat(number, out int written, "0.######", CultureInfo.InvariantCulture);
                output.Write(number[..written]);
                output.Write("px\"\n");
            }
        }
        if (curve) {
            output.Write("  ");
            output.Write(section);
            output.Write(":\n    curve: ");
            output.Write(settings.Curve switch {
                MermaidCurve.Basis => "basis",
                MermaidCurve.Linear => "linear",
                MermaidCurve.Step => "step",
                MermaidCurve.Rounded => "rounded",
                var other => throw new InvalidOperationException($"The curve {other} is not one of Mermaid's."),
            });
            output.Write('\n');
        }
    }

    private static void Variable(TextBufferWriter output, MermaidSettings settings, string name, string value) {
        if (string.IsNullOrEmpty(name) || name.AsSpan().ContainsAnyExcept(s_name))
            throw new InvalidOperationException($"The theme variable '{ControlText.Visible(name)}' is not a name: use letters, digits and _.");
        if (value is null)
            throw new InvalidOperationException($"The theme variable '{ControlText.Visible(name)}' has no value.");
        if (name == "fontSize" && settings.FontSize is not null || name == "fontFamily" && settings.FontFamily is not null)
            return;
        output.Write("    ");
        output.Write(name);
        output.Write(": ");
        Quoted(output, value);
        output.Write('\n');
    }

    /// <summary>
    /// Writes a YAML string in double quotes on one line: what could end it or the line is escaped, and half a surrogate pair,
    /// which no YAML reader takes, becomes U+FFFD.
    /// </summary>
    private static void Quoted(TextBufferWriter output, string value) {
        output.Write('"');
        ReadOnlySpan<char> rest = value;
        Span<char> code = stackalloc char[6];
        "\\u".CopyTo(code);
        while (true) {
            int at = rest.IndexOfAnyExcept(s_plain);
            if (at < 0) {
                output.Write(rest);
                break;
            }
            output.Write(rest[..at]);
            char next = rest[at];
            if (char.IsHighSurrogate(next) && at + 1 < rest.Length && char.IsLowSurrogate(rest[at + 1])) {
                output.Write(rest.Slice(at, 2));
                rest = rest[(at + 2)..];
                continue;
            }
            if (next is '"' or '\\') {
                output.Write('\\');
                output.Write(next);
            }
            else if (char.IsSurrogate(next))
                output.Write('\uFFFD');
            else if (next is < ' ' or (>= '\u007F' and <= '\u009F') or '\u2028' or '\u2029' or '\uFEFF' or '\uFFFE' or '\uFFFF') {
                _ = ((int)next).TryFormat(code[2..], out _, "X4", CultureInfo.InvariantCulture);
                output.Write(code);
            }
            else
                output.Write(next);
            rest = rest[(at + 1)..];
        }
        output.Write('"');
    }
}
