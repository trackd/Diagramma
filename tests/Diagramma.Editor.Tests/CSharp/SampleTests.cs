using System.Reflection;
using System.Runtime.Loader;
using Diagramma.Mermaid;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Xunit;

namespace Diagramma.Editor.Tests.CSharp;

/// <summary>Compiles and runs the programs in samples/diagrams.</summary>
public sealed class SampleTests {
    private const string Usings = "global using System; global using System.Collections.Generic; global using System.IO; global using System.Linq; global using System.Threading; global using System.Threading.Tasks; global using System.Net.Http;";

    public static TheoryData<string> Samples() => [.. Directory.GetFiles(Path.Combine(AppContext.BaseDirectory, "Samples"), "*.cs").Select(file => Path.GetFileNameWithoutExtension(file))];

    [Theory]
    [MemberData(nameof(Samples))]
    public void Sample_DrawsADiagram(string name) {
        // The lines for `dotnet run` are no C# for the compiler alone.
        string source = string.Join('\n', File.ReadAllLines(Path.Combine(AppContext.BaseDirectory, "Samples", name + ".cs")).Select(line => line.StartsWith("#:", StringComparison.Ordinal) ? "" : line));
        MetadataReference[] references = [.. ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator).Select(path => MetadataReference.CreateFromFile(path))];
        var compilation = CSharpCompilation.Create(name + "Sample", [CSharpSyntaxTree.ParseText(source), CSharpSyntaxTree.ParseText(Usings)], references,
            new CSharpCompilationOptions(OutputKind.ConsoleApplication, nullableContextOptions: NullableContextOptions.Enable));
        using var assembly = new MemoryStream();
        Assert.Empty(compilation.Emit(assembly).Diagnostics.Where(fault => fault.Severity >= Microsoft.CodeAnalysis.DiagnosticSeverity.Warning));
        assembly.Position = 0;
        string svg = Path.Combine(Path.GetTempPath(), $"diagramma-sample-{Guid.NewGuid():N}.svg");
        try {
            AssemblyLoadContext.Default.LoadFromStream(assembly).EntryPoint!.Invoke(null, [new[] { svg }]);
            Assert.StartsWith("<svg", File.ReadAllText(svg), StringComparison.Ordinal);
        }
        finally {
            File.Delete(svg);
        }
    }
}
