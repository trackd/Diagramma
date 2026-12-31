#:property PublishAot=false
// Run from the checkout root with the package directory and the expected Git commit.
using System.IO.Compression;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Security.Cryptography;
using System.Text.Json;
using System.Xml.Linq;

if (args.Length != 2 || args[1].Length != 40 || !args[1].All(Uri.IsHexDigit))
    throw new ArgumentException("Expected a package directory and full Git commit SHA.");

string commit = args[1];
string github = $"https://raw.githubusercontent.com/trackd/Diagramma/{commit}/*";
Guid sourceLink = new("CC110556-A091-4D38-9FEC-25AB9A351A6A");
Guid sha256 = new("8829d00f-11b8-4213-878b-770e8597ac16");
int libraries = 0;
foreach (string package in Directory.EnumerateFiles(args[0], "*.nupkg")) {
    using ZipArchive archive = ZipFile.OpenRead(package);
    ZipArchiveEntry[] assemblies = archive.Entries.Where(e => e.FullName.StartsWith("lib/", StringComparison.Ordinal)
        && e.Name.EndsWith(".dll", StringComparison.Ordinal)).ToArray();
    if (assemblies.Length == 0) {
        if (archive.GetEntry("Diagramma.Cli.nuspec") != null) continue;
        throw new InvalidDataException($"{package}: missing library assembly.");
    }
    using Stream manifest = archive.Entries.Single(e => e.Name.EndsWith(".nuspec", StringComparison.Ordinal)).Open();
    XElement repository = XDocument.Load(manifest).Descendants().Single(e => e.Name.LocalName == "repository");
    if ((string?)repository.Attribute("commit") != commit)
        throw new InvalidDataException($"{package}: repository commit differs from {commit}.");

    using ZipArchive symbols = ZipFile.OpenRead(Path.ChangeExtension(package, ".snupkg"));
    foreach (ZipArchiveEntry assembly in assemblies) {
        string name = assembly.FullName;
        using MemoryStream dll = Read(archive, name);
        using MemoryStream pdb = Read(symbols, Path.ChangeExtension(name, ".pdb"));
        using var pe = new PEReader(dll);
        using var provider = MetadataReaderProvider.FromPortablePdbStream(pdb);
        MetadataReader reader = provider.GetMetadataReader();
        DebugDirectoryEntry entry = pe.ReadDebugDirectory().Single(e => e.Type == DebugDirectoryEntryType.CodeView);
        var id = new BlobContentId(reader.DebugMetadataHeader!.Id);
        if (id.Guid != pe.ReadCodeViewDebugDirectoryData(entry).Guid || id.Stamp != entry.Stamp)
            throw new InvalidDataException($"{name}: symbols do not match the assembly.");

        CustomDebugInformation link = reader.CustomDebugInformation.Select(reader.GetCustomDebugInformation)
            .Single(i => reader.GetGuid(i.Kind) == sourceLink);
        using var json = JsonDocument.Parse(reader.GetBlobBytes(link.Value));
        JsonProperty map = json.RootElement.GetProperty("documents").EnumerateObject().Single();
        if (!map.Name.EndsWith('*') || !github.Equals(map.Value.GetString(), StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException($"{name}: expected Source Link mapping to {github}, got {map}.");

        int files = 0;
        foreach (DocumentHandle handle in reader.Documents) {
            Document document = reader.GetDocument(handle);
            string path = reader.GetString(document.Name);
            if (!path.EndsWith(".cs", StringComparison.Ordinal)) continue;
            if (!path.StartsWith(map.Name[..^1], StringComparison.Ordinal))
                throw new InvalidDataException($"{name}: no Source Link mapping for {path}.");
            string relative = path[(map.Name.Length - 1)..].Replace('\\', '/');
            if (relative.Contains("/obj/", StringComparison.Ordinal)) continue;
            using FileStream source = File.OpenRead(relative);
            if (reader.GetGuid(document.HashAlgorithm) != sha256 ||
                !reader.GetBlobBytes(document.Hash).SequenceEqual(SHA256.HashData(source))) {
                throw new InvalidDataException($"{name}: source checksum mismatch for {relative}.");
            }
            files++;
        }
        if (files == 0) throw new InvalidDataException($"{name}: no C# source files verified.");
        Console.WriteLine($"{name}: verified symbols and {files} source files at {commit}.");
        libraries++;
    }
}
if (libraries == 0) throw new InvalidDataException("No library assemblies found.");

static MemoryStream Read(ZipArchive archive, string name) {
    using Stream stream = (archive.GetEntry(name) ?? throw new InvalidDataException($"Missing {name}.")).Open();
    var copy = new MemoryStream();
    stream.CopyTo(copy);
    copy.Position = 0;
    return copy;
}
