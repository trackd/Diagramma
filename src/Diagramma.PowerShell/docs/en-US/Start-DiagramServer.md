---
document type: cmdlet
external help file: Diagramma.PowerShell.dll-Help.xml
HelpUri: https://github.com/trackd/diagramma/blob/main/docs/guide/powershell.md
Locale: en-US
Module Name: Diagramma
ms.date: 12-30-2026
PlatyPS schema version: 2024-05-01
title: Start-DiagramServer
---

# Start-DiagramServer

## SYNOPSIS

Lets an AI assistant check and draw diagrams.

## SYNTAX

### __AllParameterSets

```
Start-DiagramServer [<CommonParameters>]
```

## ALIASES

This cmdlet has no aliases.

## DESCRIPTION

Runs a server for the Model Context Protocol, which an assistant starts and talks to over stdin and stdout. The assistant can check the diagrams that it writes, correct them, and see them. It ends when the assistant closes it. Do not run it yourself: at a prompt it is an error.

Nothing else may write to stdout, so the assistant has to start pwsh with -NoProfile. The server reads and writes no files. It is the same as diagramma mcp of the command line, for a computer that has this module and not that tool.

## EXAMPLES

### Example 1: The command for an assistant

```powershell
pwsh -NoProfile -NonInteractive -Command Start-DiagramServer
```

Most assistants want the command, pwsh, and its arguments apart.

### Example 2: Add it to Claude Code

```powershell
claude mcp add diagramma -- pwsh -NoProfile -NonInteractive -Command Start-DiagramServer
```

Run this once.

### Example 3: With a module that is not installed

```powershell
pwsh -NoProfile -NonInteractive -Command "Import-Module /modules/Diagramma/Diagramma.psd1; Start-DiagramServer"
```

Give the full path of the module that you built.

## PARAMETERS

### CommonParameters

This cmdlet supports the common parameters: -Debug, -ErrorAction, -ErrorVariable,
-InformationAction, -InformationVariable, -OutBuffer, -OutVariable, -PipelineVariable,
-ProgressAction, -Verbose, -WarningAction, and -WarningVariable. For more information, see
[about_CommonParameters](https://go.microsoft.com/fwlink/?LinkID=113216).

## INPUTS

### None

You can't pipe objects to this command.

## OUTPUTS

### System.Void

Nothing. The answers go to the assistant.

## NOTES

PowerShell 7.6 or later.

## RELATED LINKS

- [PowerShell guide](https://github.com/trackd/diagramma/blob/main/docs/guide/powershell.md)
- [Test-Diagram](Test-Diagram.md)
