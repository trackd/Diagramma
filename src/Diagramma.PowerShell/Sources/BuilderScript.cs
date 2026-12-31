using System.Collections;
using Diagramma.Mermaid;

namespace Diagramma.PowerShell.Sources;

/// <summary>Runs -Begin, -Process and -End: they share their variables, have the builder as <c>$diagram</c>, and leave nothing behind.</summary>
internal static class BuilderScript {
    // Each block runs where it was written, so it sees the functions and variables from there.
    private const string Text = """
        param($__diagramma, $diagram)
        $__diagramma_run = if ($__diagramma['Handed']) {
            { $args[0].InvokeWithContext($null, [psvariable[]] @([psvariable]::new('diagram', $diagram), [psvariable]::new('_', $_))) }
        }
        else {
            { . $args[0] }
        }
        if ($null -ne $__diagramma['Begin']) {
            try {
                $__diagramma['Output'] = @(. $__diagramma_run $__diagramma['Begin'])
            }
            catch {
                $__diagramma['Fatal'] = $_
                return
            }
            if ($null -eq $diagram) {
                foreach ($__output in $__diagramma['Output']) {
                    if ($__output -is [Diagramma.Mermaid.MermaidBuilder]) {
                        $diagram = $__output
                    }
                }
            }
        }
        if ($null -eq $diagram) {
            return
        }
        $__diagramma['Diagram'] = $diagram
        foreach ($_ in $__diagramma['Items']) {
            try {
                $null = . $__diagramma_run $__diagramma['Process']
            }
            catch {
                $null = $__diagramma['Errors'].Add($_)
            }
        }
        if ($null -ne $__diagramma['End']) {
            $_ = $null
            try {
                $null = . $__diagramma_run $__diagramma['End']
            }
            catch {
                $__diagramma['Fatal'] = $_
            }
        }
        """;

    /// <returns>The builder, or null when nobody made one, the errors of single objects, and one that ended the work.</returns>
    internal static (MermaidBuilder? Builder, IReadOnlyList<ErrorRecord> Errors, ErrorRecord? Fatal) Run(
        SessionState session, MermaidBuilder? builder, ScriptBlock? begin, ScriptBlock process, ScriptBlock? end, IReadOnlyList<PSObject?> items) {
        var errors = new ArrayList();
        var state = new Hashtable {
            ["Begin"] = begin,
            ["Process"] = process,
            ["End"] = end,
            ["Items"] = items.ToArray(),
            ["Errors"] = errors,
            // Written outside of all modules and given to a function of one: it cannot see this script's variables, so it is handed them.
            ["Handed"] = process.Module is null && session.Module is not null
        };
        // In a scope of its own, below the caller's; a block runs with the variables of where it was written, wherever it was passed on.
        var script = ScriptBlock.Create(Text);
        session.InvokeCommand.InvokeScript(useLocalScope: true, process.Module?.NewBoundScriptBlock(script) ?? script, input: null, state, builder);
        return (state["Diagram"] is { } made ? Records.Unwrap(made) as MermaidBuilder : null, [.. errors.Cast<object>().Select(Own)],
            state["Fatal"] is { } fatal ? Own(fatal) : null);
    }

    /// <summary>The error of the block itself, without the call that PowerShell puts around one from a handed block.</summary>
    private static ErrorRecord Own(object error) {
        var record = (ErrorRecord)Records.Unwrap(error);
        return record.Exception is MethodInvocationException { InnerException: IContainsErrorRecord { ErrorRecord: { } inner } } ? inner : record;
    }
}
