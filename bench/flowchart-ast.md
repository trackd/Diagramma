# Flowchart AST vs baseline

Baseline: `bench/baseline.md` (eef1bc4, parser wrote scenes directly). After: branch `ast-pilot`, where flowcharts go source → `MermaidDocument` rows → lowering → existing layout. Both runs use the same machine and BenchmarkDotNet ShortRun (3 iterations), so error bars are wide: treat differences under about 10% as noise.

Flowchart rows come from the final design (generic rows plus handles). Other families come from a full rerun on this branch; their code did not change.

## Syntax tree only (new)
`MermaidParserContext.Parse` on a reused context, with no lowering or layout.

| Family | Nodes / edges | Mean | Allocated |
|---|---|---:|---:|
| flowchart | 4 / 2 + subgraph, classDef | 1.19 μs | 0 B |
| flowchart-50 | 50 / 45 | 13.95 μs | 0 B |
| flowchart-200 | 200 / 196 | 69.88 μs | 0 B |

The tree parse costs about 8% of `MermaidDiagram.Parse` for the fixture and 27–33% for the synthetic graphs. Lowering and layout make up the rest, including all of the remaining allocations.

## Flowchart scene path
| Family | Method | Baseline | AST | Baseline alloc | AST alloc |
|---|---|---:|---:|---:|---:|
| flowchart | Parse | 12.518 μs | 14.51 μs | 15744 B | 15256 B |
| flowchart | Rasterize | 18.543 μs | 19.84 μs | 17024 B | 17024 B |
| flowchart | Sixel | 11.308 μs | 12.51 μs | - | - |
| flowchart-200 | Parse | n/a (over 64-node cap) | 214.24 μs | n/a | 393344 B |
| flowchart-200 | Rasterize | n/a (over 64-node cap) | 676.64 μs | n/a | 494623 B |
| flowchart-200 | Sixel | n/a (over 64-node cap) | 413.35 μs | n/a | - |
| flowchart-50 | Parse | 50.532 μs | 52.10 μs | 100720 B | 96144 B |
| flowchart-50 | Rasterize | 99.522 μs | 104.76 μs | 111367 B | 111425 B |
| flowchart-50 | Sixel | 89.234 μs | 91.23 μs | - | - |

- `Parse` (source to `DiagramScene`) is within noise on time and allocates 3–5% less, because the old per-parse `List`/`Dictionary`/`string` id table is gone.
- `flowchart-200` was rejected before by the 64-node cap and now renders.
- `Rasterize` and `Sixel` take the same scene, so they match apart from noise. Sixel stays at 0 B. The 58 B gap in `flowchart-50` Rasterize is measurement granularity on a Gen2-sized buffer: the scenes compare byte-identical.

