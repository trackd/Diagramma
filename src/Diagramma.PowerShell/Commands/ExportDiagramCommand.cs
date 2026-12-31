using Diagramma.Charts;

namespace Diagramma.PowerShell;

/// <summary>Writes diagrams to files.</summary>
[Cmdlet(VerbsData.Export, "Diagram", HelpUri = "https://x64.se/Diagramma/cmdlets/export-diagram/", DefaultParameterSetName = PathSet, SupportsShouldProcess = true)]
[OutputType(typeof(FileInfo))]
public sealed class ExportDiagramCommand : DrawingCommand {
    private const string PathSet = "Path", LiteralPathSet = "LiteralPath";
    private static readonly UTF8Encoding s_utf8 = new(encoderShouldEmitUTF8Identifier: false);

    private readonly HashSet<string> _written = new(OperatingSystem.IsLinux() ? StringComparer.Ordinal : StringComparer.OrdinalIgnoreCase);
    private string _target = "";
    private bool _isFolder;
    private DiagramFileFormat _format;
    // The diagrams of a Markdown file, when a copy of it is what to write.
    private List<Diagram>? _document;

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

    /// <summary>For a copy of a Markdown file: the folder of its pictures; without it they are beside the copy.</summary>
    [Parameter]
    [ValidateNotNullOrEmpty]
    public string? PictureFolder { get; set; }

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
            if (!_isFolder && Markdown.IsMarkdown(_target)) {
                _document = [];
                _format = Format is DiagramFileFormat.Svg or DiagramFileFormat.Png ? Format : throw new SettingException("InvalidFormat", "The pictures of a Markdown file are Svg or Png.", Format);
                return;
            }
            if (PictureFolder is not null)
                throw new SettingException("NoDocument", "-PictureFolder is for a copy of a Markdown file. Name one with -Path, such as out.md.", PictureFolder);
            if (MyInvocation.BoundParameters.ContainsKey(nameof(Format))) {
                _format = Format;
            }
            else if (!_isFolder) {
                _format = System.IO.Path.GetExtension(_target).ToUpperInvariant() switch {
                    ".SVG" => DiagramFileFormat.Svg,
                    ".PNG" => DiagramFileFormat.Png,
                    ".TXT" => DiagramFileFormat.Text,
                    ".MMD" or ".MERMAID" => DiagramFileFormat.Mermaid,
                    ".CS" => DiagramFileFormat.CSharp,
                    var other => throw new SettingException("UnknownExtension", $"{(other.Length == 0 ? "A file without an extension" : $"The extension '{Names.Clean(other.ToLowerInvariant())}'")} does not say what to write. Use .svg, .png, .txt, .mmd or .cs, .md for a copy of a Markdown file, or add -Format. For a folder that is not there yet, end the path with a slash and add -Force.", _target),
                };
            }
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
            else {
                found = SessionState.Path.GetUnresolvedProviderPathFromPSPath(ParameterSetName == PathSet ? WildcardPattern.Unescape(path) : path, out provider, out _);
            }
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
        if (_document is not null) {
            if (drawable is Diagram { Path: { } path } diagram && Markdown.IsMarkdown(path) && (_document is [] || _document[0].Path == path))
                _document.Add(diagram);
            else
                Fail("NotOfDocument", ErrorCategory.InvalidArgument, "A Markdown file is written from the diagrams of one Markdown file, as Import-Diagram reads them.", drawable);
            return;
        }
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
        if (!HasFolder(file))
            return;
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
        if (!Save(file, drawn as byte[] ?? s_utf8.GetBytes((string)drawn)))
            _written.Remove(file);
    }

    /// <summary>Writes the copy of the Markdown file and its pictures: all of it, or nothing when one of the diagrams has a mistake.</summary>
    protected override void EndProcessing() {
        base.EndProcessing();
        if (_document is not [{ Path: { } path }, ..] diagrams)
            return;
        string home = System.IO.Path.GetDirectoryName(_target)!, stem = System.IO.Path.GetFileNameWithoutExtension(_target);
        string pictures = PictureFolder is null ? home : SessionState.Path.GetUnresolvedProviderPathFromPSPath(PictureFolder);
        string text;
        try {
            text = File.ReadAllText(path);
        }
        catch (Exception exception) when (IsFileProblem(exception)) {
            WriteError(new ErrorRecord(exception, "NotRead", ErrorCategory.ReadError, path));
            return;
        }
        var blocks = new List<MarkdownBlock>();
        var images = new List<string>();
        var files = new List<(string Path, byte[] Content)>();
        bool failed = false;
        foreach (MarkdownBlock block in Markdown.Diagrams(text)) {
            // One that was left out of the pipeline stays a block.
            if (diagrams.Find(diagram => diagram.Line == block.Line + 2) is not { } diagram)
                continue;
            // Another diagram stands there now: its text is not lost to the picture of an older one.
            if (diagram.Original != block.Source) {
                Changed(path);
                return;
            }
            string file = System.IO.Path.Combine(pictures, string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{stem}-{files.Count + 1}{(_format == DiagramFileFormat.Png ? ".png" : ".svg")}"));
            DiagramFormat format = _format == DiagramFileFormat.Png ? DiagramFormat.Png : DiagramFormat.Svg;
            failed |= !Try(diagram, () => {
                Rendering.PixelScene scene = Drawer.Scene(diagram, format, Stopped);
                object drawn = Drawer.Picture(scene, format, Stopped);
                files.Add((file, drawn as byte[] ?? s_utf8.GetBytes((string)drawn)));
                blocks.Add(block);
                images.Add(MarkdownCopy.Image(scene.AccessibleTitle, scene.AccessibleDescription, System.IO.Path.GetRelativePath(home, file)));
            });
        }
        if (failed)
            return;
        if (blocks.Count < diagrams.Count) {
            Changed(path);
            return;
        }
        files.Add((_target, s_utf8.GetBytes(MarkdownCopy.Replace(text, blocks, images))));
        foreach ((string file, _) in files) {
            if (NoClobber && File.Exists(file)) {
                Fail("FileExists", ErrorCategory.ResourceExists, $"'{Names.Clean(file)}' is there already, and -NoClobber keeps it.", file);
                return;
            }
            if (!HasFolder(file))
                return;
        }
        // One question for all of them: a copy without one of its pictures is of no use.
        if (!ShouldProcess(string.Join(", ", files.Select(static file => file.Path)), "Export diagrams"))
            return;
        try {
            // Drawing takes time, and an answer more: what was saved meanwhile is not written over.
            if (File.ReadAllText(path) != text) {
                Changed(path);
                return;
            }
        }
        catch (Exception exception) when (IsFileProblem(exception)) {
            WriteError(new ErrorRecord(exception, "NotRead", ErrorCategory.ReadError, path));
            return;
        }
        foreach ((string file, byte[] content) in files) {
            if (!Save(file, content))
                return;
        }
    }

    private void Changed(string path) =>
        Fail("DocumentChanged", ErrorCategory.InvalidData, $"'{Names.Clean(path)}' is no longer as it was when its diagrams were read. Nothing was written; read it again with Import-Diagram.", path);

    private bool HasFolder(string file) {
        if (Force || System.IO.Path.GetDirectoryName(file) is not { Length: > 0 } folder || Directory.Exists(folder))
            return true;
        Fail("FolderNotFound", ErrorCategory.ObjectNotFound, $"There is no folder '{Names.Clean(folder)}'. -Force makes it.", file);
        return false;
    }

    private bool Save(string file, byte[] content) {
        try {
            Write(file, System.IO.Path.GetDirectoryName(file), content);
        }
        catch (Exception exception) when (IsFileProblem(exception)) {
            WriteError(new ErrorRecord(exception, "NotWritten", exception is UnauthorizedAccessException ? ErrorCategory.PermissionDenied : ErrorCategory.WriteError, file));
            return false;
        }
        if (PassThru)
            WriteObject(new FileInfo(file));
        return true;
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
        string name = drawable switch {
            Diagram diagram => FileNames.Of(diagram.Name, diagram.Type?.ToString() ?? "Diagram"),
            ComparedDiagram compared => FileNames.Of(compared.After.Name, "Changes"),
            _ => FileNames.Of(((ChartModel)drawable).Title, "Chart"),
        };
        string file = System.IO.Path.Combine(_target, name + extension);
        // Two diagrams of one name: neither is lost.
        for (int i = 2; _written.Contains(file); i++)
            file = System.IO.Path.Combine(_target, string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{name}-{i}{extension}"));
        return file;
    }
}
