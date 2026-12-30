using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Text;
using Diagramma.Mermaid;
using Diagramma.Mermaid.Diagrams.Cartesian;
using Diagramma.Mermaid.Diagrams.Flowchart;
using Diagramma.Mermaid.Diagrams.Gantt;
using Diagramma.Mermaid.Diagrams.Pie;
using Diagramma.Mermaid.Syntax;

namespace Diagramma.Editor.CSharp;

/// <summary>
/// Writes a diagram as calls of the library's builder. What the builder has no call for goes through <c>Raw</c>, with the ids
/// the builder gives; what that cannot hold either is named in a comment.
/// </summary>
internal abstract partial class CSharpDiagram(SourceModel model, CSharpCode code) {
    private readonly StringBuilder _raw = new();
    private readonly Dictionary<string, string> _ids = new(StringComparer.Ordinal);
    private readonly HashSet<string> _names = new(StringComparer.Ordinal);
    private readonly Dictionary<int, List<string>> _comments = CommentsOf(model.Document.Source); // by the line they stand above
    private int _known;

    protected SourceModel Model { get; } = model;
    protected CSharpCode Code { get; } = code;

    /// <summary>The names the program adds, in that order: another order can give other ids.</summary>
    private List<string> Names { get; } = [];

    /// <summary>The call that makes the builder.</summary>
    protected abstract string Factory { get; }

    /// <summary>Writes the diagram's own calls.</summary>
    protected abstract void Write();

    /// <summary>Adds the elements to a builder whose source says how it names them, each with its label from <paramref name="label"/>.</summary>
    protected abstract string Declare(List<string> names, Func<int, string> label);

    /// <summary>What stands around an id where <see cref="Declare"/> wrote it.</summary>
    protected virtual (string Before, string After) IdBetween => ("", "[\"");

    public static string Write(MermaidDocument document, CSharpCode code) {
        var model = new SourceModel(document, forCode: true);
        CSharpDiagram? diagram = model.Type switch {
            "flowchart" or "swimlane" => new CSharpFlowchart(model, code),
            "sequence" => new CSharpSequence(model, code),
            "class" => new CSharpClasses(model, code),
            "state" => new CSharpStates(model, code),
            "er" => new CSharpEntities(model, code),
            "gantt" => new CSharpGantt(model, code),
            "pie" => new CSharpPie(model, code),
            "xychart" => new CSharpXyChart(model, code),
            "mindmap" => new CSharpMindmap(model, code),
            "timeline" => new CSharpTimeline(model, code),
            "journey" => new CSharpJourney(model, code),
            "kanban" => new CSharpKanban(model, code),
            "treeview" => new CSharpTreeView(model, code),
            "treemap" => new CSharpTreemap(model, code),
            "ishikawa" => new CSharpIshikawa(model, code),
            "eventmodeling" => new CSharpEventModel(model, code),
            "railroad" => new CSharpRailroad(model, code),
            "json" when model.Diagram.Text.StartsWith("json") => new CSharpJson(model, code),
            "zenuml" => new CSharpZenUml(model, code),
            "git" => new CSharpGit(model, code),
            "quadrant" => new CSharpQuadrant(model, code),
            "radar" => new CSharpRadar(model, code),
            "sankey" => new CSharpSankey(model, code),
            "packet" => new CSharpPacket(model, code),
            "venn" => new CSharpVenn(model, code),
            "cynefin" => new CSharpCynefin(model, code),
            "wardley" => new CSharpWardley(model, code),
            "block" => new CSharpBlocks(model, code),
            "architecture" => new CSharpArchitecture(model, code),
            "requirement" => new CSharpRequirements(model, code),
            "agentflow" => new CSharpAgentflow(model, code),
            "usecase" => new CSharpUseCases(model, code),
            "c4" when model.Diagram.Kind == SyntaxKind.C4Diagram => new CSharpC4(model, code),
            _ => null,
        };
        code.Using<MermaidBuilder>();
        if (diagram is null) {
            code.Note($"There is no builder for this type ({(model.Diagram.Kind == SyntaxKind.C4BetaDiagram ? "c4-beta" : model.Type)}), so the program draws the Mermaid source.");
            return code.FinishSource(document.Source);
        }
        diagram.WriteSettings();
        diagram.Write();
        diagram.SharedStyles();
        diagram.EndRaw();
        diagram.Comments(int.MaxValue);
        return code.Finish($"{CSharpNames.Mermaid}.{diagram.Factory}");
    }

