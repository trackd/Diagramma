using System.Buffers;
using System.Globalization;
using System.Text;
using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Jobs;
using Diagramma.Mermaid;
using Diagramma.Mermaid.Diagrams.Flowchart;
using Diagramma.Mermaid.Diagrams.Sequence;
using Diagramma.Mermaid.Syntax;

namespace Diagramma.Benchmarks;

/// <summary>From data to a flowchart's source in each style, beside plain string building, which escapes nothing.</summary>
[MemoryDiagnoser]
[ShortRunJob(RuntimeMoniker.Net10_0)]
public class FlowchartGenerationBenchmarks {
    private sealed record Service(string Id, string Name, string[] Uses);

    private Service[] _services = [];
    private ArrayBufferWriter<char> _destination = null!;
    private readonly FlowchartBuilder _reused = MermaidDiagram.Flowchart();

    [Params(10, 100)]
    public int Elements { get; set; }

    [GlobalSetup]
    public void Setup() {
        static string Id(int index) => "node" + index.ToString(CultureInfo.InvariantCulture);
        _services = [.. Enumerable.Range(0, Elements).Select(index => new Service(Id(index), "Order service " + index.ToString(CultureInfo.InvariantCulture), index == 0 ? [] : [Id(index / 2)]))];
        _destination = new ArrayBufferWriter<char>(1 << 16);
    }

    [Benchmark(Baseline = true)]
    public string StringBuilder() {
        var text = new StringBuilder("flowchart TB\n");
        foreach (Service service in _services)
            text.Append(service.Id).Append("[\"").Append(service.Name).Append("\"]\n");
        foreach (Service service in _services)
            foreach (string used in service.Uses)
                text.Append(service.Id).Append(" -->|\"").Append("uses").Append("\"| ").Append(used).Append('\n');
        return text.ToString();
    }

    [Benchmark]
    public string Chain() => Build(MermaidDiagram.Flowchart(), withIds: true).ToMermaid();

    /// <summary>Names that are no ids, so that each needs one made.</summary>
    [Benchmark]
    public string ChainWithDerivedIds() => Build(MermaidDiagram.Flowchart(), withIds: false).ToMermaid();

    [Benchmark]
    public int ChainToBuffer() => ToBuffer(MermaidDiagram.Flowchart());

    [Benchmark]
    public int ReusedChainToBuffer() {
        _reused.Clear();
        return ToBuffer(_reused);
    }

    [Benchmark]
    public string Collections() => MermaidDiagram.Flowchart()
        .Nodes(_services, static service => service.Id, static service => service.Name)
        .Edges(_services, static service => service.Id, static service => service.Uses)
        .ToMermaid();

    private int ToBuffer(FlowchartBuilder flow) {
        _destination.ResetWrittenCount();
        Build(flow, withIds: true).WriteTo(_destination);
        return _destination.WrittenCount;
    }

    private FlowchartBuilder Build(FlowchartBuilder flow, bool withIds) {
        foreach (Service service in _services)
            flow.Node(withIds ? service.Id : service.Name, service.Name);
        for (int index = 1; index < _services.Length; index++) {
            (Service from, Service to) = (_services[index], _services[index / 2]);
            flow.Edge(withIds ? from.Id : from.Name, withIds ? to.Id : to.Name, "uses");
        }
        return flow;
    }
}

/// <summary>A sequence diagram with a block for each call, with lambdas and with disposable blocks.</summary>
[MemoryDiagnoser]
[ShortRunJob(RuntimeMoniker.Net10_0)]
public class SequenceGenerationBenchmarks {
    [Params(10, 100)]
    public int Blocks { get; set; }

    [Benchmark(Baseline = true)]
    public string Lambdas() {
        SequenceBuilder sequence = MermaidDiagram.Sequence().Participants("caller", "target");
        for (int index = 0; index < Blocks; index++) {
            sequence
                .Alt("found", static steps => steps.Call("caller", "target", "Read(id)").Reply("target", "caller", "Result"))
                .Else("missing", static steps => steps.Reply("target", "caller", "404"));
        }
        return sequence.ToMermaid();
    }

