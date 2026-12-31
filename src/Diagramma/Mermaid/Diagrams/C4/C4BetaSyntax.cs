using System.Diagnostics.CodeAnalysis;

namespace Diagramma.Mermaid.Diagrams.C4;

/// <summary>The seven element words of <c>c4-beta</c>.</summary>
[Experimental(Experiments.SyntaxTrees)]
public enum C4BetaElementKind : byte {
    /// <summary><c>person</c>.</summary>
    Person,
    /// <summary><c>softwareSystem</c>.</summary>
    SoftwareSystem,
    /// <summary><c>container</c>.</summary>
    Container,
    /// <summary><c>component</c>.</summary>
    Component,
    /// <summary><c>group</c>.</summary>
    Group,
    /// <summary><c>deploymentNode</c>.</summary>
    DeploymentNode,
    /// <summary><c>infrastructureNode</c>.</summary>
    InfrastructureNode,
}

/// <summary>The written relationship arrow.</summary>
[Experimental(Experiments.SyntaxTrees)]
public enum C4BetaRelationKind : byte {
    /// <summary><c>--&gt;</c>.</summary>
    Forward,
    /// <summary><c>&lt;--</c>.</summary>
    Backward,
    /// <summary><c>&lt;--&gt;</c>.</summary>
    Bidirectional,
    /// <summary><c>---</c>.</summary>
    Undirected,
}

/// <summary>The finite style keys, with unknown authored keys preserved.</summary>
[Experimental(Experiments.SyntaxTrees)]
public enum C4BetaStylePropertyKind : byte {
    /// <summary>An authored key outside the finite supported list.</summary>
    Unknown,
    /// <summary><c>fill</c>.</summary>
    Fill,
    /// <summary><c>stroke</c>.</summary>
    Stroke,
    /// <summary><c>color</c>.</summary>
    Color,
    /// <summary><c>line</c>.</summary>
    Line,
    /// <summary><c>shape</c>.</summary>
    Shape,
}

internal struct C4BetaDiagramData {
    public SourceSpan Keyword, KindSpan;
    public C4DiagramKind Kind;
}
internal struct C4BetaElementData {
    public SourceSpan KindSpan, Id, Name, Description, Technology, Instances;
    public C4BetaElementKind Kind;
    public bool HasBody, IsClosed;
}
internal struct C4BetaRelationData {
    public SourceSpan Left, Right, Arrow, Step, Description, Technology;
    public C4BetaRelationKind Kind;
    public double StepValue;
}
internal struct C4BetaTagData {
    public SourceSpan Name;
}
internal struct C4BetaStyleData {
    public SourceSpan Target;
    public bool IsValid;
}
internal struct C4BetaStyleEntryData {
    public SourceSpan Key, Value;
    public C4BetaStylePropertyKind Kind;
}
internal struct C4BetaDirectionData {
    public SourceSpan Direction;
    public DiagramDirection Value;
}
internal struct C4BetaLegendData {
    public SourceSpan Value;
    public bool Visible;
}

/// <summary><c>c4-beta [context|container|component|dynamic|deployment]</c>. Children are authored top-level statements.</summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct C4BetaDiagram : ISyntaxNode<C4BetaDiagram> {
    internal C4BetaDiagram(SyntaxNode node) {
        Node = node;
    }

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    /// <summary>Where the header word is written.</summary>
    public SourceSpan KeywordSpan => Node.Data<C4BetaDiagramData>().Keyword;
    /// <summary>The raw header word.</summary>
    public ReadOnlySpan<char> Keyword => Node.Document.Text(KeywordSpan);
    /// <summary>The selected view, context when omitted.</summary>
    public C4DiagramKind Kind => Node.Data<C4BetaDiagramData>().Kind;
    /// <summary>Where the optional view word is written.</summary>
    public SourceSpan KindSpan => Node.Data<C4BetaDiagramData>().KindSpan;
    /// <summary>Whether a view word is authored.</summary>
    public bool HasKind => KindSpan.Start > 0;
    /// <summary>Looks up the first declaration of an element id; duplicates remain separate syntax and diagnose.</summary>
    public bool TryFindElement(ReadOnlySpan<char> id, out C4BetaElement element) {
        int row = Node.Document.FindId(id);
        bool found = row >= 0 && Node.Document.Row(row).Kind == SyntaxKind.C4BetaElement;
        element = found ? new C4BetaElement(new SyntaxNode(Node.Document, row)) : default;
        return found;
    }
    static bool ISyntaxNode<C4BetaDiagram>.Accepts(SyntaxKind kind) => kind == SyntaxKind.C4BetaDiagram;
    static C4BetaDiagram ISyntaxNode<C4BetaDiagram>.Create(SyntaxNode node) => new(node);
}

