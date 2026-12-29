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

    // The machine's culture never reaches a drawing: only the chart API defaults to it, as the fallback of a host's culture.
    [Fact]
    public void Source_ReadsTheCurrentCultureOnlyAsTheChartApisDefault() {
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
                bool fallback = relative.StartsWith("Charts/", StringComparison.Ordinal) && ChartFallback().IsMatch(code)
                    && ChartFallback().Count(code) == CurrentCulture().Count(code);
                if (!fallback)
                    found.Add($"src/Diagramma/{relative}:{i + 1}: {line.Trim()}");
            }
        }
        Assert.True(found.Count == 0,
            "Text a reader sees takes the host's culture (PixelLayoutOptions.Culture, ChartOptions.Culture or a text call's culture) and " +
            "otherwise its output's default: invariant for Mermaid. Only src/Diagramma/Charts may fall back to the machine's culture, " +
            "written `?? CultureInfo.CurrentCulture`.\n" + string.Join('\n', found));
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

    [GeneratedRegex(@"\?\?\s*CultureInfo\.CurrentCulture\b")]
    private static partial Regex ChartFallback();
    [GeneratedRegex(@"CurrentCulture")]
    private static partial Regex CurrentCulture();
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
        "Layout/DiagramTheme.cs", "Layout/ThemeVariables.cs", "Layout/ThemeList.cs", "Rendering/RecordBuffer.cs", "Charts/ScheduleContent.cs",
        "Mermaid/Diagrams/State/StateSyntaxParser.cs", "Mermaid/Diagrams/Flowchart/AgentflowConfiguration.cs",
        "Mermaid/Diagrams/Flowchart/AgentflowLabelDiagnostics.cs",
    };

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

    private static string Root() {
        for (DirectoryInfo? directory = new(AppContext.BaseDirectory); directory is not null; directory = directory.Parent) {
            if (File.Exists(Path.Combine(directory.FullName, "Diagramma.slnx")))
                return directory.FullName;
        }
        throw new DirectoryNotFoundException("No Diagramma.slnx above " + AppContext.BaseDirectory);
    }
}
