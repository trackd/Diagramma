using System.Text;

namespace Diagramma.Cli.Tests;

/// <summary>A folder for one test, and the command run in it.</summary>
public sealed class Folder : IDisposable {
    public const string Flow = "flowchart LR\nA[Cart] --> B[Paid]\n";

    public string Root { get; } = Directory.CreateTempSubdirectory("diagramma-cli-").FullName;

    public string this[string name] => Path.Combine(Root, name.Replace('/', Path.DirectorySeparatorChar));

    public string Write(string name, string text) {
        string path = this[name];
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);
        return path;
    }

    public string Read(string name) => File.ReadAllText(this[name]);

    public bool Has(string name) => File.Exists(this[name]);

    internal static Result Run(params string[] args) => RunWith(null, false, args);

    internal static Result RunWith(string? input, bool isTerminal, params string[] args) {
        using MemoryStream given = new(Encoding.UTF8.GetBytes(input ?? "")), output = new();
        using var error = new StringWriter();
        int code = Tool.Run(args, new Shell(given, output, error) { IsTerminal = isTerminal, HasInput = input is not null, Columns = isTerminal ? 100 : null });
        return new(code, output.ToArray(), error.ToString().ReplaceLineEndings("\n"));
    }

    public void Dispose() => Directory.Delete(Root, recursive: true);
}

internal sealed record Result(int Code, byte[] Bytes, string Error) {
    public string Output => Encoding.UTF8.GetString(Bytes);
}
