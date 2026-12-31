using System.Collections;
using Diagramma.Mermaid;
using Diagramma.Projects;

namespace Diagramma.PowerShell;

/// <summary>Makes a diagram of objects, or with the library's builders.</summary>
[Cmdlet(VerbsCommon.New, "Diagram", HelpUri = "https://x64.se/Diagramma/cmdlets/new-diagram/", DefaultParameterSetName = AutoSet)]
[OutputType(typeof(Diagram))]
public sealed class NewDiagramCommand : DiagramCommand {
    private const string AutoSet = "Auto", ScriptSet = "Script", MapSet = "Map";
    private const int DefaultFirst = 200, DefaultDepth = 3, DefaultValueDepth = 5;
    private static readonly string[] s_map = [nameof(Name), nameof(Label), nameof(From), nameof(To), nameof(Value), nameof(Group), nameof(Start), nameof(Finish)];

    private enum Kind { Rows, Types, Files, Processes, Shape, Values }
    private const string SolutionEndings = ".slnx .sln .csproj .fsproj .vbproj";

    private readonly List<PSObject?> _items = [];
    private MermaidSettings? _settings;
    private Kind? _kind;
    private int _leftOut;

    /// <summary>The type of diagram; types, files and processes have one of their own.</summary>
    [Parameter(Position = 0)]
    public DiagramType Type { get; set; }

    /// <summary>The objects to draw.</summary>
    [Parameter(ValueFromPipeline = true)]
    [AllowNull]
    public PSObject? InputObject { get; set; }

    /// <summary>Runs for each object, which is <c>$_</c>, with the builder of the type as <c>$diagram</c>.</summary>
    [Parameter(Mandatory = true, Position = 1, ParameterSetName = ScriptSet)]
    [ValidateNotNull]
    public ScriptBlock? Process { get; set; }

    /// <summary>Runs before the first object. Without -Type, the builder that it outputs is used.</summary>
    [Parameter(ParameterSetName = ScriptSet)]
    [ValidateNotNull]
    public ScriptBlock? Begin { get; set; }

    /// <summary>Runs after the last object.</summary>
    [Parameter(ParameterSetName = ScriptSet)]
    [ValidateNotNull]
    public ScriptBlock? End { get; set; }

    /// <summary>What an element, slice, task or card is called: a property's name or a script block.</summary>
    [Parameter(ParameterSetName = MapSet)]
    [ValidateNotNull]
    public object? Name { get; set; }

    /// <summary>The text on an element or a link; in a timeline what happened, in a tree view the description.</summary>
    [Parameter(ParameterSetName = MapSet)]
    [ValidateNotNull]
    public object? Label { get; set; }

    /// <summary>The element that a link starts at; the object's own name if this is not given.</summary>
    [Parameter(ParameterSetName = MapSet)]
    [ValidateNotNull]
    public object? From { get; set; }

    /// <summary>The element that a link ends at, or several.</summary>
    [Parameter(ParameterSetName = MapSet)]
    [ValidateNotNull]
    public object? To { get; set; }

    /// <summary>The size of a slice, bar, box or flow.</summary>
    [Parameter(ParameterSetName = MapSet)]
    [ValidateNotNull]
    public object? Value { get; set; }

    /// <summary>The group, section or column; in a mindmap and a tree view, the name of the element above.</summary>
    [Parameter(ParameterSetName = MapSet)]
    [ValidateNotNull]
    public object? Group { get; set; }

    /// <summary>When a task starts.</summary>
    [Parameter(ParameterSetName = MapSet)]
    [ValidateNotNull]
    public object? Start { get; set; }

    /// <summary>When a task ends, or how long it takes.</summary>
    [Parameter(ParameterSetName = MapSet)]
    [ValidateNotNull]
    public object? Finish { get; set; }

    /// <summary>The heading.</summary>
    [Parameter]
    [ValidateNotNullOrEmpty]
    public string? Title { get; set; }

    /// <summary>Where the diagram flows.</summary>
    [Parameter]
    public DiagramDirection Direction { get; set; }

    /// <summary>Settings that go into the diagram's text: a hashtable or MermaidSettings.</summary>
    [Parameter]
    [ValidateNotNull]
    public object? Setting { get; set; }

    /// <summary>How many levels to go down: in folders, in the values of objects, or from type to type.</summary>
    [Parameter]
    [ValidateRange(0, 100)]
    public int Depth { get; set; }

    /// <summary>How many objects to draw at most.</summary>
    [Parameter]
    [ValidateRange(1, int.MaxValue)]
    public int First { get; set; }

    /// <summary>The members or properties to show; wildcards are allowed.</summary>
    [Parameter]
    [SupportsWildcards]
    [ValidateNotNullOrEmpty]
    public string[]? Member { get; set; }

