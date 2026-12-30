# Image output: cell versus high-resolution rasterizing, and each encoder

Benchmark `ImagingBenchmarks` (BenchmarkDotNet 0.15.2 ShortRun, 3 iterations, .NET 10.0.15, X64 AVX2). Treat differences under about 10% as noise. Every case uses 10×20 pixel cells and reused targets and writers, so the allocation column is the steady state. Rasterizing is timed on its own. Each encoder runs on an image rasterized once in setup (the high-resolution RGBA image, or the cell raster for `SixelCells` and `PngIndexedCells`).

- **RasterizeCells:** `Scene.Rasterize(10, 20, Raster)`, the existing cell rasterizer (the baseline).
- **RasterizeHighResolution:** `Scene.Rasterize(RasterOptions, RgbaRaster)`, anti-aliased geometry into RGBA.
- **SixelCells:** the existing indexed path. **SixelHighResolution:** `ColorQuantizer` and then sixel, with a matte.
- **Kitty:** uncompressed RGBA, base64-chunked. **KittyCompressed:** `o=z`.
- **PngStored / PngFastest / PngOptimal:** PNG of colors (color type 6, or 2 when opaque and not stored). **PngIndexedCells:** the cell raster as color type 3, optimal.
- **ITerm2:** optimal PNG wrapped in OSC 1337.

## Results
| Method | flowchart | pie | xychart | flowchart-200 |
|---|---:|---:|---:|---:|
| RasterizeCells | 91.3 μs | 2,006 μs | 12.8 μs | 701 μs |
| RasterizeHighResolution | 116.6 μs | 951 μs | 435 μs | 3,618 μs |
| SixelCells | 55.9 μs | 252 μs | 435 μs | 1,564 μs |
| SixelHighResolution | 226 μs | 1,794 μs | 2,640 μs | 7,601 μs |
| Kitty | 70.7 μs | 198 μs | 291 μs | 4,495 μs |
| KittyCompressed | 99.6 μs (52.8 KB) | 290 μs (144.6 KB) | 407 μs (216.7 KB) | 3,268 μs (1.55 MB) |
| PngStored | 352 μs | 958 μs | 1,397 μs | 10,922 μs |
| PngFastest | 180 μs (264 B) | 381 μs (264 B) | 531 μs (264 B) | 4,481 μs (264 B) |
| PngOptimal | 555 μs (264 B) | 1,147 μs (264 B) | 1,486 μs (264 B) | 15,336 μs (264 B) |
| PngIndexedCells | 588 μs (264 B) | 734 μs (264 B) | 1,157 μs (264 B) | 10,677 μs (264 B) |
| ITerm2 | 573 μs (264 B) | 1,115 μs (264 B) | 1,500 μs (264 B) | 15,419 μs (264 B) |

Allocation is 0 B unless shown. The 264 B is the managed `ZLibStream` and its wrapper; the native deflate state is not counted by the GC. KittyCompressed also allocates its compressed-bytes buffer. The first full run had byte-at-a-time CRC-32, at which point `PngStored` took 942 μs, 2,551 μs, 3,819 μs and 28,338 μs. The `PngStored` and `PngIndexedCells` rows come from a rerun with slicing-by-8 CRC. The other PNG rows were measured before that change, so they are slightly pessimistic.

## Takeaways
- **High resolution costs about the same as cells for small diagrams** (flowchart +28%), and **is faster for pie** (−53%): `FillPolygon` fills a sector with span arithmetic, where the cell rasterizer tests every pixel with `SectorGeometry.Contains`. It is slower where the cell rasterizer has almost nothing to do: xychart (the cell chart is a few 1-pixel lines and bar fills) and the 200-node flowchart (5×, because every capsule stroke tests the pixels around it and RGBA is 4× the bytes to clear).
- **Kitty is the cheapest output for high resolution,** because base64 is the only work. It is cheaper than quantized sixel on every sample, by 1.7× (200-node flowchart) to 9× (pie, xychart).
- **Sixel from high resolution pays for the quantizer.** Anti-aliased edges add colors, and each color is another sixel plane per band.
- **Stored PNG is not the fastest PNG.** It allocates nothing, but it checksums and copies every raw byte (CRC-32 and Adler-32 over 4 bytes per pixel), while `Fastest` deflate shrinks flat diagram rows so much that it ends up 2× faster. Use `Stored` when zero allocations matter (a redraw loop), and `Fastest` otherwise.
- **The 200-node flowchart is a tall 800 px wide image** (several MB of RGBA), so every output takes milliseconds. Incremental kitty updates (deferred) would avoid resending it.

## Adaptive PNG filters
The table above was measured before PNG got scanline filters, so its `PngFastest`, `PngOptimal` and `ITerm2` rows are what `PngFilter.Unfiltered` gives now. `PngFilter.Adaptive` is now the default: per RGBA row it picks None, Sub or Up (vectorized, with a shortcut for a row identical to the one above). Same ShortRun setup, rerun together:

