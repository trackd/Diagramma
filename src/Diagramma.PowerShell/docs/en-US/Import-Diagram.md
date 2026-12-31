---
document type: cmdlet
external help file: Diagramma.PowerShell.dll-Help.xml
HelpUri: https://x64.se/Diagramma/cmdlets/import-diagram/
Locale: en-US
Module Name: Diagramma
ms.date: 12-30-2026
PlatyPS schema version: 2024-05-01
title: Import-Diagram
---

# Import-Diagram

## SYNOPSIS

Reads diagrams from Mermaid files, Markdown files and pictures.

## SYNTAX

### Path (Default)

```
Import-Diagram [-Path] <string[]> [-Security <Object>] [<CommonParameters>]
```

### LiteralPath

```
Import-Diagram -LiteralPath <string[]> [-Security <Object>] [<CommonParameters>]
```

## ALIASES

This cmdlet has no aliases.

## DESCRIPTION

Reads a Markdown file (.md or .markdown) for its mermaid blocks, a picture (.svg or .png) for the Mermaid text that Diagramma put into it, and every other file as one diagram. Each diagram knows its file and its line there, and errors name them.

A picture has no text in it if it was made with -NoSource or by another program, or if a program or website took it out. That is an error for this file, and the next one goes on. The text can come from a stranger, as the picture can: use -Security then.

The text is read but not checked: use Test-Diagram for that. A file may have 64 MB at most.

## EXAMPLES

### Example 1: Read a Mermaid file

```powershell
Import-Diagram -Path ./flow.mmd
```

Lists the type, the name and the place of the diagram.

### Example 2: Read all Markdown files below a folder

```powershell
Get-ChildItem -Path . -Filter *.md -Recurse | Import-Diagram
```

Outputs a diagram for each mermaid block.

### Example 3: Change the diagram of a file and write it back

```powershell
Import-Diagram -Path ./flow.mmd | Edit-Diagram -Direction TopToBottom | Export-Diagram -Path ./flow.mmd
```

Only Export-Diagram changes the file.

### Example 4: Get the text back from a picture

```powershell
Import-Diagram -Path ./flow.png | Export-Diagram -Path ./flow.mmd
```

Writes the Mermaid text that the picture was drawn from.

## PARAMETERS

### -LiteralPath

The files to read, with every character as it is: [ and * are no wildcards. Files from Get-ChildItem and Get-Item come in here.

```yaml
Type: System.String[]
DefaultValue: ''
SupportsWildcards: false
Aliases:
- PSPath
- LP
ParameterSets:
- Name: LiteralPath
  Position: Named
  IsRequired: true
  ValueFromPipeline: false
  ValueFromPipelineByPropertyName: true
  ValueFromRemainingArguments: false
DontShow: false
AcceptedValues: []
HelpMessage: ''
```

### -Path

The files to read. Wildcards are allowed.

```yaml
Type: System.String[]
DefaultValue: ''
SupportsWildcards: true
Aliases: []
ParameterSets:
- Name: Path
  Position: 0
  IsRequired: true
  ValueFromPipeline: true
  ValueFromPipelineByPropertyName: false
  ValueFromRemainingArguments: false
DontShow: false
AcceptedValues: []
HelpMessage: ''
```

### -Security

What a diagram may ask for. Give the name of a profile (Standard, Strict or Stricter), a hashtable of settings over the profile that its key Base names, such as @{ Base = 'Strict'; AllowedHosts = @('contoso.com') }, or a SecurityProfile of the library. Use Strict or Stricter for text from people you do not know. Without this parameter it is Standard. The limit on the length of the text and the types that are allowed are checked here; give it again to the command that draws.

```yaml
Type: System.Object
DefaultValue: ''
SupportsWildcards: false
Aliases: []
ParameterSets:
- Name: (All)
  Position: Named
  IsRequired: false
  ValueFromPipeline: false
  ValueFromPipelineByPropertyName: false
  ValueFromRemainingArguments: false
DontShow: false
AcceptedValues: []
HelpMessage: ''
```

### CommonParameters

This cmdlet supports the common parameters: -Debug, -ErrorAction, -ErrorVariable,
-InformationAction, -InformationVariable, -OutBuffer, -OutVariable, -PipelineVariable,
-ProgressAction, -Verbose, -WarningAction, and -WarningVariable. For more information, see
[about_CommonParameters](https://go.microsoft.com/fwlink/?LinkID=113216).

## INPUTS

### System.String[]

Paths. Files from Get-ChildItem come in by their property PSPath.

## OUTPUTS

### Diagramma.PowerShell.Diagram

A diagram for each file, block or picture, with Type, Name, Path, Line and Source.

## NOTES

PowerShell 7.6 or later.

## RELATED LINKS

- [PowerShell guide](https://x64.se/lib/diagramma/powershell/)
- [Test-Diagram](https://x64.se/Diagramma/cmdlets/test-diagram/)
- [Show-Diagram](https://x64.se/Diagramma/cmdlets/show-diagram/)
- [Export-Diagram](https://x64.se/Diagramma/cmdlets/export-diagram/)
