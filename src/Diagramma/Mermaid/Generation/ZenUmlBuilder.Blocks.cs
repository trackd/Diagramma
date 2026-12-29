namespace Diagramma.Mermaid;

public partial class ZenUmlBuilder {
    private ZenUmlIfBuilder? _if;
    private ZenUmlTryBuilder? _try;
    private Branches _branches;
    private int _branchAt; // where the last block ended: a branch of it can only stand there

    private protected enum Branches : byte { None, If, Try }

    /// <summary>Adds steps that happen if a condition holds. <c>ElseIf</c> and <c>Else</c> can follow.</summary>
    /// <param name="condition">The condition. Mermaid draws one with quotes, slashes or single parentheses in quotes.</param>
    /// <param name="body">Adds the steps.</param>
    public ZenUmlIfBuilder If(string condition, Action<ZenUmlBuilder> body) {
        ArgumentNullException.ThrowIfNull(condition);
        ArgumentNullException.ThrowIfNull(body);
        SourceText output = Step();
        output.Write("if");
        ZenUmlSource.Expression(output, condition);
        ZenUmlBuilder diagram = Diagram;
        diagram.Block(output, body, Branches.If);
        return diagram._if ??= new ZenUmlIfBuilder(diagram);
    }

    /// <summary>Adds steps that may fail. <c>Catch</c> and <c>Finally</c> can follow.</summary>
    /// <param name="body">Adds the steps.</param>
    public ZenUmlTryBuilder Try(Action<ZenUmlBuilder> body) {
        ArgumentNullException.ThrowIfNull(body);
        SourceText output = Step();
        output.Write("try");
        ZenUmlBuilder diagram = Diagram;
        diagram.Block(output, body, Branches.Try);
        return diagram._try ??= new ZenUmlTryBuilder(diagram);
    }

    /// <summary>Adds steps that repeat.</summary>
    /// <param name="text">How often, or for what.</param>
    /// <param name="body">Adds the steps.</param>
    public ZenUmlBuilder Loop(string text, Action<ZenUmlBuilder> body) => Block("loop", text, body);

    /// <summary>Adds steps that repeat as long as a condition holds.</summary>
    /// <param name="condition">The condition.</param>
    /// <param name="body">Adds the steps.</param>
    public ZenUmlBuilder While(string condition, Action<ZenUmlBuilder> body) => Block("while", condition, body);

    /// <summary>Adds steps that happen for each of several things.</summary>
    /// <param name="text">The things, such as <c>order in orders</c>.</param>
    /// <param name="body">Adds the steps.</param>
    public ZenUmlBuilder ForEach(string text, Action<ZenUmlBuilder> body) => Block("forEach", text, body);

    /// <summary>Adds steps that happen only in some case.</summary>
    /// <param name="text">The case; empty for none.</param>
    /// <param name="body">Adds the steps.</param>
    public ZenUmlBuilder Opt(string text, Action<ZenUmlBuilder> body) => Block("opt", text, body);

    /// <summary>Adds steps that happen at the same time, each on its own.</summary>
    /// <param name="text">What they do; empty for nothing.</param>
    /// <param name="body">Adds the steps.</param>
    public ZenUmlBuilder Par(string text, Action<ZenUmlBuilder> body) => Block("par", text, body);

    /// <summary>Adds steps that nothing may interrupt.</summary>
    /// <param name="text">What they do; empty for nothing.</param>
    /// <param name="body">Adds the steps.</param>
    public ZenUmlBuilder Critical(string text, Action<ZenUmlBuilder> body) => Block("critical", text, body);

    /// <summary>Draws a frame with a title around steps.</summary>
    /// <param name="text">The title.</param>
    /// <param name="body">Adds the steps.</param>
    public ZenUmlBuilder Section(string text, Action<ZenUmlBuilder> body) => Block("section", text, body);

    /// <summary>Another branch, straight after its block.</summary>
    private protected void Branch(Branches of, string keyword, string? condition, Action<ZenUmlBuilder> body, bool isLast) {
        ArgumentNullException.ThrowIfNull(body);
        ZenUmlBuilder diagram = Diagram;
        if (diagram._branches != of || diagram._branchAt != Source.Steps.Length)
            throw new InvalidOperationException("Add a branch straight after its block, before any other step.");
        SourceText output = Step();
        output.Write(keyword);
        if (!string.IsNullOrWhiteSpace(condition))
            ZenUmlSource.Expression(output, condition);
        diagram.Block(output, body, isLast ? Branches.None : of);
    }

    private ZenUmlBuilder Block(string keyword, string text, Action<ZenUmlBuilder> body) {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(body);
        SourceText output = Step();
        output.Write(keyword);
        if (!string.IsNullOrWhiteSpace(text)) {
            output.Write(' ');
            ZenUmlSource.Name(output, text);
        }
        Diagram.Block(output, body);
        return Diagram;
    }

    private void Block(SourceText output, Action<ZenUmlBuilder> body, Branches branches = Branches.None) {
        ZenUmlBuilder diagram = Diagram;
        output.Write(" {\n");
        Source.Depth++;
        try {
            if (Source.Depth > DeepestBlock)
                throw new InvalidOperationException("Mermaid reads calls and blocks only to a depth of 250.");
            body(diagram);
        }
        finally {
            Source.Depth--;
            Step().Write("}\n");
            (diagram._branches, diagram._branchAt) = (branches, Source.Steps.Length);
        }
    }
}

/// <summary>A <see cref="ZenUmlBuilder"/> straight after an <c>if</c>, which can get more branches.</summary>
public sealed class ZenUmlIfBuilder : ZenUmlBuilder {
    internal ZenUmlIfBuilder(ZenUmlBuilder diagram) : base(diagram) { }

    /// <summary>Adds steps that happen if none of the conditions before holds, but this one does.</summary>
    /// <param name="condition">The condition. Mermaid draws one with quotes, slashes or single parentheses in quotes.</param>
    /// <param name="body">Adds the steps.</param>
    public ZenUmlIfBuilder ElseIf(string condition, Action<ZenUmlBuilder> body) {
        ArgumentException.ThrowIfNullOrWhiteSpace(condition);
        Branch(Branches.If, "else if", condition, body, isLast: false);
        return this;
    }

    /// <summary>Adds steps that happen if no condition holds.</summary>
    /// <param name="body">Adds the steps.</param>
    public ZenUmlBuilder Else(Action<ZenUmlBuilder> body) {
        Branch(Branches.If, "else", null, body, isLast: true);
        return Diagram;
    }
}

/// <summary>A <see cref="ZenUmlBuilder"/> straight after a <c>try</c>, which can get what happens on a failure and at the end.</summary>
public sealed class ZenUmlTryBuilder : ZenUmlBuilder {
    internal ZenUmlTryBuilder(ZenUmlBuilder diagram) : base(diagram) { }

    /// <summary>Adds steps that happen on a failure.</summary>
    /// <param name="failure">Which failure. Mermaid does not draw it.</param>
    /// <param name="body">Adds the steps.</param>
    public ZenUmlTryBuilder Catch(string failure, Action<ZenUmlBuilder> body) {
        ArgumentNullException.ThrowIfNull(failure);
        Branch(Branches.Try, "catch", failure, body, isLast: false);
        return this;
    }

    /// <summary>Adds steps that happen in any case, at the end.</summary>
    /// <param name="body">Adds the steps.</param>
    public ZenUmlBuilder Finally(Action<ZenUmlBuilder> body) {
        Branch(Branches.Try, "finally", null, body, isLast: true);
        return Diagram;
    }
}
