using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace Diagramma.Tools;

/// <summary>
/// The API reference as Markdown: a page for each public type of the given assemblies, and an index by task. The texts come from the XML file
/// beside each assembly. The experimental types (<c>DIAGRAMMA001</c>) say so on their page. The same assemblies give the same text on every machine.
/// </summary>
internal sealed partial class ApiReference {
    /// <summary>With more members than this, a page starts with a table of them.</summary>
    private const int TableFrom = 13;

    private const BindingFlags Declared = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;

    private const string SyntaxTrees = "Syntax trees";

    private static readonly string[] BuildersFirst = ["MermaidBuilder", "MermaidBuilderExtensions"];

    /// <summary>The index: what a reader wants to do, the types to start from in their order, and which other types belong there. The first task that takes a type has it.</summary>
    private static readonly (string Title, string Text, string[] First, Func<Type, bool> Others)[] Tasks = [
        ("Draw", "Read the text of a diagram and draw it.",
            ["MermaidDiagram", "PixelScene", "TextScene", "ImageRenderer", "FrameRenderer", "MermaidParserContext", "MermaidDocument", "DiagramType"],
            static type => type.Namespace is "Diagramma.Imaging" or "Diagramma.Rendering" && type.Name is not ("ImageOptions" or "SvgOptions" or "RasterOptions")),
        ("Build diagrams in code", "Make a diagram from your own code and data. `MermaidDiagram` starts each builder.",
            BuildersFirst, static type => (type.Namespace == "Diagramma.Mermaid" && !IsElsewhere(type.Name)) || type.Namespace!.StartsWith("Diagramma.Mermaid.Diagrams.", StringComparison.Ordinal) || type.Name == "DiagramDirection"),
        ("Options and themes", "Set the size, look and limits of a drawing.",
            ["PixelLayoutOptions", "TextLayoutOptions", "DiagramTheme", "SecurityProfile", "MermaidSettings", "ImageOptions", "SvgOptions", "RasterOptions", "MermaidNames"],
            static type => type.Namespace is "Diagramma.Layout" or "Diagramma.Text" || type.Name is "MermaidTheme" or "MermaidCurve" or "MermaidSetting" or "MermaidSettingType"),
        ("Charts", "Draw charts of your numbers.",
            ["ChartModel", "ChartSeries", "ChartAxis", "TimeSeries", "ChartOptions", "ChartView"], static type => type.Namespace == "Diagramma.Charts"),
        ("Compare", "Find what changed between two versions of a diagram.",
            ["DiagramComparison", "DiagramChange"], static type => type.Name is "DiagramChangeKind" or "DiagramPartKind"),
        ("Edit text", "Read and change the text of a diagram, as an editor does. In the package `Diagramma.Editor`.",
            ["DiagramEditor", "DiagramModel", "DiagramEdit", "EditResult", "CompletionList", "CSharpProgram"], static type => type.Namespace == "Diagramma.Editor"),
        ("Errors", "Find out what is wrong in a diagram, and where.",
            ["MermaidException", "Diagnostic", "DiagnosticFix", "DiagnosticFormatter"], static type => type.Namespace == "Diagramma.Mermaid.Syntax"),
        ("Web and data packages", "Diagrams in Markdown, Blazor and Entity Framework Core. Each is a package of its own.",
            ["DiagrammaMarkdigExtensions", "DiagrammaMarkdownOptions", "Diagram", "ModelDiagramExtensions", "ModelDiagramOptions"],
            static _ => true),
        (SyntaxTrees, "What the parser reads out of each type of diagram: `MermaidDocument.Syntax`. They are experimental and can change in any version.",
            [], static _ => true),
    ];

    private static bool IsElsewhere(string name) => Array.Exists(Tasks, task => task.First != BuildersFirst && task.First.Contains(name))
        || name is "MermaidTheme" or "MermaidCurve" or "MermaidSetting" or "MermaidSettingType" or "DiagramChangeKind" or "DiagramPartKind";

    private readonly Dictionary<string, XElement> _docs = [];
    private readonly Dictionary<Type, string> _files = [];
    /// <summary>Where a name of the XML docs is: its page, the heading on it if it has one, and how it is written on another page.</summary>
    private readonly Dictionary<string, (string File, string? Heading, string Own, string Full)> _targets = [];
    private readonly List<(Type Type, MethodInfo Method)> _extensions = [];
    private readonly SortedSet<string> _problems = new(StringComparer.Ordinal);
    private readonly HashSet<string> _assemblies = [];
    private string _page = "";

    /// <summary>The pages by file name, <c>index.md</c> among them.</summary>
    public SortedDictionary<string, string> Pages { get; } = new(StringComparer.Ordinal);

    /// <summary>What a page can't show well: a public member without a text, or a link to something that isn't public.</summary>
    public IReadOnlyCollection<string> Problems => _problems;

    public ApiReference(IEnumerable<Assembly> assemblies) {
        var types = new List<Type>();
        foreach (Assembly assembly in assemblies) {
            _ = _assemblies.Add(assembly.GetName().Name!);
            foreach (XElement member in XDocument.Load(Path.ChangeExtension(assembly.Location, ".xml"), LoadOptions.PreserveWhitespace).Descendants("member"))
                _docs[member.Attribute("name")!.Value] = member;
            types.AddRange(assembly.GetExportedTypes());
        }
        types.Sort(static (a, b) => string.CompareOrdinal(a.FullName, b.FullName));
        foreach (Type type in types) {
            string file = NotInFile().Replace(Name(type).ToLowerInvariant(), "-").TrimEnd('-') + ".md";
            if (file == "index.md" || _files.ContainsValue(file))
                throw new InvalidOperationException($"Two pages are called {file}.");
            _files.Add(type, file);
        }
        foreach (Type type in types)
            FindTargets(type);
        foreach (Type type in types)
            Pages.Add(_files[type], Page(type));
        _page = "index.md";
        Pages.Add(_page, Index(types));
    }

