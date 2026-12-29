# Benchmark baseline (eef1bc4)

Parsers write scenes directly. `Parse` = `MermaidDiagram.Parse(source, 80)`, `Rasterize` = `DiagramScene.Rasterize(4, 8)`, `Sixel` = `DiagramSixel.WriteSixel` into a reused `TextBufferWriter`. Inputs: one block per family from `tests/Diagramma.Tests/Fixtures/mermaid.md` plus `flowchart-50` (50 nodes, 5 per rank, 45 edges).

Run: `dotnet run -c Release --project bench/Diagramma.Benchmarks -- --filter *` (ShortRun, so error bars are wide).

```

BenchmarkDotNet v0.15.2, Windows 11 (10.0.26300.10075)
Unknown processor
.NET SDK 10.0.404
  [Host]             : .NET 10.0.15 (10.0.1526.53008), X64 RyuJIT AVX2
  ShortRun-.NET 10.0 : .NET 10.0.15 (10.0.1526.53008), X64 RyuJIT AVX2

Job=ShortRun-.NET 10.0  Runtime=.NET 10.0  IterationCount=3  
LaunchCount=1  WarmupCount=3  

```
| Method    | Family             | Mean       | Error       | StdDev     | Gen0    | Gen1    | Gen2    | Allocated |
|---------- |------------------- |-----------:|------------:|-----------:|--------:|--------:|--------:|----------:|
| Parse     | architecture-beta  |   9.984 μs |   1.5842 μs |  0.0868 μs |  1.6632 |  0.0153 |       - |   13944 B |
| Rasterize | architecture-beta  |   5.253 μs |   4.1687 μs |  0.2285 μs |  2.0828 |  0.1221 |       - |   17488 B |
| Sixel     | architecture-beta  |  10.634 μs |   2.1256 μs |  0.1165 μs |       - |       - |       - |         - |
| Parse     | block-beta         |  16.576 μs |   6.1090 μs |  0.3349 μs |  1.8005 |  0.0305 |       - |   15288 B |
| Rasterize | block-beta         |   7.090 μs |   6.8219 μs |  0.3739 μs |  6.4087 |       - |       - |   53840 B |
| Sixel     | block-beta         |  22.020 μs |  11.5709 μs |  0.6342 μs |       - |       - |       - |         - |
| Parse     | C4Context          |   3.887 μs |   0.8447 μs |  0.0463 μs |  0.8049 |  0.0076 |       - |    6744 B |
| Rasterize | C4Context          |  25.265 μs |   2.6948 μs |  0.1477 μs |  0.9460 |       - |       - |    8032 B |
| Sixel     | C4Context          |   7.432 μs |   0.5347 μs |  0.0293 μs |       - |       - |       - |         - |
| Parse     | classDiagram       |   3.201 μs |   1.1527 μs |  0.0632 μs |  0.7782 |  0.0076 |       - |    6520 B |
| Rasterize | classDiagram       |   3.090 μs |   0.6365 μs |  0.0349 μs |  0.9842 |  0.0267 |       - |    8240 B |
| Sixel     | classDiagram       |   6.477 μs |   0.3569 μs |  0.0196 μs |       - |       - |       - |         - |
| Parse     | erDiagram          |   5.656 μs |   2.7778 μs |  0.1523 μs |  1.0986 |  0.0153 |       - |    9240 B |
| Rasterize | erDiagram          |   4.164 μs |   3.1051 μs |  0.1702 μs |  2.0218 |  0.1221 |       - |   17008 B |
| Sixel     | erDiagram          |  12.751 μs |   3.0487 μs |  0.1671 μs |       - |       - |       - |         - |
| Parse     | flowchart          |  12.518 μs |   1.7103 μs |  0.0937 μs |  1.8768 |  0.0458 |       - |   15744 B |
| Rasterize | flowchart          |  18.543 μs |   0.4908 μs |  0.0269 μs |  2.0142 |  0.1221 |       - |   17024 B |
| Sixel     | flowchart          |  11.308 μs |   1.3266 μs |  0.0727 μs |       - |       - |       - |         - |
| Parse     | flowchart-50       |  50.532 μs |   2.2333 μs |  0.1224 μs | 12.0239 |  2.3804 |       - |  100720 B |
| Rasterize | flowchart-50       |  99.522 μs |  47.4229 μs |  2.5994 μs | 34.4238 | 34.4238 | 34.4238 |  111367 B |
| Sixel     | flowchart-50       |  89.234 μs |  12.3424 μs |  0.6765 μs |       - |       - |       - |         - |
| Parse     | gantt              |  26.939 μs |   5.6930 μs |  0.3121 μs |  3.2959 |  0.0610 |       - |   27600 B |
| Rasterize | gantt              |  51.737 μs |  17.4744 μs |  0.9578 μs |  6.4087 |  1.2207 |       - |   54048 B |
| Sixel     | gantt              |  37.217 μs |  10.4176 μs |  0.5710 μs |       - |       - |       - |         - |
| Parse     | gitGraph           |  33.352 μs |  26.6975 μs |  1.4634 μs |  1.3428 |       - |       - |   11304 B |
| Rasterize | gitGraph           |  11.416 μs |   8.5733 μs |  0.4699 μs |  3.2501 |  0.3204 |       - |   27360 B |
| Sixel     | gitGraph           |  14.358 μs |   1.6341 μs |  0.0896 μs |       - |       - |       - |         - |
| Parse     | journey            |  31.896 μs |  13.8707 μs |  0.7603 μs |  3.9063 |  0.0610 |       - |   32776 B |
| Rasterize | journey            |   7.078 μs |   6.9514 μs |  0.3810 μs |  3.2806 |       - |       - |   27584 B |
| Sixel     | journey            |  15.215 μs |  17.2800 μs |  0.9472 μs |       - |       - |       - |         - |
| Parse     | kanban             |   5.573 μs |   0.9750 μs |  0.0534 μs |  1.4343 |  0.0229 |       - |   12032 B |
| Rasterize | kanban             |   8.336 μs |  12.3762 μs |  0.6784 μs |  3.0670 |  0.2747 |       - |   25824 B |
| Sixel     | kanban             |  21.473 μs |  11.0872 μs |  0.6077 μs |       - |       - |       - |         - |
| Parse     | mindmap            |  17.448 μs |  13.8515 μs |  0.7592 μs |  3.0518 |  0.1221 |       - |   25640 B |
| Rasterize | mindmap            |   7.769 μs |   8.5211 μs |  0.4671 μs |  9.0790 |       - |       - |   76176 B |
| Sixel     | mindmap            |  35.397 μs |   9.0627 μs |  0.4968 μs |       - |       - |       - |         - |
| Parse     | packet             |  21.714 μs |  11.6538 μs |  0.6388 μs |  2.4414 |  0.0305 |       - |   20672 B |
| Rasterize | packet             |   7.244 μs |   5.5569 μs |  0.3046 μs |  3.6621 |  0.4044 |       - |   30800 B |
| Sixel     | packet             |  20.785 μs |   6.2250 μs |  0.3412 μs |       - |       - |       - |         - |
| Parse     | pie                |  30.723 μs |  11.5719 μs |  0.6343 μs |  2.5024 |  0.0610 |       - |   21072 B |
| Rasterize | pie                | 337.933 μs | 248.3733 μs | 13.6142 μs |  5.3711 |  0.4883 |       - |   46368 B |
| Sixel     | pie                |  48.301 μs |  27.6832 μs |  1.5174 μs |       - |       - |       - |         - |
| Parse     | quadrantChart      |  48.370 μs |  10.2582 μs |  0.5623 μs |  5.6152 |  0.4272 |       - |   47232 B |
| Rasterize | quadrantChart      | 809.475 μs | 333.2664 μs | 18.2675 μs | 28.3203 | 28.3203 | 28.3203 |   92475 B |
| Sixel     | quadrantChart      | 159.627 μs |  18.0079 μs |  0.9871 μs |       - |       - |       - |         - |
| Parse     | radar-beta         |  72.458 μs |  52.2312 μs |  2.8630 μs |  7.2021 |  0.4883 |       - |   60496 B |
| Rasterize | radar-beta         |  67.680 μs |  30.3018 μs |  1.6609 μs | 38.4521 | 38.4521 | 38.4521 |  123194 B |
| Sixel     | radar-beta         |  88.881 μs |  34.5695 μs |  1.8949 μs |       - |       - |       - |         - |
| Parse     | requirementDiagram |   9.233 μs |   2.6929 μs |  0.1476 μs |  1.6327 |  0.0305 |       - |   13704 B |
| Rasterize | requirementDiagram |   5.550 μs |   3.1792 μs |  0.1743 μs |  3.1281 |  0.3052 |       - |   26288 B |
| Sixel     | requirementDiagram |  13.245 μs |   2.7508 μs |  0.1508 μs |       - |       - |       - |         - |
| Parse     | sankey-beta        |  16.494 μs |  12.5162 μs |  0.6861 μs |  2.8992 |  0.1373 |       - |   24344 B |
| Rasterize | sankey-beta        |  33.282 μs |   9.5110 μs |  0.5213 μs |  9.3994 |       - |       - |   79648 B |
| Sixel     | sankey-beta        | 131.201 μs | 230.2081 μs | 12.6185 μs |       - |       - |       - |         - |
| Parse     | sequenceDiagram    |   9.829 μs |   9.1377 μs |  0.5009 μs |  1.8158 |  0.0610 |       - |   15288 B |
| Rasterize | sequenceDiagram    |   9.640 μs |   9.8819 μs |  0.5417 μs |  3.2043 |  0.3052 |       - |   26960 B |
| Sixel     | sequenceDiagram    |  18.146 μs |   1.8129 μs |  0.0994 μs |       - |       - |       - |         - |
| Parse     | stateDiagram-v2    |   8.352 μs |   4.3481 μs |  0.2383 μs |  1.4496 |  0.0305 |       - |   12208 B |
| Rasterize | stateDiagram-v2    |   5.918 μs |   4.8105 μs |  0.2637 μs |  3.1128 |  0.2823 |       - |   26064 B |
| Sixel     | stateDiagram-v2    |  19.089 μs |   6.9495 μs |  0.3809 μs |       - |       - |       - |         - |
| Parse     | timeline           |  22.582 μs |  23.3559 μs |  1.2802 μs |  2.7161 |  0.0305 |       - |   22816 B |
| Rasterize | timeline           |   5.103 μs |   2.9453 μs |  0.1614 μs |  2.0142 |       - |       - |   16880 B |
| Sixel     | timeline           |   9.397 μs |   3.9647 μs |  0.2173 μs |       - |       - |       - |         - |
| Parse     | treemap-beta       |  20.413 μs |   4.1447 μs |  0.2272 μs |  2.6245 |  0.0610 |       - |   21968 B |
| Rasterize | treemap-beta       |  18.229 μs |  18.6366 μs |  1.0215 μs |  9.4299 |       - |       - |   79656 B |
| Sixel     | treemap-beta       | 164.054 μs | 199.4503 μs | 10.9325 μs |       - |       - |       - |         - |
| Parse     | xychart            |  49.015 μs |  11.7762 μs |  0.6455 μs |  4.2725 |  0.1831 |       - |   35984 B |
| Rasterize | xychart            |   5.409 μs |   9.1447 μs |  0.5013 μs |  8.2626 |  2.0599 |       - |   69344 B |
| Sixel     | xychart            |  75.737 μs |  67.7896 μs |  3.7158 μs |       - |       - |       - |         - |
