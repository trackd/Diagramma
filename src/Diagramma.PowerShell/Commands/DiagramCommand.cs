using System.Collections;
using System.Globalization;
using Diagramma.Charts;
using Diagramma.Mermaid;
using Diagramma.Mermaid.Syntax;

namespace Diagramma.PowerShell;

/// <summary>What the module's commands share: what they read, how they report, and that Ctrl+C stops them.</summary>
public abstract class DiagramCommand : PSCmdlet, IDisposable {
    private readonly CancellationTokenSource _stop = new();

    private protected DiagramCommand() { }

    /// <summary>Stops the work when the pipeline is stopped.</summary>
    private protected CancellationToken Stopped => _stop.Token;

    /// <inheritdoc/>
    protected override void StopProcessing() => _stop.Cancel();

    /// <summary>Lets go of what the command holds.</summary>
    public void Dispose() {
        Release();
        _stop.Dispose();
        GC.SuppressFinalize(this);
    }

    private protected virtual void Release() { }

    /// <summary>Runs what must work before the command can start; what is wrong with a parameter ends the command.</summary>
    private protected void Prepare(Action work) {
        try {
            work();
        }
        catch (SettingException exception) {
            ThrowTerminatingError(new ErrorRecord(exception, exception.Id, ErrorCategory.InvalidArgument, exception.Value));
        }
    }

    private protected void Fail(string id, ErrorCategory category, string message, object? target, Exception? cause = null) =>
        WriteError(new ErrorRecord(new InvalidOperationException(message, cause), id, category, target));

    /// <summary>Does one item's work; what goes wrong is that item's error, and the next one goes on.</summary>
    private protected bool Try(object? target, Action work) {
        try {
            work();
            return true;
        }
        catch (OperationCanceledException) when (Stopping) {
            throw new PipelineStoppedException();
        }
        catch (MermaidException exception) {
            WriteError(Mistake(exception, target));
        }
        catch (SettingException exception) {
            WriteError(new ErrorRecord(exception, exception.Id, ErrorCategory.InvalidArgument, target));
        }
        catch (Exception exception) when (exception is InvalidOperationException or ArgumentException or NotSupportedException or OverflowException && exception is not RuntimeException) {
            WriteError(new ErrorRecord(exception, "CannotDraw", ErrorCategory.InvalidOperation, target));
        }
        return false;
    }

    /// <summary>A diagram's mistake, with the library's code as its id (<c>MD102</c>) and the place in the file it came from.</summary>
    private static ErrorRecord Mistake(MermaidException exception, object? target) {
        DiagnosticCode? code = exception.Diagnostics.IsEmpty ? null : exception.Diagnostics.Span[0].Code;
        ErrorCategory category = code is { } known && known.IsLimit() ? ErrorCategory.LimitsExceeded
            : exception.Code is "UNSUPPORTED_FORMAT" ? ErrorCategory.NotImplemented : ErrorCategory.ParserError;
        var record = new ErrorRecord(exception, code is { } number ? CodeOf(number) : exception.Code, category, target);
        string where = target is Diagram { Path: { } path } diagram ? string.Create(CultureInfo.InvariantCulture, $"{Names.Clean(path)}:{diagram.Line + exception.Line - 1}: ") : "";
        string hint = target is Diagram { Path: null } text && !text.Source.Contains('\n', StringComparison.Ordinal) && exception.Line == 1
            ? "\nA diagram is one string. For the lines of a file use Import-Diagram, or Get-Content -Raw." : "";
        if (where.Length + hint.Length > 0)
            record.ErrorDetails = new ErrorDetails(where + exception.Message + hint);
        return record;
    }

    private protected static string CodeOf(DiagnosticCode code) => string.Create(CultureInfo.InvariantCulture, $"MD{(int)code}");

    /// <summary>
    /// The diagram that an object is: a <see cref="Diagram"/>, Mermaid text, or a builder. Anything else is an error, and null.
    /// </summary>
    private protected Diagram? Read(PSObject? input) => Drawable(input, charts: false) as Diagram;

