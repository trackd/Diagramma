# Comparison with other C# libraries

How many diagrams each library draws, and how long it takes from Mermaid text to SVG. One command repeats all of it.

The diagrams are the examples in [Mermaid's own documentation](https://github.com/mermaid-js/mermaid/tree/mermaid%4013.0.0/packages/docs/syntax), version 13.0.0: every one on
the pages about the syntax, 543 in all. None of them was written or chosen by us, except for two long flowcharts, which show how the time grows.

## Run it

You need the .NET 10 SDK and Git. From the root of this repository:

```sh
git clone --depth 1 --branch mermaid@13.0.0 https://github.com/mermaid-js/mermaid ../mermaid
dotnet run -c Release --project bench/Comparison -- ../mermaid
```

It prints the tables below, in about 20 minutes. With `count` at the end it only counts, in a few seconds. Close other programs while it measures.

## Which diagrams are drawn

"Drawn" means that the library gives back an SVG, without an error and within 30 seconds. **It does not say that the drawing is right**, or
pretty: look at a few before you choose. Many of these types are new, and the other libraries don't say that they aim at all of Mermaid 13.

| Type | Examples | Diagramma 0.1.0 | CanvasNet 0.4.2 | ChartForgeX 5.7.3 | Mermaider 0.20.2 | Meziantou 1.0.22 |
|---|---:|---:|---:|---:|---:|---:|
| agentflow | 11 | 11 | 0 | 0 | 0 | 0 |
| architecture | 6 | 6 | 0 | 0 | 3 | 0 |
| block | 30 | 30 | 0 | 0 | 30 | 30 |
| c4 | 6 | 6 | 0 | 6 | 5 | 6 |
| class | 37 | 37 | 37 | 36 | 35 | 37 |
| cynefin | 3 | 3 | 0 | 0 | 0 | 0 |
| er | 24 | 24 | 24 | 24 | 24 | 24 |
| eventmodeling | 13 | 13 | 0 | 13 | 0 | 13 |
| flowchart | 125 | 125 | 123 | 123 | 54 | 122 |
| gantt | 11 | 11 | 11 | 9 | 10 | 11 |
| gitGraph | 35 | 35 | 35 | 34 | 34 | 35 |
| ishikawa | 1 | 1 | 0 | 1 | 0 | 1 |
| journey | 1 | 1 | 0 | 1 | 1 | 1 |
| json | 2 | 2 | 0 | 0 | 0 | 0 |
| kanban | 3 | 3 | 0 | 2 | 3 | 3 |
| mindmap | 17 | 17 | 17 | 16 | 17 | 17 |
| packet | 4 | 4 | 4 | 0 | 4 | 4 |
| pie | 2 | 2 | 2 | 2 | 2 | 2 |
| quadrantChart | 3 | 3 | 0 | 3 | 3 | 3 |
| radar | 3 | 3 | 0 | 0 | 0 | 0 |
| railroad | 1 | 1 | 0 | 0 | 0 | 0 |
| railroad-abnf | 2 | 2 | 0 | 0 | 0 | 0 |
| railroad-ebnf | 9 | 9 | 0 | 0 | 0 | 0 |
| railroad-peg | 2 | 2 | 0 | 0 | 0 | 0 |
| requirement | 8 | 8 | 0 | 8 | 8 | 8 |
| sankey | 8 | 8 | 0 | 8 | 8 | 8 |
| sequence | 36 | 36 | 36 | 36 | 36 | 36 |
| state | 21 | 21 | 20 | 20 | 21 | 20 |
| swimlane | 11 | 11 | 0 | 0 | 0 | 0 |
| timeline | 14 | 14 | 0 | 14 | 14 | 14 |
| treemap | 8 | 8 | 0 | 0 | 8 | 8 |
| treeView | 13 | 13 | 0 | 13 | 13 | 0 |
| usecase | 23 | 23 | 0 | 0 | 0 | 0 |
| venn | 6 | 6 | 0 | 4 | 0 | 0 |
| wardley | 19 | 19 | 0 | 0 | 0 | 0 |
| xychart | 8 | 8 | 0 | 8 | 8 | 8 |
| yaml | 1 | 1 | 0 | 0 | 0 | 0 |
| zenuml | 16 | 16 | 0 | 9 | 0 | 0 |
| **All** | **543** | **543** | **309** | **390** | **341** | **411** |

## How long it takes

Of each type that all five libraries draw, the example of middle length. `chain-50` and `chain-200` are flowcharts of that many boxes in a row. Less is better;
the second number is the 99.9 % confidence interval.

| Time, ms | Diagramma | CanvasNet | ChartForgeX | Mermaider | Meziantou |
|---|---:|---:|---:|---:|---:|
| class (classDiagram-8) | 0.010 ±0.000 | 2.786 ±0.006 | 0.326 ±0.003 | 0.075 ±0.000 | 0.014 ±0.000 |
| er (entityRelationshipDiagram-7) | 0.032 ±0.000 | 4.488 ±0.085 | 3.070 ±0.232 | 0.231 ±0.001 | 0.045 ±0.000 |
| flowchart (flowchart-16) | 0.007 ±0.000 | 2.595 ±0.077 | 0.212 ±0.001 | 0.041 ±0.000 | 0.011 ±0.000 |
| gantt (gantt-9) | 0.018 ±0.000 | 3.363 ±0.009 | 0.400 ±0.003 | 0.083 ±0.000 | 0.024 ±0.000 |
| gitGraph (gitgraph-31) | 0.032 ±0.000 | 4.006 ±0.010 | 0.316 ±0.001 | 0.097 ±0.000 | 0.043 ±0.000 |
| mindmap (mindmap-13) | 0.012 ±0.000 | 2.971 ±0.008 | 1.116 ±0.006 | 0.075 ±0.000 | 0.012 ±0.000 |
| pie (pie-2) | 0.019 ±0.000 | 2.824 ±0.005 | 1.168 ±0.005 | 0.087 ±0.000 | 0.029 ±0.000 |
| sequence (sequenceDiagram-4) | 0.011 ±0.000 | 2.892 ±0.006 | 0.506 ±0.002 | 0.066 ±0.000 | 0.021 ±0.000 |
| state (stateDiagram-13) | 0.019 ±0.000 | 4.778 ±0.015 | 0.601 ±0.006 | 0.081 ±0.000 | 0.031 ±0.000 |
| flowchart (chain-50) | 0.123 ±0.000 | 12.857 ±0.241 | 8.952 ±0.188 | 1.001 ±0.005 | 0.378 ±0.001 |
| flowchart (chain-200) | 0.524 ±0.002 | – | 30.646 ±1.229 | 5.746 ±0.139 | 2.196 ±0.089 |

| Allocated, KB | Diagramma | CanvasNet | ChartForgeX | Mermaider | Meziantou |
|---|---:|---:|---:|---:|---:|
| class (classDiagram-8) | 17 | 3,536 | 604 | 133 | 32 |
| er (entityRelationshipDiagram-7) | 41 | 5,584 | 4,394 | 424 | 85 |
| flowchart (flowchart-16) | 15 | 3,174 | 394 | 89 | 27 |
| gantt (gantt-9) | 30 | 4,487 | 548 | 124 | 47 |
| gitGraph (gitgraph-31) | 49 | 5,688 | 505 | 141 | 79 |
| mindmap (mindmap-13) | 24 | 3,640 | 2,268 | 118 | 28 |
| pie (pie-2) | 29 | 3,653 | 1,868 | 125 | 51 |
| sequence (sequenceDiagram-4) | 20 | 3,773 | 762 | 103 | 42 |
| state (stateDiagram-13) | 24 | 6,018 | 968 | 145 | 60 |
| flowchart (chain-50) | 98 | 20,230 | 11,776 | 1,260 | 828 |
| flowchart (chain-200) | 330 | – | 48,886 | 5,471 | 3,256 |

CanvasNet limits a picture to 8,192 pixels a side, and `chain-200` is longer than that. It would draw it at a smaller scale.

Measured on 2026-12-31 on a virtual machine in the cloud:

```text
BenchmarkDotNet 0.15.8, Ubuntu 24.04.5 LTS
Intel Xeon 2.70 GHz, 4 cores
.NET SDK 10.0.116
```

## What to keep in mind

- **We wrote Diagramma and this comparison.** Each library is called by its shortest public way with its own defaults, in [Libraries.cs](Libraries.cs).
  If you know a better way for one of them, please open an issue.
- **The libraries don't do the same work.** Some draw shadows, measure text more carefully or write more into the SVG. CanvasNet makes its SVG through its
  Viewer package, which has other things to do as well. A shorter time is not a better drawing.
- **The program is warm.** The first drawing after a start takes far longer in every library, and the order can be another one there. This does not measure it.
- **A difference of a few microseconds matters to almost nobody.** On most of the small examples Diagramma and Meziantou are close, and on the mindmap they are level.
- PNG is not compared, because not all of these libraries make one.
- The versions are the newest on nuget.org on the day of the measurement.
