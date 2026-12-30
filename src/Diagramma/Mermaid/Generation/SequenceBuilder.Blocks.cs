using Diagramma.Mermaid.Diagrams.Sequence;
using Diagramma.Rendering;

namespace Diagramma.Mermaid;

public partial class SequenceBuilder {
    private SequenceAltBuilder? _alt;
    private SequenceParBuilder? _par;
    private SequenceCriticalBuilder? _critical;

    /// <summary>Adds steps that repeat.</summary>
    /// <param name="text">How often, or for what.</param>
    /// <param name="body">Adds the steps.</param>
    public SequenceBuilder Loop(string text, Action<SequenceBuilder> body) => Block(SequenceBlockKind.Loop, text, body);

    /// <summary>Adds steps that happen only if a condition holds.</summary>
    /// <param name="condition">The condition.</param>
    /// <param name="body">Adds the steps.</param>
    public SequenceBuilder Opt(string condition, Action<SequenceBuilder> body) => Block(SequenceBlockKind.Opt, condition, body);

    /// <summary>Adds steps that end the sequence, for example when something fails.</summary>
    /// <param name="condition">When it happens.</param>
    /// <param name="body">Adds the steps.</param>
    public SequenceBuilder Break(string condition, Action<SequenceBuilder> body) => Block(SequenceBlockKind.Break, condition, body);

    /// <summary>Adds steps on a coloured background.</summary>
    /// <param name="fill">The colour.</param>
    /// <param name="body">Adds the steps.</param>
    public SequenceBuilder Rect(RgbaColor fill, Action<SequenceBuilder> body) {
        ArgumentNullException.ThrowIfNull(body);
        using (OpenRect(fill))
            body(Diagram);
        return Diagram;
    }

    /// <summary>Adds steps that happen if a condition holds. Go on with <see cref="SequenceAltBuilder.Else"/> for the other cases.</summary>
    /// <param name="condition">The condition.</param>
    /// <param name="body">Adds the steps.</param>
    public SequenceAltBuilder Alt(string condition, Action<SequenceBuilder> body) {
        SequenceBuilder diagram = Block(SequenceBlockKind.Alt, condition, body);
        return diagram._alt ??= new SequenceAltBuilder(diagram);
    }

    /// <summary>Adds steps that run at the same time as others. Go on with <see cref="SequenceParBuilder.And"/> for the others.</summary>
    /// <param name="text">What these steps do.</param>
    /// <param name="body">Adds the steps.</param>
    public SequenceParBuilder Par(string text, Action<SequenceBuilder> body) {
        SequenceBuilder diagram = Block(SequenceBlockKind.Par, text, body);
        return diagram._par ??= new SequenceParBuilder(diagram);
    }

    /// <summary>Adds steps that must happen. Go on with <see cref="SequenceCriticalBuilder.Option"/> for how failures are handled.</summary>
    /// <param name="text">What these steps do.</param>
    /// <param name="body">Adds the steps.</param>
    public SequenceCriticalBuilder Critical(string text, Action<SequenceBuilder> body) {
        SequenceBuilder diagram = Block(SequenceBlockKind.Critical, text, body);
        return diagram._critical ??= new SequenceCriticalBuilder(diagram);
    }

    /// <summary>
    /// Opens a block that lasts until it is disposed, for code that a lambda does not fit: <c>await</c>, a kind known only at
    /// run time, or a loop whose lambda would capture a variable and so allocate.
    /// </summary>
    /// <param name="kind">Any kind but <see cref="SequenceBlockKind.Rect"/>, which is <see cref="OpenRect"/>.</param>
    /// <param name="text">The condition or description.</param>
    public MermaidScope OpenBlock(SequenceBlockKind kind, string text) {
        ArgumentNullException.ThrowIfNull(text);
        WriteText(Source.Steps, kind switch {
            SequenceBlockKind.Loop => "loop ",
            SequenceBlockKind.Alt => "alt ",
            SequenceBlockKind.Opt => "opt ",
            SequenceBlockKind.Par => "par ",
            SequenceBlockKind.Critical => "critical ",
            SequenceBlockKind.Break => "break ",
            _ => throw new ArgumentOutOfRangeException(nameof(kind)),
        }, text);
        return new(Diagram, ++Source.Depth, (byte)kind);
    }