    protected static string Text(string text) => CSharpText.Literal(text);

    protected static bool IsMarkdown(TextForm form) => (form & TextForm.Markdown) != 0;

    protected static string? Named(string argument, string? value) => string.IsNullOrEmpty(value) ? null : $"{argument}: {value}";

    /// <summary>A label as it is read. Tags, icons and formulas are not text, so they are none for a builder: see <see cref="IsMarkup"/>.</summary>
    protected static string Decode(ReadOnlySpan<char> label) => MermaidText.Decode(label);

    /// <summary>A text in quotes of the types whose strings have escapes: <c>\"</c> is a quote, and <c>\n</c> a line break.</summary>
    /// <param name="text">The text without its quotes.</param>
    /// <param name="readsTags">Whether the type reads <c>&lt;br&gt;</c>; if not, a line has no breaks at all.</param>
    protected static string Escaped(ReadOnlySpan<char> text, bool readsTags = true) {
        var plain = new StringBuilder(text.Length);
        for (int i = 0; i < text.Length; i++) {
            if (text[i] == '\\' && ++i < text.Length) {
                _ = text[i] switch {
                    'n' => plain.Append(readsTags ? "<br>" : " "),
                    'r' or 't' or 'v' or 'f' => plain.Append(' '),
                    'b' or '0' => plain,
                    '\\' => plain.Append("&#92;"),
                    '<' when !readsTags => plain.Append("&lt;"),
                    _ => plain.Append(text[i]),
                };
            }
            else if (i < text.Length)
                _ = !readsTags && text[i] == '<' ? plain.Append("&lt;") : plain.Append(!readsTags && text[i] is '\n' or '\r' ? ' ' : text[i]);
        }
        return Decode(plain.ToString());
    }

    /// <summary>A text for a builder that takes plain text only; what it loses is told.</summary>
    /// <param name="written">The text as it is written.</param>
    /// <param name="form">How it is quoted.</param>
    /// <param name="hasEscapes">Whether its quotes have escapes: see <see cref="Escaped"/>.</param>
    protected string Plain(ReadOnlySpan<char> written, TextForm form = default, bool hasEscapes = false) {
        if (written.Length > 2 && written[0] == '`' && written[^1] == '`') {
            written = written[1..^1];
            form = TextForm.Markdown;
        }
        if (IsMarkdown(form) || IsMarkup(written))
            Code.Lost("The markdown, tags, icons and formulas in the texts: this builder writes them as text.");
        return hasEscapes ? Escaped(written) : Decode(written);
    }

    /// <summary>A label as an argument.</summary>
    /// <param name="label">The label as it is written.</param>
    /// <param name="form">How it is quoted.</param>
    /// <param name="readsMarkdown">Whether the type reads markdown in every label, not only in a markdown string.</param>
    protected static string Label(ReadOnlySpan<char> label, TextForm form, bool readsMarkdown = false) {
        string text = Text(Decode(label));
        return IsMarkdown(form) || (readsMarkdown && label.ContainsAny('*', '_', '`')) ? $"{CSharpNames.Markdown}({text})" : text;
    }

    /// <summary>A label of a type whose tree keeps the backticks of a markdown string in the text.</summary>
    protected static string QuotedLabel(ReadOnlySpan<char> label, TextForm form) =>
        form == TextForm.Quoted && label is ['`', .. var inner, '`'] ? Label(inner, form | TextForm.Markdown) : Label(label, form);

    /// <summary>Writes the author's comments that stand before a place in the source and were not written yet.</summary>
    protected void Comments(int before) {
        if (_comments.Count == 0)
            return;
        int last = before == int.MaxValue ? int.MaxValue : Model.Document.GetLineColumn(before).Line;
        var lines = new List<int>(_comments.Keys);
        lines.Sort();
        foreach (int line in lines) {
            if (line <= last)
                CommentsAbove(line);
        }
    }

