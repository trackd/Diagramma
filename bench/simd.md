# SIMD study (2026-11-30)

Question: is AVX2 worth using for the heavy stages? Constraint: the library stays Native AOT and trim compatible, with no external dependencies.

**Answer:** use portable `Vector128` (plus SSSE3 and PCLMULQDQ for checksums), not AVX2, and fix the per-pixel loops first. AVX2 adds almost nothing over 128 bits here, and a default Native AOT build does not use it at all.

Ryzen 7 3700X, .NET 10. Medians of repeated calls in a Stopwatch harness (not BenchmarkDotNet), two runs; differences under about 10% are noise. The prototypes are not in the library.

## Where the time goes, and what helped (μs)
Columns: the library today, algorithm changes only, those plus 128-bit SIMD, those plus 256-bit SIMD/AVX2. First run.

| Stage | Chart | Today | Algorithm | + 128-bit | + 256-bit |
|---|---|---:|---:|---:|---:|
| rasterize | small (101 kpx) | 354 | 342 | 289 | 303 |
| rasterize | tree of 200 (9.8 Mpx) | 33,122 | 29,219 | 23,469 | 23,122 |
| quantize | small | 93 | 59 | 59 | 61 |
| quantize | pie (288 kpx, over 255 colors) | 1,623 | 142 | 142 | 142 |
| sixel encode | small | 401 | 264 | 269 | 266 |
| sixel encode | tree of 200 | 32,846 | 19,567 | 19,341 | 18,718 |
| sixel encode | pie | 669 | 254 | 251 | 252 |
| PNG, stored | small | 327 | 332 | 62 | 64 |
| PNG, stored | tree of 200 | 35,100 | 35,133 | 7,903 | 7,807 |

In both SIMD columns PNG used the AVX2 Adler-32. The SSSE3 version, measured separately, takes 69 μs (small).

Layout is about 25 μs (small) and 550 μs (200 nodes). Kitty's base64 is already vectorized by the BCL.

## The changes prototyped
- **Algorithm:** the quantizer and the sixel encoder take runs of equal pixels, found with `IndexOfAnyExcept`, instead of single pixels. Strokes clear and scan only the columns they touched in a row. Polygons fill solid spans. Span helpers are vectorized by the BCL for whatever CPU runs them, under AOT too.
- **SIMD:** stroke coverage 4 or 8 pixels at a time with the same float operations in the same order (no FMA), CRC-32 by PCLMULQDQ folding, Adler-32 with `MultiplyAddAdjacent`.

Output is identical: all 1628 tests, including the pixel hashes, pass for each variant, with `DOTNET_EnableAVX2=0`, and with `DOTNET_EnableHWIntrinsic=0` (the last two run on the SIMD variant).

## Native AOT and trimming
The library publishes with Native AOT (win-x64, the whole assembly rooted) and with `TrimMode=full` without a warning. All 22 fixture diagrams through PNG, sixel, kitty, iTerm2 and SVG hash the same under JIT, AOT and trimming, before and after the prototypes.

A default AOT build targets x86-64-v2: `Vector256.IsHardwareAccelerated` and `Avx2.IsSupported` are false, and `Vector<byte>` is 16 bytes, on this AVX2 machine. An app can opt in with `IlcInstructionSet=x86-64-v3`, but a library cannot. Small chart, μs:

| Stage | AOT today | AOT, prototypes (SSSE3 Adler) | AOT, AVX2 Adler, default | Same, x86-64-v3 | JIT, prototypes |
|---|---:|---:|---:|---:|---:|
| rasterize | 396 | 355 | 352 | 326 | 293 |
| quantize | 147 | 70 | 66 | 70 | 60 |
| sixel encode | 718 | 547 | 567 | 566 | 261 |
| PNG, stored | 335 | 75 | 163 | 64 | 69 |

## Recommendation
1. Port the algorithm changes (most of the gain for sixel, and no intrinsics).
2. Port CRC-32 (PCLMULQDQ) and Adler-32 (SSSE3), with the scalar code as fallback.
3. Port `Vector128` stroke coverage. ARM64 gets it for free; the checksums stay scalar there unless AdvSimd/PMULL versions are added.
4. Skip 256-bit code.
5. Look at why sixel encoding is twice as slow under AOT as under JIT (547 against 261 μs). A guess, not measured: the generic `IBufferWriter<char>` calls per character are devirtualized by dynamic PGO, which AOT lacks. Writing into a span and advancing once per row of runs would avoid them.
6. Keep an AOT publish with zero warnings as a check for every change.

## Ported
Recommendations 1 to 3 and 5 are in the library, and 6 is `tests/Diagramma.AotCheck`. Output is byte for byte what it was before (22 fixtures, five formats), under JIT and AOT. The slow AOT sixel encoding was the per-character `IBufferWriter<char>` calls: a plane's runs are now written into one span. Small chart, μs, medians of two runs:

| Stage | JIT before | JIT after | AOT before | AOT after |
|---|---:|---:|---:|---:|
| rasterize | 352 | 292 | 395 | 350 |
| quantize | 136 | 60 | 146 | 64 |
| sixel encode | 375 | 243 | 722 | 292 |
| PNG, stored | 327 | 70 | 335 | 74 |

(The quantizer's JIT time before varies by harness: 93 in the first table.)