    /// <summary>Shows the NuGet packages of projects too, with their versions.</summary>
    [Parameter]
    public SwitchParameter Package { get; set; }

    /// <summary>Shows hidden files, and members of types that are not public.</summary>
    [Parameter]
    public SwitchParameter Force { get; set; }

    private bool Has(string name) => MyInvocation.BoundParameters.ContainsKey(name);

    private DiagramDirection? Flow => Has(nameof(Direction)) ? Direction : null;

    /// <inheritdoc/>
    protected override void BeginProcessing() => Prepare(() => {
        _settings = (Setting is null ? null : Records.Unwrap(Setting)) switch {
            null => null,
            MermaidSettings settings => settings,
            IDictionary table => (MermaidSettings)Records.With(new MermaidSettings(), table, nameof(Setting)),
            var other => throw new SettingException("InvalidSetting", $"-Setting takes a hashtable or MermaidSettings, not {other.GetType()}.", other),
        };
        if (ParameterSetName == MapSet) {
            if (!Has(nameof(Type)))
                throw new SettingException("NoType", "Say with -Type which diagram to make of the objects, for example -Type Flowchart.");
            Rows.Check(Type, s_map.Where(Has));
        }
        else if (ParameterSetName == ScriptSet && !Has(nameof(Type)) && Begin is null) {
            throw new SettingException("NoType", "Say with -Type which builder $diagram is, or output a builder from -Begin.");
        }
    });

    /// <inheritdoc/>
    protected override void ProcessRecord() {
        if (!Has(nameof(InputObject)) && !MyInvocation.ExpectingInput)
            return;
        if (InputObject?.BaseObject is IEnumerable list and not string and not IDictionary && !MyInvocation.ExpectingInput) {
            foreach (object? item in list)
                Take(item is null ? null : PSObject.AsPSObject(item));
        }
        else {
            Take(InputObject);
        }
    }

    private void Take(PSObject? item) {
        if (item is null && ParameterSetName != ScriptSet) {
            Fail("NoInput", ErrorCategory.InvalidData, "The object is empty ($null).", null);
            return;
        }
        if (ParameterSetName == AutoSet) {
            Kind kind = KindOf(item!);
            if (_kind is null && kind == Kind.Rows && !Has(nameof(Type))) {
                Fail("NoType", ErrorCategory.InvalidType, $"A {TypeNames.Of(item!.BaseObject.GetType())} has no diagram of its own. Say with -Type which one to make, for example 'a', 'b' | New-Diagram -Type Flowchart, or count them first with Group-Object for -Type PieChart.", item);
                return;
            }
            // Texts among objects are entries of the same tree.
            if (kind != _kind && IsTree && kind is Kind.Rows or Kind.Values && _kind is Kind.Rows or Kind.Values)
                _kind = kind = Kind.Values;
            _kind ??= kind;
            if (_kind != kind) {
                Fail("OtherKind", ErrorCategory.InvalidType, $"This is {Names.Clean(item!.BaseObject.GetType().ToString())}, and the diagram is of {_kind switch { Kind.Types => "types", Kind.Files => "files", Kind.Processes => "processes", Kind.Shape => "how objects look", _ => "other objects" }}, as its first object.", item);
                return;
            }
        }
        // Files count what is in the folders too, types what they lead to and shapes the kinds of object, and do it themselves.
        if (_kind is not (Kind.Files or Kind.Types or Kind.Shape) && _items.Count >= Limit) {
            _leftOut++;
            return;
        }
        _items.Add(item);
    }

    private int Limit => Has(nameof(First)) ? First : ParameterSetName == AutoSet && _kind is not Kind.Rows ? DefaultFirst : int.MaxValue;

    private bool IsTree => Has(nameof(Type)) && Type is DiagramType.TreeView or DiagramType.Mindmap;

    /// <summary>What an object is on its own, if the type that was asked for can show that.</summary>
    private Kind KindOf(PSObject item) {
        bool isFree = !Has(nameof(Type)), isShape = isFree || Type is DiagramType.ClassDiagram or DiagramType.EntityDiagram;
        return item.BaseObject switch {
            System.Type when isShape => Kind.Types,
            FileSystemInfo when isFree || Type is DiagramType.TreeView or DiagramType.Treemap => Kind.Files,
            System.Diagnostics.Process when isFree || Type is DiagramType.Flowchart => Kind.Processes,
            _ when (isFree || Type is DiagramType.TreeView or DiagramType.Treemap) && FileTree.FileItem.From(item) is not null => Kind.Files,
            _ when (isFree || Type is DiagramType.Flowchart) && ObjectReader.Is(item, "System.Diagnostics.Process") => Kind.Processes,
            not PSCustomObject when ObjectReader.IsPlain(item.BaseObject) => Kind.Rows,
            _ when isShape => Kind.Shape,
            _ when IsTree => Kind.Values,
            _ => Kind.Rows,
        };
    }

