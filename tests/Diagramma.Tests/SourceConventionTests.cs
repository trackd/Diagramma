using System.Text.RegularExpressions;

namespace Diagramma.Tests;

/// <summary>Conventions the library's source keeps, checked by reading src/Diagramma.</summary>
public sealed partial class SourceConventionTests {
    [Fact]
    public void Source_SearchesNoSpanRanges() {
        string source = Path.Combine(Root(), "src", "Diagramma");
        var found = new List<string>();
        foreach (string file in Directory.EnumerateFiles(source, "*.cs", SearchOption.AllDirectories)) {
            string relative = Path.GetRelativePath(source, file).Replace('\\', '/');
            if (relative.StartsWith("obj/", StringComparison.Ordinal) || relative.StartsWith("bin/", StringComparison.Ordinal))
                continue;
            string[] lines = File.ReadAllLines(file);
            for (int i = 0; i < lines.Length; i++) {
                string line = lines[i];
                int comment = line.IndexOf("//", StringComparison.Ordinal);
                if (RangeSearch().IsMatch(comment < 0 ? line : line[..comment]))
                    found.Add($"src/Diagramma/{relative}:{i + 1}: {line.Trim()}");
            }
        }
        Assert.True(found.Count == 0,
            "Search with a static readonly SearchValues<char> and IndexOfAny, ContainsAny or ContainsAnyExcept, not a span *AnyInRange or " +
            "*AnyExceptInRange call: on .NET 10 x64 without AVX-512 those allocate 96 bytes on every call for char, even after tier-up, " +
            "which breaks the 0-byte parse tests on such machines.\n" + string.Join('\n', found));
    }

    // The machine's culture never reaches a drawing: a culture comes only from the host.
    [Fact]
    public void Source_NeverReadsTheCurrentCulture() {
        string source = Path.Combine(Root(), "src", "Diagramma");
        var found = new List<string>();
        foreach (string file in Directory.EnumerateFiles(source, "*.cs", SearchOption.AllDirectories)) {
            string relative = Path.GetRelativePath(source, file).Replace('\\', '/');
            if (relative.StartsWith("obj/", StringComparison.Ordinal) || relative.StartsWith("bin/", StringComparison.Ordinal))
                continue;
            string[] lines = File.ReadAllLines(file);
            for (int i = 0; i < lines.Length; i++) {
                string line = lines[i];
                int comment = line.IndexOf("//", StringComparison.Ordinal);
                string code = comment < 0 ? line : line[..comment];
                if (!code.Contains("CurrentCulture", StringComparison.Ordinal))
                    continue;
                found.Add($"src/Diagramma/{relative}:{i + 1}: {line.Trim()}");
            }
        }
        Assert.True(found.Count == 0,
            "Text a reader sees takes the host's culture (PixelLayoutOptions.Culture, ChartSettings.Culture or a text call's culture) and " +
            "is invariant otherwise; the machine's culture is never read.\n" + string.Join('\n', found));
    }

    // The machine's clock never reaches a drawing the host pinned: a time the host gives (PixelLayoutOptions.Now, a text
    // call's now) always wins, and the local clock is read only as its fallback.
    [Fact]
    public void Source_ReadsTheClockOnlyAsTheHostsTimesDefault() {
        string source = Path.Combine(Root(), "src", "Diagramma");
        var found = new List<string>();
        foreach (string file in Directory.EnumerateFiles(source, "*.cs", SearchOption.AllDirectories)) {
            string relative = Path.GetRelativePath(source, file).Replace('\\', '/');
            if (relative.StartsWith("obj/", StringComparison.Ordinal) || relative.StartsWith("bin/", StringComparison.Ordinal))
                continue;
            string[] lines = File.ReadAllLines(file);
            for (int i = 0; i < lines.Length; i++) {
                string line = lines[i];
                int comment = line.IndexOf("//", StringComparison.Ordinal);
                string code = comment < 0 ? line : line[..comment];
                int reads = ClockRead().Count(code);
                if (reads > 0 && ClockFallback().Count(code) != reads)
                    found.Add($"src/Diagramma/{relative}:{i + 1}: {line.Trim()}");
            }
        }
        Assert.True(found.Count == 0,
            "A drawing reads the time the host gives it (PixelLayoutOptions.Now, or TextLayoutOptions.Now of the text calls), and the local clock only as that time's default, written `?? DateTime.Now`. No " +
            "DateTime.Today, UtcNow, DateTimeOffset or TimeProvider.\n" + string.Join('\n', found));
    }