    /// <summary>Writes the author's comments right above a statement.</summary>
    protected void Comments(SyntaxNode node) {
        if (_comments.Count > 0)
            CommentsAbove(node.Line);
    }

    protected bool HasComments(SyntaxNode node) => _comments.Count > 0 && _comments.ContainsKey(node.Line);

    private void CommentsAbove(int line) {
        if (_comments.Remove(line, out List<string>? comments))
            comments.ForEach(Code.Remark);
    }

    private static Dictionary<int, List<string>> CommentsOf(string source) {
        var above = new Dictionary<int, List<string>>();
        var waiting = new List<string>();
        int number = 0;
        foreach (ReadOnlySpan<char> written in source.AsSpan().EnumerateLines()) {
            number++;
            ReadOnlySpan<char> line = written.Trim();
            if (line.IsEmpty)
                continue;
            if (line.StartsWith("%%") && !line.StartsWith("%%{")) {
                if (line.TrimStart('%').Trim() is { IsEmpty: false } text)
                    waiting.Add(text.ToString());
            }
            else if (waiting.Count > 0) {
                above.Add(number, waiting);
                waiting = [];
            }
        }
        if (waiting.Count > 0)
            above.Add(number + 1, waiting);
        return above;
    }

    /// <summary>The lines with a statement of this kind.</summary>
    protected static HashSet<int> Lines(SourceModel model, SyntaxKind kind) {
        var lines = new HashSet<int>();
        foreach (SyntaxNode node in model.Nodes) {
            if (node.Kind == kind)
                lines.Add(node.Line);
        }
        return lines;
    }

    /// <summary>Whether a label holds what a builder would show as text: a tag other than a line break, an icon or a formula.</summary>
    protected static bool IsMarkup(ReadOnlySpan<char> label) {
        if (label.Contains("$$", StringComparison.Ordinal) || label.Contains(":fa", StringComparison.Ordinal))
            return true;
        for (int at; (at = label.IndexOf('<')) >= 0 && at + 1 < label.Length;) {
            label = label[(at + 1)..];
            if ((char.IsAsciiLetter(label[0]) || label[0] == '/') && !label.StartsWith("br", StringComparison.OrdinalIgnoreCase) && label.Contains('>'))
                return true;
        }
        return false;
    }

    /// <summary>Takes a setting that the type's builder has an argument for, or a part of it; true when nothing of it is left.</summary>
    protected virtual bool Take(ConfigValue setting) => false;

    /// <summary>The diagram's direction as an argument; empty for the one that is meant without it.</summary>
    protected string Direction() => Model.Direction switch {
        "LR" => Of(DiagramDirection.LeftToRight),
        "RL" => Of(DiagramDirection.RightToLeft),
        "BT" => Of(DiagramDirection.BottomToTop),
        _ => "",
    };

    /// <summary>A value of an enum, whose namespace the program then needs.</summary>
    protected string Of<T>(T value) where T : struct, Enum {
        Code.Using<T>();
        return $"{CSharpNames.Of<T>().Name}.{value}";
    }

    /// <summary>How an edge looks, with a style if it has one; empty for the usual arrow.</summary>
    protected string Arrow(FlowchartArrow arrow, string? style) {
        string? name = arrow == default ? "" : arrow == FlowchartArrow.Dotted ? nameof(FlowchartArrow.Dotted) : arrow == FlowchartArrow.Thick ? nameof(FlowchartArrow.Thick)
            : arrow == FlowchartArrow.Open ? nameof(FlowchartArrow.Open) : arrow == FlowchartArrow.TwoWay ? nameof(FlowchartArrow.TwoWay)
            : arrow == FlowchartArrow.Invisible ? nameof(FlowchartArrow.Invisible) : null;
        if (name is not null && style is null)
            return name.Length == 0 ? "" : $"{CSharpNames.Arrow}.{name}";
        var parts = new List<string>();
        if (arrow.Line != FlowchartEdgeStroke.Normal)
            parts.Add($"{CSharpNames.ArrowLine} = {Of(arrow.Line)}");
        if (arrow.Start != FlowchartArrowHead.None)
            parts.Add($"{CSharpNames.ArrowStart} = {Of(arrow.Start)}");
        if (arrow.End != FlowchartArrowHead.Arrow)
            parts.Add($"{CSharpNames.ArrowEnd} = {Of(arrow.End)}");
        if (arrow.Length != 1)
            parts.Add(string.Create(CultureInfo.InvariantCulture, $"{CSharpNames.ArrowLength} = {arrow.Length}"));
        if (style is not null)
            parts.Add($"{CSharpNames.ArrowStyle} = {style}");
        return $"new {CSharpNames.Arrow} {{ {string.Join(", ", parts)} }}";
    }

