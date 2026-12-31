namespace Diagramma;

/// <summary>Scanline filtering before deflate.</summary>
public enum PngFilter : byte {
    /// <summary>
    /// A row like the one above is Up, nothing but zeros. Another whose colors are mostly those of the pixel before, as a drawing's are,
    /// stays as it is. The rest get the filter type (None, Sub or Up) with the smallest sum of absolute signed residuals, the libpng heuristic. Indexed rows stay unfiltered, as the PNG specification recommends, and
    /// <see cref="PngCompression.Stored"/> output is never filtered, because filtering cannot shrink stored data.
    /// </summary>
    Adaptive,
    /// <summary>Filter type 0 on every row.</summary>
    Unfiltered,
}
