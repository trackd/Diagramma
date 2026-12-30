---
document type: cmdlet
external help file: Diagramma.PowerShell.dll-Help.xml
HelpUri: https://github.com/trackd/diagramma/blob/main/docs/guide/powershell.md
Locale: en-US
Module Name: Diagramma
ms.date: 12-29-2026
PlatyPS schema version: 2024-05-01
title: Get-DiagramElement
---

# Get-DiagramElement

## SYNOPSIS

Lists what is in a diagram.

## SYNTAX

### Element (Default)

```
Get-DiagramElement [[-Id] <string[]>] -InputObject <psobject> [-Group <string>] [-Kind <string>]
 [<CommonParameters>]
```

### Link

```
Get-DiagramElement -InputObject <psobject> -Link [-From <string>] [-To <string>] [-Kind <string>]
 [<CommonParameters>]
```

## ALIASES

This cmdlet has no aliases.

## DESCRIPTION

Outputs the parts of a diagram, such as boxes, participants, classes, tasks or the slices of a pie, and its groups; or with -Link, the lines between them. Their ids and indexes are what Edit-Diagram takes.

A type whose parts cannot be listed, such as Info, is an error. One without lines, such as a pie, outputs nothing with -Link.

## EXAMPLES

### Example 1: List the elements

```powershell
'flowchart LR; A[Start] --> B{Ready?} --> C' | Get-DiagramElement
```

Shows the id, kind and label of three elements.

### Example 2: List the links from one element

```powershell
'flowchart LR; A --> B; A --> C; B --> C' | Get-DiagramElement -Link -From A
```

Shows two of the three links, with their indexes.

### Example 3: Count the elements of each kind

```powershell
Import-Diagram -Path ./flow.mmd | Get-DiagramElement | Group-Object -Property Kind
```

The output is made of objects, so other commands can take it on.

## PARAMETERS

### -From

The element that a link starts at, by its id. Wildcards are allowed.

```yaml
Type: System.String
DefaultValue: ''
SupportsWildcards: true
Aliases: []
ParameterSets:
- Name: Link
  Position: Named
  IsRequired: false
  ValueFromPipeline: false
  ValueFromPipelineByPropertyName: false
  ValueFromRemainingArguments: false
DontShow: false
AcceptedValues: []
HelpMessage: ''
```

### -Group

The group that the elements are in, by its id. Wildcards are allowed, and an empty text means those in no group.

```yaml
Type: System.String
DefaultValue: ''
SupportsWildcards: true
Aliases: []
ParameterSets:
- Name: Element
  Position: Named
  IsRequired: false
  ValueFromPipeline: false
  ValueFromPipelineByPropertyName: false
  ValueFromRemainingArguments: false
DontShow: false
AcceptedValues: []
HelpMessage: ''
```

### -Id

The names of the elements in the Mermaid text. Wildcards are allowed.

```yaml
Type: System.String[]
DefaultValue: ''
SupportsWildcards: true
Aliases: []
ParameterSets:
- Name: Element
  Position: 0
  IsRequired: false
  ValueFromPipeline: false
  ValueFromPipelineByPropertyName: false
  ValueFromRemainingArguments: false
DontShow: false
AcceptedValues: []
HelpMessage: ''
```

### -InputObject

What Import-Diagram, New-Diagram or Edit-Diagram gives, Mermaid text, or a builder of the library. One string is one diagram.

```yaml
Type: System.Management.Automation.PSObject
DefaultValue: ''
SupportsWildcards: false
Aliases: []
ParameterSets:
- Name: (All)
  Position: Named
  IsRequired: true
  ValueFromPipeline: true
  ValueFromPipelineByPropertyName: false
  ValueFromRemainingArguments: false
DontShow: false
AcceptedValues: []
HelpMessage: ''
```

### -Kind

The shape of an element or the arrow of a link, by the name that it has in the output. Wildcards are allowed.

```yaml
Type: System.String
DefaultValue: ''
SupportsWildcards: true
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

### -Link

Lists the links instead of the elements.

```yaml
Type: System.Management.Automation.SwitchParameter
DefaultValue: ''
SupportsWildcards: false
Aliases: []
ParameterSets:
- Name: Link
  Position: Named
  IsRequired: true
  ValueFromPipeline: false
  ValueFromPipelineByPropertyName: false
  ValueFromRemainingArguments: false
DontShow: false
AcceptedValues: []
HelpMessage: ''
```

### -To

The element that a link ends at, by its id. Wildcards are allowed.

```yaml
Type: System.String
DefaultValue: ''
SupportsWildcards: true
Aliases: []
ParameterSets:
- Name: Link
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

A diagram, Mermaid text or a builder.

## OUTPUTS

### Diagramma.Editor.DiagramElement

Each element and group.

### Diagramma.Editor.DiagramLink

With -Link, each link.

## NOTES

PowerShell 7.6 or later.

## RELATED LINKS

- [PowerShell guide](https://github.com/trackd/diagramma/blob/main/docs/guide/powershell.md)
- [Edit-Diagram](Edit-Diagram.md)
