---
document type: cmdlet
external help file: Diagramma.PowerShell.dll-Help.xml
HelpUri: https://x64.se/Diagramma/cmdlets/new-diagramchart/
Locale: en-US
Module Name: Diagramma
ms.date: 12-30-2026
PlatyPS schema version: 2024-05-01
title: New-DiagramChart
---

# New-DiagramChart

## SYNOPSIS

Makes a chart of numbers.

## SYNTAX

### __AllParameterSets

```
New-DiagramChart [[-Kind] <DiagramChartKind>] -InputObject <psobject> [-X <Object>] [-Y <Object[]>]
 [-Group <Object>] [-First <int>] [-Title <string>] [-Stacking <ChartStacking>]
 [-Scale <ChartScale>] [-Unit <string>] [-Horizontal] [<CommonParameters>]
```

## ALIASES

This cmdlet has no aliases.

## DESCRIPTION

Draws the values of objects, or numbers from the pipeline, as lines, areas, bars, steps, points, a histogram or a pie. Show-Diagram, Export-Diagram and Convert-Diagram draw the chart.

A chart is a picture of its own and not Mermaid text, so it can be SVG or PNG but not characters. For bars and pies as Mermaid text, use New-Diagram with -Type XyChart or PieChart.

## EXAMPLES

### Example 1: Draw a few numbers

```powershell
3, 1, 4, 1, 5 | New-DiagramChart | Export-Diagram -Path ./numbers.svg
```

Numbers alone make a line.

### Example 2: Compare the size of files

```powershell
Get-ChildItem -Path . -File | New-DiagramChart -Kind Bar -X Name -Y @{ Name = 'Size'; Expression = { $_.Length / 1KB } } -Unit KB -Horizontal | Export-Diagram -Path ./files.png
```

The values are the sizes in KB, which a calculated property works out.

### Example 3: Draw a series for each group

```powershell
$sales = foreach ($year in 2025, 2026) {
    foreach ($quarter in 1..4) {
        [pscustomobject] @{ Year = $year; Quarter = "Q$quarter"; Sold = 10 * $quarter + $year - 2020 }
    }
}
$sales | New-DiagramChart -Kind Bar -X Quarter -Y Sold -Group Year -Title Sales | Export-Diagram -Path ./sales.svg
```

Each year has bars in its own colour.

## PARAMETERS

### -First

How many objects to draw at most. A warning says how many are left out.

```yaml
Type: System.Int32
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

### -Group

What tells the series apart. Give a property's name, a script block in which $_ is the object, or a calculated property as Select-Object takes it: @{ Name = 'KB'; Expression = { $_.Length / 1KB } }.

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

### -Horizontal

Draws the bars to the right, with the names down the side.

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

The objects, or the numbers themselves.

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

How the values are drawn: Line, Area, Bar, Step, Scatter, Histogram or Pie. Without it, names get bars, and numbers and times get a line.

```yaml
Type: Diagramma.PowerShell.DiagramChartKind
DefaultValue: ''
SupportsWildcards: false
Aliases: []
ParameterSets:
- Name: (All)
  Position: 0
  IsRequired: false
  ValueFromPipeline: false
  ValueFromPipelineByPropertyName: false
  ValueFromRemainingArguments: false
DontShow: false
AcceptedValues: []
HelpMessage: ''
```

### -Scale

Linear, or Logarithmic for values that are very different in size.

```yaml
Type: Diagramma.Charts.ChartScale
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

### -Stacking

Whether bars and areas stand on each other: None, Stacked or Percent.

```yaml
Type: Diagramma.Charts.ChartStacking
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

### -Title

The heading.

```yaml
Type: System.String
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

### -Unit

The unit to write behind the values.

```yaml
Type: System.String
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

### -X

What stands along the chart: names, numbers or times. Give a property's name, a script block in which $_ is the object, or a calculated property as Select-Object takes it: @{ Name = 'KB'; Expression = { $_.Length / 1KB } }.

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

### -Y

The values. Give a property's name, a script block in which $_ is the object, or a calculated property as Select-Object takes it: @{ Name = 'KB'; Expression = { $_.Length / 1KB } }. Several make a series each. Without it, that is the property Value or Count, or else the first property that is a number and no Id; for processes it is WorkingSet64. -Verbose says which.

```yaml
Type: System.Object[]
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

Any objects, or numbers.

## OUTPUTS

### Diagramma.Charts.ChartModel

The chart.

## NOTES

PowerShell 7.6 or later.

## RELATED LINKS

- [PowerShell guide](https://x64.se/lib/diagramma/powershell/)
- [New-Diagram](https://x64.se/Diagramma/cmdlets/new-diagram/)
- [Export-Diagram](https://x64.se/Diagramma/cmdlets/export-diagram/)
