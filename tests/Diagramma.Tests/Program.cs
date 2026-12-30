namespace Diagramma.Tests;

/// <summary>Runs one check in a process of its own, for a fault that would end the test run: <c>dotnet Diagramma.Tests.dll nesting &lt;entry point&gt; …</c>.</summary>
internal static class Program {
    private static int Main(string[] args) => args is ["nesting", .. string[] entries] ? Mermaid.Limits.DeepNestingTests.Child(entries) : 2;
}
