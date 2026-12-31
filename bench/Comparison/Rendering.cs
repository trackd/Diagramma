using BenchmarkDotNet.Attributes;

namespace Comparison;

/// <summary>One diagram from its text to its SVG, in a warm process.</summary>
public class Rendering {
    internal const string FolderVariable = "COMPARISON_FOLDER";
    private static readonly string s_folder = Environment.GetEnvironmentVariable(FolderVariable) ?? "";
    private string _source = "";
    private Func<string, string> _toSvg = static source => source;

    [ParamsSource(nameof(ExampleNames))] public string Example { get; set; } = "";
    [ParamsSource(nameof(LibraryNames))] public string Library { get; set; } = "";

    public static IEnumerable<string> ExampleNames => Directory.EnumerateFiles(s_folder, "*.mmd").Select(static file => Path.GetFileNameWithoutExtension(file)).Order(StringComparer.Ordinal);
    public static IEnumerable<string> LibraryNames => Libraries.All.Select(static library => library.Name);

    [GlobalSetup]
    public void Setup() {
        _source = File.ReadAllText(Path.Combine(s_folder, Example + ".mmd"));
        _toSvg = Libraries.All.First(library => library.Name == Library).ToSvg;
    }

    [Benchmark]
    public string ToSvg() => _toSvg(_source);
}
