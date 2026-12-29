using System.Text.Json;
using Diagramma.Layout;
using Diagramma.Mermaid.Syntax;
using Diagramma.Rendering;

/// <summary>Explicit test-host pixels; the library itself never downloads or decodes image references.</summary>
internal sealed class ImageFixtureResolver : IDiagramImageResolver {
    private readonly (string Reference, GeometryImage Image)[] _images;

    internal ImageFixtureResolver(string path) {
        using var document = JsonDocument.Parse(File.ReadAllBytes(path));
        _images = new (string, GeometryImage)[document.RootElement.GetArrayLength()];
        int index = 0;
        foreach (var item in document.RootElement.EnumerateArray()) {
            string reference = item.GetProperty("reference").GetString() ?? throw new InvalidDataException("Image reference is missing.");
            _images[index++] = (reference, new GeometryImage(item.GetProperty("width").GetInt32(), item.GetProperty("height").GetInt32(),
                item.GetProperty("rgba").GetBytesFromBase64()));
        }
    }

    public bool TryResolve(ReadOnlySpan<char> reference, SourceSpan span, out GeometryImage image) {
        foreach (var item in _images)
            if (reference.SequenceEqual(item.Reference)) {
                image = item.Image;
                return true;
            }
        image = default;
        return false;
    }
}