    /// <summary>The id that GitHub and the site give a heading, the first of its text on a page.</summary>
    public static string Anchor(string heading) => NotInAnchor().Replace(heading.ToLowerInvariant(), "").Replace(' ', '-');

    [GeneratedRegex(@"[^\p{L}\p{N}\p{M}_ -]")]
    private static partial Regex NotInAnchor();

    [GeneratedRegex("[^a-z0-9]+")]
    private static partial Regex NotInFile();

    [GeneratedRegex(@"\[(`[^`]*`)\]\([^)]*\)")]
    private static partial Regex LinkedCode();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Blanks();

    /// <summary>The generic parts of a name in the XML docs.</summary>
    [GeneratedRegex(@"\{.*\}|`+\d+")]
    private static partial Regex Generic();

    private static bool IsExperimental(MemberInfo member) => member.IsDefined(typeof(ExperimentalAttribute), false) || (member is Type { DeclaringType: { } outer } && IsExperimental(outer));

    private static bool IsRecord(Type type) => type.GetMethod("PrintMembers", Declared) is { } print && print.IsDefined(typeof(CompilerGeneratedAttribute));

    // ---- What a page has ----

    private sealed record Group(string Heading, string Kind, List<(string Name, List<MemberInfo> Overloads)> Members);

    private List<Group> Groups(Type type) {
        if (type.IsEnum)
            return [];
        var constructors = new List<MemberInfo>();
        var properties = new List<MemberInfo>();
        var methods = new List<MemberInfo>();
        var conversions = new List<MemberInfo>();
        var events = new List<MemberInfo>();
        foreach (MemberInfo member in type.GetMembers(Declared)) {
            // The constructor that the compiler makes when there is none has no text.
            if (!IsSeen(type, member) || (member is ConstructorInfo made && made.GetParameters().Length == 0 && !_docs.ContainsKey(Id(made))))
                continue;
            (member switch {
                ConstructorInfo => constructors,
                MethodInfo { IsSpecialName: true } => conversions,
                MethodInfo => methods,
                EventInfo => events,
                _ => properties,
            }).Add(member);
        }
        return [.. new[] {
            Made("Constructors", "Constructor", constructors), Made("Properties", "Property", properties), Made("Methods", "Method", methods),
            Made("Events", "Event", events), Made("Conversions", "Conversion", conversions),
        }.Where(static group => group.Members.Count > 0)];

        static Group Made(string heading, string kind, List<MemberInfo> members) {
            return new(heading, kind, [.. members.GroupBy(MemberName, StringComparer.Ordinal)
            .OrderBy(static named => named.Key, StringComparer.OrdinalIgnoreCase).ThenBy(static named => named.Key, StringComparer.Ordinal)
            .Select(static named => (named.Key, named.OrderBy(static member => Parameters(member).Length)
                // The text of a diagram before a document that was read, and a span before the array for languages without spans.
                .ThenBy(static member => Parameters(member) is [{ } first, ..] && first.ParameterType != typeof(string))
                .ThenBy(static member => Parameters(member) is [.., { } last] && last.IsDefined(typeof(ParamArrayAttribute))).ThenBy(Id, StringComparer.Ordinal).ToList()))]);
        }
    }

    private static bool HasTable(List<Group> groups) => groups.Sum(static group => group.Members.Count) >= TableFrom;

    /// <summary>Public and written by hand: not what the compiler makes for a record, nor the parts of a property.</summary>
    private static bool IsSeen(Type type, MemberInfo member) => member switch {
        ConstructorInfo constructor => IsOpen(constructor) && !constructor.IsStatic && !constructor.IsDefined(typeof(CompilerGeneratedAttribute))
            && !(constructor.GetParameters() is [{ } only] && only.ParameterType == type && IsRecord(type)),
        MethodInfo method => IsOpen(method) && !method.IsDefined(typeof(CompilerGeneratedAttribute))
            && (!method.IsSpecialName || method.Name is "op_Implicit" or "op_Explicit") && method.Name is not ("Equals" or "GetHashCode" or "Finalize"),
        PropertyInfo property => (property.GetMethod ?? property.SetMethod) is { } part && IsOpen(part) && property.Name != "EqualityContract",
        FieldInfo field => field.IsPublic,
        EventInfo named => named.AddMethod is { } part && IsOpen(part),
        _ => false,
    };

    private static bool IsOpen(MethodBase method) => method.IsPublic || (method.IsFamily && !method.DeclaringType!.IsSealed);

    private static ParameterInfo[] Parameters(MemberInfo member) => member switch {
        MethodBase method => method.GetParameters(),
        PropertyInfo property => property.GetIndexParameters(),
        _ => [],
    };

    private static string MemberName(MemberInfo member) => member switch {
        ConstructorInfo => "new " + Name(member.DeclaringType!),
        MethodInfo { IsSpecialName: true } conversion => conversion.ReturnType == conversion.DeclaringType
            ? "From " + Name(conversion.GetParameters()[0].ParameterType) : "To " + Name(conversion.ReturnType),
        PropertyInfo property when property.GetIndexParameters().Length > 0 => "this[]",
        _ => member.Name,
    };

