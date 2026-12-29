# Pixel layout: flowchart

Benchmark `PixelLayoutBenchmarks` (BenchmarkDotNet 0.15.2 ShortRun, 3 iterations, .NET 10.0). Treat differences under about 10% as noise; the 200-node PNG rows have wide error bars (±5 to ±10 ms).

- **CellLayout / PixelLayout:** one parsed document to a `Scene` or a `PixelScene` (parsing excluded).
- **Svg / PngStored / PngFastest:** a laid-out `PixelScene` into a reused buffer at scale 1, so the allocation column is the steady state.

| Method | flowchart (3 nodes, 1 subgraph) | flowchart-50 | flowchart-200 |
|---|---:|---:|---:|
| CellLayout | 11.6 μs, 15 KB | 34.6 μs, 94 KB | 145 μs, 384 KB |
| PixelLayout | 11.8 μs, 19 KB | 116 μs, 162 KB | 477 μs, 642 KB |
| Svg | 15.2 μs, 0 B | 234 μs, 0 B | 1,079 μs, 0 B |
| PngStored | 355 μs, 0 B | 3,397 μs, 0 B | 15,860 μs, 0 B |
| PngFastest | 374 μs, 264 B | 2,920 μs, 264 B | 12,951 μs, 264 B |

The 264 B is the managed `ZLibStream`. BenchmarkDotNet printed 1 to 8 B on the millisecond rows, which is measurement noise spread over few operations; `FlowchartPixelTests.ReusedOutputs_AllocateNothing` measures exactly 0 B for every output with the 200-node chart.

## Takeaways
- **Layout costs about 3.3 times the cell layout** at 50 and 200 nodes and 1.7 times its allocations, for ordering, 40 alignment rounds and real routes. It grows linearly here. These charts are parallel chains with no crossings; a dense chart runs more ordering rounds.
- **Layout is minor next to pixels:** 477 μs of layout against 13 to 16 ms of PNG at 200 nodes. Keep the `PixelScene` and redraw it.
