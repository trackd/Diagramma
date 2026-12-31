using Diagramma.Shared.Docs;

namespace Diagramma.PowerShell;

/// <summary>Keeps the pictures of Markdown files up to date with their diagrams.</summary>
[Cmdlet(VerbsData.Update, "DiagramPicture", HelpUri = "https://x64.se/Diagramma/cmdlets/update-diagrampicture/", DefaultParameterSetName = PathSet, SupportsShouldProcess = true)]
[OutputType(typeof(DiagramPicture))]
public sealed class UpdateDiagramPictureCommand : DrawingCommand {
    private const string PathSet = "Path", LiteralPathSet = "LiteralPath";
    private readonly HashSet<string> _known = new(StringComparer.Ordinal);
    private DocUpdate? _update;

    /// <summary>The Markdown files, or folders of them; wildcards are allowed.</summary>
    [Parameter(Mandatory = true, Position = 0, ValueFromPipeline = true, ParameterSetName = PathSet)]
    [ValidateNotNullOrEmpty]
    [SupportsWildcards]
    public string[] Path { get; set; } = [];

    /// <summary>The files or folders, with every character as it is.</summary>
    [Parameter(Mandatory = true, ValueFromPipelineByPropertyName = true, ParameterSetName = LiteralPathSet)]
    [Alias("PSPath", "LP")]
    [ValidateNotNullOrEmpty]
    public string[] LiteralPath { get; set; } = [];

    /// <summary>Writes nothing, and outputs the pictures that are missing or old.</summary>
    [Parameter]
    public SwitchParameter Check { get; set; }

    /// <summary>Replaces pictures that another program made.</summary>
    [Parameter]
    public SwitchParameter Force { get; set; }

    private protected override bool DrawsForDocuments => true;

    /// <inheritdoc/>
    protected override void BeginProcessing() {
        base.BeginProcessing();
        _update = new(Check, Force, Draw, Say) { MayWrite = file => ShouldProcess(file, "Draw diagram") };
    }

    /// <inheritdoc/>
    protected override void ProcessRecord() {
        bool isLiteral = ParameterSetName == LiteralPathSet;
        string here = SessionState.Path.CurrentFileSystemLocation.ProviderPath;
        foreach (string path in isLiteral ? LiteralPath : Path) {
            foreach (string found in Files(path, isLiteral, withFolders: true)) {
                if (!Directory.Exists(found) && !Markdown.IsMarkdown(found)) {
                    Fail("NotMarkdown", ErrorCategory.InvalidArgument, $"'{Names.Clean(found)}' is no Markdown file.", found);
                    continue;
                }
                try {
                    foreach (DocPage page in DocPage.Of(System.IO.Path.TrimEndingDirectorySeparator(found), here)) {
                        Stopped.ThrowIfCancellationRequested();
                        if (_known.Add(page.Path))
                            _update!.Draw(page, File.ReadAllText(page.Path));
                    }
                }
                catch (Exception exception) when (IsFileProblem(exception)) {
                    WriteError(new ErrorRecord(exception, "NotUpdated", exception is UnauthorizedAccessException ? ErrorCategory.PermissionDenied : ErrorCategory.WriteError, found));
                }
            }
        }
    }

    /// <inheritdoc/>
    protected override void EndProcessing() {
        base.EndProcessing();
        _update!.Finish();
        WriteVerbose($"{_known.Count} files, {_update.Diagrams} diagrams.");
    }

    private byte[]? Draw(DocPage page, MarkdownBlock block, string source, bool isPng) =>
        Draw(new Diagram(source, System.IO.Path.GetFileNameWithoutExtension(page.Path), page.Path, block.Line + 2), isPng ? DiagramFormat.Png : DiagramFormat.Svg) switch {
            byte[] png => png,
            string svg => Encoding.UTF8.GetBytes(svg),
            _ => null,
        };

    private void Say(DocNote note) {
        string picture = $"{note.Page.Name}:{note.Image.Line + 1}: The picture '{Names.Clean(note.Image.Target)}'";
        switch (note.State) {
            case DocState.Foreign:
                Fail("OtherPicture", ErrorCategory.ResourceExists, $"{picture} was made by something else. -Force replaces it.", note.Target);
                return;
            case DocState.Taken:
                Fail("PictureTaken", ErrorCategory.InvalidData, $"{picture} shows another diagram already, in {note.Other}.", note.Target);
                return;
            case DocState.Outside:
                Fail("PictureOutside", ErrorCategory.InvalidArgument, $"{picture} must be named from the Markdown file and be in '{note.Page.Root}'.", note.Image.Target);
                return;
            case DocState.Detached when !Check:
                WriteWarning($"{picture} is no longer drawn: something stands between it and the diagram below it.");
                return;
            default:
                WriteObject(new DiagramPicture(note.State switch {
                    DocState.Written => DiagramPictureStatus.Written,
                    DocState.Missing => DiagramPictureStatus.Missing,
                    DocState.Outdated => DiagramPictureStatus.Outdated,
                    _ => DiagramPictureStatus.Detached,
                }, note.Target!, note.Page.Path, note.Image.Line + 1));
                return;
        }
    }
}