    // The processor never reaches a drawing: .NET's own transforms and interpolations fuse where it can (AVX2 or Arm64).
    [Fact]
    public void Source_FusesNoArithmetic() {
        string source = Path.Combine(Root(), "src", "Diagramma");
        var found = new List<string>();
        foreach (string file in Directory.EnumerateFiles(source, "*.cs", SearchOption.AllDirectories)) {
            string relative = Path.GetRelativePath(source, file).Replace('\\', '/');
            if (relative.StartsWith("obj/", StringComparison.Ordinal) || relative.StartsWith("bin/", StringComparison.Ordinal))
                continue;
            string[] lines = File.ReadAllLines(file);
            for (int i = 0; i < lines.Length; i++) {
                string line = lines[i];
                int comment = line.IndexOf("//", StringComparison.Ordinal);
                if (Fused().IsMatch(comment < 0 ? line : line[..comment]))
                    found.Add($"src/Diagramma/{relative}:{i + 1}: {line.Trim()}");
            }
        }
        Assert.True(found.Count == 0,
            "Turn points with PointRotation and interpolate with Between.Lerp, or write the multiplications and additions out: the " +
            "runtime's transforms, matrices, Lerp, Cross, vector math functions and *Estimate use a fused multiply-add or an estimate " +
            "where the processor has one, so the same diagram would give other pixels on another machine.\n" + string.Join('\n', found));
    }

    // The system never reaches a drawing: each has its own C library, and two of those differ in the last bit of a single-precision sine.
    [Fact]
    public void Source_TakesNoSineInSinglePrecision() {
        string source = Path.Combine(Root(), "src", "Diagramma");
        var found = new List<string>();
        foreach (string file in Directory.EnumerateFiles(source, "*.cs", SearchOption.AllDirectories)) {
            string relative = Path.GetRelativePath(source, file).Replace('\\', '/');
            if (relative.StartsWith("obj/", StringComparison.Ordinal) || relative.StartsWith("bin/", StringComparison.Ordinal))
                continue;
            string[] lines = File.ReadAllLines(file);
            for (int i = 0; i < lines.Length; i++) {
                string line = lines[i];
                int comment = line.IndexOf("//", StringComparison.Ordinal);
                if (SingleSine().IsMatch(comment < 0 ? line : line[..comment]))
                    found.Add($"src/Diagramma/{relative}:{i + 1}: {line.Trim()}");
            }
        }
        Assert.True(found.Count == 0,
            "Take sines and angles from Angle, and powers and logarithms from Math, rounded to a float afterwards: those of MathF differ in " +
            "their last bit between Windows and Linux, so the same diagram would give other digits there.\n" + string.Join('\n', found));
    }

    [Theory]
    [InlineData("MathF.SinCos(angle)", true)]
    [InlineData("MathF.Pow(a, b)", true)]
    [InlineData("float.Atan2(y, x)", true)]
    [InlineData("MathF.Log10(a)", true)]
    [InlineData("Angle.SinCos(angle)", false)]
    [InlineData("Math.Pow(a, b)", false)]
    [InlineData("MathF.Sqrt(a)", false)]
    [InlineData("MathF.IEEERemainder(a, b)", false)]
    public void SingleSine_IsFound(string code, bool found) => Assert.Equal(found, SingleSine().IsMatch(code));

    [GeneratedRegex(@"\b(?:MathF|float|Single)\s*\.\s*(?:A?(?:Sin|Cos|Tan)h?(?:Pi)?|SinCos(?:Pi)?|Atan2(?:Pi)?|Pow|Exp(?:2|10)?(?:M1)?|Log(?:2|10)?(?:P1)?|Cbrt|RootN|Hypot)\s*\(")]
    private static partial Regex SingleSine();