/// <summary>One authored typed element. Its span includes the body and closing brace; children are tags and nested elements.</summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct C4BetaElement : ISyntaxNode<C4BetaElement> {
    internal C4BetaElement(SyntaxNode node) {
        Node = node;
    }

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    private ref C4BetaElementData Data => ref Node.Data<C4BetaElementData>();
    /// <summary>The typed element word.</summary>
    public C4BetaElementKind Kind => Data.Kind;
    /// <summary>Where the element word is written.</summary>
    public SourceSpan KindSpan => Data.KindSpan;
    /// <summary>Where the id is written.</summary>
    public SourceSpan IdSpan => Data.Id;
    /// <summary>The raw id.</summary>
    public ReadOnlySpan<char> Id => Node.Document.Text(IdSpan);
    /// <summary>Where the name is written, excluding quotes and explicit markdown backticks.</summary>
    public SourceSpan NameSpan => C4BetaText.Inner(Node.Document, Data.Name);
    /// <summary>The raw, undecoded name.</summary>
    public ReadOnlySpan<char> Name => Node.Document.Text(NameSpan);
    /// <summary>The authored name delimiters.</summary>
    public TextForm NameForm => C4BetaText.Form(Node.Document, Data.Name);
    /// <summary>Whether a description is authored, including an empty quoted one.</summary>
    public bool HasDescription => Data.Description.Start > 0;
    /// <summary>Where the raw description is written, without delimiters.</summary>
    public SourceSpan DescriptionSpan => C4BetaText.Inner(Node.Document, Data.Description);
    /// <summary>The raw, undecoded description.</summary>
    public ReadOnlySpan<char> Description => Node.Document.Text(DescriptionSpan);
    /// <summary>The authored description delimiters.</summary>
    public TextForm DescriptionForm => C4BetaText.Form(Node.Document, Data.Description);
    /// <summary>Whether technology is authored; semantic applicability depends on the kind.</summary>
    public bool HasTechnology => Data.Technology.Start > 0;
    /// <summary>Where the raw technology is written, without delimiters.</summary>
    public SourceSpan TechnologySpan => C4BetaText.Inner(Node.Document, Data.Technology);
    /// <summary>The raw, undecoded technology.</summary>
    public ReadOnlySpan<char> Technology => Node.Document.Text(TechnologySpan);
    /// <summary>The authored technology delimiters.</summary>
    public TextForm TechnologyForm => C4BetaText.Form(Node.Document, Data.Technology);
    /// <summary>Whether instances are authored; only deployment nodes render them.</summary>
    public bool HasInstances => Data.Instances.Start > 0;
    /// <summary>Where the raw instances text is written, without delimiters.</summary>
    public SourceSpan InstancesSpan => C4BetaText.Inner(Node.Document, Data.Instances);
    /// <summary>The raw, undecoded instances text.</summary>
    public ReadOnlySpan<char> Instances => Node.Document.Text(InstancesSpan);
    /// <summary>The authored instances delimiters.</summary>
    public TextForm InstancesForm => C4BetaText.Form(Node.Document, Data.Instances);
    /// <summary>Whether braces are authored, including an empty body.</summary>
    public bool HasBody => Data.HasBody;
    /// <summary>Whether an authored body is closed; true when no body is written.</summary>
    public bool IsClosed => !HasBody || Data.IsClosed;
    /// <summary>Whether it is a boundary: a group, deployment node, or element with nested elements.</summary>
    public bool IsBoundary {
        get {
            if (Kind is C4BetaElementKind.Group or C4BetaElementKind.DeploymentNode)
                return true;
            foreach (C4BetaElement child in Elements)
                return true;
            return false;
        }
    }
    /// <summary>The directly nested authored elements.</summary>
    public SyntaxChildren<C4BetaElement> Elements => Node.Children<C4BetaElement>();
    /// <summary>The authored tags in order.</summary>
    public SyntaxChildren<C4BetaTag> Tags => Node.Children<C4BetaTag>();
    static bool ISyntaxNode<C4BetaElement>.Accepts(SyntaxKind kind) => kind == SyntaxKind.C4BetaElement;
    static C4BetaElement ISyntaxNode<C4BetaElement>.Create(SyntaxNode node) => new(node);
}

