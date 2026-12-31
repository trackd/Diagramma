using System.Text.Json;
using Diagramma;
using Diagramma.Mermaid;
using Diagramma.Rendering;

/// <summary>Explicit test-host pixels; the library itself never downloads or decodes image references.</summary>
internal sealed class ImageFixtureResolver : IDiagramImageResolver {
    private readonly (string Reference, GeometryImage Image)[] _images;

    internal ImageFixtureResolver(string path) {
        using var document = JsonDocument.Parse(File.ReadAllBytes(path));
        _images = new (string, GeometryImage)[document.RootElement.GetArrayLength()];
        int index = 0;
        foreach (JsonElement item in document.RootElement.EnumerateArray()) {
            string reference = item.GetProperty("reference").GetString() ?? throw new InvalidDataException("Image reference is missing.");
            _images[index++] = (reference, new GeometryImage(item.GetProperty("width").GetInt32(), item.GetProperty("height").GetInt32(),
                item.GetProperty("rgba").GetBytesFromBase64()));
        }
    }

    public bool TryResolve(ReadOnlySpan<char> reference, SourceSpan span, out GeometryImage image) {
        foreach ((string Reference, GeometryImage Image) item in _images) {
            if (reference.SequenceEqual(item.Reference)) {
                image = item.Image;
                return true;
            }
        }

        image = default;
        return false;
    }
}