    /// <inheritdoc/>
    protected override void EndProcessing() {
        MermaidBuilder? builder = null;
        if (ParameterSetName == ScriptSet)
            builder = RunScript();
        else if (_items.Count == 0)
            // Every object had its error; with none at all there is nothing to say one about.
            WriteVerbose("There was no object to draw.");
        else
            Prepare(() => builder = Build());
        if (_leftOut > 0)
            WriteWarning($"{_leftOut} more were left out. -First sets how many are drawn.");
        if (builder is not null)
            Try(builder, () => WriteObject(new Diagram(builder.ToMermaid(), Title)));
    }

    private MermaidBuilder? RunScript() {
        MermaidBuilder? builder = null;
        if (Has(nameof(Type)))
            Prepare(() => builder = Builders.Create(Type, Flow, Title, _settings));
        // Without a pipeline the block runs once, to build the diagram alone.
        PSObject?[] items = Has(nameof(InputObject)) || MyInvocation.ExpectingInput ? [.. _items] : [null];
        (MermaidBuilder? made, IReadOnlyList<ErrorRecord> errors, ErrorRecord? fatal) = BuilderScript.Run(SessionState, builder, Begin, Process!, End, items);
        foreach (ErrorRecord error in errors)
            WriteError(error);
        if (fatal is not null)
            ThrowTerminatingError(fatal);
        Prepare(() => {
            if (made is null)
                throw new SettingException("NoBuilder", "-Begin output no builder. End it with one, for example [Diagramma.Mermaid.MermaidDiagram]::C4('Container'), or use -Type.");
            if (builder is null)
                Builders.Finish(made, Title, _settings, default);
        });
        return made;
    }

    private MermaidBuilder? Build() {
        PSObject[] items = [.. _items.Select(item => item!)];
        if (SolutionIn(items) is { } solution)
            return Projects(solution);
        if (Package)
            WriteWarning("-Package is for the projects of a solution, which these are not.");
        switch (_kind) {
            case Kind.Types:
                return Classes(items);
            case Kind.Files:
                return Files(items);
            case Kind.Processes:
                var processes = (FlowchartBuilder)Builders.Create(DiagramType.Flowchart, Flow ?? DiagramDirection.LeftToRight, Title, _settings);
                ProcessTree.Draw(processes, items, Stopped);
                return processes;
            case Kind.Shape:
                return Shape(items);
            case Kind.Values:
                return Values(items);
        }
        if (Type == DiagramType.Json)
            return Builders.Create(Type, Flow, Title, _settings, Json(items));
        Rows.Check(Type, []);
        var failed = new HashSet<PSObject>(ReferenceEqualityComparer.Instance);
        var rows = new Rows(s_map.Where(Has).ToDictionary(name => name, name => (object?)MyInvocation.BoundParameters[name]), (item, work) => {
            Stopped.ThrowIfCancellationRequested();
            try {
                if (!Try(item, work))
                    failed.Add(item);
            }
            catch (RuntimeException exception) when (exception is not PipelineStoppedException) {
                // The user's own script block.
                WriteError(new ErrorRecord(exception.ErrorRecord, exception));
                failed.Add(item);
            }
        }, WriteVerbose);
        MermaidBuilder builder = Builders.Create(Type, Flow, Title, _settings);
        rows.Fill(builder, Type, items);
        foreach (string missing in rows.NotFound)
            WriteWarning(missing);
        // An empty diagram would hide that nothing of what came in is there.
        return failed.Count == items.Length ? null : builder;
    }

    /// <summary>A solution or project on its own, and a folder when a flowchart is asked for, is what its projects refer to.</summary>
    private FileSystemInfo? SolutionIn(PSObject[] items) => ParameterSetName != AutoSet || (Has(nameof(Type)) && Type != DiagramType.Flowchart) ? null : items switch {
        [{ BaseObject: FileInfo file }] when SolutionEndings.Split(' ').Contains(file.Extension, StringComparer.OrdinalIgnoreCase) => file,
        [{ BaseObject: DirectoryInfo folder }] when Has(nameof(Type)) => folder,
        _ => null,
    };