    [Benchmark]
    public string DisposableBlocks() {
        SequenceBuilder sequence = MermaidDiagram.Sequence().Participants("caller", "target");
        for (int index = 0; index < Blocks; index++) {
            using (sequence.OpenBlock(SequenceBlockKind.Alt, "found"))
                sequence.Call("caller", "target", "Read(id)").Reply("target", "caller", "Result");
            using (sequence.OpenBranch("missing"))
                sequence.Reply("target", "caller", "404");
        }
        return sequence.ToMermaid();
    }
}

/// <summary>Sections, columns and trees: a lambda that uses nothing from around it, one that does, and the builder in a variable.</summary>
[MemoryDiagnoser]
[ShortRunJob(RuntimeMoniker.Net10_0)]
public class NestedGenerationBenchmarks {
    private readonly ArrayBufferWriter<char> _destination = new(1 << 16);
    private readonly MindmapBuilder _map = MermaidDiagram.Mindmap("Root");
    private readonly JourneyBuilder _journey = MermaidDiagram.Journey();
    private readonly KanbanBuilder _board = MermaidDiagram.Kanban();
    private string[] _names = [];

    [Params(10, 100)]
    public int Parts { get; set; }

    [GlobalSetup]
    public void Setup() => _names = [.. Enumerable.Range(0, Parts).Select(index => "part" + index.ToString(CultureInfo.InvariantCulture))];

    [Benchmark(Baseline = true)]
    public int Lambdas() {
        Clear();
        foreach (string name in _names) {
            _map.Topic(name, static topic => topic.Topics("a", "b"));
            _journey.Section(name, static section => section.Task("a", 3, "Ann"));
            _board.Column(name, static column => column.Card("a", priority: KanbanPriority.High));
            _board.Clear(); // names are one of a kind on a board
        }
        return Write();
    }

    [Benchmark]
    public int LambdasThatCapture() {
        Clear();
        foreach (string name in _names) {
            _map.Topic(name, topic => topic.Topics(name, "b"));
            _journey.Section(name, section => section.Task(name, 3, "Ann"));
            _board.Column(name, column => column.Card("a", name, priority: KanbanPriority.High));
            _board.Clear();
        }
        return Write();
    }

    [Benchmark]
    public int Variables() {
        Clear();
        foreach (string name in _names) {
            MindmapBuilder topic = _map.InTopic(name);
            topic.Topics(name, "b");
            JourneyBuilder section = _journey.InSection(name);
            section.Task(name, 3, "Ann");
            KanbanColumnBuilder column = _board.InColumn(name);
            column.Card("a", name, priority: KanbanPriority.High);
            _board.Clear();
        }
        return Write();
    }

    private void Clear() {
        _map.Clear();
        _journey.Clear();
        _board.Clear();
    }

    private int Write() {
        _destination.ResetWrittenCount();
        _map.WriteTo(_destination);
        _journey.WriteTo(_destination);
        return _destination.WrittenCount;
    }
}

/// <summary>Boxes with edges between them: systems, agents, use cases and services, each part in a container of its own.</summary>
[MemoryDiagnoser]
[ShortRunJob(RuntimeMoniker.Net10_0)]
public class BoxGenerationBenchmarks {
    private readonly ArrayBufferWriter<char> _destination = new(1 << 17);
    private readonly C4Builder _systems = MermaidDiagram.C4();
    private readonly AgentflowBuilder _agents = MermaidDiagram.Agentflow();
    private readonly UseCaseBuilder _uses = MermaidDiagram.UseCase();
    private readonly BlockBuilder _blocks = MermaidDiagram.Block();
    private (string Group, string Part)[] _names = [];

    [Params(10, 100)]
    public int Parts { get; set; }