    private void FindTargets(Type type) {
        string file = _files[type], name = Name(type);
        _targets.Add(Id(type), (file, null, name, name));
        if (type.IsEnum) {
            foreach (FieldInfo value in type.GetFields(BindingFlags.Public | BindingFlags.Static))
                _targets.Add(Id(value), (file, "Values", value.Name, $"{name}.{value.Name}"));
        }
        // The headings of the page in their order: one that comes again gets a number.
        var seen = new Dictionary<string, int> { [Anchor(name)] = 0 };
        List<Group> groups = Groups(type);
        XElement? doc = Doc(type);
        if (doc?.Element("example") is not null)
            _ = Taken("Example");
        if (doc?.Element("remarks") is not null)
            _ = Taken("Remarks");
        if (HasTable(groups))
            _ = Taken("Members");
        foreach (Group group in groups) {
            _ = Taken(group.Heading);
            foreach ((string member, List<MemberInfo> overloads) in group.Members) {
                string anchor = Taken(member);
                foreach (MemberInfo overload in overloads) {
                    string own = group.Kind is "Constructor" or "Conversion" ? name : member;
                    if (overloads.Count > 1)
                        own += $"({string.Join(", ", Parameters(overload).Select(static parameter => Name(parameter.ParameterType)))})";
                    _targets.Add(Id(overload), (file, anchor, own, group.Kind is "Constructor" or "Conversion" ? name : $"{name}.{member}"));
                }
            }
        }
        if (type is { IsAbstract: true, IsSealed: true })
            _extensions.AddRange(type.GetMethods(Declared).Where(method => method.IsDefined(typeof(ExtensionAttribute)) && IsSeen(type, method)).Select(method => (type, method)));

        string Taken(string heading) {
            string anchor = Anchor(heading);
            if (seen.TryAdd(anchor, 0))
                return anchor;
            string next;
            do
                next = $"{anchor}-{++seen[anchor]}";
            while (!seen.TryAdd(next, 0));
            return next;
        }
    }

    // ---- The pages ----

    private string Page(Type type) {
        _page = _files[type];
        var text = new StringBuilder();
        List<Group> groups = Groups(type);
        XElement? doc = Doc(type);
        Block(text, "# " + Escaped(Name(type)));
        Block(text, $"Package `{type.Assembly.GetName().Name}`, namespace `{type.Namespace}`");
        if (IsExperimental(type))
            Block(text, "> Experimental (`DIAGRAMMA001`): it can change in any version. To use it, switch that warning off in your project.");
        Texts(text, doc?.Element("summary"));
        Fence(text, Declaration(type));
        if (doc?.Element("summary") is null)
            _ = _problems.Add($"{Id(type)}: no summary");
        if (doc?.Element("example") is { } example) {
            Block(text, "## Example");
            Example(text, example);
        }
        if (doc?.Element("remarks") is { } remarks) {
            Block(text, "## Remarks");
            Texts(text, remarks);
        }
        if (type.IsEnum) {
            Block(text, "## Values");
            FieldInfo[] values = [.. type.GetFields(BindingFlags.Public | BindingFlags.Static)
                .OrderBy(static value => Convert.ToDecimal(value.GetRawConstantValue(), CultureInfo.InvariantCulture)).ThenBy(static value => value.Name, StringComparer.Ordinal)];
            _ = text.Append("| Value | Meaning |\n| --- | --- |\n");
            foreach (FieldInfo value in values)
                _ = text.Append(CultureInfo.InvariantCulture, $"| `{value.Name}` | {Cell(Paragraphs(Summary(value)))} |\n");
            _ = text.Append('\n');
        }
        if (HasTable(groups)) {
            Block(text, "## Members");
            _ = text.Append("| Name | What it is |\n| --- | --- |\n");
            foreach ((_, List<MemberInfo> overloads) in groups.SelectMany(static group => group.Members))
                _ = text.Append(CultureInfo.InvariantCulture, $"| {Link(Id(overloads[0]), MemberName(overloads[0]))} | {Cell([FirstSentence(Paragraphs(Summary(overloads[0])))])} |\n");
            _ = text.Append('\n');
        }
        Inherited(text, type);
        foreach (Group group in groups) {
            Block(text, "## " + group.Heading);
            foreach ((string name, List<MemberInfo> overloads) in group.Members) {
                Block(text, "### " + Escaped(name));
                foreach (MemberInfo member in overloads)
                    Member(text, type, member);
            }
        }
        return text.ToString().TrimEnd('\n') + "\n";
    }

    /// <summary>The members of the types before it, and the extension methods that take it: their names, with links.</summary>
    private void Inherited(StringBuilder text, Type type) {
        int start = text.Length;
        for (Type? before = type.BaseType; before is not null && _files.ContainsKey(before); before = before.BaseType) {
            string[] names = [.. Groups(before).Where(static group => group.Kind is not ("Constructor" or "Conversion")).SelectMany(static group => group.Members)
                .Select(member => Link(Id(member.Overloads[0]), member.Name))];
            if (names.Length > 0)
                Block(text, $"From {Link(Id(before))}: {string.Join(", ", names)}.");
        }
        foreach (IGrouping<Type, (Type Type, MethodInfo Method)> group in _extensions.Where(item => Takes(item.Method, type)).GroupBy(static item => item.Type)) {
            IEnumerable<string> names = group.Select(static item => item.Method).DistinctBy(static method => method.Name)
                .OrderBy(static method => method.Name, StringComparer.Ordinal).Select(method => Link(Id(method), method.Name));
            Block(text, $"Extension methods of {Link(Id(group.Key))}: {string.Join(", ", names)}.");
        }
        if (text.Length > start)
            _ = text.Insert(start, "## From other types\n\n");

        static bool Takes(MethodInfo method, Type type) {
            Type first = method.GetParameters()[0].ParameterType;
            return first.IsGenericParameter ? first.GetGenericParameterConstraints() is { Length: > 0 } limits && Array.TrueForAll(limits, limit => limit.IsAssignableFrom(type))
                : first.IsAssignableFrom(type) && first != typeof(object);
        }
    }