    /// <summary>The id the builder gives a name in the source it writes.</summary>
    protected string Id(string name) {
        if (_known != Names.Count) {
            _known = Names.Count;
            (string before, string after) = IdBetween;
            // The label says which name a line is for.
            string source = Declare(Names, i => string.Create(CultureInfo.InvariantCulture, $"?{i}?"));
            foreach (ReadOnlySpan<char> line in source.AsSpan().EnumerateLines()) {
                int mark = line.IndexOf('?');
                if (mark < 0 || !int.TryParse(line[(mark + 1)..line.LastIndexOf('?')], NumberStyles.None, CultureInfo.InvariantCulture, out int at))
                    continue;
                int start = line.IndexOf(before) + before.Length, end = after.Length == 0 ? line.Length : start + line[start..].IndexOf(after);
                _ids[Names[at]] = line[start..end].ToString();
            }
        }
        return _ids.GetValueOrDefault(name, name);
    }

    /// <summary>The builder's name of what a style, a class or a link names.</summary>
    protected virtual string NameAt(SourceSpan span) => span.Of(Model.Document.Source).ToString();

    protected bool IsKnown(string name) => _names.Contains(name);

    protected void AddName(string name) {
        if (_names.Add(name))
            Names.Add(name);
    }

    /// <summary>A line of Mermaid for the one <c>Raw</c> at the end.</summary>
    protected void Raw(ReadOnlySpan<char> line, string? note = null) {
        _raw.Append(line).Append('\n');
        if (note is not null)
            Code.Note(note);
    }

    /// <summary>Source with the builder's ids for the names in <paramref name="names"/>.</summary>
    protected string Rewrite(SourceSpan span, params ReadOnlySpan<SourceSpan> names) {
        string source = Model.Document.Source;
        var text = new StringBuilder();
        int at = span.Start;
        foreach (SourceSpan name in names) {
            if (name.IsEmpty || name.Start < at || name.End > span.End)
                continue;
            text.Append(source, at, name.Start - at).Append(Id(name.Of(source).ToString()));
            at = name.End;
        }
        return text.Append(source, at, span.End - at).ToString();
    }

    private void EndRaw() {
        if (_raw.Length > 0)
            Code.Call(CSharpNames.Raw, Code.Source(_raw.ToString()));
    }

    /// <summary>Writes the statements that several types share; false for any other.</summary>
    protected bool TryShared(SyntaxNode node) {
        const string Accessible = "The builders have no call for accTitle and accDescr: Raw has them.";
        switch (node.Kind) {
            case SyntaxKind.Directive:
                if (node.As<Directive>().Name is not ("init" or "initialize"))
                    RawStatement(node.Text.ToString(), null);
                return true;
            case SyntaxKind.AccessibleTitle or SyntaxKind.AccessibleDescription:
                RawStatement(node.Text.ToString(), Accessible);
                return true;
            case SyntaxKind.Title:
                return true; // written with the settings
            case SyntaxKind.StyleClassDefinition:
                if (RawClasses(node.As<StyleClassDefinition>().Names) is { Length: > 0 } defined)
                    RawStatement($"classDef {defined} {node.As<StyleClassDefinition>().Value}", _rawNote);
                return true;
            case SyntaxKind.StyleClassAssignment: {
                var assignment = node.As<StyleClassAssignment>();
                if (RawClasses(assignment.Classes) is { Length: > 0 } classes)
                    RawStatement(assignment.IsCssClass ? $"cssClass \"{Ids(assignment.Targets)}\" {classes}" : $"class {Ids(assignment.Targets)} {classes}", _rawNote);
                return true;
            }
            case SyntaxKind.StyleStatement: {
                SharedStyles();
                var style = node.As<StyleStatement>();
                bool hasStyle = Model.Type is "flowchart" or "swimlane" or "block" or "requirement" or "usecase" or "agentflow" or "class" or "state";
                if (!hasStyle || !TryStyle(style.Declarations, out string? given) || !AllKnown(style.Targets)) {
                    RawStatement($"style {Ids(style.Targets)} {style.Value}", hasStyle
                        ? "MermaidStyle has only fill, stroke, colour, width, dashes and bold: Raw has the other styles." : "This type's builder has no call for style: Raw has it.");
                    return true;
                }
                var names = new List<string?> { given };
                foreach (SourceSpan name in style.Targets)
                    names.Add(Text(NameAt(name)));
                Code.Call(CSharpNames.Style, names.ToArray());
                return true;
            }
            case SyntaxKind.Click:
                WriteClick(node);
                return true;
            default:
                return false;
        }
    }

