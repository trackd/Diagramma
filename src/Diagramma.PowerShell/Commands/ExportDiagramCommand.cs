using System.Text;
using Diagramma.Charts;

namespace Diagramma.PowerShell;

/// <summary>Writes diagrams to files.</summary>
[Cmdlet(VerbsData.Export, "Diagram", DefaultParameterSetName = PathSet, SupportsShouldProcess = true)]
[OutputType(typeof(FileInfo))]
public sealed class ExportDiagramCommand : DrawingCommand {
    private const string PathSet = "Path", LiteralPathSet = "LiteralPath";
    private static readonly UTF8Encoding s_utf8 = new(encoderShouldEmitUTF8Identifier: false);

    private readonly HashSet<string> _written = new(OperatingSystem.IsLinux() ? StringComparer.Ordinal : StringComparer.OrdinalIgnoreCase);
    private string _target = "";
    private bool _isFolder;
    private DiagramFileFormat _format;

    /// <summary>A diagram, Mermaid text, a builder or a chart.</summary>
    [Parameter(Mandatory = true, ValueFromPipeline = true)]
    [AllowNull]
    public PSObject? InputObject { get; set; }

    /// <summary>The file, or the folder for a file per diagram.</summary>
    [Parameter(Mandatory = true, Position = 0, ParameterSetName = PathSet)]
    [ValidateNotNullOrEmpty]
    public string Path { get; set; } = "";

    /// <summary>The file or folder, with every character as it is.</summary>
    [Parameter(Mandatory = true, ParameterSetName = LiteralPathSet)]
    [Alias("PSPath", "LP")]
    [ValidateNotNullOrEmpty]
    public string LiteralPath { get; set; } = "";

    /// <summary>What to write; without it, what the file's extension says, and SVG in a folder.</summary>
    [Parameter]
    public DiagramFileFormat Format { get; set; }

    /// <summary>Makes folders that are missing, and writes over read-only files.</summary>
    [Parameter]
    public SwitchParameter Force { get; set; }

    /// <summary>Leaves files alone that are there already.</summary>
    [Parameter]
    public SwitchParameter NoClobber { get; set; }

    /// <summary>Leaves the Mermaid text out of a picture.</summary>
    [Parameter]
    public SwitchParameter NoSource { get; set; }

    /// <summary>Outputs the files.</summary>
    [Parameter]
    public SwitchParameter PassThru { get; set; }

    private protected override bool LeavesOutSource => NoSource;

    /// <inheritdoc/>
    protected override void BeginProcessing() {
        base.BeginProcessing();
        Prepare(() => {
            _target = Resolve();
            _isFolder = Directory.Exists(_target) || System.IO.Path.EndsInDirectorySeparator(ParameterSetName == PathSet ? Path : LiteralPath);
            if (MyInvocation.BoundParameters.ContainsKey(nameof(Format)))
                _format = Format;
            else if (!_isFolder)
                _format = System.IO.Path.GetExtension(_target).ToUpperInvariant() switch {
                    ".SVG" => DiagramFileFormat.Svg,
                    ".PNG" => DiagramFileFormat.Png,
                    ".TXT" => DiagramFileFormat.Text,
                    ".MMD" or ".MERMAID" => DiagramFileFormat.Mermaid,
                    ".CS" => DiagramFileFormat.CSharp,
                    var other => throw new SettingException("UnknownExtension", $"{(other.Length == 0 ? "A file without an extension" : $"The extension '{Names.Clean(other.ToLowerInvariant())}'")} does not say what to write. Use .svg, .png, .txt, .mmd or .cs, or add -Format. For a folder that is not there yet, end the path with a slash and add -Force.", _target),
                };
        });
    }

    private string Resolve() {
        ProviderInfo provider;
        string path = ParameterSetName == PathSet ? Path : LiteralPath, found;
        try {
            if (ParameterSetName == PathSet && WildcardPattern.ContainsWildcardCharacters(path)) {
                System.Collections.ObjectModel.Collection<string> all = GetResolvedProviderPathFromPSPath(path, out provider);
                if (all.Count != 1)
                    throw new SettingException("PathNotSingle", $"'{Names.Clean(path)}' fits {all.Count} files. Name one file or folder; -LiteralPath takes the characters *, ? and [ as they are.", path);
                found = all[0];
            }
            else
                found = SessionState.Path.GetUnresolvedProviderPathFromPSPath(ParameterSetName == PathSet ? WildcardPattern.Unescape(path) : path, out provider, out _);
        }
        catch (Exception exception) when (exception is ItemNotFoundException or System.Management.Automation.DriveNotFoundException or ProviderNotFoundException or PSArgumentException or ProviderInvocationException or NotSupportedException) {
            throw new SettingException("PathNotFound", exception.Message, path, exception);
        }
        return provider.ImplementingType == typeof(Microsoft.PowerShell.Commands.FileSystemProvider) ? found
            : throw new SettingException("NotAFile", $"'{Names.Clean(path)}' is in {provider.Name}, not in the file system.", path);
    }