    private void Member(StringBuilder text, Type type, MemberInfo member) {
        XElement? doc = Doc(member);
        Fence(text, Signature(member));
        if (IsExperimental(member) && !IsExperimental(type))
            Block(text, "Experimental (`DIAGRAMMA001`): it can change in any version.");
        // The compiler gives the constructor in a record's first line the text of the record.
        if (member is ConstructorInfo && doc is not null && doc.Element("summary")?.Value == Doc(type)?.Element("summary")?.Value)
            doc = new XElement("member", doc.Elements().Where(static element => element.Name.LocalName is not ("summary" or "remarks" or "example")));
        else if (doc?.Element("summary") is null)
            _ = _problems.Add($"{Id(member)}: no summary");
        Texts(text, doc?.Element("summary"));
        Texts(text, doc?.Element("remarks"));
        if (doc is null)
            return;
        string[] parameters = [.. doc.Elements("typeparam").Concat(doc.Elements("param")).Select(element => $"- `{element.Attribute("name")!.Value}`: {OneParagraph(element)}\n")];
        if (parameters.Length > 0) {
            Block(text, "**Parameters**");
            Block(text, string.Concat(parameters).TrimEnd('\n'));
        }
        if (doc.Element("returns") is { } returns)
            Block(text, $"**Returns** {OneParagraph(returns)}");
        string[] exceptions = [.. doc.Elements("exception").Select(element => $"- {Link(element.Attribute("cref")!.Value)}: {OneParagraph(element)}\n")];
        if (exceptions.Length > 0) {
            Block(text, "**Throws**");
            Block(text, string.Concat(exceptions).TrimEnd('\n'));
        }
        if (doc.Element("example") is { } example) {
            Block(text, "**Example**");
            Example(text, example);
        }
    }

    private string Index(List<Type> types) {
        var text = new StringBuilder();
        Block(text, "# API reference");
        Block(text, "Every public type of the Diagramma packages, by what you want to do. The types to start from come first.");
        var left = new List<Type>(types);
        foreach ((string title, string about, string[] first, Func<Type, bool> rest) in Tasks) {
            List<Type> starts = [.. first.Select(name => left.Find(type => Name(type) == name)).OfType<Type>()];
            _ = left.RemoveAll(starts.Contains);
            if (first == BuildersFirst)
                starts.AddRange(left.Where(static type => type.BaseType?.Name == "MermaidBuilder"));
            _ = left.RemoveAll(starts.Contains);
            // The syntax trees are last, whichever task has their namespace.
            List<Type> others = left.FindAll(type => rest(type) && (title == SyntaxTrees || !IsExperimental(type)));
            _ = left.RemoveAll(others.Contains);
            if (starts.Count + others.Count == 0)
                continue;
            Block(text, "## " + title);
            Block(text, about);
            if (starts.Count > 0)
                Block(text, string.Join('\n', starts.Select(type => $"- {Link(Id(type))}: {LinkedCode().Replace(FirstSentence(Paragraphs(Summary(type))), "$1")}")));
            if (others.Count > 0)
                Block(text, $"{(starts.Count > 0 ? "Used with them: " : "")}{string.Join(", ", others.OrderBy(Name, StringComparer.Ordinal).Select(type => Link(Id(type))))}.");
        }
        return text.ToString().TrimEnd('\n') + "\n";
    }

    // ---- C# ----

    private static readonly Dictionary<Type, string> Keywords = new() {
        [typeof(bool)] = "bool",
        [typeof(byte)] = "byte",
        [typeof(sbyte)] = "sbyte",
        [typeof(short)] = "short",
        [typeof(ushort)] = "ushort",
        [typeof(int)] = "int",
        [typeof(uint)] = "uint",
        [typeof(long)] = "long",
        [typeof(ulong)] = "ulong",
        [typeof(float)] = "float",
        [typeof(double)] = "double",
        [typeof(decimal)] = "decimal",
        [typeof(char)] = "char",
        [typeof(string)] = "string",
        [typeof(object)] = "object",
        [typeof(void)] = "void",
        [typeof(nint)] = "nint",
        [typeof(nuint)] = "nuint",
    };

    private static string Name(Type type) => Written(type, null, null);