    [Theory]
    [InlineData("Vector2.Transform(point, matrix)", true)]
    [InlineData("Vector2.TransformNormal(point, matrix)", true)]
    [InlineData("Vector2.Lerp(a, b, 0.5f)", true)]
    [InlineData("Matrix3x2? rotation", true)]
    [InlineData("float.Lerp(a, b, t)", true)]
    [InlineData("Vector128.MultiplyAddEstimate(a, b, c)", true)]
    [InlineData("MathF.FusedMultiplyAdd(a, b, c)", true)]
    [InlineData("Between.Lerp(a, b, t)", false)]
    [InlineData("_y.Transform(value)", false)]
    [InlineData("Vector2.Dot(a, b)", false)]
    [InlineData("MathF.SinCos(angle)", false)]
    public void FusedArithmetic_IsFound(string code, bool found) => Assert.Equal(found, Fused().IsMatch(code));

    [GeneratedRegex(@"\bVector(?:[234]|64|128|256|512)?\s*\.\s*(?:Transform(?:Normal)?|Lerp|Cross|Sin|Cos|SinCos|Exp|Log2?|Hypot)\s*\(|" +
        @"\b(?:float|double|Single|Double|Half)\s*\.\s*Lerp\s*\(|\bMatrix(?:3x2|4x4)\b|\bQuaternion\b|\bTensorPrimitives\b|\bFma\b|FusedMultiply|Estimate\s*\(")]
    private static partial Regex Fused();

    [GeneratedRegex(@"\bDateTime(?:Offset)?\s*\.\s*(?:Now|Today|UtcNow)\b|\bTimeProvider\b|\bEnvironment\s*\.\s*TickCount")]
    private static partial Regex ClockRead();
    [GeneratedRegex(@"\?\?\s*DateTime\.Now\b")]
    private static partial Regex ClockFallback();

    [GeneratedRegex(@"Any(?:Except)?InRange\s*\(")]
    private static partial Regex RangeSearch();

    /// <summary>The folders whose code runs on every render, laying out and drawing.</summary>
    private static readonly string[] s_drawing = [
        "Layout/", "Rendering/", "Imaging/", "Text/", "Sixel/", "Styling/", "Charts/",
        "Mermaid/Diagrams/Flowchart/", "Mermaid/Diagrams/Class/", "Mermaid/Diagrams/State/", "Mermaid/Diagrams/Sequence/",
        "Mermaid/Diagrams/Block/", "Mermaid/Diagrams/Architecture/", "Mermaid/Diagrams/C4/", "Mermaid/Diagrams/Entity/",
    ];

    /// <summary>
    /// Files there that may: the themes' palettes and a parser's character set, built once; an agentflow's palette and its label
    /// diagnostics, once a document; a list that is itself enumerable; a schedule's ticks, an iterator.
    /// </summary>
    private static readonly HashSet<string> s_drawingExceptions = new(StringComparer.Ordinal) {
        "Layout/Themes/DiagramTheme.cs", "Layout/Themes/ThemeVariables.cs", "Layout/Themes/ThemeList.cs", "Rendering/Painting/RecordBuffer.cs", "Charts/Content/ScheduleContent.cs",
        "Mermaid/Diagrams/State/StateSyntaxParser.cs", "Mermaid/Diagrams/Flowchart/AgentflowConfiguration.cs",
        "Mermaid/Diagrams/Flowchart/AgentflowLabelDiagnostics.cs",
    };

    /// <summary>A file's namespace is its folder. Public types stay in the namespace above their folder, so that a program needs few usings.</summary>
    [Theory]
    [InlineData("src", "Diagramma", true)]
    [InlineData("src", "Diagramma.Editor", true)]
    [InlineData("src", "Diagramma.PowerShell", true)]
    [InlineData("tests", "Diagramma.Tests", false)]
    [InlineData("tests", "Diagramma.Editor.Tests", false)]
    public void Namespace_IsTheFolder(string parent, string project, bool library) {
        string root = Path.Combine(Root(), parent, project);
        var wrong = new List<string>();
        foreach (string file in Directory.EnumerateFiles(root, "*.cs", SearchOption.AllDirectories)) {
            string relative = Path.GetRelativePath(root, file).Replace('\\', '/');
            if (relative.StartsWith("bin/", StringComparison.Ordinal) || relative.StartsWith("obj/", StringComparison.Ordinal))
                continue;
            string source = File.ReadAllText(file);
            // An example that a program would hold as it is has namespaces of its own.
            if (NamespaceOf().Match(source) is not { Success: true } found || relative.StartsWith("Guide/", StringComparison.Ordinal))
                continue;
            string folder = relative.Contains('/') ? "." + relative[..relative.LastIndexOf('/')].Replace('/', '.') : "", name = found.Groups[1].Value;
            bool above = library && PublicType().IsMatch(source) && (project + folder + ".").StartsWith(name + ".", StringComparison.Ordinal);
            if (name != project + folder && !above)
                wrong.Add($"{relative}: {name}");
        }
        Assert.True(wrong.Count == 0, string.Join('\n', wrong));
    }