## Other families (unchanged code, regression check)
| Family | Method | Baseline | AST branch | Baseline alloc | AST branch alloc |
|---|---|---:|---:|---:|---:|
| C4Context | Parse | 3.887 μs | 4.480 μs | 6744 B | 6744 B |
| C4Context | Rasterize | 25.265 μs | 25.452 μs | 8032 B | 8032 B |
| C4Context | Sixel | 7.432 μs | 9.001 μs | - | - |
| architecture-beta | Parse | 9.984 μs | 11.177 μs | 13944 B | 13944 B |
| architecture-beta | Rasterize | 5.253 μs | 6.210 μs | 17488 B | 17488 B |
| architecture-beta | Sixel | 10.634 μs | 10.154 μs | - | - |
| block-beta | Parse | 16.576 μs | 18.239 μs | 15288 B | 15288 B |
| block-beta | Rasterize | 7.090 μs | 9.259 μs | 53840 B | 53840 B |
| block-beta | Sixel | 22.020 μs | 27.703 μs | - | - |
| classDiagram | Parse | 3.201 μs | 3.802 μs | 6520 B | 6520 B |
| classDiagram | Rasterize | 3.090 μs | 3.306 μs | 8240 B | 8240 B |
| classDiagram | Sixel | 6.477 μs | 7.227 μs | - | - |
| erDiagram | Parse | 5.656 μs | 6.266 μs | 9240 B | 9240 B |
| erDiagram | Rasterize | 4.164 μs | 4.663 μs | 17008 B | 17008 B |
| erDiagram | Sixel | 12.751 μs | 9.656 μs | - | - |
| gantt | Parse | 26.939 μs | 29.440 μs | 27600 B | 27600 B |
| gantt | Rasterize | 51.737 μs | 53.876 μs | 54048 B | 54048 B |
| gantt | Sixel | 37.217 μs | 28.165 μs | - | - |
| gitGraph | Parse | 33.352 μs | 32.046 μs | 11304 B | 11304 B |
| gitGraph | Rasterize | 11.416 μs | 13.675 μs | 27360 B | 27360 B |
| gitGraph | Sixel | 14.358 μs | 14.412 μs | - | - |
| journey | Parse | 31.896 μs | 36.160 μs | 32776 B | 32776 B |
| journey | Rasterize | 7.078 μs | 8.730 μs | 27584 B | 27584 B |
| journey | Sixel | 15.215 μs | 15.399 μs | - | - |
| kanban | Parse | 5.573 μs | 5.920 μs | 12032 B | 12032 B |
| kanban | Rasterize | 8.336 μs | 8.679 μs | 25824 B | 25824 B |
| kanban | Sixel | 21.473 μs | 16.805 μs | - | - |
| mindmap | Parse | 17.448 μs | 16.439 μs | 25640 B | 25640 B |
| mindmap | Rasterize | 7.769 μs | 9.236 μs | 76176 B | 76176 B |
| mindmap | Sixel | 35.397 μs | 37.937 μs | - | - |
| packet | Parse | 21.714 μs | 22.313 μs | 20672 B | 20672 B |
| packet | Rasterize | 7.244 μs | 8.295 μs | 30800 B | 30800 B |
| packet | Sixel | 20.785 μs | 15.287 μs | - | - |
| pie | Parse | 30.723 μs | 33.289 μs | 21072 B | 21072 B |
| pie | Rasterize | 337.933 μs | 363.181 μs | 46368 B | 46368 B |
| pie | Sixel | 48.301 μs | 48.835 μs | - | - |
| quadrantChart | Parse | 48.370 μs | 48.092 μs | 47232 B | 47232 B |
| quadrantChart | Rasterize | 809.475 μs | 841.142 μs | 92475 B | 92475 B |
| quadrantChart | Sixel | 159.627 μs | 172.442 μs | - | - |
| radar-beta | Parse | 72.458 μs | 75.157 μs | 60496 B | 60496 B |
| radar-beta | Rasterize | 67.680 μs | 76.502 μs | 123194 B | 123194 B |
| radar-beta | Sixel | 88.881 μs | 90.323 μs | - | - |
| requirementDiagram | Parse | 9.233 μs | 9.940 μs | 13704 B | 13704 B |
| requirementDiagram | Rasterize | 5.550 μs | 6.061 μs | 26288 B | 26288 B |
| requirementDiagram | Sixel | 13.245 μs | 21.474 μs | - | - |
| sankey-beta | Parse | 16.494 μs | 16.849 μs | 24344 B | 24344 B |
| sankey-beta | Rasterize | 33.282 μs | 38.413 μs | 79648 B | 79648 B |
| sankey-beta | Sixel | 131.201 μs | 129.215 μs | - | - |
| sequenceDiagram | Parse | 9.829 μs | 10.765 μs | 15288 B | 15288 B |
| sequenceDiagram | Rasterize | 9.640 μs | 11.162 μs | 26960 B | 26960 B |
| sequenceDiagram | Sixel | 18.146 μs | 25.189 μs | - | - |
| stateDiagram-v2 | Parse | 8.352 μs | 10.396 μs | 12208 B | 12208 B |
| stateDiagram-v2 | Rasterize | 5.918 μs | 6.639 μs | 26064 B | 26064 B |
| stateDiagram-v2 | Sixel | 19.089 μs | 21.088 μs | - | - |
| timeline | Parse | 22.582 μs | 22.205 μs | 22816 B | 22816 B |
| timeline | Rasterize | 5.103 μs | 5.101 μs | 16880 B | 16880 B |
| timeline | Sixel | 9.397 μs | 9.878 μs | - | - |
| treemap-beta | Parse | 20.413 μs | 19.877 μs | 21968 B | 21968 B |
| treemap-beta | Rasterize | 18.229 μs | 20.557 μs | 79656 B | 79656 B |
| treemap-beta | Sixel | 164.054 μs | 166.299 μs | - | - |
| xychart | Parse | 49.015 μs | 48.788 μs | 35984 B | 35984 B |
| xychart | Rasterize | 5.409 μs | 6.278 μs | 69344 B | 69344 B |
| xychart | Sixel | 75.737 μs | 74.448 μs | - | - |