/// <summary>An authored relation, with raw left/right endpoints and the semantic direction exposed separately. Children are tags.</summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct C4BetaRelation : ISyntaxNode<C4BetaRelation> {
    internal C4BetaRelation(SyntaxNode node) {
        Node = node;
    }

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    private ref C4BetaRelationData Data => ref Node.Data<C4BetaRelationData>();
    /// <summary>The written arrow kind.</summary>
    public C4BetaRelationKind Kind => Data.Kind;
    /// <summary>The written arrow span.</summary>
    public SourceSpan ArrowSpan => Data.Arrow;
    /// <summary>The raw arrow.</summary>
    public ReadOnlySpan<char> Arrow => Node.Document.Text(ArrowSpan);
    /// <summary>The authored left endpoint span.</summary>
    public SourceSpan LeftSpan => Data.Left;
    /// <summary>The authored left endpoint.</summary>
    public ReadOnlySpan<char> Left => Node.Document.Text(LeftSpan);
    /// <summary>The authored right endpoint span.</summary>
    public SourceSpan RightSpan => Data.Right;
    /// <summary>The authored right endpoint.</summary>
    public ReadOnlySpan<char> Right => Node.Document.Text(RightSpan);
    /// <summary>The semantic source span; the right endpoint for a backward arrow.</summary>
    public SourceSpan FromSpan => Kind == C4BetaRelationKind.Backward ? RightSpan : LeftSpan;
    /// <summary>The semantic source id.</summary>
    public ReadOnlySpan<char> From => Node.Document.Text(FromSpan);
    /// <summary>The semantic target span; the left endpoint for a backward arrow.</summary>
    public SourceSpan ToSpan => Kind == C4BetaRelationKind.Backward ? LeftSpan : RightSpan;
    /// <summary>The semantic target id.</summary>
    public ReadOnlySpan<char> To => Node.Document.Text(ToSpan);
    /// <summary>Where an optional dynamic step is written.</summary>
    public SourceSpan StepSpan => Data.Step;
    /// <summary>The authored numeric step, whether or not the view draws it.</summary>
    public double? Step => StepSpan.Start > 0 ? Data.StepValue : null;
    /// <summary>Whether a relation description is authored.</summary>
    public bool HasDescription => Data.Description.Start > 0;
    /// <summary>The raw description span without delimiters.</summary>
    public SourceSpan DescriptionSpan => C4BetaText.Inner(Node.Document, Data.Description);
    /// <summary>The raw, undecoded description.</summary>
    public ReadOnlySpan<char> Description => Node.Document.Text(DescriptionSpan);
    /// <summary>The description delimiters.</summary>
    public TextForm DescriptionForm => C4BetaText.Form(Node.Document, Data.Description);
    /// <summary>Whether a technology is authored.</summary>
    public bool HasTechnology => Data.Technology.Start > 0;
    /// <summary>The raw technology span without delimiters.</summary>
    public SourceSpan TechnologySpan => C4BetaText.Inner(Node.Document, Data.Technology);
    /// <summary>The raw, undecoded technology.</summary>
    public ReadOnlySpan<char> Technology => Node.Document.Text(TechnologySpan);
    /// <summary>The technology delimiters.</summary>
    public TextForm TechnologyForm => C4BetaText.Form(Node.Document, Data.Technology);
    /// <summary>The authored tags in order.</summary>
    public SyntaxChildren<C4BetaTag> Tags => Node.Children<C4BetaTag>();
    static bool ISyntaxNode<C4BetaRelation>.Accepts(SyntaxKind kind) => kind == SyntaxKind.C4BetaRelation;
    static C4BetaRelation ISyntaxNode<C4BetaRelation>.Create(SyntaxNode node) => new(node);
}

