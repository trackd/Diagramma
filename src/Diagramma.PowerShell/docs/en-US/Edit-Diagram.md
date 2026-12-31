---
document type: cmdlet
external help file: Diagramma.PowerShell.dll-Help.xml
HelpUri: https://x64.se/Diagramma/cmdlets/edit-diagram/
Locale: en-US
Module Name: Diagramma
ms.date: 12-30-2026
PlatyPS schema version: 2024-05-01
title: Edit-Diagram
---

# Edit-Diagram

## SYNOPSIS

Outputs a changed copy of a diagram.

## SYNTAX

### Diagram (Default)

```
Edit-Diagram -InputObject <psobject> [-Direction <DiagramDirection>] [-Theme <MermaidTheme>]
 [-Config <IDictionary>] [<CommonParameters>]
```

### Add

```
Edit-Diagram -InputObject <psobject> -Add <string> [-Behind <string>] [-Id <string>]
 [-Kind <string>] [-Group <string>] [-After <int>] [-Fill <string>] [-Stroke <string>]
 [-TextColor <string>] [<CommonParameters>]
```

### Element

```
Edit-Diagram -InputObject <psobject> -Element <string[]> [-Move <DiagramMove>]
 [-Value <IDictionary>] [-Label <string>] [-Kind <string>] [-Group <string>] [-Fill <string>]
 [-Stroke <string>] [-TextColor <string>] [<CommonParameters>]
```

### RemoveElement

```
Edit-Diagram -InputObject <psobject> -Element <string[]> -Remove [<CommonParameters>]
```

### Connect

```
Edit-Diagram -InputObject <psobject> -Connect <string> -To <string> [-Label <string>]
 [-Kind <string>] [-After <int>] [<CommonParameters>]
```

### Link

```
Edit-Diagram -InputObject <psobject> -Link <int[]> [-Label <string>] [-Kind <string>] [-Reverse]
 [<CommonParameters>]
```

### RemoveLink

```
Edit-Diagram -InputObject <psobject> -Link <int[]> -Remove [<CommonParameters>]
```

## ALIASES

This cmdlet has no aliases.

## DESCRIPTION

Changes the direction, the settings, the elements or the links of a diagram, and leaves the rest of its text as it is. The result is a new diagram: the one that came in stays as it was, and so does the file it is from, also with -Add and -Remove. Use Export-Diagram to write the result.

Which changes are possible depends on the type of the diagram. One that is not is an error.

## EXAMPLES

### Example 1: Add an element and connect it

```powershell
'flowchart LR; A[Start] --> B' | Edit-Diagram -Add 'Send the bill' -Id bill -Fill '#ffd8a8' | Edit-Diagram -Connect B -To bill -Label paid | Show-Diagram -As Text
```

Each command outputs a new diagram, so they can follow each other.

### Example 2: Change a label

```powershell
'flowchart LR; A[Start] --> B' | Edit-Diagram -Element A -Label 'Begin here' | Convert-Diagram -To Mermaid
```

Only the text of that box changes. Convert-Diagram shows the new Mermaid text.

### Example 3: Take links out

```powershell
$diagram = 'flowchart LR; A --> B; B --> A' | Edit-Diagram -Direction LeftToRight
$diagram | Edit-Diagram -Link ($diagram | Get-DiagramElement -Link -From B) -Remove | Convert-Diagram -To Mermaid
```

The diagram in the variable still has both links.

### Example 4: Set the theme and a setting

```powershell
Import-Diagram -Path ./flow.mmd | Edit-Diagram -Theme Forest -Config @{ flowchart = @{ curve = 'basis' } } | Convert-Diagram -To Mermaid
```

Both go into the text, so other programs draw it so too.

### Example 5: Add a slice to a pie and move it

```powershell
"pie`n'Paid' : 3`n'Open' : 1" | Edit-Diagram -Add 'Late' -Behind Paid | Edit-Diagram -Element Late -Move Up | Get-DiagramElement
```

The new slice gets a value like the one before it.

### Example 6: Change a value

```powershell
"pie`n'Paid' : 3`n'Open' : 1" | Edit-Diagram -Element Open -Value @{ Value = 2 } | Convert-Diagram -To Mermaid
```

The other slices stay as they are.

## PARAMETERS

### -Add

Adds an element with this label. With -Kind group it is a group.

```yaml
Type: System.String
DefaultValue: ''
SupportsWildcards: false
Aliases: []
ParameterSets:
- Name: Add
  Position: Named
  IsRequired: true
  ValueFromPipeline: false
  ValueFromPipelineByPropertyName: false
  ValueFromRemainingArguments: false
DontShow: false
AcceptedValues: []
HelpMessage: ''
```

### -After

In a sequence diagram, the message to write the new one behind, by its index. -1 is before the first. Without it, the new one is the last.