    /// <summary>A whole statement for <c>Raw</c>; a sequence diagram has it where it stands.</summary>
    protected virtual void RawStatement(string statement, string? note) => Raw(statement, note);

    protected string ClassesOf(string name, SyntaxNode node) {
        var classes = new StringBuilder();
        foreach (SyntaxNode child in node.Children()) {
            if (child.Kind == SyntaxKind.StyleClassReference && IsRaw(child.Text))
                classes.Append(classes.Length == 0 ? "" : "\n").Append(Model.Type == "class" ? $"cssClass \"{Id(name)}\" {child.As<StyleClassReference>().Name}" : $"class {Id(name)} {child.As<StyleClassReference>().Name}");
        }
        return classes.ToString();
    }

    private void WriteClick(SyntaxNode node) {
        var click = node.As<Click>();
        string source = Model.Document.Source;
        string? tooltip = click.HasTooltip ? Text(Decode(click.Tooltip)) : null;
        bool isPlain = click.Action == ClickAction.Link && click.Window != LinkTarget.Unknown && AllKnown(click.Targets) && !(click.HasTooltip && IsMarkup(click.Tooltip));
        if (!isPlain) {
            RawStatement(Rewrite(node.Span, click.TargetSpan), "The builders have no call for click with a function: Raw has it.");
            return;
        }
        MermaidLinkTarget target = click.Window switch {
            LinkTarget.Self => MermaidLinkTarget.Self,
            LinkTarget.Blank => MermaidLinkTarget.Blank,
            LinkTarget.Parent => MermaidLinkTarget.Parent,
            LinkTarget.Top => MermaidLinkTarget.Top,
            _ => MermaidLinkTarget.Default,
        };
        if (target != MermaidLinkTarget.Default && Model.Type == "state") {
            Code.Lost("A state's link has no target window in the builder.");
            target = MermaidLinkTarget.Default;
        }
        foreach (SourceSpan name in click.Targets) {
            Code.Call(CSharpNames.Link, Text(name.Of(source).ToString()), Text(Decode(click.Value)), tooltip,
                target == MermaidLinkTarget.Default ? null : tooltip is null ? $"{CSharpNames.Target}: {Of(target)}" : Of(target));
        }
    }

    protected string Ids(NameList names) {
        var ids = new List<string>();
        foreach (SourceSpan name in names)
            ids.Add(Id(NameAt(name)));
        return string.Join(',', ids);
    }

    private bool AllKnown(NameList names) {
        foreach (SourceSpan name in names) {
            if (!IsKnown(NameAt(name)))
                return false;
        }
        return true;
    }