    /// <summary>Opens a coloured background that lasts until it is disposed.</summary>
    /// <param name="fill">The colour.</param>
    public MermaidScope OpenRect(RgbaColor fill) {
        RgbaColor.ThrowIfNone(fill, nameof(fill));
        Source.Steps.Write("rect ");
        WriteColor(Source.Steps, fill);
        Source.Steps.Write('\n');
        return new(Diagram, ++Source.Depth, (byte)SequenceBlockKind.Rect);
    }

    /// <summary>Opens the next branch of the block that ended just now, as <c>OpenBlock</c> opens the first.</summary>
    /// <param name="text">The condition or description: of an <c>else</c> after alt, an <c>and</c> after par, an <c>option</c> after critical.</param>
    /// <exception cref="InvalidOperationException">The last step was not the end of such a block.</exception>
    public MermaidScope OpenBranch(string text) {
        ArgumentNullException.ThrowIfNull(text);
        if (Source.EndedBlock is not (SequenceBlockKind.Alt or SequenceBlockKind.Par or SequenceBlockKind.Critical))
            throw new InvalidOperationException("Add a branch straight after its alt, par or critical block, before any other step.");
        SequenceBlockKind kind = Source.EndedBlock.Value;
        Source.EndedBlock = null;
        WriteText(Source.Steps, kind switch {
            SequenceBlockKind.Alt => "else ",
            SequenceBlockKind.Par => "and ",
            _ => "option ",
        }, text);
        return new(Diagram, ++Source.Depth, (byte)kind);
    }

    private protected override void Close(byte kind) {
        _ = Source.Steps; // writes the end of a block that ended inside this one
        Source.Depth--;
        Source.EndedBlock = (SequenceBlockKind)kind;
    }

    private SequenceBuilder Block(SequenceBlockKind kind, string text, Action<SequenceBuilder> body) {
        ArgumentNullException.ThrowIfNull(body);
        using (OpenBlock(kind, text))
            body(Diagram);
        return Diagram;
    }

    private protected void Branch(SequenceBlockKind kind, string text, Action<SequenceBuilder> body) {
        ArgumentNullException.ThrowIfNull(body);
        if (Source.EndedBlock != kind)
            throw new InvalidOperationException("Add a branch straight after its block, before any other step.");
        using (OpenBranch(text))
            body(Diagram);
    }
}

/// <summary>A <see cref="SequenceBuilder"/> straight after an <c>alt</c> block, which can get more branches.</summary>
public sealed class SequenceAltBuilder : SequenceBuilder {
    internal SequenceAltBuilder(SequenceBuilder diagram) : base(diagram) { }

    /// <summary>Adds steps that happen if another condition holds.</summary>
    /// <param name="condition">The condition; empty for "otherwise".</param>
    /// <param name="body">Adds the steps.</param>
    public SequenceAltBuilder Else(string condition, Action<SequenceBuilder> body) {
        Branch(SequenceBlockKind.Alt, condition, body);
        return this;
    }
}

/// <summary>A <see cref="SequenceBuilder"/> straight after a <c>par</c> block, which can get more branches.</summary>
public sealed class SequenceParBuilder : SequenceBuilder {
    internal SequenceParBuilder(SequenceBuilder diagram) : base(diagram) { }

    /// <summary>Adds steps that run at the same time.</summary>
    /// <param name="text">What these steps do.</param>
    /// <param name="body">Adds the steps.</param>
    public SequenceParBuilder And(string text, Action<SequenceBuilder> body) {
        Branch(SequenceBlockKind.Par, text, body);
        return this;
    }
}

/// <summary>A <see cref="SequenceBuilder"/> straight after a <c>critical</c> block, which can get more branches.</summary>
public sealed class SequenceCriticalBuilder : SequenceBuilder {
    internal SequenceCriticalBuilder(SequenceBuilder diagram) : base(diagram) { }

    /// <summary>Adds steps that happen instead in some circumstance.</summary>
    /// <param name="circumstance">The circumstance, such as a failure.</param>
    /// <param name="body">Adds the steps.</param>
    public SequenceCriticalBuilder Option(string circumstance, Action<SequenceBuilder> body) {
        Branch(SequenceBlockKind.Critical, circumstance, body);
        return this;
    }
}