    /// <inheritdoc/>
    protected override void ProcessRecord() {
        if (Drawable(InputObject) is not { } drawable)
            return;
        if (!_isFolder && _written.Contains(_target)) {
            Fail("SecondDiagram", ErrorCategory.InvalidOperation, $"'{Names.Clean(_target)}' has the first diagram already. For several diagrams, name a folder.", drawable);
            return;
        }
        string file = _isFolder ? InFolder(drawable) : _target;
        if (NoClobber && File.Exists(file)) {
            Fail("FileExists", ErrorCategory.ResourceExists, $"'{Names.Clean(file)}' is there already, and -NoClobber keeps it.", file);
            return;
        }
        if (Directory.Exists(file)) {
            Fail("PathIsFolder", ErrorCategory.InvalidArgument, $"'{Names.Clean(file)}' is a folder.", file);
            return;
        }
        string? folder = System.IO.Path.GetDirectoryName(file);
        if (!Force && folder is { Length: > 0 } && !Directory.Exists(folder)) {
            Fail("FolderNotFound", ErrorCategory.ObjectNotFound, $"There is no folder '{Names.Clean(folder)}'. -Force makes it.", file);
            return;
        }
        _written.Add(file);
        if (!ShouldProcess(file, "Export diagram"))
            return;
        // Drawn before the file is touched: a mistake in the diagram leaves an older file as it is.
        object? drawn = Draw(drawable, _format switch {
            DiagramFileFormat.Png => DiagramFormat.Png,
            DiagramFileFormat.Text => DiagramFormat.Text,
            DiagramFileFormat.Mermaid => DiagramFormat.Mermaid,
            DiagramFileFormat.CSharp => DiagramFormat.CSharp,
            _ => DiagramFormat.Svg,
        });
        if (drawn is null) {
            _written.Remove(file);
            return;
        }
        try {
            Write(file, folder, drawn as byte[] ?? s_utf8.GetBytes((string)drawn));
        }
        catch (Exception exception) when (IsFileProblem(exception)) {
            _written.Remove(file);
            WriteError(new ErrorRecord(exception, "NotWritten", exception is UnauthorizedAccessException ? ErrorCategory.PermissionDenied : ErrorCategory.WriteError, file));
            return;
        }
        if (PassThru)
            WriteObject(new FileInfo(file));
    }

    private void Write(string file, string? folder, byte[] content) {
        if (Force && folder is { Length: > 0 })
            Directory.CreateDirectory(folder);
        if (Force && File.Exists(file) && File.GetAttributes(file) is var attributes && attributes.HasFlag(FileAttributes.ReadOnly))
            File.SetAttributes(file, attributes & ~FileAttributes.ReadOnly);
        // CreateNew: what came there since the look above is not written over.
        using var stream = new FileStream(file, NoClobber ? FileMode.CreateNew : FileMode.Create, FileAccess.Write, FileShare.Read);
        stream.Write(content);
    }

    private string InFolder(object drawable) {
        string extension = _format switch {
            DiagramFileFormat.Png => ".png",
            DiagramFileFormat.Text => ".txt",
            DiagramFileFormat.Mermaid => ".mmd",
            DiagramFileFormat.CSharp => ".cs",
            _ => ".svg",
        };
        string name = drawable is Diagram diagram ? FileNames.Of(diagram.Name, diagram.Type?.ToString() ?? "Diagram") : FileNames.Of(((ChartModel)drawable).Title, "Chart");
        string file = System.IO.Path.Combine(_target, name + extension);
        // Two diagrams of one name: neither is lost.
        for (int i = 2; _written.Contains(file); i++)
            file = System.IO.Path.Combine(_target, string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{name}-{i}{extension}"));
        return file;
    }
}