/// <summary>One <c>:::tag</c>, including its colons in the node span.</summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct C4BetaTag : ISyntaxNode<C4BetaTag> {
    internal C4BetaTag(SyntaxNode node) {
        Node = node;
    }

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    /// <summary>The tag name span, excluding colons.</summary>
    public SourceSpan NameSpan => Node.Data<C4BetaTagData>().Name;
    /// <summary>The raw tag name.</summary>
    public ReadOnlySpan<char> Name => Node.Document.Text(NameSpan);
    static bool ISyntaxNode<C4BetaTag>.Accepts(SyntaxKind kind) => kind == SyntaxKind.C4BetaTag;
    static C4BetaTag ISyntaxNode<C4BetaTag>.Create(SyntaxNode node) => new(node);
}

/// <summary><c>style kind-or-tag key:value, …</c>. Children are entries in authored order.</summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct C4BetaStyle : ISyntaxNode<C4BetaStyle> {
    internal C4BetaStyle(SyntaxNode node) {
        Node = node;
    }

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    /// <summary>Where the selector is written.</summary>
    public SourceSpan TargetSpan => Node.Data<C4BetaStyleData>().Target;
    /// <summary>The raw kind or tag selector.</summary>
    public ReadOnlySpan<char> Target => Node.Document.Text(TargetSpan);
    /// <summary>Whether the line has readable style values; an unreadable value keeps syntax but drops the line.</summary>
    public bool IsValid => Node.Data<C4BetaStyleData>().IsValid;
    /// <summary>The authored entries.</summary>
    public SyntaxChildren<C4BetaStyleEntry> Entries => Node.Children<C4BetaStyleEntry>();
    static bool ISyntaxNode<C4BetaStyle>.Accepts(SyntaxKind kind) => kind == SyntaxKind.C4BetaStyle;
    static C4BetaStyle ISyntaxNode<C4BetaStyle>.Create(SyntaxNode node) => new(node);
}

/// <summary>One authored style key/value entry, including unsupported keys.</summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct C4BetaStyleEntry : ISyntaxNode<C4BetaStyleEntry> {
    internal C4BetaStyleEntry(SyntaxNode node) {
        Node = node;
    }

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    /// <summary>The finite key classification.</summary>
    public C4BetaStylePropertyKind Kind => Node.Data<C4BetaStyleEntryData>().Kind;
    /// <summary>The raw key span.</summary>
    public SourceSpan KeySpan => Node.Data<C4BetaStyleEntryData>().Key;
    /// <summary>The raw key.</summary>
    public ReadOnlySpan<char> Key => Node.Document.Text(KeySpan);
    /// <summary>The raw value span.</summary>
    public SourceSpan ValueSpan => Node.Data<C4BetaStyleEntryData>().Value;
    /// <summary>The raw value.</summary>
    public ReadOnlySpan<char> Value => Node.Document.Text(ValueSpan);
    static bool ISyntaxNode<C4BetaStyleEntry>.Accepts(SyntaxKind kind) => kind == SyntaxKind.C4BetaStyleEntry;
    static C4BetaStyleEntry ISyntaxNode<C4BetaStyleEntry>.Create(SyntaxNode node) => new(node);
}

