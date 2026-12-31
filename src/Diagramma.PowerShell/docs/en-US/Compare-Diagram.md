---
document type: cmdlet
external help file: Diagramma.PowerShell.dll-Help.xml
HelpUri: https://x64.se/Diagramma/cmdlets/compare-diagram/
Locale: en-US
Module Name: Diagramma
ms.date: 12-30-2026
PlatyPS schema version: 2024-05-01
title: Compare-Diagram
---

# Compare-Diagram

## SYNOPSIS

Says what changed between two versions of a diagram, or draws it.

## SYNTAX

### __AllParameterSets

```
Compare-Diagram [-ReferenceObject] <psobject> [-DifferenceObject] <psobject> [-AsDiagram]
 [-Security <Object>] [<CommonParameters>]
```

## ALIASES

This cmdlet has no aliases.

## DESCRIPTION

Outputs one object for each change: what happened (Added, Removed, Changed or Moved), to what, and where it is. The place is the one in the newer version, and for something that was removed the one in the older. Two diagrams that say the same give nothing.

With -AsDiagram it outputs one object with both versions. Show-Diagram, Export-Diagram and Convert-Diagram draw it: the newer diagram, with what changed marked in it. Some types, such as pie charts, can't show what was removed; then a warning names it.

Both have to be of the same type.

## EXAMPLES

### Example 1: See what changed

```powershell
Compare-Diagram 'flowchart LR; A --> B' 'flowchart LR; A --> C'
```

The first is the older one, as with Compare-Object.

### Example 2: Draw what changed

```powershell
Import-Diagram -Path ./flow.mmd |
    Edit-Diagram -Element A -Label 'Begin' |
    Compare-Diagram (Get-Item -Path ./flow.mmd) -AsDiagram |
    Export-Diagram -Path ./changes.svg
```

The newer one can come through the pipeline.

### Example 3: List what is gone

```powershell
Compare-Diagram 'flowchart LR; A --> B' 'flowchart LR; A' |
    Where-Object -Property Kind -EQ -Value Removed
```

Shows B and the link to it.

## PARAMETERS

### -AsDiagram

Outputs one object that the commands that draw take, in place of the changes.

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

### -DifferenceObject

The newer version, given in the same ways.

```yaml
Type: System.Management.Automation.PSObject
DefaultValue: ''
SupportsWildcards: false
Aliases: []
ParameterSets:
- Name: (All)
  Position: 1
  IsRequired: true
  ValueFromPipeline: true
  ValueFromPipelineByPropertyName: false
  ValueFromRemainingArguments: false
DontShow: false
AcceptedValues: []
HelpMessage: ''
```

### -ReferenceObject

The older version: what Import-Diagram, New-Diagram or Edit-Diagram gives, Mermaid text, a builder of the library, or a file from Get-Item.

```yaml
Type: System.Management.Automation.PSObject
DefaultValue: ''
SupportsWildcards: false
Aliases: []
ParameterSets:
- Name: (All)
  Position: 0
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

### CommonParameters

This cmdlet supports the common parameters: -Debug, -ErrorAction, -ErrorVariable,
-InformationAction, -InformationVariable, -OutBuffer, -OutVariable, -PipelineVariable,
-ProgressAction, -Verbose, -WarningAction, and -WarningVariable. For more information, see
[about_CommonParameters](https://go.microsoft.com/fwlink/?LinkID=113216).

## INPUTS

### System.Management.Automation.PSObject

The newer version.

## OUTPUTS

### Diagramma.PowerShell.ChangedPart

A change.

### Diagramma.PowerShell.ComparedDiagram

With -AsDiagram, both versions, to draw.

## NOTES

PowerShell 7.6 or later.

## RELATED LINKS

- [PowerShell guide](https://x64.se/lib/diagramma/powershell/)
- [Show-Diagram](https://x64.se/Diagramma/cmdlets/show-diagram/)
- [Edit-Diagram](https://x64.se/Diagramma/cmdlets/edit-diagram/)
