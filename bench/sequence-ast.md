# Sequence AST vs raster reuse and flowchart AST

Before: `bench/raster-reuse.md` (sequence still on the legacy parser, which wrote scenes directly), with `bench/flowchart-ast.md` as the reference for an AST family. After: this branch, where `sequenceDiagram` goes source → `MermaidDocument` rows → `SequenceLowering` → the unchanged sequence layout. All runs use the same machine and BenchmarkDotNet ShortRun (3 iterations), so treat differences under about 10% as noise. Cells are 4×8 pixels.

- `sequenceDiagram` is the fixture block (2 participants, autonumber, alt/else, activation, note).
- `sequence-40` is synthetic (new on this branch): 6 participants, 40 messages in 4 loops, 4 notes and 4 activation pairs. That is close to the renderer's limits (128 events, 64 elements; 6 participants is the most that fit 80 columns).
- `sequence-400` is the same pattern with 400 messages. It is over the render limits, so it is AST-only.

## Syntax tree only (new)
`MermaidParserContext.Parse` on a reused context, with no lowering or layout (`SequenceSyntaxBenchmarks`).

| Family | Statements | Mean | Allocated |
|---|---|---:|---:|
| sequenceDiagram | 10 | 1.016 μs | 0 B |
| sequence-40 | 59 | 6.328 μs | 0 B |
| sequence-400 | 527 | 60.280 μs | 0 B |
| *flowchart (reference)* | *4 nodes, 2 edges* | *1.19 μs* | *0 B* |
| *flowchart-50 (reference)* | *50 / 45* | *13.95 μs* | *0 B* |
| *flowchart-200 (reference)* | *200 / 196* | *69.88 μs* | *0 B* |

The parse is linear (about 0.1 μs per statement) and 0 B at every size. It costs about 10% of `MermaidDiagram.Parse` for the fixture and 4% for `sequence-40`. Lowering and layout (`Wrap`, the event lists, the cell canvas) make up the rest, including every allocation.

## Sequence scene path
| Family | Method | flowchart-ast (legacy) | raster-reuse (legacy) | Sequence AST | Alloc before | Alloc after |
|---|---|---:|---:|---:|---:|---:|
| sequenceDiagram | Parse | 10.765 μs | – | 9.656 μs | 15288 B | 15096 B |
| sequenceDiagram | Rasterize | 11.162 μs | 9.039 μs | 9.521 μs | 26960 B | 26952 B |
| sequenceDiagram | RasterizeInto | – | 7.911 μs | 9.411 μs | 0 B | 0 B |
| sequenceDiagram | Sixel | 25.189 μs | – | 17.017 μs | – | – |
| sequence-40 | Parse | n/a | n/a | 150.6 μs ± 10 | n/a | 137712 B |
| sequence-40 | Rasterize | n/a | n/a | 285.9 μs ± 33 | n/a | 374082 B |
| sequence-40 | RasterizeInto | n/a | n/a | 99.2 μs ± 7 | n/a | 0 B |
| sequence-40 | Sixel | n/a | n/a | 233.1 μs | n/a | – |

`raster-reuse.md` did not rerun Parse or Sixel, so those "before" numbers come from `flowchart-ast.md`. The legacy parser no longer exists, so `sequence-40` has no before column. It would have produced the identical scene (see `SOURCES.md`).

## Takeaways
- `Parse` for the fixture is within noise on time and allocates 192 B less (−1.3%). The legacy `Dictionary<string,int>` id table and per-line string work are gone, and the remaining bytes are the lowering's event lists, decoded labels and the scene.
- `Rasterize`, `RasterizeInto` and `Sixel` take the same scene as before, so their differences are noise. The fixture's Sixel at 17 μs against 25 μs is a ShortRun outlier on the old side. `RasterizeInto` stays at 0 B.
- The design held for a second, structurally different family (containers with branch sections, implicit participants, a scope stack). Its tree parse matches flowchart's cost per element and is 0 B in steady state.
- For larger sequences the cost is in rendering, not parsing: `sequence-40` spends 6 μs of 150 μs in the tree. The next sequence win would be the lowering's per-event `List<string>` lines and the closures over the event list in the layout, which were not profiled here.
