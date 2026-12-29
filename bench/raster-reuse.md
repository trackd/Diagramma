# Rasterize into a reused target vs flowchart AST

Before: `bench/flowchart-ast.md` (768ee69). After: this branch, which adds `DiagramScene.Rasterize(cellWidth, cellHeight, DiagramRaster target)` and keeps `Rasterize(int, int)` as a wrapper that builds a fresh target. Both runs use the same machine and BenchmarkDotNet ShortRun (3 iterations), so treat differences under about 10% as noise. All cells are 4×8 pixels.

- **Rasterize**: the convenience overload, a new raster every call.
- **RasterizeInto**: the console redraw path. One `DiagramRaster` is reused across calls (benchmark `MermaidBenchmarks.RasterizeInto`).

## Where the allocations were
The raster helpers (`DiagramPath`, `DiagramPolygons`, `DiagramSector`, `DiagramCartesian`) already used `stackalloc` and the local functions capture by struct, so the whole cost came from three places in `Rasterize` itself:

1. The pixel array, `new byte[width * height]`: almost all of the bytes (a 4×8 raster of an 80-column scene is tens of KB).
2. The palette, a `List<int>` grown per call plus `palette.ToArray()` for the result (styled scenes only).
3. The `DiagramRaster` object.

The reused target owns a pixel buffer that grows only when a larger raster is drawn (it is cleared, not reallocated, otherwise) and a palette buffer that grows geometrically up to 256 entries. Output is byte-identical: pixels and palette hashes match 768ee69 for every block in `tests/Diagramma.Tests/Fixtures/mermaid.md` at 4×8, 2×4 and 10×20 cells.

## Results
| Family | Before mean | Before alloc | Rasterize mean | Rasterize alloc | RasterizeInto mean | RasterizeInto alloc |
|---|---:|---:|---:|---:|---:|---:|
| flowchart | 19.84 μs | 17024 B | 18.49 μs | 16.52 KB | 18.64 μs | 0 B |
| flowchart-50 | 104.76 μs | 111425 B | 105.97 μs | 108.81 KB | 62.82 μs | 0 B |
| flowchart-200 | 676.64 μs | 494623 B | 692.15 μs | 483.02 KB | 480.75 μs | 0 B |
| architecture-beta | 6.210 μs | 17488 B | 5.537 μs | 17.07 KB | 4.950 μs | 0 B |
| block-beta | 9.259 μs | 53840 B | 7.150 μs | 52.57 KB | 7.412 μs | 0 B |
| C4Context | 25.452 μs | 8032 B | 25.992 μs | 7.73 KB | 25.105 μs | 0 B |
| classDiagram | 3.306 μs | 8240 B | 2.989 μs | 8.04 KB | 2.687 μs | 0 B |
| erDiagram | 4.663 μs | 17008 B | 4.210 μs | 16.6 KB | 3.716 μs | 0 B |
| gantt | 53.876 μs | 54048 B | 51.532 μs | 52.66 KB | 48.943 μs | 0 B |
| gitGraph | 13.675 μs | 27360 B | 11.306 μs | 26.61 KB | 10.994 μs | 0 B |
| journey | 8.730 μs | 27584 B | 6.542 μs | 26.83 KB | 5.756 μs | 0 B |
| kanban | 8.679 μs | 25824 B | 7.043 μs | 25.11 KB | 6.557 μs | 0 B |
| mindmap | 9.236 μs | 76176 B | 6.623 μs | 74.38 KB | 5.911 μs | 0 B |
| packet | 8.295 μs | 30800 B | 6.923 μs | 30.07 KB | 6.144 μs | 0 B |
| pie | 363.181 μs | 46368 B | 343.052 μs | 45.16 KB | 338.732 μs | 0 B |
| quadrantChart | 841.142 μs | 92475 B | 803.799 μs | 90.18 KB | 790.954 μs | 0 B |
| radar-beta | 76.502 μs | 123194 B | 66.638 μs | 120.19 KB | 21.916 μs | 0 B |
| requirementDiagram | 6.061 μs | 26288 B | 5.311 μs | 25.66 KB | 4.584 μs | 0 B |
| sankey-beta | 38.413 μs | 79648 B | 33.283 μs | 77.66 KB | 34.718 μs | 0 B |
| sequenceDiagram | 11.162 μs | 26960 B | 9.039 μs | 26.32 KB | 7.911 μs | 0 B |
| stateDiagram-v2 | 6.639 μs | 26064 B | 5.401 μs | 25.45 KB | 5.083 μs | 0 B |
| timeline | 5.101 μs | 16880 B | 4.233 μs | 16.48 KB | 3.818 μs | 0 B |
| treemap-beta | 20.557 μs | 79656 B | 16.616 μs | 77.66 KB | 15.389 μs | 0 B |
| xychart | 6.278 μs | 69344 B | 4.536 μs | 67.61 KB | 3.764 μs | 0 B |

BenchmarkDotNet printed the second `Rasterize` run in KB (1 KB = 1024 B); it is within a few hundred bytes of before, slightly lower because the palette no longer goes through a `List<int>` and a final copy. `RasterizeInto` mean times come from the first run, where `Rasterize` sat 1–3% from the second run's numbers.

## Takeaways
- The redraw path is now allocation-free end to end: `Rasterize(w, h, target)` then `DiagramSixel.WriteSixel` into a reused `TextBufferWriter` allocates 0 B after warm-up (`RasterReuseTests` checks flowchart, 200-node flowchart, pie, sankey, radar, xychart, gantt and sequence).
- Large rasters also get faster, because they skip Gen2 / LOH allocation and zeroing of a fresh buffer: flowchart-50 −40%, flowchart-200 −29%, radar −71%. Small rasters move within noise.
- Pie and quadrantChart stay slow (340–800 μs) at 0 B, so their cost is per-pixel drawing work, not memory. Not profiled here.
