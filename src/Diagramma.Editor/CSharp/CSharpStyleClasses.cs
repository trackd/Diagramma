using System.Diagnostics.CodeAnalysis;
using Diagramma.Mermaid;
using Diagramma.Mermaid.Diagrams.Block;
using Diagramma.Mermaid.Diagrams.Class;
using Diagramma.Mermaid.Diagrams.Flowchart;
using Diagramma.Mermaid.Diagrams.Requirement;
using Diagramma.Mermaid.Syntax;

namespace Diagramma.Editor.CSharp;

/// <summary>
/// The classes of a source as C#: the styles of a <c>classDef</c> are a variable with its name, and one <c>Style</c> call gives them to all
/// that have the class. <c>Raw</c> keeps those that the builder cannot say, and those that would then win over a later one of these.
/// </summary>
internal abstract partial class CSharpDiagram {
    private const string NoStyle = "MermaidStyle has only fill, stroke, colour, width, dashes and bold: Raw has the other styles.";
    private List<(string Class, List<string> Names)>? _shared; // null before the classes are read
    private readonly Dictionary<string, string> _styleOf = new(StringComparer.Ordinal); // of the classes that C# can say
    private readonly HashSet<string> _defined = new(StringComparer.Ordinal);
    private string _rawNote = "";
    private bool _isStyled;

    /// <summary>Why the classes of <see cref="IsRaw"/> are in <c>Raw</c>.</summary>
    protected string RawNote {
        get {
            ReadClasses();
            return _rawNote;
        }
    }

    /// <summary>Whether the builder can give elements the styles of a class.</summary>
    private bool HasStyleCalls => Model.Type is "flowchart" or "swimlane" or "block" or "class" or "state" or "requirement" or "usecase";

    /// <summary>The name of what <c>:::</c> gives a class; null for what has no name of its own.</summary>
    /// <param name="node">What the class stands in.</param>
    /// <param name="name">Where the class stands.</param>
    protected virtual string? ClassOwner(SyntaxNode node, SourceSpan name) => node.Kind switch {
        SyntaxKind.FlowchartNode => node.As<FlowchartNode>().Id.ToString(),
        SyntaxKind.FlowchartSubgraph => node.As<FlowchartSubgraph>().AsNode.Id.ToString(),
        SyntaxKind.ClassDeclaration => node.As<ClassDeclaration>().Id.ToString(),
        SyntaxKind.BlockNode or SyntaxKind.BlockMention => node.As<BlockMention>().Id.ToString(),
        _ => null,
    };

    /// <summary>Whether <c>Raw</c> has this class. One without a definition, which changes nothing, is nowhere.</summary>
    protected bool IsRaw(ReadOnlySpan<char> name) {
        ReadClasses();
        string its = name.Trim().ToString();
        return !HasStyleCalls || (_defined.Contains(its) && !_styleOf.ContainsKey(its));
    }

    /// <summary>Those of a list of classes that <c>Raw</c> has.</summary>
    protected string RawClasses(ReadOnlySpan<char> names) {
        string raw = "";
        foreach (Range range in names.Split(',')) {
            ReadOnlySpan<char> name = names[range].Trim();
            if (name.Length > 0 && IsRaw(name))
                raw += raw.Length == 0 ? name.ToString() : $",{name}";
        }
        return raw;
    }

    private string RawClasses(NameList names) {
        string raw = "";
        foreach (SourceSpan name in names) {
            if (!name.IsEmpty && IsRaw(name.Of(Model.Document.Source)))
                raw += raw.Length == 0 ? name.Of(Model.Document.Source).ToString() : $",{name.Of(Model.Document.Source)}";
        }
        return raw;
    }

