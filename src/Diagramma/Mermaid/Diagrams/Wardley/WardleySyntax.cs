using System.Diagnostics.CodeAnalysis;

namespace Diagramma.Mermaid.Diagrams.Wardley;

/// <summary>What a <see cref="WardleyComponent"/> is.</summary>
[Experimental(Experiments.SyntaxTrees)]
public enum WardleyComponentKind : byte {
    /// <summary>A component of the chain.</summary>
    Component,
    /// <summary>Who or what the chain is for.</summary>
    Anchor,
    /// <summary>A component in a pipeline, as visible as the pipeline is.</summary>
    Pipeline,
}

/// <summary>Where a component comes from.</summary>
[Experimental(Experiments.SyntaxTrees)]
public enum WardleyStrategy : byte {
    /// <summary>It does not say.</summary>
    None,
    /// <summary><c>(build)</c>.</summary>
    Build,
    /// <summary><c>(buy)</c>.</summary>
    Buy,
    /// <summary><c>(outsource)</c>.</summary>
    Outsource,
    /// <summary><c>(market)</c>.</summary>
    Market,
}

/// <summary>Which way something flows along a link.</summary>
[Experimental(Experiments.SyntaxTrees)]
public enum WardleyFlow : byte {
    /// <summary>Nothing does: it only depends.</summary>
    None,
    /// <summary>From its start to its end.</summary>
    Forward,
    /// <summary>From its end to its start.</summary>
    Backward,
    /// <summary>Both ways.</summary>
    Both,
}

/// <summary>What a <see cref="WardleyMark"/> is.</summary>
[Experimental(Experiments.SyntaxTrees)]
public enum WardleyMarkKind : byte {
    /// <summary>A note.</summary>
    Note,
    /// <summary><c>annotations</c>: where the texts of the annotations are listed.</summary>
    Annotations,
    /// <summary>A numbered annotation.</summary>
    Annotation,
    /// <summary>What speeds evolution up.</summary>
    Accelerator,
    /// <summary>What slows it down.</summary>
    Deaccelerator,
}

internal struct WardleySizeData {
    public int Width, Height;
}

internal struct WardleyStageData {
    public SourceSpan Name, Second;
    public double Boundary;
    public bool HasBoundary, HasSecond;
}

internal struct WardleyComponentData {
    public SourceSpan Name;
    public TextForm Form;
    public WardleyComponentKind Kind;
    public WardleyStrategy Strategy;
    public double Visibility, Evolution;
    public int OffsetX, OffsetY;
    public bool HasOffset, Inertia;
}

internal struct WardleyPipelineData {
    public SourceSpan Name;
    public TextForm Form;
}

internal struct WardleyLinkData {
    public SourceSpan From, To, Label;
    public WardleyFlow Flow;
    public bool Dashed, HasLabel;
}

internal struct WardleyEvolveData {
    public SourceSpan Name;
    public double Target;
    /// <summary>Where a target past 100 % is written: Mermaid 13 checks it only once the name is known (kept as 100).</summary>
    public SourceSpan TargetSpan;
    public bool OutOfRange;
}

internal struct WardleyMarkData {
    public SourceSpan Text;
    public TextForm Form;
    public WardleyMarkKind Kind;
    public double Visibility, Evolution;
    public int Number;
}

/// <summary><c>wardley-beta</c>. Children: an optional <see cref="Title"/> and its statements, as written.</summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct WardleyDiagram : ISyntaxNode<WardleyDiagram> {
    internal WardleyDiagram(SyntaxNode node) => Node = node;

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    /// <summary>The components and anchors that are not in a pipeline.</summary>
    public SyntaxChildren<WardleyComponent> Components => Node.Children<WardleyComponent>();
    /// <summary>The links.</summary>
    public SyntaxChildren<WardleyLink> Links => Node.Children<WardleyLink>();

    static bool ISyntaxNode<WardleyDiagram>.Accepts(SyntaxKind kind) => kind == SyntaxKind.WardleyDiagram;
    static WardleyDiagram ISyntaxNode<WardleyDiagram>.Create(SyntaxNode node) => new(node);
}

/// <summary><c>size [width, height]</c>.</summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct WardleySize : ISyntaxNode<WardleySize> {
    internal WardleySize(SyntaxNode node) => Node = node;

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    /// <summary>The map's width in pixels.</summary>
    public int Width => Node.Data<WardleySizeData>().Width;
    /// <summary>The map's height in pixels.</summary>
    public int Height => Node.Data<WardleySizeData>().Height;

    static bool ISyntaxNode<WardleySize>.Accepts(SyntaxKind kind) => kind == SyntaxKind.WardleySize;
    static WardleySize ISyntaxNode<WardleySize>.Create(SyntaxNode node) => new(node);
}

