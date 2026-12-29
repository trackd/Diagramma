# Chart family AST vs graph family AST

Before: the legacy chart parsers, as measured in `bench/flowchart-ast.md` (Parse and Sixel, its "after" column, where the chart families were still legacy) and `bench/raster-reuse.md` (Rasterize and RasterizeInto, its "after" columns). `bench/graph-family-ast.md` is the reference for the previous AST families. After: this branch, where journey, timeline, packet, pie, quadrantChart, sankey, treemap, radar, gantt and xychart go source → `MermaidDocument` → their `*Lowering` → the same drawing code → `Scene`. Same machine, BenchmarkDotNet ShortRun (3 iterations), so treat differences under about 10% as noise. The before numbers come from earlier runs, not this one. The inputs are the fixture blocks. Cells are 4×8 pixels.

## Syntax tree only (new)
`MermaidParserContext.Parse` on a reused context, with no lowering or layout (`ChartSyntaxBenchmarks`).

| Family | Mean | Allocated |
|---|---:|---:|
| journey | 0.601 μs | 0 B |
| timeline | 0.493 μs | 0 B |
| packet | 0.321 μs | 0 B |
| pie | 0.484 μs | 0 B |
| quadrantChart | 0.825 μs | 0 B |
| sankey-beta | 0.775 μs | 0 B |
| treemap-beta | 0.587 μs | 0 B |
| radar-beta | 1.751 μs | 0 B |
| gantt | 1.454 μs | 0 B |
| xychart | 1.323 μs | 0 B |
| *flowchart (this run)* | *1.134 μs* | *0 B* |
| *stateDiagram-v2 / classDiagram / erDiagram (graph-family-ast)* | *0.95 / 0.75 / 1.04 μs* | *0 B* |

Every chart family parses its fixture in 0.3–1.8 μs and allocates nothing in steady state: 1–4% of `MermaidDiagram.Parse` for these blocks. Gantt includes parsing its dates and durations; radar and xychart are slower per byte because every value is parsed in the tree.

## Scene path
| Family | Method | Legacy | AST | Alloc before | Alloc after |
|---|---|---:|---:|---:|---:|
| journey | Parse | 36.160 μs | 31.741 μs | 32776 B | 32776 B |
| journey | Rasterize | 6.542 μs | 6.940 μs | – | 27472 B |
| journey | RasterizeInto | 5.756 μs | 5.610 μs | 0 B | 0 B |
| journey | Sixel | 15.399 μs | 15.216 μs | – | – |
| timeline | Parse | 22.205 μs | 19.570 μs | 22816 B | 22816 B |
| timeline | Rasterize | 4.233 μs | 4.128 μs | – | 16872 B |
| timeline | RasterizeInto | 3.818 μs | 3.728 μs | 0 B | 0 B |
| timeline | Sixel | 9.878 μs | 8.816 μs | – | – |
| packet | Parse | 22.313 μs | 19.734 μs | 20672 B | 20672 B |
| packet | Rasterize | 6.923 μs | 7.146 μs | – | 30792 B |
| packet | RasterizeInto | 6.144 μs | 5.898 μs | 0 B | 0 B |
| packet | Sixel | 15.287 μs | 14.167 μs | – | – |
| pie | Parse | 33.289 μs | 30.813 μs | 21072 B | 21120 B |
| pie | Rasterize | 343.052 μs | 334.369 μs | – | 46248 B |
| pie | RasterizeInto | 338.732 μs | 325.314 μs | 0 B | 0 B |
| pie | Sixel | 48.835 μs | 45.156 μs | – | – |
| quadrantChart | Parse | 48.092 μs | 45.203 μs | 47232 B | 47288 B |
| quadrantChart | Rasterize | 803.799 μs | 773.826 μs | – | 92347 B |
| quadrantChart | RasterizeInto | 790.954 μs | 749.376 μs | 0 B | 0 B |
| quadrantChart | Sixel | 172.442 μs | 137.471 μs | – | – |
| sankey-beta | Parse | 16.849 μs | 15.630 μs | 24344 B | 23712 B |
| sankey-beta | Rasterize | 33.283 μs | 35.485 μs | – | 79528 B |
| sankey-beta | RasterizeInto | 34.718 μs | 29.717 μs | 0 B | 0 B |
| sankey-beta | Sixel | 129.215 μs | 124.790 μs | – | – |
| treemap-beta | Parse | 19.877 μs | 18.819 μs | 21968 B | 21952 B |
| treemap-beta | Rasterize | 16.616 μs | 16.939 μs | – | 79528 B |
| treemap-beta | RasterizeInto | 15.389 μs | 14.382 μs | 0 B | 0 B |
| treemap-beta | Sixel | 166.299 μs | 154.816 μs | – | – |
| radar-beta | Parse | 75.157 μs | 73.235 μs | 60496 B | 60400 B |
| radar-beta | Rasterize | 66.638 μs | 63.770 μs | – | 123074 B |
| radar-beta | RasterizeInto | 21.916 μs | 21.759 μs | 0 B | 0 B |
| radar-beta | Sixel | 90.323 μs | 90.768 μs | – | – |
| gantt | Parse | 29.440 μs | 26.576 μs | 27600 B | 26656 B |
| gantt | Rasterize | 51.532 μs | 54.657 μs | – | 53928 B |
| gantt | RasterizeInto | 48.943 μs | 47.061 μs | 0 B | 0 B |
| gantt | Sixel | 28.165 μs | 39.745 μs | – | – |
| xychart | Parse | 48.788 μs | 45.402 μs | 35984 B | 36064 B |
| xychart | Rasterize | 4.536 μs | 4.756 μs | – | 69232 B |
| xychart | RasterizeInto | 3.764 μs | 3.659 μs | 0 B | 0 B |
| xychart | Sixel | 74.448 μs | 76.890 μs | – | – |

## Takeaways
- `Parse` is faster for all ten families, by 3–12%: journey, timeline, packet and gantt −10% to −12%, the rest −3% to −7%. That is about the noise level, so read it as "no slower". Allocation is unchanged within ±100 B except gantt (−944 B: no per-task `List<string>` of values or text copies of dates) and sankey (−632 B: no `Dictionary<string,int>` of names). Pie, quadrant and xychart allocate 48–80 B more, for the per-type `MermaidParserContext` and the lowering's lists.
- Unlike the graph families, the legacy chart parsers were already single passes over spans that built the scene directly, so the tree parse (0.3–1.8 μs) has little to remove. Nearly all of `Parse` is drawing: labels, wrapping and the cell canvas.
- `Rasterize`, `RasterizeInto` and `Sixel` take the same scene as before, so their differences are noise. Gantt Sixel moved +41% with a ±94 μs ShortRun error, and xychart Sixel has a ±283 μs error. `RasterizeInto` stays at 0 B for every family.
- Pie and quadrantChart remain the slow rasters (325–775 μs at 0 B): per-pixel drawing work, not parsing or memory.
- The design held for ten more families without changes to the shared syntax code apart from appended kinds and diagnostic codes, plus `Parsing/SourceLines` (see `SOURCES.md`).
