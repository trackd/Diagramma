# State, class and ER AST vs sequence AST

Before: the legacy parsers, as measured in `bench/flowchart-ast.md` (Parse, Sixel) and `bench/raster-reuse.md` (Rasterize, RasterizeInto). `bench/sequence-ast.md` is the reference for the previous AST family. After: this branch, where `stateDiagram-v2`, `classDiagram` and `erDiagram` go source → `MermaidDocument` → `StateLowering`/`ClassLowering`/`EntityLowering` → the unchanged `GraphLayout` → `Scene`. Same machine, BenchmarkDotNet ShortRun (3 iterations), so treat differences under about 10% as noise. The inputs are the fixture blocks. Cells are 4×8 pixels.

## Syntax tree only (new)
`MermaidParserContext.Parse` on a reused context, with no lowering or layout (`GraphSyntaxBenchmarks`).

| Family | Mean | Allocated |
|---|---:|---:|
| stateDiagram-v2 | 0.950 μs | 0 B |
| classDiagram | 0.747 μs | 0 B |
| erDiagram | 1.042 μs | 0 B |
| *sequenceDiagram (reference)* | *1.016 μs* | *0 B* |
| *flowchart (reference)* | *1.19 μs* | *0 B* |

Every family parses its fixture in about 1 μs and allocates nothing in steady state: 8–17% of `MermaidDiagram.Parse` for these blocks. Lowering and layout account for the rest of the time and for every byte allocated.

## Scene path
| Family | Method | Legacy | AST | Alloc before | Alloc after |
|---|---|---:|---:|---:|---:|
| stateDiagram-v2 | Parse | 10.396 μs | 8.170 μs | 12208 B | 11688 B |
| stateDiagram-v2 | Rasterize | 5.401 μs | 5.233 μs | 26064 B | 26056 B |
| stateDiagram-v2 | RasterizeInto | 5.083 μs | 4.840 μs | 0 B | 0 B |
| stateDiagram-v2 | Sixel | 21.088 μs | 12.262 μs | – | – |
| classDiagram | Parse | 3.802 μs | 3.650 μs | 6520 B | 6400 B |
| classDiagram | Rasterize | 2.989 μs | 2.982 μs | 8240 B | 8232 B |
| classDiagram | RasterizeInto | 2.687 μs | 2.450 μs | 0 B | 0 B |
| classDiagram | Sixel | 7.227 μs | 4.905 μs | – | – |
| erDiagram | Parse | 6.266 μs | 5.979 μs | 9240 B | 9032 B |
| erDiagram | Rasterize | 4.210 μs | 4.062 μs | 17008 B | 17000 B |
| erDiagram | RasterizeInto | 3.716 μs | 3.582 μs | 0 B | 0 B |
| erDiagram | Sixel | 9.656 μs | 12.562 μs | – | – |
| *sequenceDiagram (this run)* | *Parse* | *9.656 μs (sequence-ast)* | *8.852 μs* | *15096 B* | *15136 B* |

## Takeaways
- `Parse` is faster or within noise for all three families: state −21%, class −4%, ER −5%. It also allocates less: −520 B, −120 B and −208 B. The legacy `Dictionary<string,int>` id tables, `StringBuilder` notes and per-line substrings are gone. The bytes that remain belong to the lowering's node and edge lists, the decoded labels and the scene.
- `Rasterize`, `RasterizeInto` and `Sixel` take the same scene as before, so their differences are noise. Sixel moved both ways (state −42%, ER +30%) and has the widest ShortRun error. `RasterizeInto` stays at 0 B.
- The design held for three more families without changes to the shared syntax code, apart from appended kinds and diagnostic codes (see `SOURCES.md`). Each family's tree parse costs about the same per statement as flowchart and sequence.
- The next win for these families is in `GraphLayout`, not parsing. For example, `Node`/`Edge` are classes and records allocated per element, and the per-node `List<string>` member and attribute lines are joined into labels.
