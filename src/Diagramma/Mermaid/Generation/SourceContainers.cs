using Diagramma.Text;

namespace Diagramma.Mermaid.Generation;

/// <summary>A subgraph, box or other element that holds elements. The first one is the diagram itself.</summary>
internal struct SourceContainer {
    internal string? Label;

    /// <summary>What the source calls it, where its content has to say so.</summary>
    internal string? Id;
    internal bool IsMarkdown;

    /// <summary>Whether Mermaid rejects it when nothing is in it.</summary>
    internal bool NeedsContent;

    /// <summary>What else a later call that goes on with the container must agree with, such as the direction; zero for none.</summary>
    internal int Trait;
    internal int Parent, Depth;

    /// <summary>The lines that open it.</summary>
    internal int HeadStart, HeadLength;

    /// <summary>Its content: linked runs, or -1.</summary>
    internal int First, Last;

    /// <summary>While the source is put together: where the head went, and what follows the container in its parent.</summary>
    internal int HeadOutput, After;
}

/// <summary>Lines of one container that stand together in the text, or a container in it.</summary>
internal struct SourceRun {
    internal int Owner, Start, Length, Next, Output;

    /// <summary>The container that stands here; zero for lines.</summary>
    internal int Child;
}

/// <summary>
/// Which lines stand in which container. Lines are written in the order of the calls, whatever container they belong to; only where
/// that changes, a new run begins. A diagram without containers has no runs at all.
/// </summary>
internal sealed class SourceContainers(SourceText text) {
    private SourceContainer[] _containers = [];
    private SourceRun[] _runs = [];
    private int _runCount, _open = -1;

    internal SourceSyntax Syntax { get; set; } = SourceSyntax.Plain;
    internal int Count { get; private set; }
    internal int Capacity => Math.Max(_containers.Length, _runs.Length);

    internal ref SourceContainer this[int index] => ref _containers.AsSpan(0, Count)[index];

    internal void Clear() {
        Array.Clear(_containers, 0, Count);
        Count = _runCount = 0;
        _open = -1;
    }

    /// <summary>Throws if a container that a builder stands for is gone.</summary>
    internal void Check(int container) {
        if (container != 0 && container >= Count)
            throw new InvalidOperationException("The diagram was cleared, and this part of it is gone.");
    }

    /// <summary>The text, ready for a line of <paramref name="container"/>.</summary>
    internal SourceText Line(int container) {
        Check(container);
        if (Count == 0) {
            Indent(text, Syntax.Depth);
            return text;
        }
        if (_open < 0 || _runs[_open].Owner != container) {
            Close();
            _open = Append(container, child: 0);
        }
        Indent(text, _containers[container].Depth);
        return text;
    }

    /// <summary>Adds a container. The caller writes its head to the text and then calls <see cref="EndHead"/>.</summary>
    internal int Add(int parent, string? label, bool isMarkdown = false, int trait = 0, bool needsContent = false) {
        Check(parent);
        if (Count == 0) {
            AddContainer(new() { Depth = Syntax.Depth, First = -1, Last = -1 });
            _open = Append(0, child: 0);
            _runs[_open].Start = 0;
        }
        int depth = this[parent].Depth;
        Close();
        Append(parent, child: Count);
        AddContainer(new() { Label = label, IsMarkdown = isMarkdown, NeedsContent = needsContent, Trait = trait, Parent = parent, Depth = depth + 1, HeadStart = text.Length, First = -1, Last = -1 });
        Indent(text, depth);
        return Count - 1;
    }

    /// <summary>Begins another line of the head of the container added last.</summary>
    internal SourceText HeadLine() {
        Indent(text, _containers[Count - 1].Depth);
        return text;
    }

    /// <param name="direction">The direction inside the container, if it has its own.</param>
    internal void EndHead(string? direction = null) {
        ref SourceContainer container = ref _containers[Count - 1];
        if (direction is not null) {
            Indent(text, container.Depth);
            text.Write("direction ");
            text.Write(direction);
            text.Write('\n');
        }
        container.HeadLength = text.Length - container.HeadStart;
    }

    internal static int Trait(DiagramDirection? direction) => direction is { } given ? 1 + (int)given : 0;

    /// <summary>Throws unless a call that names a container again can mean the same one.</summary>
    internal void CheckSame(int index, int parent, string kind, string name, string? label, bool isMarkdown, DiagramDirection? direction) {
        ref SourceContainer there = ref this[index];
        if (there.Parent != parent)
            throw new ArgumentException($"The {kind} '{ControlText.Visible(name)}' stands in {(there.Parent == 0 ? "the diagram itself" : $"'{ControlText.Visible(this[there.Parent].Label)}'")}. Go on with it there, or give this one another name.", nameof(name));
        if (label is not null && (label != there.Label || isMarkdown != there.IsMarkdown))
            throw new ArgumentException($"The {kind} '{ControlText.Visible(name)}' has the title '{ControlText.Visible(there.Label)}' already. Leave the title out to go on with it.", nameof(label));
        if (direction is not null && there.Trait != Trait(direction))
            throw new ArgumentException($"The {kind} '{ControlText.Visible(name)}' was added with another direction. Leave it out to go on with it.", nameof(direction));
    }