    /// <summary>A type as C# writes it, with the marks for null and the names of a tuple's parts.</summary>
    private static string Written(Type type, NullabilityInfo? nulls, Queue<string?>? tupleNames) {
        if (type.IsByRef)
            return Written(type.GetElementType()!, nulls?.ElementType ?? nulls, tupleNames);
        if (Nullable.GetUnderlyingType(type) is { } value)
            return Written(value, nulls is { GenericTypeArguments: [{ } inside] } ? inside : nulls, tupleNames) + "?";
        // A type parameter without a limit reads as one that can be null, also without a mark.
        string mark = !type.IsValueType && !type.IsGenericParameter && nulls is not null && (nulls.ReadState == NullabilityState.Nullable || nulls.WriteState == NullabilityState.Nullable) ? "?" : "";
        if (type.IsArray)
            return $"{Written(type.GetElementType()!, nulls?.ElementType, tupleNames)}[{new string(',', type.GetArrayRank() - 1)}]{mark}";
        if (type.IsPointer)
            return Written(type.GetElementType()!, null, null) + "*";
        if (Keywords.TryGetValue(type, out string? keyword))
            return keyword + mark;
        Type[] arguments = type.GetGenericArguments();
        string outer = "";
        if (type is { IsNested: true, IsGenericParameter: false, DeclaringType: { } around }) {
            // It has the arguments of the type around it first.
            Type[] first = arguments[..around.GetGenericArguments().Length];
            outer = Written(first.Length > 0 ? around.MakeGenericType(first) : around, null, null) + ".";
            arguments = arguments[first.Length..];
        }
        if (arguments.Length == 0)
            return outer + type.Name + mark;
        if (type.FullName?.StartsWith("System.ValueTuple`", StringComparison.Ordinal) == true) {
            string?[] names = [.. arguments.Select(_ => tupleNames is { Count: > 0 } ? tupleNames.Dequeue() : null)];
            return $"({string.Join(", ", arguments.Select((argument, index) => Written(argument, Inside(index), tupleNames) + (names[index] is { } name ? " " + name : "")))}){mark}";
        }
        return $"{outer}{type.Name[..type.Name.IndexOf('`', StringComparison.Ordinal)]}<{string.Join(", ", arguments.Select((argument, index) => Written(argument, Inside(index), tupleNames)))}>{mark}";

        NullabilityInfo? Inside(int index) {
            return nulls is not null && nulls.GenericTypeArguments.Length > index ? nulls.GenericTypeArguments[index] : null;
        }
    }

    private static Queue<string?>? TupleNames(ICustomAttributeProvider member) =>
        member.GetCustomAttributes(typeof(TupleElementNamesAttribute), false) is [TupleElementNamesAttribute names] ? new(names.TransformNames) : null;

    private static string Declaration(Type type) {
        var text = new StringBuilder();
        if (type.IsEnum)
            return $"{(type.IsDefined(typeof(FlagsAttribute)) ? "[Flags]\n" : "")}public enum {Name(type)}";
        bool record = IsRecord(type);
        _ = text.Append("public ");
        if (type.IsInterface) {
            _ = text.Append("interface ");
        }
        else if (type.IsValueType) {
            _ = text.Append(type.IsDefined(typeof(IsReadOnlyAttribute)) ? "readonly " : "").Append(type.IsByRefLike ? "ref " : "").Append(record ? "record struct " : "struct ");
        }
        else {
            _ = text.Append(type switch { { IsAbstract: true, IsSealed: true } => "static ", { IsAbstract: true } => "abstract ", { IsSealed: true } => "sealed ", _ => "" })
                .Append(record ? "record " : "class ");
        }
        _ = text.Append(Name(type));
        Type[] all = type.GetInterfaces();
        IEnumerable<Type> before = all.Except(type.BaseType?.GetInterfaces() ?? []).Except(all.SelectMany(static item => item.GetInterfaces()))
            .Where(item => item.IsPublic && !(record && item.IsGenericType && item.GetGenericTypeDefinition() == typeof(IEquatable<>)))
            .OrderBy(Name, StringComparer.Ordinal);
        if (type.BaseType is { } parent && parent != typeof(object) && parent != typeof(ValueType))
            before = before.Prepend(parent);
        string[] names = [.. before.Select(Name)];
        return names.Length == 0 ? text.ToString() : text.Append(" : ").AppendJoin(", ", names).ToString();
    }

    private static string Signature(MemberInfo member) {
        var nulls = new NullabilityInfoContext();
        bool inside = member.DeclaringType!.IsInterface;
        switch (member) {
            case ConstructorInfo constructor:
                return Called(Access(constructor) + Name(member.DeclaringType!), constructor.GetParameters(), "");
            case MethodInfo { IsSpecialName: true } conversion:
                return Called($"public static {(conversion.Name == "op_Implicit" ? "implicit" : "explicit")} operator {Result(conversion)}", conversion.GetParameters(), "");
            case MethodInfo method: {
                Type[] generics = method.GetGenericArguments();
                string name = method.Name + (generics.Length == 0 ? "" : $"<{string.Join(", ", generics.Select(static type => type.Name))}>");
                return Called($"{Access(method)}{Kind(method)}{Result(method)} {name}", method.GetParameters(), string.Concat(generics.Select(Limits)));
            }
            case PropertyInfo property: {
                MethodInfo part = (property.GetMethod ?? property.SetMethod)!;
                bool read = property.GetMethod is { } get && IsOpen(get), write = property.SetMethod is { } set && IsOpen(set);
                string setter = write && property.SetMethod!.ReturnParameter.GetRequiredCustomModifiers().Contains(typeof(IsExternalInit)) ? "init; " : "set; ";
                string type = (property.PropertyType.IsByRef ? "ref readonly " : "") + Written(property.PropertyType, nulls.Create(property), TupleNames(property));
                string name = property.GetIndexParameters() is { Length: > 0 } index ? $"this[{string.Join(", ", index.Select(Parameter))}]" : property.Name;
                return $"{Access(part)}{Kind(part)}{(property.IsDefined(typeof(RequiredMemberAttribute)) ? "required " : "")}{type} {name} {{ {(read ? "get; " : "")}{(write ? setter : "")}}}{Default(property)}";
            }
            case FieldInfo field:
                return $"public {(field.IsLiteral ? "const " : (field.IsStatic ? "static " : "") + (field.IsInitOnly ? "readonly " : ""))}{Written(field.FieldType, nulls.Create(field), TupleNames(field))} {field.Name}"
                    + (field.IsLiteral ? " = " + Value(field.FieldType, field.GetRawConstantValue()) : "");
            case EventInfo named:
                return $"{Access(named.AddMethod!)}{Kind(named.AddMethod!)}event {Written(named.EventHandlerType!, nulls.Create(named), null)} {named.Name}";
            default:
                throw new InvalidOperationException(member.ToString());
        }

        string Access(MethodBase method) {
            return inside ? "" : method.IsPublic ? "public " : "protected ";
        }

        string Kind(MethodInfo method) {
            return method.IsStatic ? inside && method.IsAbstract ? "static abstract " : "static " : inside ? ""
                    : method.GetBaseDefinition() != method ? "override " : method.IsAbstract ? "abstract " : method is { IsVirtual: true, IsFinal: false } ? "virtual " : "";
        }

        string Result(MethodInfo method) {
            return (method.ReturnType.IsByRef ? method.ReturnParameter.IsDefined(typeof(IsReadOnlyAttribute)) ? "ref readonly " : "ref " : "")
                    + Written(method.ReturnType, nulls.Create(method.ReturnParameter), TupleNames(method.ReturnParameter));
        }

        // One line while it is short, else a line for each parameter.
        string Called(string start, ParameterInfo[] parameters, string end) {
            string[] written = [.. parameters.Select(Parameter)];
            if (member.IsDefined(typeof(ExtensionAttribute)))
                written[0] = "this " + written[0];
            string line = $"{start}({string.Join(", ", written)}){end}";
            return line.Length <= 100 || written.Length < 2 ? line : $"{start}(\n    {string.Join(",\n    ", written)}){end}";
        }

        string Parameter(ParameterInfo parameter) {
            string way = !parameter.ParameterType.IsByRef ? "" : parameter.IsOut ? "out " : parameter.IsDefined(typeof(RequiresLocationAttribute)) ? "ref readonly " : parameter.IsIn ? "in " : "ref ";
            string many = parameter.IsDefined(typeof(ParamArrayAttribute)) || parameter.IsDefined(typeof(ParamCollectionAttribute)) ? "params " : "";
            string without = parameter.HasDefaultValue ? " = " + Value(parameter.ParameterType, parameter.RawDefaultValue) : "";
            return $"{many}{way}{Written(parameter.ParameterType, nulls.Create(parameter), TupleNames(parameter))} {parameter.Name}{without}";
        }
    }