/// <summary><c>evolution A -&gt; B@0.5 / C</c>. Children: its stages.</summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct WardleyEvolution : ISyntaxNode<WardleyEvolution> {
    internal WardleyEvolution(SyntaxNode node) => Node = node;

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    /// <summary>The stages, from the left.</summary>
    public SyntaxChildren<WardleyStage> Stages => Node.Children<WardleyStage>();

    static bool ISyntaxNode<WardleyEvolution>.Accepts(SyntaxKind kind) => kind == SyntaxKind.WardleyEvolution;
    static WardleyEvolution ISyntaxNode<WardleyEvolution>.Create(SyntaxNode node) => new(node);
}

/// <summary>A stage of evolution.</summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct WardleyStage : ISyntaxNode<WardleyStage> {
    internal WardleyStage(SyntaxNode node) => Node = node;

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    private ref WardleyStageData Data => ref Node.Data<WardleyStageData>();
    /// <summary>Where <see cref="Name"/> is written in the source, without quotes.</summary>
    public SourceSpan NameSpan => Data.Name;
    /// <summary>The text of <see cref="NameSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Name => Node.Document.Text(Data.Name);
    /// <summary>Whether a second name was written, after a slash.</summary>
    public bool HasSecondName => Data.HasSecond;
    /// <summary>Where <see cref="SecondName"/> is written in the source, without quotes.</summary>
    public SourceSpan SecondNameSpan => Data.Second;
    /// <summary>The text of <see cref="SecondNameSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> SecondName => Node.Document.Text(Data.Second);
    /// <summary>Where it ends, as a part of the map's width, or null when that was not written.</summary>
    public double? Boundary => Data.HasBoundary ? Data.Boundary : null;

    static bool ISyntaxNode<WardleyStage>.Accepts(SyntaxKind kind) => kind == SyntaxKind.WardleyStage;
    static WardleyStage ISyntaxNode<WardleyStage>.Create(SyntaxNode node) => new(node);
}

/// <summary><c>component name [visibility, evolution] label [x, y] (strategy) (inertia)</c>, an <c>anchor</c>, or a component of a pipeline.</summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct WardleyComponent : ISyntaxNode<WardleyComponent> {
    internal WardleyComponent(SyntaxNode node) => Node = node;

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    private ref WardleyComponentData Data => ref Node.Data<WardleyComponentData>();
    /// <summary>What it is.</summary>
    public WardleyComponentKind Kind => Data.Kind;
    /// <summary>Where <see cref="Name"/> is written in the source, without quotes.</summary>
    public SourceSpan NameSpan => Data.Name;
    /// <summary>The text of <see cref="NameSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Name => Node.Document.Text(Data.Name);
    /// <summary>How <see cref="Name"/> is quoted.</summary>
    public TextForm NameForm => Data.Form;
    /// <summary>How visible it is, from 0 at the bottom to 100; 0 in a pipeline, which has its own.</summary>
    public double Visibility => Data.Visibility;
    /// <summary>How evolved it is, from 0 at the left to 100.</summary>
    public double Evolution => Data.Evolution;
    /// <summary>Where its label is, in pixels from its middle, or null for beside it.</summary>
    public (int X, int Y)? LabelOffset => Data.HasOffset ? (Data.OffsetX, Data.OffsetY) : null;
    /// <summary>Where it comes from.</summary>
    public WardleyStrategy Strategy => Data.Strategy;
    /// <summary>Whether it resists change.</summary>
    public bool HasInertia => Data.Inertia;

    static bool ISyntaxNode<WardleyComponent>.Accepts(SyntaxKind kind) => kind == SyntaxKind.WardleyComponent;
    static WardleyComponent ISyntaxNode<WardleyComponent>.Create(SyntaxNode node) => new(node);
}

/// <summary><c>pipeline name { … }</c>. Children: its components.</summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct WardleyPipeline : ISyntaxNode<WardleyPipeline> {
    internal WardleyPipeline(SyntaxNode node) => Node = node;

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    /// <summary>Where <see cref="Name"/> is written in the source, without quotes.</summary>
    public SourceSpan NameSpan => Node.Data<WardleyPipelineData>().Name;
    /// <summary>The name of the component it is the pipeline of.</summary>
    public ReadOnlySpan<char> Name => Node.Document.Text(NameSpan);
    /// <summary>How <see cref="Name"/> is quoted.</summary>
    public TextForm NameForm => Node.Data<WardleyPipelineData>().Form;
    /// <summary>What is in it.</summary>
    public SyntaxChildren<WardleyComponent> Components => Node.Children<WardleyComponent>();

    static bool ISyntaxNode<WardleyPipeline>.Accepts(SyntaxKind kind) => kind == SyntaxKind.WardleyPipeline;
    static WardleyPipeline ISyntaxNode<WardleyPipeline>.Create(SyntaxNode node) => new(node);
}

