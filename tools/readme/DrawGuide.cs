#:project ../../src/Diagramma/Diagramma.csproj
#:property PublishAot=false
// Draws the pictures of docs/guide/gallery*.md and docs/guide/options.md again, into docs/guide/images:
//   dotnet run --no-cache --file tools/readme/DrawGuide.cs
// Without --no-cache, a change of the library or of the files that this program shares with the tests is not seen.
// The pages hold the sources, so change a diagram there. Pictures that no page shows are deleted from the two folders.
using System.Runtime.CompilerServices;
using Diagramma.Tests.Guide;

string guide = Path.GetFullPath(Path.Combine(Here(), "../../docs/guide"));
SortedDictionary<string, byte[]> pictures = GuidePictures.Draw(guide);
int written = 0;
foreach ((string name, byte[] bytes) in pictures) {
    string file = Path.Combine(guide, name);
    if (File.Exists(file) && File.ReadAllBytes(file).AsSpan().SequenceEqual(bytes))
        continue;
    _ = Directory.CreateDirectory(Path.GetDirectoryName(file)!);
    File.WriteAllBytes(file, bytes);
    Console.WriteLine(name);
    written++;
}
foreach (string name in GuidePictures.Files(guide).Where(name => !pictures.ContainsKey(name))) {
    File.Delete(Path.Combine(guide, name));
    Console.WriteLine($"{name}: deleted, no page shows it");
}
Console.WriteLine($"{pictures.Count} pictures, {pictures.Values.Sum(static bytes => bytes.Length) / 1024} KB; {written} written");

static string Here([CallerFilePath] string file = "") => Path.GetDirectoryName(file)!;