```yaml
Type: System.Int32
DefaultValue: ''
SupportsWildcards: false
Aliases: []
ParameterSets:
- Name: Add
  Position: Named
  IsRequired: false
  ValueFromPipeline: false
  ValueFromPipelineByPropertyName: false
  ValueFromRemainingArguments: false
- Name: Connect
  Position: Named
  IsRequired: false
  ValueFromPipeline: false
  ValueFromPipelineByPropertyName: false
  ValueFromRemainingArguments: false
DontShow: false
AcceptedValues: []
HelpMessage: ''
```

### -Behind

The element to add the new one behind, in a type without links such as a pie chart, a timeline or a mindmap. The new one is of the same kind, so -Kind and the other parameters for a new element do not go with it.

```yaml
Type: System.String
DefaultValue: ''
SupportsWildcards: false
Aliases: []
ParameterSets:
- Name: Add
  Position: Named
  IsRequired: false
  ValueFromPipeline: false
  ValueFromPipelineByPropertyName: false
  ValueFromRemainingArguments: false
DontShow: false
AcceptedValues: []
HelpMessage: ''
```

### -Config

Settings of Mermaid to write into the diagram's text, such as @{ flowchart = @{ curve = 'basis' } }. A value of $null takes a setting out.

```yaml
Type: System.Collections.IDictionary
DefaultValue: ''
SupportsWildcards: false
Aliases: []
ParameterSets:
- Name: Diagram
  Position: Named
  IsRequired: false
  ValueFromPipeline: false
  ValueFromPipelineByPropertyName: false
  ValueFromRemainingArguments: false
DontShow: false
AcceptedValues: []
HelpMessage: ''
```

### -Connect

Adds a link that starts at this element.

```yaml
Type: System.String
DefaultValue: ''
SupportsWildcards: false
Aliases: []
ParameterSets:
- Name: Connect
  Position: Named
  IsRequired: true
  ValueFromPipeline: false
  ValueFromPipelineByPropertyName: false
  ValueFromRemainingArguments: false
DontShow: false
AcceptedValues: []
HelpMessage: ''
```

### -Direction

Where the diagram flows: TopToBottom, BottomToTop, LeftToRight or RightToLeft.

```yaml
Type: Diagramma.Mermaid.DiagramDirection
DefaultValue: ''
SupportsWildcards: false
Aliases: []
ParameterSets:
- Name: Diagram
  Position: Named
  IsRequired: false
  ValueFromPipeline: false
  ValueFromPipelineByPropertyName: false
  ValueFromRemainingArguments: false
DontShow: false
AcceptedValues: []
HelpMessage: ''
```

### -Element

The elements or groups to change, by their id or their text, or as Get-DiagramElement outputs them. A text has to belong to one element only.

```yaml
Type: System.String[]
DefaultValue: ''
SupportsWildcards: false
Aliases: []
ParameterSets:
- Name: Element
  Position: Named
  IsRequired: true
  ValueFromPipeline: false
  ValueFromPipelineByPropertyName: false
  ValueFromRemainingArguments: false
- Name: RemoveElement
  Position: Named
  IsRequired: true
  ValueFromPipeline: false
  ValueFromPipelineByPropertyName: false
  ValueFromRemainingArguments: false
DontShow: false
AcceptedValues: []
HelpMessage: ''
```

### -Fill

The colour inside, as '#ffd8a8' or 'orange'.

```yaml
Type: System.String
DefaultValue: ''
SupportsWildcards: false
Aliases: []
ParameterSets:
- Name: Add
  Position: Named
  IsRequired: false
  ValueFromPipeline: false
  ValueFromPipelineByPropertyName: false
  ValueFromRemainingArguments: false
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

### -Group

The group to put the element in, by its id or its label. A group that is not there is made, and an empty text takes the element out of its group. In a type without links, such as a mindmap or a timeline, it is the element to put this one into.

```yaml
Type: System.String
DefaultValue: ''
SupportsWildcards: false
Aliases: []
ParameterSets:
- Name: Add
  Position: Named
  IsRequired: false
  ValueFromPipeline: false
  ValueFromPipelineByPropertyName: false
  ValueFromRemainingArguments: false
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

The new element's name in the Mermaid text. Without it, one is made from the label.

```yaml
Type: System.String
DefaultValue: ''
SupportsWildcards: false
Aliases: []
ParameterSets:
- Name: Add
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

The shape of an element or the arrow of a link, by the name that Get-DiagramElement shows. A wrong one is an error that lists the right ones.

```yaml
Type: System.String
DefaultValue: ''
SupportsWildcards: false
Aliases: []
ParameterSets:
- Name: Add
  Position: Named
  IsRequired: false
  ValueFromPipeline: false
  ValueFromPipelineByPropertyName: false
  ValueFromRemainingArguments: false
- Name: Element
  Position: Named
  IsRequired: false
  ValueFromPipeline: false
  ValueFromPipelineByPropertyName: false
  ValueFromRemainingArguments: false
- Name: Connect
  Position: Named
  IsRequired: false
  ValueFromPipeline: false
  ValueFromPipelineByPropertyName: false
  ValueFromRemainingArguments: false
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