    [GlobalSetup]
    public void Setup() => _names = [.. Enumerable.Range(0, Parts).Select(index => ("group" + index.ToString(CultureInfo.InvariantCulture), "part" + index.ToString(CultureInfo.InvariantCulture)))];

    /// <summary>The call for a list, whose lambda gets the item, so that it needs nothing from around it.</summary>
    [Benchmark(Baseline = true)]
    public int Lists() {
        Clear();
        _systems.Boundaries(_names, static item => item.Group, static (inner, item) => inner.System(item.Part)).Relations(_names, static item => item.Part, static _ => "part0", static _ => "uses");
        _agents.Flows(_names, static item => item.Group, static (inner, item) => inner.Task(item.Part)).Edges(_names, static item => item.Part, static _ => "part0");
        _uses.Boundaries(_names, static item => item.Group, static (inner, item) => inner.UseCase(item.Part)).Edges(_names, static item => item.Part, static _ => "part0");
        _blocks.Groups(_names, static item => item.Group, static (inner, item) => inner.Block(item.Part)).Edges(_names, static item => item.Part, static _ => "part0");
        return Write();
    }

    [Benchmark]
    public int LambdasThatCapture() {
        Clear();
        foreach ((string group, string part) in _names) {
            _systems.Boundary(group, inner => inner.System(part)).Relation(part, "part0", "uses");
            _agents.Flow(group, flow => flow.Task(part)).Edge(part, "part0");
            _uses.Boundary(group, inner => inner.UseCase(part)).Edge(part, "part0");
            _blocks.Group(group, inner => inner.Block(part)).Edge(part, "part0");
        }
        return Write();
    }

    [Benchmark]
    public int Variables() {
        Clear();
        foreach ((string group, string part) in _names) {
            _systems.InBoundary(group).System(part).Relation(part, "part0", "uses");
            _agents.InFlow(group).Task(part).Edge(part, "part0");
            _uses.InBoundary(group).UseCase(part).Edge(part, "part0");
            _blocks.InGroup(group).Block(part).Edge(part, "part0");
        }
        return Write();
    }

    private void Clear() {
        _systems.Clear();
        _agents.Clear();
        _uses.Clear();
        _blocks.Clear();
    }

    private int Write() {
        _destination.ResetWrittenCount();
        _systems.WriteTo(_destination);
        _agents.WriteTo(_destination);
        _uses.WriteTo(_destination);
        _blocks.WriteTo(_destination);
        return _destination.WrittenCount;
    }
}

/// <summary>What writing and parsing the source add to a drawing made by a builder.</summary>
[MemoryDiagnoser]
[ShortRunJob(RuntimeMoniker.Net10_0)]
public class GenerateAndDrawBenchmarks {
    private readonly MermaidParserContext _context = new();
    private FlowchartBuilder _flow = null!;
    private ArrayBufferWriter<char> _destination = null!;

    [Params(10, 100)]
    public int Elements { get; set; }

    [GlobalSetup]
    public void Setup() {
        _flow = MermaidDiagram.Flowchart();
        for (int index = 0; index < Elements; index++) {
            string name = "Order service " + index.ToString(CultureInfo.InvariantCulture);
            _flow.Node(name, shape: FlowchartNodeShape.Rounded);
            if (index > 0)
                _flow.Edge(name, "Order service " + (index / 2).ToString(CultureInfo.InvariantCulture), "uses");
        }
        _destination = new ArrayBufferWriter<char>(1 << 16);
    }

    [Benchmark]
    public int Write() {
        _destination.ResetWrittenCount();
        _flow.WriteTo(_destination);
        return _destination.WrittenCount;
    }

    [Benchmark]
    public bool WriteAndParse() {
        Write();
        return _context.Parse(_destination.WrittenSpan).HasErrors;
    }

    [Benchmark(Baseline = true)]
    public string WriteParseAndDraw() => _flow.ToSvg();
}
