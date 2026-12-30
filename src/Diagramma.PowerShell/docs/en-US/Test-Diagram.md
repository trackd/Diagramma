---
document type: cmdlet
external help file: Diagramma.PowerShell.dll-Help.xml
HelpUri: https://github.com/trackd/diagramma/blob/main/docs/guide/powershell.md
Locale: en-US
Module Name: Diagramma
ms.date: 12-30-2026
PlatyPS schema version: 2024-05-01
title: Test-Diagram
---

# Test-Diagram

## SYNOPSIS

Says whether a diagram is right, or what is wrong with it.

## SYNTAX

### InputObject (Default)

```
Test-Diagram [-InputObject] <psobject> [-Detailed] [-Strict] [-Security <Object>]
 [<CommonParameters>]
```

### Path

```
Test-Diagram -Path <string[]> [-Detailed] [-Strict] [-Security <Object>] [<CommonParameters>]
```

### LiteralPath

```
Test-Diagram -LiteralPath <string[]> [-Detailed] [-Strict] [-Security <Object>] [<CommonParameters>]
```

## ALIASES

This cmdlet has no aliases.

## DESCRIPTION

Outputs true for a diagram that can be drawn, and false for one with a mistake. With -Detailed it outputs the mistakes and warnings instead, each with its code, line and column, and nothing for a diagram that has none.

For a file, the lines are those of the file. A Markdown file is right if all its mermaid blocks are. For an SVG or PNG of Diagramma, the text in it is tested; one without text is an error.

## EXAMPLES

### Example 1: Test Mermaid text

```powershell
'flowchart LR; A --> B' | Test-Diagram
```

Outputs True.

### Example 2: See what is wrong

```powershell
'flowchart LR; A[Start --> B' | Test-Diagram -Detailed
```

Shows the code, the place and the message of the mistake.

### Example 3: Find the mistakes in your documents

```powershell
Get-ChildItem -Path . -Filter *.md -Recurse | Test-Diagram -Detailed -Strict | Format-Table -Property Path, Line, Message
```

Warnings count too. In a build, fail if there is any output.

## PARAMETERS

### -Detailed

Outputs what is wrong, one object each, in place of true or false.

```yaml
Type: System.Management.Automation.SwitchParameter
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

### -InputObject

What Import-Diagram, New-Diagram or Edit-Diagram gives, Mermaid text, or a builder of the library. One string is one diagram. A file from Get-Item or Get-ChildItem works too.

```yaml
Type: System.Management.Automation.PSObject
DefaultValue: ''
SupportsWildcards: false
Aliases: []
ParameterSets:
- Name: InputObject
  Position: 0
  IsRequired: true
  ValueFromPipeline: true
  ValueFromPipelineByPropertyName: false
  ValueFromRemainingArguments: false
DontShow: false
AcceptedValues: []
HelpMessage: ''
```

### -LiteralPath

The files to read, with every character as it is.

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
  ValueFromPipelineByPropertyName: false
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
SupportsWildcards: false
Aliases: []
ParameterSets:
- Name: Path
  Position: Named
  IsRequired: true
  ValueFromPipeline: false
  ValueFromPipelineByPropertyName: false
  ValueFromRemainingArguments: false
DontShow: false
AcceptedValues: []
HelpMessage: ''
```

### -Security

What a diagram may ask for. Give the name of a profile (Standard, Strict or Stricter), a hashtable of settings over the profile that its key Base names, such as @{ Base = 'Strict'; AllowedHosts = @('contoso.com') }, or a SecurityProfile of the library. Use Strict or Stricter for text from people you do not know. Without this parameter it is Standard.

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

### -Strict

A diagram with warnings is false too, such as one with a setting that Mermaid does not know.

```yaml
Type: System.Management.Automation.SwitchParameter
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

### System.Management.Automation.PSObject

A diagram, Mermaid text, a builder or a file.

## OUTPUTS

### System.Boolean

Whether the diagram is right.

### Diagramma.PowerShell.DiagramMistake

With -Detailed, each mistake and warning.

## NOTES

PowerShell 7.6 or later.

## RELATED LINKS

- [PowerShell guide](https://github.com/trackd/diagramma/blob/main/docs/guide/powershell.md)
- [Import-Diagram](Import-Diagram.md)