    /// <summary>The style declarations as a <see cref="MermaidStyle"/>; false when it has no place for one of them, or for any if <paramref name="partly"/>.</summary>
    protected static bool TryStyle(SyntaxChildren declarations, [NotNullWhen(true)] out string? style, bool partly = false) {
        style = null;
        string fill = "", stroke = "", text = "", width = "", marks = "";
        foreach (SyntaxNode node in declarations) {
            if (node.Kind != SyntaxKind.StyleDeclaration)
                continue;
            var declaration = node.As<StyleDeclaration>();
            ReadOnlySpan<char> value = declaration.Value.Trim();
            if (declaration.IsImportant && !partly)
                return false;
            switch (declaration.Property) {
                case "fill" or "stroke" or "color" when TryColor(value, out int rgb, out byte alpha):
                    string color = Ink(rgb, alpha);
                    (fill, stroke, text) = declaration.Property switch { "fill" => (color, stroke, text), "stroke" => (fill, color, text), _ => (fill, stroke, color) };
                    break;
                case "stroke-width" when int.TryParse(value.EndsWith("px") ? value[..^2] : value, NumberStyles.None, CultureInfo.InvariantCulture, out int pixels) && pixels is > 0 and < 1000:
                    width = pixels.ToString(CultureInfo.InvariantCulture);
                    break;
                case "stroke-dasharray" when value is "5 5" or "5" or "5,5":
                    marks += $", {CSharpNames.Dashed} = true";
                    break;
                case "font-weight" when value is "bold" or "700":
                    marks += $", {CSharpNames.Bold} = true";
                    break;
                default:
                    if (!partly)
                        return false;
                    break;
            }
        }
        string written = Style(fill, stroke, text, width, marks);
        if (written.Length == 0)
            return false;
        style = written;
        return true;
    }

    /// <summary>A <see cref="MermaidStyle"/> of its written parts, those that are not empty; empty without any.</summary>
    protected static string Style(string fill, string stroke, string text, string width, string marks = "") {
        string parts = Part(CSharpNames.Fill, fill) + Part(CSharpNames.Stroke, stroke) + Part(CSharpNames.TextColor, text) + Part(CSharpNames.StrokeWidth, width) + marks;
        return parts.Length == 0 ? "" : $"new {CSharpNames.StyleType} {{ {parts[2..]} }}";

        static string Part(string name, string value) => value.Length == 0 ? "" : $", {name} = {value}";
    }

    /// <summary>A colour as the builders take it: its number, with the opacity where it lets something through.</summary>
    protected static string Ink(int rgb, byte alpha) => alpha == 255 ? CSharpText.Color(rgb) : string.Create(CultureInfo.InvariantCulture, $"new({CSharpText.Color(rgb)}, {alpha})");

    /// <summary>A colour as <c>#rgb</c> or <c>#rgba</c>, by its name or as <c>rgb(…)</c>.</summary>
    protected static bool TryColor(ReadOnlySpan<char> text, out int rgb, out byte alpha) {
        (rgb, alpha) = (0, 255);
        if (text.StartsWith("#")) {
            if (text.Length is 5 or 9) { // the opacity last
                int digits = text.Length == 5 ? 4 : 7;
                if (!byte.TryParse(text[digits..], NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out alpha))
                    return false;
                if (text.Length == 5)
                    alpha *= 17;
                text = text[..digits];
            }
            bool isHex = Diagramma.Text.TextColor.TryParse(text, out Diagramma.Text.TextColor hex);
            rgb = hex.Rgb;
            return isHex;
        }
        if (text.StartsWith("rgb", StringComparison.OrdinalIgnoreCase) && text.IndexOf('(') is var open and > 0 && text[^1] == ')') {
            Span<Range> parts = stackalloc Range[5];
            ReadOnlySpan<char> inner = text[(open + 1)..^1];
            int count = inner.Split(parts, ',', StringSplitOptions.TrimEntries);
            if (count is not (3 or 4))
                return false;
            foreach (Range part in parts[..3]) {
                if (!byte.TryParse(inner[part], NumberStyles.None, CultureInfo.InvariantCulture, out byte channel))
                    return false;
                rgb = rgb << 8 | channel;
            }
            if (count == 3)
                return true;
            bool isOpacity = double.TryParse(inner[parts[3]], NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out double opacity) && opacity <= 1;
            alpha = isOpacity ? (byte)Math.Round(opacity * 255) : (byte)255;
            return isOpacity;
        }
        var named = System.Drawing.Color.FromName(text.ToString());
        rgb = named.ToArgb() & 0xffffff;
        return named is { IsKnownColor: true, IsSystemColor: false, A: 255 };
    }

    /// <summary>The title that a statement gives.</summary>
    private string Title() {
        foreach (SyntaxNode node in Model.Nodes) {
            if (node.Kind == SyntaxKind.Title) {
                ReadOnlySpan<char> title = node.As<Title>().Text;
                return Decode(Model.Type is "pie" or "venn" && title is ['"', .. var quoted, '"'] ? quoted : title);
            }
        }
        return "";
    }

