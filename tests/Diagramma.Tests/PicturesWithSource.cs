using System.Runtime.CompilerServices;
using Diagramma.Imaging;

namespace Diagramma.Tests;

/// <summary>
/// Pictures hold their Mermaid source by default. Most tests here compare drawings, so for them it is left out, in this one place. The classes of
/// this collection run after the others, alone, and see the library as it is for everybody.
/// </summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class PicturesWithSource : ICollectionFixture<PicturesWithSource.Default> {
    public const string Name = "Pictures with source";

    [ModuleInitializer]
    internal static void LeaveOut() => PictureSource.IsLeftOut = true;

    public sealed class Default : IDisposable {
        public Default() {
            PictureSource.IsLeftOut = false;
        }

        public void Dispose() => PictureSource.IsLeftOut = true;
    }
}