    /// <summary>As <see cref="Read"/>, and a chart too.</summary>
    private protected object? Drawable(PSObject? input, bool charts = true) {
        switch (input?.BaseObject) {
            case Diagram diagram:
                return diagram;
            case string text:
                return new Diagram(text);
            case ChartModel or ComparedDiagram when charts:
                return input.BaseObject;
            case ChartModel chart:
                Fail("ChartNotSupported", ErrorCategory.InvalidType, "A chart has no Mermaid text. Show-Diagram, Export-Diagram and Convert-Diagram draw it as a picture.", chart);
                return null;
            case ComparedDiagram compared:
                Fail("ComparisonNotSupported", ErrorCategory.InvalidType, "What changed between two diagrams has no Mermaid text. Show-Diagram, Export-Diagram and Convert-Diagram draw it; its After is the newer diagram.", compared);
                return null;
            case MermaidBuilder builder:
                Diagram? built = null;
                Try(builder, () => built = new Diagram(builder.ToMermaid()));
                return built;
            case FileSystemInfo file:
                Fail("FileNotRead", ErrorCategory.InvalidType, $"This command does not read files. Read '{Names.Clean(file.Name)}' with Import-Diagram, and pipe the result here.", file);
                return null;
            case PSCustomObject when input.TypeNames.Contains("Deserialized.Diagramma.PowerShell.Diagram") && input.Properties["Source"]?.Value is string source:
                // From a job or another computer.
                return new Diagram(source, input.Properties["Name"]?.Value as string, input.Properties["Path"]?.Value as string, input.Properties["Line"]?.Value is int line ? line : 1);
            case null:
                Fail("NoInput", ErrorCategory.InvalidData, "The input is empty ($null).", null);
                return null;
            case IEnumerable list:
                object?[] items = [.. list.Cast<object?>().Take(2)];
                if (items.Length == 1)
                    return Drawable(items[0] is null ? null : PSObject.AsPSObject(items[0]), charts);
                Fail("ListNotSupported", ErrorCategory.InvalidType, "The input is a list in one piece. Pipe its items one by one.", input);
                return null;
            default:
                Fail("InputNotSupported", ErrorCategory.InvalidType, $"This is no diagram but {Names.Clean(input.BaseObject.GetType().ToString())}. It takes what New-Diagram and Import-Diagram give, Mermaid text, or a builder. New-Diagram makes a diagram from objects.", input);
                return null;
        }
    }

    /// <summary>The files that a path names. What is not in the file system, or is not there, is an error.</summary>
    private protected IEnumerable<string> Files(string path, bool isLiteral, bool withFolders = false) {
        System.Collections.ObjectModel.Collection<string> found;
        ProviderInfo provider;
        try {
            if (isLiteral)
                found = [SessionState.Path.GetUnresolvedProviderPathFromPSPath(path, out provider, out _)];
            else
                found = GetResolvedProviderPathFromPSPath(path, out provider);
        }
        catch (Exception exception) when (exception is ItemNotFoundException or System.Management.Automation.DriveNotFoundException or ProviderNotFoundException or PSArgumentException or ProviderInvocationException or NotSupportedException) {
            WriteError(new ErrorRecord(exception, "PathNotFound", ErrorCategory.ObjectNotFound, path));
            yield break;
        }
        if (!IsFileSystem(provider, path))
            yield break;
        foreach (string file in found) {
            if (File.Exists(file) || withFolders && Directory.Exists(file))
                yield return file;
            else if (!Directory.Exists(file))
                Fail("PathNotFound", ErrorCategory.ObjectNotFound, $"There is no file '{Names.Clean(file)}'.", path);
            else if (isLiteral || !WildcardPattern.ContainsWildcardCharacters(path))
                Fail("PathIsFolder", ErrorCategory.InvalidArgument, $"'{Names.Clean(file)}' is a folder. Name its files, for example with '*.mmd'.", path);
        }
    }

    private protected bool IsFileSystem(ProviderInfo provider, string path) {
        if (provider.ImplementingType == typeof(Microsoft.PowerShell.Commands.FileSystemProvider))
            return true;
        Fail("NotAFile", ErrorCategory.InvalidArgument, $"'{Names.Clean(path)}' is in {provider.Name}, not in the file system.", path);
        return false;
    }

    /// <summary>The diagrams of a file; none, and an error, where it cannot be read.</summary>
    private protected IReadOnlyList<Diagram> Open(string file) {
        try {
            return DiagramFile.Read(file);
        }
        catch (Exception exception) when (IsFileProblem(exception)) {
            WriteError(new ErrorRecord(exception, "NotRead", exception is UnauthorizedAccessException ? ErrorCategory.PermissionDenied : ErrorCategory.ReadError, file));
            return [];
        }
        catch (SettingException exception) {
            WriteError(new ErrorRecord(exception, exception.Id, ErrorCategory.InvalidData, file));
            return [];
        }
    }

    private protected static bool IsFileProblem(Exception exception) => exception is IOException or UnauthorizedAccessException or NotSupportedException or System.Security.SecurityException;
}