    /// <summary>Writes all lines, each container's together.</summary>
    internal void WriteTo(TextBufferWriter output, SourceSyntax syntax) {
        if (Count == 0) {
            output.Write(text.Written);
            return;
        }
        Close();
        if (syntax.OwnFirst) {
            for (int own = _containers[0].First; own >= 0; own = _runs[own].Next) {
                if (_runs[own].Child == 0)
                    WriteLines(output, ref _runs[own]);
            }
        }
        int current = 0;
        int next = _containers[0].First;
        while (true) {
            if (next < 0) {
                if (current == 0)
                    return;
                ref SourceContainer done = ref _containers[current];
                if (syntax.Foot.Length > 0) {
                    for (int index = Blanks(done.Depth - 1); index > 0; index--)
                        output.Write(' ');
                    output.Write(syntax.Foot);
                }
                (current, next) = (done.Parent, done.After);
                continue;
            }
            ref SourceRun run = ref _runs[next];
            if (run.Child == 0) {
                if (current != 0 || !syntax.OwnFirst)
                    WriteLines(output, ref run);
                next = run.Next;
                continue;
            }
            ref SourceContainer child = ref _containers[run.Child];
            if (child.First < 0 && child.NeedsContent)
                throw new InvalidOperationException($"'{ControlText.Visible(child.Label)}' is empty, which Mermaid cannot read. Add it only when there is something for it.");
            child.HeadOutput = output.Length;
            output.Write(text.Written.Slice(child.HeadStart, child.HeadLength));
            child.After = run.Next;
            (current, next) = (run.Child, child.First);
        }
    }

    private void WriteLines(TextBufferWriter output, ref SourceRun run) {
        run.Output = output.Length;
        output.Write(text.Written.Slice(run.Start, run.Length));
    }

    /// <summary>The containers and runs as they stand in the output written last, whose elements begin at <paramref name="start"/>.</summary>
    internal (SourceContainer[] Containers, SourceRun[] Runs) Copy(int start) {
        SourceContainer[] containers = _containers.AsSpan(0, Count).ToArray();
        foreach (ref SourceContainer container in containers.AsSpan())
            container.HeadStart = container.HeadOutput - start;
        SourceRun[] runs = _runs.AsSpan(0, Count == 0 ? 0 : _runCount).ToArray();
        foreach (ref SourceRun run in runs.AsSpan())
            run.Start = run.Output - start;
        return (containers, runs);
    }

    /// <summary>Takes over a copy, whose text was written already.</summary>
    internal void Load(SourceContainer[] containers, SourceRun[] runs) {
        if (_containers.Length < containers.Length)
            _containers = new SourceContainer[containers.Length];
        if (_runs.Length < runs.Length)
            _runs = new SourceRun[runs.Length];
        containers.CopyTo(_containers, 0);
        runs.CopyTo(_runs, 0);
        Count = containers.Length;
        _runCount = runs.Length;
        _open = -1;
    }

    private void AddContainer(in SourceContainer container) {
        if (Count == _containers.Length)
            Array.Resize(ref _containers, Math.Max(8, Count * 2));
        _containers[Count++] = container;
    }

    private int Append(int owner, int child) {
        if (_runCount == _runs.Length)
            Array.Resize(ref _runs, Math.Max(16, _runCount * 2));
        _runs[_runCount] = new() { Owner = owner, Start = text.Length, Next = -1, Child = child };
        ref SourceContainer container = ref _containers[owner];
        if (container.Last < 0)
            container.First = _runCount;
        else
            _runs[container.Last].Next = _runCount;
        container.Last = _runCount;
        return _runCount++;
    }

    private void Close() {
        if (_open >= 0)
            _runs[_open].Length = text.Length - _runs[_open].Start;
        _open = -1;
    }

    private void Indent(SourceText output, int depth) {
        for (int index = Blanks(depth); index > 0; index--)
            output.Write(' ');
    }

    /// <summary>Deep lines are not indented further, which keeps the text linear, unless the indentation is what nests them.</summary>
    private int Blanks(int depth) {
        const int MaxIndent = 32;
        return (Math.Min(depth, MaxIndent) * 2) + (Syntax.IndentNests ? Math.Max(0, depth - MaxIndent) : 0);
    }
}