/// <summary>A top-level <c>direction TB|BT|LR|RL</c> statement.</summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct C4BetaDirection : ISyntaxNode<C4BetaDirection> {
    internal C4BetaDirection(SyntaxNode node) {
        Node = node;
    }

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    /// <summary>The selected layout direction.</summary>
    public DiagramDirection Direction => Node.Data<C4BetaDirectionData>().Value;
    /// <summary>The raw direction span.</summary>
    public SourceSpan DirectionSpan => Node.Data<C4BetaDirectionData>().Direction;
    static bool ISyntaxNode<C4BetaDirection>.Accepts(SyntaxKind kind) => kind == SyntaxKind.C4BetaDirection;
    static C4BetaDirection ISyntaxNode<C4BetaDirection>.Create(SyntaxNode node) => new(node);
}

/// <summary>A top-level <c>legend on|off</c> statement.</summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct C4BetaLegend : ISyntaxNode<C4BetaLegend> {
    internal C4BetaLegend(SyntaxNode node) {
        Node = node;
    }

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    /// <summary>The authored visibility.</summary>
    public bool IsVisible => Node.Data<C4BetaLegendData>().Visible;
    /// <summary>Where on or off is written.</summary>
    public SourceSpan ValueSpan => Node.Data<C4BetaLegendData>().Value;
    /// <summary>The text of <see cref="ValueSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Value => Node.Document.Text(ValueSpan);
    static bool ISyntaxNode<C4BetaLegend>.Accepts(SyntaxKind kind) => kind == SyntaxKind.C4BetaLegend;
    static C4BetaLegend ISyntaxNode<C4BetaLegend>.Create(SyntaxNode node) => new(node);
}

internal static class C4BetaText {
    internal static TextForm Form(MermaidDocument document, SourceSpan written) {
        if (written.Start == 0)
            return TextForm.Plain;
        TextForm form = document.Text(written)[0] == '\'' ? TextForm.SingleQuoted : TextForm.Quoted;
        ReadOnlySpan<char> inner = document.Text(new SourceSpan(written.Start + 1, written.Length - 2));
        return MarkdownEdges(inner, out _, out _) ? form | TextForm.Markdown : form;
    }

    internal static SourceSpan Inner(MermaidDocument document, SourceSpan written) {
        if (written.Start == 0)
            return default;
        SourceSpan inner = new(written.Start + 1, written.Length - 2);
        return MarkdownEdges(document.Text(inner), out int left, out int right)
            ? new(inner.Start + left, inner.Length - left - right) : inner;
    }

    private static bool MarkdownEdges(ReadOnlySpan<char> text, out int left, out int right) {
        left = text.StartsWith("\\`") ? 2 : !text.IsEmpty && text[0] == '`' ? 1 : 0;
        right = !text.IsEmpty && text[^1] == '`' ? 1 : 0;
        if (right != 0) {
            int escapes = 0;
            for (int i = text.Length - 2; i >= 0 && text[i] == '\\'; i--)
                escapes++;
            if ((escapes & 1) != 0)
                right++;
        }
        return left > 0 && right > 0 && text.Length >= left + right;
    }

    internal static int DecodedLength(ReadOnlySpan<char> raw) {
        int length = raw.Length;
        for (int i = 0; i < raw.Length - 1; i++) {
            if (raw[i] == '\\') {
                length--;
                i++;
            }
        }

        return length;
    }

    internal static int Write(ReadOnlySpan<char> raw, Span<char> target) {
        int at = 0;
        for (int i = 0; i < raw.Length; i++) {
            char value = raw[i];
            if (value == '\\' && i + 1 < raw.Length) {
                value = raw[++i];
                if (value == 'n')
                    value = '\n';
            }
            target[at++] = value;
        }
        return at;
    }

    internal static string Decode(MermaidDocument document, SourceSpan inner) =>
        string.Create(DecodedLength(document.Text(inner)), (document.SourceMemory, inner), static (target, state) =>
            Write(state.inner.Of(state.SourceMemory.Span), target));
}