    /// <summary>Writes the styles of the classes, before the first <c>style</c>, which wins over them all.</summary>
    private void SharedStyles() {
        if (_isStyled)
            return;
        _isStyled = true;
        ReadClasses();
        var variables = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach ((string name, List<string> names) in _shared) {
            if (!variables.TryGetValue(name, out string? variable))
                variables[name] = variable = Code.Value(name, "style", _styleOf[name]);
            Code.Call(CSharpNames.Style, [variable, .. names.ConvertAll(Text)]);
        }
    }

    [MemberNotNull(nameof(_shared))]
    private void ReadClasses() {
        if (_shared is not null)
            return;
        _shared = [];
        _rawNote = "The builders have no call for classDef and class: Raw has them.";
        if (!HasStyleCalls)
            return;
        string source = Model.Document.Source;
        bool hasDefault = false, hasOther = false;
        foreach (SyntaxNode node in Model.Nodes) {
            if (node.Kind != SyntaxKind.StyleClassDefinition)
                continue;
            StyleClassDefinition definition = node.As<StyleClassDefinition>();
            bool isKnown = TryStyle(definition.Declarations, out string? style);
            foreach (SourceSpan span in definition.Names) {
                string name = span.Of(source).ToString();
                // Every element has the class `default`, and every node of a flowchart one named `node`.
                bool isDefault = name == "default" || (name == "node" && Model.Type is "flowchart" or "swimlane");
                // A second definition adds to the first.
                if (_defined.Add(name) && isKnown && !isDefault)
                    _styleOf[name] = style!;
                else
                    _styleOf.Remove(name);
                hasDefault |= isDefault;
                hasOther |= !isDefault && !_styleOf.ContainsKey(name);
            }
        }
        List<(string Name, string Class)> uses = Uses();
        foreach ((string name, string its) in uses) {
            if (!IsKnown(name))
                _styleOf.Remove(its); // such as an edge
        }
        // A style wins over every class, so a class before one that stays in Raw stays there too.
        for (bool isDone = false; !isDone;) {
            isDone = true;
            var raw = new HashSet<string>(StringComparer.Ordinal);
            for (int i = uses.Count - 1; i >= 0; i--) {
                (string name, string its) = uses[i];
                if (_defined.Contains(its) && (raw.Contains(name) || !_styleOf.ContainsKey(its))) {
                    raw.Add(name);
                    isDone &= !_styleOf.Remove(its);
                }
            }
        }
        foreach ((string name, string its) in uses) {
            if (!_styleOf.ContainsKey(its))
                continue;
            // The later class wins: a call can take one more name only if none behind it has that.
            int last = _shared.FindLastIndex(call => call.Names.Contains(name));
            int at = _shared.FindLastIndex(call => call.Class == its);
            if (at < 0 || at < last)
                _shared.Add((its, [name]));
            else if (at > last)
                _shared[at].Names.Add(name);
        }
        _rawNote = hasOther ? NoStyle : hasDefault ? "The builders have no call for the style of every element: Raw has classDef default." : "Style is for elements only: Raw has the classes of edges.";
    }

    /// <summary>Which element has which class, in the order of the source.</summary>
    private List<(string Name, string Class)> Uses() {
        string source = Model.Document.Source;
        var uses = new List<(string, string)>();
        foreach (SyntaxNode node in Model.Nodes) {
            if (node.Kind == SyntaxKind.StyleClassReference && ClassOwner(node.Parent, node.Span) is { } owner) {
                uses.Add((owner, node.Text.ToString()));
            }
            else if (node.Kind == SyntaxKind.RequirementDefinition && node.As<RequirementDefinition>() is { HasClass: true } box) {
                foreach (string name in box.Class.ToString().Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
                    uses.Add((ClassOwner(node, default)!, name));
            }
            else if (node.Kind == SyntaxKind.StyleClassAssignment) {
                StyleClassAssignment assignment = node.As<StyleClassAssignment>();
                foreach (SourceSpan target in assignment.Targets) {
                    foreach (SourceSpan name in assignment.Classes)
                        uses.Add((NameAt(target), name.Of(source).ToString()));
                }
            }
        }
        return uses;
    }
}