| Case | flowchart | pie | xychart | flowchart-200 |
|---|---:|---:|---:|---:|
| Fastest, adaptive | 209 μs | 587 μs | 700 μs | 5,308 μs |
| Fastest, unfiltered | 178 μs | 376 μs | 555 μs | 4,406 μs |
| Optimal, adaptive | 366 μs | 1,299 μs | 1,117 μs | 9,095 μs |
| Optimal, unfiltered | 545 μs | 1,127 μs | 1,472 μs | 15,739 μs |

Encoded sizes in bytes (`dotnet run -c Release --project bench/Diagramma.Benchmarks -- --sizes`):

| Case | flowchart 210×500 | pie 800×360 | xychart 800×540 | flowchart-200 520×5940 |
|---|---:|---:|---:|---:|
| Fastest, adaptive | 12,180 | 24,280 | 31,201 | 241,099 |
| Fastest, unfiltered | 12,507 | 22,402 | 32,004 | 288,297 |
| Optimal, adaptive | 2,332 | 9,422 | 9,099 | 45,540 |
| Optimal, unfiltered | 2,877 | 8,791 | 11,376 | 89,218 |
| SmallestSize, adaptive | 1,842 | 8,391 | 7,629 | 38,496 |
| SmallestSize, unfiltered | 1,925 | 6,672 | 7,330 | 56,111 |
| Stored (never filtered) | 420,598 | 1,152,513 | 1,728,738 | 12,362,148 |

- **Optimal gets smaller and faster** with adaptive filters on three of four samples: the 200-node flowchart halves (89 KB to 46 KB) and encodes in 58% of the time, because deflate has far less to match once Up turns repeated rows into zeros.
- **Pie is the exception:** large anti-aliased curves give Sub and Up residuals that deflate less well than the raw runs, so it comes out 7–26% larger. Pass `PngFilter.Unfiltered` for pie-heavy output.
- **Fastest** gets 3% smaller (16% for the 200-node flowchart; pie 8% larger) and takes 17–56% more time, because its fastest level gains little from the filtered zeros.
- A first version scored all five filter types per byte (scalar, with Paeth); it made `PngOptimal` 4–7× slower (2.1 ms for flowchart, 61 ms for the 200-node flowchart). It compressed better in places (xychart 6.1 KB against 9.1 KB now, flowchart 2.2 KB against 2.3 KB), but not by enough to justify the time.

## SVG and the geometry layer
`Scene.Rasterize` now draws through `Scene.Draw`, the shared geometry walk, with the rasterizer as one `IGeometrySink` (`PixelSink`); SVG is another (`SvgWriter`). Same ShortRun setup, rerun together; `RasterizeHighResolution` before the split was measured in the same session from the previous commit.

| Case | flowchart | pie | xychart | flowchart-200 |
|---|---:|---:|---:|---:|
| RasterizeHighResolution, before the split | 117.4 μs | 955 μs | 427 μs | 4,110 μs |
| RasterizeHighResolution, after the split | 119.8 μs | 1,030 μs | 452 μs | 4,020 μs |
| RasterizeHighResolution, rerun with SVG | 118.4 μs | 954 μs | 447 μs | 3,787 μs |
| Svg (reserved labels, transparent) | 10.8 μs | 7.2 μs | 11.0 μs | 1,220 μs |
| SvgOverlay (text over an opaque background) | 9.5 μs | 5.5 μs | 7.4 μs | 1,290 μs |
| PngStored (same run, for scale) | 447 μs | 953 μs | 1,387 μs | 10,912 μs |

SVG sizes in bytes (`--sizes`): flowchart 2,636 (overlay 2,218), pie 1,620 (1,083), xychart 2,904 (1,966), 200-node flowchart 166,499 (154,460). Allocation is 0 B for every SVG case (the 1–2 B on the 200-node flowchart is BenchmarkDotNet's rounding, also seen on the rasterizer before the split).

- **The split costs nothing measurable.** The walk is generic over the sink (`allows ref struct`), so the rasterizer's calls are direct; the before and after rows differ within ShortRun noise (the pie's 1,030 μs had a ±1,030 μs error and reran at 954 μs).
- **SVG is 10–130× cheaper than rasterizing** because nothing touches pixels: the pie is seven elements. It is the cheapest image output Diagramma has, and the smallest file for flat diagrams (pie 1.6 KB against 9.4 KB for optimal PNG).
- **The 200-node flowchart is the outlier** (1.2 ms for 166 KB): the walk's `Extend` step looks at every shape for each stroke end, which is quadratic in the scene size. The rasterizer pays it too; indexing shapes by cell would remove it (deferred).