/// <summary>A link: <c>A -&gt; B; label</c>, <c>A -.-&gt; B</c>, <c>A +'label'&gt; B</c>, <c>A +&lt;&gt; B</c> and the like.</summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct WardleyLink : ISyntaxNode<WardleyLink> {
    internal WardleyLink(SyntaxNode node) => Node = node;

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    private ref WardleyLinkData Data => ref Node.Data<WardleyLinkData>();
    /// <summary>Where <see cref="From"/> is written in the source, without quotes.</summary>
    public SourceSpan FromSpan => Data.From;
    /// <summary>The name of what it starts at.</summary>
    public ReadOnlySpan<char> From => Node.Document.Text(Data.From);
    /// <summary>Where <see cref="To"/> is written in the source, without quotes.</summary>
    public SourceSpan ToSpan => Data.To;
    /// <summary>The name of what it ends at.</summary>
    public ReadOnlySpan<char> To => Node.Document.Text(Data.To);
    /// <summary>Whether a label was written, in the arrow or after a semicolon.</summary>
    public bool HasLabel => Data.HasLabel;
    /// <summary>Where <see cref="Label"/> is written in the source.</summary>
    public SourceSpan LabelSpan => Data.Label;
    /// <summary>The text of <see cref="LabelSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Label => Node.Document.Text(Data.Label);
    /// <summary>Which way something flows along it.</summary>
    public WardleyFlow Flow => Data.Flow;
    /// <summary>Whether it is dashed.</summary>
    public bool IsDashed => Data.Dashed;

    static bool ISyntaxNode<WardleyLink>.Accepts(SyntaxKind kind) => kind == SyntaxKind.WardleyLink;
    static WardleyLink ISyntaxNode<WardleyLink>.Create(SyntaxNode node) => new(node);
}

/// <summary><c>evolve name target</c>.</summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct WardleyEvolve : ISyntaxNode<WardleyEvolve> {
    internal WardleyEvolve(SyntaxNode node) => Node = node;

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    /// <summary>Where <see cref="Name"/> is written in the source, without quotes.</summary>
    public SourceSpan NameSpan => Node.Data<WardleyEvolveData>().Name;
    /// <summary>The component that evolves.</summary>
    public ReadOnlySpan<char> Name => Node.Document.Text(NameSpan);
    /// <summary>How evolved it will be, from 0 to 100.</summary>
    public double Target => Node.Data<WardleyEvolveData>().Target;

    static bool ISyntaxNode<WardleyEvolve>.Accepts(SyntaxKind kind) => kind == SyntaxKind.WardleyEvolve;
    static WardleyEvolve ISyntaxNode<WardleyEvolve>.Create(SyntaxNode node) => new(node);
}

/// <summary>A note, annotation, accelerator or deaccelerator, or the place of the annotations' texts.</summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct WardleyMark : ISyntaxNode<WardleyMark> {
    internal WardleyMark(SyntaxNode node) => Node = node;

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    private ref WardleyMarkData Data => ref Node.Data<WardleyMarkData>();
    /// <summary>What it is.</summary>
    public WardleyMarkKind Kind => Data.Kind;
    /// <summary>Where <see cref="Text"/> is written in the source, without quotes; empty for <see cref="WardleyMarkKind.Annotations"/>.</summary>
    public SourceSpan TextSpan => Data.Text;
    /// <summary>The text of <see cref="TextSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Text => Node.Document.Text(Data.Text);
    /// <summary>How <see cref="Text"/> is quoted.</summary>
    public TextForm TextForm => Data.Form;
    /// <summary>The first coordinate: how visible, from 0 at the bottom to 100.</summary>
    public double Visibility => Data.Visibility;
    /// <summary>The second coordinate: how evolved, from 0 at the left to 100.</summary>
    public double Evolution => Data.Evolution;
    /// <summary>An annotation's number.</summary>
    public int Number => Data.Number;

    static bool ISyntaxNode<WardleyMark>.Accepts(SyntaxKind kind) => kind == SyntaxKind.WardleyMark;
    static WardleyMark ISyntaxNode<WardleyMark>.Create(SyntaxNode node) => new(node);
}