    /// <summary>What a property of an options record is when nobody sets it; nothing for null and for what takes more than a value to write.</summary>
    private static string Default(PropertyInfo property) {
        Type type = property.DeclaringType!;
        if (!IsRecord(type) || property.SetMethod is not { IsPublic: true, IsStatic: false } || type.GetConstructors().Any(static constructor => constructor.GetParameters().Length > 0)
            || (!type.IsValueType && type.GetConstructor(Type.EmptyTypes) is null) || property.IsDefined(typeof(RequiredMemberAttribute))) {
            return "";
        }

        object? value = property.GetValue(Activator.CreateInstance(type));
        return value is bool or Enum or string or int or long or float or double ? $" = {Value(value.GetType(), value is Enum ? Convert.ToInt64(value, CultureInfo.InvariantCulture) : value)};" : "";
    }

    /// <summary>The <c>where</c> of a type parameter.</summary>
    private static string Limits(Type parameter) {
        GenericParameterAttributes flags = parameter.GenericParameterAttributes;
        bool value = flags.HasFlag(GenericParameterAttributes.NotNullableValueTypeConstraint);
        string[] limits = [
            .. value ? ["struct"] : flags.HasFlag(GenericParameterAttributes.ReferenceTypeConstraint) ? ["class"] : Array.Empty<string>(),
            .. parameter.GetGenericParameterConstraints().Where(static type => type != typeof(ValueType)).Select(Name),
            .. !value && flags.HasFlag(GenericParameterAttributes.DefaultConstructorConstraint) ? ["new()"] : Array.Empty<string>(),
        ];
        return limits.Length == 0 ? "" : $"\n    where {parameter.Name} : {string.Join(", ", limits)}";
    }