    private FlowchartBuilder? Projects(FileSystemInfo solution) {
        try {
            var graph = ProjectGraph.Read(solution.FullName, Stopped);
            foreach (ProjectProblem problem in graph.Problems)
                WriteWarning(string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{Names.Clean(graph.Relative(problem.File))}({Math.Max(1, problem.Line)}): {Names.Clean(problem.Text)}"));
            FlowchartBuilder chart = graph.ToFlowchart(Package, Flow ?? DiagramDirection.TopToBottom);
            Builders.Finish(chart, Title, _settings, default);
            return chart;
        }
        catch (Exception exception) when (IsFileProblem(exception) || exception is System.Xml.XmlException) {
            WriteError(new ErrorRecord(exception, "NotRead", exception is UnauthorizedAccessException ? ErrorCategory.PermissionDenied : ErrorCategory.ReadError, solution));
            return null;
        }
    }

    private string Json(PSObject[] items) {
        // One text is JSON already.
        if (items.Length == 1 && items[0].BaseObject is string text)
            return text;
        object value = items.Length == 1 ? items[0] : items;
        // PowerShell's own way of writing objects, with what it says of a depth that is not enough.
        var convert = ScriptBlock.Create("param($value, $depth) Microsoft.PowerShell.Utility\\ConvertTo-Json -InputObject $value -Depth $depth -EnumsAsStrings");
        return LanguagePrimitives.ConvertTo<string>(SessionState.InvokeCommand.InvokeScript(SessionState, convert, value, Has(nameof(Depth)) ? Depth : 5)[0]);
    }

    private WildcardPattern[]? Members => Member is null ? null : Array.ConvertAll(Member, member => WildcardPattern.Get(member, WildcardOptions.IgnoreCase | WildcardOptions.CultureInvariant));

    private ObjectReader Reader => new((script, argument) => SessionState.InvokeCommand.InvokeScript(SessionState, ScriptBlock.Create(script), argument), Members, Force);

    private int? Steps => Has(nameof(Depth)) ? Depth : null;

    private MermaidBuilder Classes(PSObject[] items) {
        (Func<System.Reflection.MemberInfo, bool>? shows, bool isAll) = Reader.Choice;
        MermaidBuilder builder = Builders.Create(Has(nameof(Type)) ? Type : DiagramType.ClassDiagram, Flow, Title, _settings);
        IEnumerable<Type> all = TypeGraph.From(items.Select(item => (Type)item.BaseObject), Steps, shows, isAll);
        var types = new List<Type>();
        foreach (Type type in all) {
            Stopped.ThrowIfCancellationRequested();
            if (types.Count < Limit)
                types.Add(type);
            // Enough to say that there are many.
            else if (++_leftOut == 10_000)
                break;
        }
        if (builder is EntityDiagramBuilder entities)
            entities.Types(types, shows, isAll);
        else
            ((ClassDiagramBuilder)builder).Types(types, shows, isAll);
        return builder;
    }

    private MermaidBuilder Shape(PSObject[] items) {
        MermaidBuilder builder = Builders.Create(Has(nameof(Type)) ? Type : DiagramType.ClassDiagram, Flow, Title, _settings);
        var shapes = new Shapes(Reader, builder is EntityDiagramBuilder, Steps, Limit, Stopped);
        shapes.Add(items);
        _leftOut = shapes.LeftOut;
        if (builder is EntityDiagramBuilder entities)
            shapes.Draw(entities);
        else
            shapes.Draw((ClassDiagramBuilder)builder);
        return builder;
    }

    private MermaidBuilder Values(PSObject[] items) {
        var tree = new ValueTree(Reader, Has(nameof(Depth)) ? Depth : DefaultValueDepth, WriteVerbose, Stopped);
        tree.Fill(items);
        _leftOut += tree.LeftOut;
        MermaidBuilder builder = Builders.Create(Type, Flow, Title ?? (Type == DiagramType.Mindmap ? tree.TakeRoot() : null), _settings);
        if (builder is MindmapBuilder mindmap)
            tree.Draw(mindmap);
        else
            tree.Draw((TreeViewBuilder)builder);
        return builder;
    }

    private MermaidBuilder Files(PSObject[] items) {
        // One folder is read; several objects are what somebody chose, and drawn as they are.
        int depth = Has(nameof(Depth)) ? Depth : items is [{ BaseObject: DirectoryInfo }] ? DefaultDepth : 0;
        var tree = new FileTree([.. items.Select(item => FileTree.FileItem.From(item)!.Value)], depth, Has(nameof(First)) ? First : DefaultFirst, Force,
            (folder, exception) => WriteError(new ErrorRecord(exception, "NotRead", exception is UnauthorizedAccessException ? ErrorCategory.PermissionDenied : ErrorCategory.ReadError, folder)), Stopped);
        _leftOut = tree.LeftOut;
        if (tree.Links > 0)
            WriteVerbose($"{tree.Links} links to folders were not followed.");
        MermaidBuilder builder = Builders.Create(Has(nameof(Type)) ? Type : DiagramType.TreeView, Flow, Title, _settings);
        if (builder is TreemapBuilder treemap)
            tree.Draw(treemap);
        else
            tree.Draw((TreeViewBuilder)builder);
        return builder;
    }
}