### -Label

The new text. An empty text takes the label of a link away.

```yaml
Type: System.String
DefaultValue: ''
SupportsWildcards: false
Aliases: []
ParameterSets:
- Name: Element
  Position: Named
  IsRequired: false
  ValueFromPipeline: false
  ValueFromPipelineByPropertyName: false
  ValueFromRemainingArguments: false
- Name: Connect
  Position: Named
  IsRequired: false
  ValueFromPipeline: false
  ValueFromPipelineByPropertyName: false
  ValueFromRemainingArguments: false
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

### -Link

The links to change, by their index or as Get-DiagramElement -Link outputs them. The first link has the index 0.

```yaml
Type: System.Int32[]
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
- Name: RemoveLink
  Position: Named
  IsRequired: true
  ValueFromPipeline: false
  ValueFromPipelineByPropertyName: false
  ValueFromRemainingArguments: false
DontShow: false
AcceptedValues: []
HelpMessage: ''
```

### -Move

Changes places with the element before it (Up) or behind it (Down), in a type without links. It takes one element at a time.

```yaml
Type: Diagramma.PowerShell.DiagramMove
DefaultValue: ''
SupportsWildcards: false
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

### -Remove

Leaves the elements or links out of the copy. The links of an element go with it.

```yaml
Type: System.Management.Automation.SwitchParameter
DefaultValue: ''
SupportsWildcards: false
Aliases: []
ParameterSets:
- Name: RemoveElement
  Position: Named
  IsRequired: true
  ValueFromPipeline: false
  ValueFromPipelineByPropertyName: false
  ValueFromRemainingArguments: false
- Name: RemoveLink
  Position: Named
  IsRequired: true
  ValueFromPipeline: false
  ValueFromPipelineByPropertyName: false
  ValueFromRemainingArguments: false
DontShow: false
AcceptedValues: []
HelpMessage: ''
```

### -Reverse

Turns the links round.

```yaml
Type: System.Management.Automation.SwitchParameter
DefaultValue: ''
SupportsWildcards: false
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

### -Stroke

The colour of the outline.

```yaml
Type: System.String
DefaultValue: ''
SupportsWildcards: false
Aliases: []
ParameterSets:
- Name: Add
  Position: Named
  IsRequired: false
  ValueFromPipeline: false
  ValueFromPipelineByPropertyName: false
  ValueFromRemainingArguments: false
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

### -TextColor

The colour of the text.

```yaml
Type: System.String
DefaultValue: ''
SupportsWildcards: false
Aliases: []
ParameterSets:
- Name: Add
  Position: Named
  IsRequired: false
  ValueFromPipeline: false
  ValueFromPipelineByPropertyName: false
  ValueFromRemainingArguments: false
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

### -Theme

The theme to write into the diagram's text. To choose colours for one drawing only, use -Theme of the command that draws.

```yaml
Type: Diagramma.Mermaid.MermaidTheme
DefaultValue: ''
SupportsWildcards: false
Aliases: []
ParameterSets:
- Name: Diagram
  Position: Named
  IsRequired: false
  ValueFromPipeline: false
  ValueFromPipelineByPropertyName: false
  ValueFromRemainingArguments: false
DontShow: false
AcceptedValues: []
HelpMessage: ''
```

### -To

The element that the new link ends at.

```yaml
Type: System.String
DefaultValue: ''
SupportsWildcards: false
Aliases: []
ParameterSets:
- Name: Connect
  Position: Named
  IsRequired: true
  ValueFromPipeline: false
  ValueFromPipelineByPropertyName: false
  ValueFromRemainingArguments: false
DontShow: false
AcceptedValues: []
HelpMessage: ''
```

### -Value

Numbers, dates and durations to change, as a hashtable with the names that Get-DiagramElement shows in Values, such as @{ Value = 7 } for a slice of a pie or @{ Length = '5d' } for a task. Dates and time spans work too.

```yaml
Type: System.Collections.IDictionary
DefaultValue: ''
SupportsWildcards: false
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

### CommonParameters

This cmdlet supports the common parameters: -Debug, -ErrorAction, -ErrorVariable,
-InformationAction, -InformationVariable, -OutBuffer, -OutVariable, -PipelineVariable,
-ProgressAction, -Verbose, -WarningAction, and -WarningVariable. For more information, see
[about_CommonParameters](https://go.microsoft.com/fwlink/?LinkID=113216).

## INPUTS

### System.Management.Automation.PSObject

A diagram, Mermaid text or a builder.

## OUTPUTS

### Diagramma.PowerShell.Diagram

The changed copy.

## NOTES

PowerShell 7.6 or later.

## RELATED LINKS

- [PowerShell guide](https://x64.se/lib/diagramma/powershell/)
- [Get-DiagramElement](https://x64.se/Diagramma/cmdlets/get-diagramelement/)
- [Export-Diagram](https://x64.se/Diagramma/cmdlets/export-diagram/)
