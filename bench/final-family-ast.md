# Final family ASTs vs chart family ASTs

Before: the legacy parsers for these seven types, as measured in `bench/flowchart-ast.md` (Parse and Sixel, its "after" column, where these types were still legacy) and `bench/raster-reuse.md` (Rasterize and RasterizeInto, its "after" columns). `bench/chart-family-ast.md` is the reference for the previous batch. After: this branch, where requirementDiagram, mindmap, kanban, architecture-beta, C4, gitGraph and block go source → `MermaidDocument` → their `*Lowering` → the same drawing code → `Scene`, and `SceneParser` dispatches every type through `MermaidPipeline.Default`. Same machine, BenchmarkDotNet ShortRun (3 iterations), so treat differences under about 10% as noise. The before numbers come from earlier runs, not this one. The inputs are the fixture blocks. Cells are 4×8 pixels.

## Syntax tree only (new)
`MermaidParserContext.Parse` on a reused context, with no lowering or layout (`FinalSyntaxBenchmarks`).

| Family | Mean | Allocated |
|---|---:|---:|
| requirementDiagram | 0.999 μs | 0 B |
| mindmap | 0.994 μs | 0 B |
| kanban | 0.804 μs | 0 B |
| architecture-beta | 0.685 μs | 0 B |
| C4Context | 0.793 μs | 0 B |
| gitGraph | 0.622 μs | 0 B |
| block-beta | 1.030 μs | 0 B |
| *journey … xychart (chart-family-ast)* | *0.32–1.75 μs* | *0 B* |

Every type parses its fixture in 0.6–1.0 μs and allocates nothing in steady state: 2–17% of `MermaidDiagram.Parse` for these blocks (17% for C4, whose scene is small; 2% for git).

## Scene path
| Family | Method | Legacy | AST | Alloc before | Alloc after |
|---|---|---:|---:|---:|---:|
| requirementDiagram | Parse | 9.940 μs | 8.950 μs | 13704 B | 12944 B |
| requirementDiagram | Rasterize | 5.311 μs | 5.250 μs | 25.66 KB | 26280 B |
| requirementDiagram | RasterizeInto | 4.584 μs | 4.460 μs | 0 B | 0 B |
| requirementDiagram | Sixel | 21.474 μs | 18.718 μs | – | – |
| mindmap | Parse | 16.439 μs | 16.106 μs | 25640 B | 24920 B |
| mindmap | Rasterize | 6.623 μs | 6.809 μs | 74.38 KB | 76168 B |
| mindmap | RasterizeInto | 5.911 μs | 5.741 μs | 0 B | 0 B |
| mindmap | Sixel | 37.937 μs | 49.427 μs | – | – |
| kanban | Parse | 5.920 μs | 6.093 μs | 12032 B | 11488 B |
| kanban | Rasterize | 7.043 μs | 7.117 μs | 25.11 KB | 25712 B |
| kanban | RasterizeInto | 6.557 μs | 6.328 μs | 0 B | 0 B |
| kanban | Sixel | 16.805 μs | 17.195 μs | – | – |
| architecture-beta | Parse | 11.177 μs | 10.358 μs | 13944 B | 13920 B |
| architecture-beta | Rasterize | 5.537 μs | 5.446 μs | 17.07 KB | 17480 B |
| architecture-beta | RasterizeInto | 4.950 μs | 4.723 μs | 0 B | 0 B |
| architecture-beta | Sixel | 10.154 μs | 10.241 μs | – | – |
| C4Context | Parse | 4.480 μs | 4.563 μs | 6744 B | 6544 B |
| C4Context | Rasterize | 25.992 μs | 25.996 μs | 7.73 KB | 7912 B |
| C4Context | RasterizeInto | 25.105 μs | 25.790 μs | 0 B | 0 B |
| C4Context | Sixel | 9.001 μs | 9.256 μs | – | – |
| gitGraph | Parse | 32.046 μs | 30.753 μs | 11304 B | 10544 B |
| gitGraph | Rasterize | 11.306 μs | 12.003 μs | 26.61 KB | 27248 B |
| gitGraph | RasterizeInto | 10.994 μs | 11.979 μs | 0 B | 0 B |
| gitGraph | Sixel | 14.412 μs | 15.057 μs | – | – |
| block-beta | Parse | 18.239 μs | 18.086 μs | 15288 B | 15520 B |
| block-beta | Rasterize | 7.150 μs | 7.272 μs | 52.57 KB | 53832 B |
| block-beta | RasterizeInto | 7.412 μs | 6.258 μs | 0 B | 0 B |
| block-beta | Sixel | 27.703 μs | 27.708 μs | – | – |

## Takeaways
- `Parse` is within noise for all seven: requirement −10%, architecture −7%, git −4%, mindmap −2%, block −1%, C4 +2%, kanban +3%. Allocation falls for six types, by 24–760 B (requirement, mindmap and git −720 to −760 B: no per-line substrings or field sets), because text stays as spans until lowering. Block allocates 232 B more: lowering keeps a row-to-group map that the legacy parser did not need.
- The removed per-type thread-static contexts did not cost anything measurable: one shared `MermaidParserContext` in `SceneParser` serves every type, and each type still parses at 0 B once warm.
- `Rasterize`, `RasterizeInto` and `Sixel` take the same scene as before (the equivalence check compared scenes and rasters), so their differences are noise. Mindmap Sixel moved +30% with a ±16 μs ShortRun error. `RasterizeInto` stays at 0 B for every type.
- As with the chart families, nearly all of `Parse` is layout and drawing; the tree parse is 0.6–1.0 μs of it.
- The design held for the last seven types with only appended `SyntaxKind` blocks and two diagnostic codes (245 `InvalidArguments`, 246 `InvalidOperation`). With every type on the tree, `Legacy/` and `SyntaxReader.ReadNode` are gone (see `SOURCES.md`).