    [GeneratedRegex(@"^namespace ([\w.]+)", RegexOptions.Multiline)]
    private static partial Regex NamespaceOf();

    [GeneratedRegex(@"^public (?:\w+ )*?(?:class|struct|interface|enum|record|delegate) ", RegexOptions.Multiline)]
    private static partial Regex PublicType();

    /// <summary>
    /// Layout and drawing use no LINQ and take no IEnumerable: Enumerable.Sum or Max with a selector, or a foreach over a list typed
    /// as an interface, boxes the list's enumerator, and tier-1 code with dynamic PGO keeps that box off the heap at some times and
    /// not at others, so a render's allocation would depend on how warm the process is. The library has no implicit System.Linq
    /// using, so a file that wants LINQ says so; layout and drawing use loops and Layout's <c>Folds</c>.
    /// </summary>
    [Fact]
    public void Source_UsesNoLinqWhereItDraws() {
        string source = Path.Combine(Root(), "src", "Diagramma");
        var found = new List<string>();
        foreach (string file in Directory.EnumerateFiles(source, "*.cs", SearchOption.AllDirectories)) {
            string relative = Path.GetRelativePath(source, file).Replace('\\', '/');
            if (!Array.Exists(s_drawing, folder => relative.StartsWith(folder, StringComparison.Ordinal)) || s_drawingExceptions.Contains(relative))
                continue;
            string[] lines = File.ReadAllLines(file);
            for (int i = 0; i < lines.Length; i++) {
                string line = lines[i];
                int comment = line.IndexOf("//", StringComparison.Ordinal);
                if (Enumeration().IsMatch(comment < 0 ? line : line[..comment]))
                    found.Add($"src/Diagramma/{relative}:{i + 1}: {line.Trim()}");
            }
        }
        Assert.True(found.Count == 0,
            "Layout and drawing loop over spans and lists, with no LINQ and no IEnumerable, so a render allocates the same however warm " +
            "the JIT is (Layout's Folds sums and takes extremes as Enumerable does).\n" + string.Join('\n', found));
    }

    [GeneratedRegex(@"\bSystem\.Linq\b|\bEnumerable\.|\bIEnumerable<")]
    private static partial Regex Enumeration();

    internal static string Root() {
        for (DirectoryInfo? directory = new(AppContext.BaseDirectory); directory is not null; directory = directory.Parent) {
            if (File.Exists(Path.Combine(directory.FullName, "Diagramma.slnx")))
                return directory.FullName;
        }
        throw new DirectoryNotFoundException("No Diagramma.slnx above " + AppContext.BaseDirectory);
    }

    /// <summary>
    /// A listener to the runtime's events is on for the whole process: with one to the array pools' events, each buffer that any thread
    /// rents and returns allocates 464 bytes there, and an allocation test beside it fails.
    /// </summary>
    [Fact]
    public void Tests_ListenToTheRuntimeAlone() {
        foreach (Type listener in typeof(SourceConventionTests).Assembly.GetTypes().Where(static type => type.IsSubclassOf(typeof(System.Diagnostics.Tracing.EventListener)))) {
            var collection = listener.DeclaringType?.GetCustomAttributesData().FirstOrDefault(static data => data.AttributeType == typeof(CollectionAttribute));
            Assert.True(collection?.ConstructorArguments[0].Value is SerialAllocations.Name or SerialImaging.Name, $"{listener} listens while other tests run.");
        }
    }
}
