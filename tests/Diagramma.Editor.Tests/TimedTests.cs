using Xunit;

namespace Diagramma.Editor.Tests;

/// <summary>What is held against a clock runs alone, after the tests that run side by side.</summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class TimedTests {
    public const string Name = "Timed";
}