    private static bool IsName(string key) {
        foreach (char c in key) {
            if (!char.IsAsciiLetterOrDigit(c) && c != '_')
                return false;
        }
        return key.Length > 0;
    }

    private void WriteSettings() {
        List<ConfigValue> settings = new ConfigEdit(Model.Document).Settings();
        var given = new List<string>();
        string section = Model.Type;
        string? family = null, size = null, curve = null, theme = null;
        var variables = new List<string>();
        for (int i = settings.Count - 1; i >= 0; i--) {
            ConfigValue setting = settings[i];
            bool taken = true;
            switch (setting.Key) {
                case "theme" when Enum.TryParse(setting.Text.Replace("-", "", StringComparison.Ordinal), ignoreCase: true, out MermaidTheme known) && char.IsAsciiLetter(setting.Text[0]):
                    theme = $"{CSharpNames.Theme} = {Of(known)}";
                    break;
                case "fontFamily" when setting.Children is null:
                    family = $"{CSharpNames.FontFamily} = {Text(setting.Text)}";
                    break;
                case "themeVariables" when setting.Children is { } inner:
                    for (int at = 0; at < inner.Count; at++) {
                        ConfigValue variable = inner[at];
                        if (variable.Children is not null || !IsName(variable.Key) || variable.Written.StartsWith('['))
                            continue;
                        if (variable.Key == "fontSize" && variable.Text.EndsWith("px", StringComparison.Ordinal) && int.TryParse(variable.Text.AsSpan(0, variable.Text.Length - 2), NumberStyles.None, CultureInfo.InvariantCulture, out int pixels) && pixels > 0)
                            size = string.Create(CultureInfo.InvariantCulture, $"{CSharpNames.FontSize} = {pixels}");
                        else
                            variables.Add($"[{Text(variable.Key)}] = {Text(variable.Text)},");
                        inner.RemoveAt(at--);
                    }
                    taken = inner.Count == 0;
                    break;
                case "flowchart" or "swimlane" or "state" when (setting.Key == section || (setting.Key == "flowchart" && section == "swimlane")) && setting.Children is { } inner:
                    int found = inner.FindIndex(entry => entry.Key == "curve");
                    if (found >= 0 && Enum.TryParse(inner[found].Text, ignoreCase: true, out MermaidCurve line) && char.IsAsciiLetter(inner[found].Text[0])) {
                        if (setting.Key == section || curve is null) // a swimlane's own curve wins over that of flowcharts
                            curve = $"{CSharpNames.Curve} = {Of(line)}";
                        inner.RemoveAt(found);
                    }
                    taken = inner.Count == 0;
                    break;
                default:
                    taken = Take(setting);
                    break;
            }
            if (taken)
                settings.RemoveAt(i);
        }
        foreach (string? part in (ReadOnlySpan<string?>)[theme, family, size, curve]) {
            if (part is not null)
                given.Add(part);
        }
        if (variables.Count > 0) {
            var lines = new List<string>();
            foreach (string part in given)
                lines.Add(part + ",");
            lines.Add($"{CSharpNames.ThemeVariables} = new Dictionary<string, string> {{");
            foreach (string variable in variables)
                lines.Add("    " + variable);
            lines.Add("},");
            Code.Call(CSharpNames.Settings, $"new {CSharpNames.SettingsType} {{{Code.Block(lines, "}")}");
        }
        else if (given.Count > 0)
            Code.Call(CSharpNames.Settings, $"new {CSharpNames.SettingsType} {{ {string.Join(", ", given)} }}");
        if (Model.Document.TryGetFrontMatter(out FrontMatter front) && front.HasTitle)
            Code.Call(CSharpNames.Title, Text(Decode(new ConfigValue("", front.Title.ToString(), null).Text)));
        else if (Title() is { Length: > 0 } title)
            Code.Call(CSharpNames.Title, Text(title));
        if (settings.Count > 0) {
            RawStatement($"%%{{init: {new ConfigValue("", "", settings).Json()}}}%%", "MermaidSettings has no place for some settings ("
                + string.Join(", ", settings.ConvertAll(setting => setting.Key)) + "): Raw has them.");
        }
    }
}