    private static string Value(Type type, object? value) {
        if (value is null)
            return type.IsValueType && Nullable.GetUnderlyingType(type) is null ? "default" : "null";
        type = Nullable.GetUnderlyingType(type) ?? type;
        if (type.IsEnum) {
            object member = Enum.ToObject(type, value);
            string names = member.ToString()!;
            return char.IsAsciiLetter(names[0]) ? string.Join(" | ", names.Split(", ").Select(name => $"{type.Name}.{name}")) : $"({type.Name}){names}";
        }
        return value switch {
            bool flag => flag ? "true" : "false",
            string text => $"\"{text.Replace("\\", "\\\\", StringComparison.Ordinal).Replace("\"", "\\\"", StringComparison.Ordinal).Replace("\n", "\\n", StringComparison.Ordinal)}\"",
            char letter => letter == '\0' ? "'\\0'" : $"'{letter}'",
            float number => float.IsPositiveInfinity(number) ? "float.PositiveInfinity" : float.IsNaN(number) ? "float.NaN" : number.ToString(CultureInfo.InvariantCulture) + "f",
            double number => double.IsPositiveInfinity(number) ? "double.PositiveInfinity" : double.IsNaN(number) ? "double.NaN" : number.ToString(CultureInfo.InvariantCulture),
            IFormattable number => number.ToString(null, CultureInfo.InvariantCulture),
            _ => throw new InvalidOperationException($"No C# for {value}"),
        };
    }

    // ---- The names in the XML docs ----

    private static string Id(MemberInfo member) {
        if (member is Type type)
            return "T:" + Full(type);
        string start = Full(member.DeclaringType!) + ".";
        return member switch {
            ConstructorInfo constructor => $"M:{start}#ctor{Taken(constructor.GetParameters())}",
            MethodInfo method => $"M:{start}{method.Name}{(method.IsGenericMethod ? $"``{method.GetGenericArguments().Length}" : "")}{Taken(method.GetParameters())}"
                + (method.Name is "op_Implicit" or "op_Explicit" ? "~" + Full(method.ReturnType) : ""),
            PropertyInfo property => $"P:{start}{property.Name}{Taken(property.GetIndexParameters())}",
            FieldInfo => $"F:{start}{member.Name}",
            EventInfo => $"E:{start}{member.Name}",
            _ => throw new InvalidOperationException(member.ToString()),
        };

        static string Taken(ParameterInfo[] parameters) {
            return parameters.Length == 0 ? "" : $"({string.Join(',', parameters.Select(static parameter => Full(parameter.ParameterType)))})";
        }
    }

    private static string Full(Type type) {
        if (type.IsByRef)
            return Full(type.GetElementType()!) + "@";
        if (type.IsPointer)
            return Full(type.GetElementType()!) + "*";
        if (type.IsArray)
            return $"{Full(type.GetElementType()!)}[{string.Join(',', Enumerable.Repeat(type.GetArrayRank() > 1 ? "0:" : "", type.GetArrayRank()))}]";
        if (type.IsGenericParameter)
            return (type.DeclaringMethod is null ? "`" : "``") + type.GenericParameterPosition.ToString(CultureInfo.InvariantCulture);
        string name = (type.IsNested ? Full(type.DeclaringType!) : type.Namespace) + "." + type.Name;
        return type is { IsGenericType: true, IsGenericTypeDefinition: false }
            ? $"{name[..name.LastIndexOf('`')]}{{{string.Join(',', type.GetGenericArguments().Select(Full))}}}" : name;
    }

    /// <summary>The docs of a member; for one that takes them over, those of the member that it is made after.</summary>
    private XElement? Doc(MemberInfo member) {
        if (!_docs.TryGetValue(Id(member), out XElement? doc))
            return null;
        if (doc.Element("inheritdoc") is not { } from)
            return doc;
        XElement? taken = from.Attribute("cref") is { } cref ? _docs.GetValueOrDefault(cref.Value) : Before(member).Select(Doc).FirstOrDefault(static found => found is not null);
        // What the member says itself wins.
        return taken is null ? doc : new XElement("member", doc.Elements().Where(static element => element.Name != "inheritdoc"),
            taken.Elements().Where(element => element.Name.LocalName is "param" or "exception" or "typeparam"
                ? !doc.Elements(element.Name).Any(own => (own.Attribute("name") ?? own.Attribute("cref"))?.Value == (element.Attribute("name") ?? element.Attribute("cref"))?.Value)
                : doc.Element(element.Name) is null));
    }

    /// <summary>What a member overrides or does for an interface.</summary>
    private static IEnumerable<MemberInfo> Before(MemberInfo member) {
        Type type = member as Type ?? member.DeclaringType!;
        IEnumerable<Type> before = type.IsInterface ? type.GetInterfaces() : [.. type.BaseType is { } parent ? [parent] : Type.EmptyTypes, .. type.GetInterfaces()];
        // The docs are at the type as it is written: List<T>, not List<int>.
        before = before.Select(static item => item.IsGenericType ? item.GetGenericTypeDefinition() : item);
        if (member is Type)
            return before;
        string end = Id(member)[(Id(type).Length + 1)..];
        return before.SelectMany(static item => item.GetMembers(Declared)).Where(item => item.MemberType == member.MemberType && Id(item)[(Id(item.DeclaringType!).Length + 1)..] == end);
    }

    private XElement? Summary(MemberInfo member) {
        XElement? summary = Doc(member)?.Element("summary");
        if (summary is null)
            _ = _problems.Add($"{Id(member)}: no summary");
        return summary;
    }

    // ---- Markdown ----

    private static void Block(StringBuilder text, string block) => text.Append(block).Append("\n\n");

    private static void Fence(StringBuilder text, string code, string language = "csharp") => Block(text, $"```{language}\n{code}\n```");

    private void Example(StringBuilder text, XElement example) {
        foreach (XElement element in example.Elements()) {
            if (element.Name != "code") {
                Block(text, OneParagraph(element));
                continue;
            }
            string code = Code(element);
            Fence(text, code, code[0] is '<' or '@' ? "razor" : "csharp");
        }
    }

    /// <summary>The lines of a <c>code</c> without the indent that they have in common.</summary>
    private static string Code(XElement element) {
        string[] lines = element.Value.ReplaceLineEndings("\n").Trim('\n').TrimEnd().Split('\n');
        int indent = lines.Where(static line => line.Trim().Length > 0).Min(static line => line.Length - line.TrimStart().Length);
        return string.Join('\n', lines.Select(line => line.Trim().Length == 0 ? "" : line[indent..]));
    }

    private void Texts(StringBuilder text, XElement? element) {
        foreach (string paragraph in Paragraphs(element))
            Block(text, paragraph);
    }

    private string OneParagraph(XElement element) => string.Join(' ', Paragraphs(element));

    private static string Cell(IEnumerable<string> paragraphs) => string.Join(' ', paragraphs).Replace("|", "\\|", StringComparison.Ordinal).Replace("\\\\|", "\\|", StringComparison.Ordinal);

    private List<string> Paragraphs(XElement? element) {
        var paragraphs = new List<string>();
        var line = new StringBuilder();
        foreach (XNode node in element?.Nodes() ?? []) {
            if (node is XElement { Name.LocalName: "para" or "list" or "code" } block) {
                End();
                switch (block.Name.LocalName) {
                    case "para":
                        paragraphs.AddRange(Paragraphs(block));
                        break;
                    case "code":
                        paragraphs.Add($"```text\n{Code(block)}\n```");
                        break;
                    default:
                        paragraphs.Add(string.Join('\n', block.Elements("item").Select(item => "- " + string.Join(": ", item.HasElements && item.Elements().All(static part => part.Name.LocalName is "term" or "description")
                            ? item.Elements().Select(OneParagraph) : [OneParagraph(item)]))));
                        break;
                }
            }
            else {
                _ = line.Append(Inline(node));
            }
        }
        End();
        return paragraphs;

        void End() {
            string text = Blanks().Replace(line.ToString(), " ").Trim();
            _ = line.Clear();
            if (text.Length > 0)
                paragraphs.Add(text[0] is '#' or '+' or '-' or '=' || (char.IsAsciiDigit(text[0]) && ListNumber().IsMatch(text)) ? AtStart(text) : text);
        }

        static string AtStart(string text) {
            return char.IsAsciiDigit(text[0]) ? ListNumber().Replace(text, "$1\\$2") : "\\" + text;
        }
    }

    [GeneratedRegex(@"^(\d+)([.)])(?= )")]
    private static partial Regex ListNumber();

    /// <summary>A page of the guide, which is a folder up on the site.</summary>
    [GeneratedRegex(@"docs/guide/([\w-]+)\.md")]
    private static partial Regex GuidePage();

    private string Inline(XNode node) {
        if (node is XText plain)
            return GuidePage().Replace(Escaped(plain.Value), "[the guide](../$1.md)");
        if (node is not XElement element)
            return "";
        switch (element.Name.LocalName) {
            case "c":
                return Coded(Blanks().Replace(element.Value, " "));
            case "paramref" or "typeparamref":
                return Coded(element.Attribute("name")!.Value);
            case "b":
                return $"**{string.Concat(element.Nodes().Select(Inline))}**";
            case "i":
                return $"*{string.Concat(element.Nodes().Select(Inline))}*";
            case "see" or "seealso":
                if (element.Attribute("cref") is { } cref)
                    return Link(cref.Value, element.IsEmpty ? null : Blanks().Replace(element.Value, " "));
                if (element.Attribute("langword") is { } word)
                    return Coded(word.Value);
                string address = element.Attribute("href")!.Value;
                return $"[{(element.IsEmpty ? address : string.Concat(element.Nodes().Select(Inline)))}]({address})";
            default:
                throw new InvalidOperationException($"{_page}: no Markdown for <{element.Name}>.");
        }
    }

    private static string Coded(string code) {
        string ticks = "`";
        while (code.Contains(ticks, StringComparison.Ordinal))
            ticks += "`";
        // Between longer marks, and around a blank at an end, a blank more on each side is not shown.
        string pad = ticks.Length > 1 || (code.Length > 0 && code[0] == ' ' && code[^1] == ' ' && code.Trim().Length > 0) ? " " : "";
        return ticks + pad + code + pad + ticks;
    }

    /// <summary>Text with a backslash before what Markdown or HTML would read as a mark.</summary>
    private static string Escaped(string text) => Marks().Replace(text, @"\$0");

    [GeneratedRegex(@"[\\`*\[\]<>|~]|(?<![\p{L}\p{N}])_|_(?![\p{L}\p{N}])|&(?=[#\w])|(?<=-)-")]
    private static partial Regex Marks();

    /// <summary>A link to what an id of the XML docs names, or its name as code when it has no page.</summary>
    private string Link(string id, string? text = null) {
        if (_targets.TryGetValue(id, out (string File, string? Heading, string Own, string Full) target)) {
            string place = (target.File == _page ? "" : target.File) + (target.Heading is { } heading ? "#" + Anchor(heading) : "");
            string shown = Coded(text ?? (target.File == _page ? target.Own : target.Full));
            return place.Length == 0 ? shown : $"[{shown}]({place})";
        }
        string name = Generic().Replace(id[2..].Split('(')[0], "").Replace(".#ctor", "", StringComparison.Ordinal);
        string[] parts = name.Split('.');
        if (id[0] == '!' || (_docs.ContainsKey(id) && !IsPublic(id)))
            _ = _problems.Add($"{_page}: {name} is not public");
        return Coded(text ?? (id[0] == 'T' || id.Contains("#ctor", StringComparison.Ordinal) || parts.Length < 2 ? parts[^1] : $"{parts[^2]}.{parts[^1]}"));
    }

    /// <summary>Whether users can reach what has no page: an experimental type, or a member of one.</summary>
    private bool IsPublic(string id) {
        string name = id[2..].Split('(')[0];
        for (int end = name.Length; end > 0; end = name.LastIndexOf('.', end - 1)) {
            foreach (string assembly in _assemblies) {
                if (Assembly.Load(assembly).GetType(name[..end]) is { } type)
                    return type.IsVisible && (id[0] == 'T' || type.GetMember(Generic().Replace(name[(end + 1)..], "").Replace("#ctor", ".ctor", StringComparison.Ordinal)).Length > 0);
            }
        }
        return false;
    }

    /// <summary>The first sentence of a text, for a list.</summary>
    private static string FirstSentence(List<string> paragraphs) {
        if (paragraphs.Count == 0)
            return "";
        string text = paragraphs[0];
        bool code = false;
        int inside = 0;
        for (int index = 0; index < text.Length; index++) {
            char letter = text[index];
            if (letter == '`')
                code = !code;
            else if (!code && letter is '(' or '[')
                inside++;
            else if (!code && letter is ')' or ']')
                inside--;
            else if (!code && inside <= 0 && letter == '.' && index + 2 < text.Length && text[index + 1] == ' ' && !char.IsLower(text[index + 2]))
                return text[..(index + 1)];
        }
        return text;
    }
}
