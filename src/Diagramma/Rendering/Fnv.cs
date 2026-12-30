namespace Diagramma.Rendering;

/// <summary>The FNV-1a hash (32 bits), a value at a time: the same in every process, so what is written with it is too.</summary>
internal static class Fnv {
    internal const uint Start = 2166136261;

    internal static uint Add(uint hash, uint value) => unchecked((hash ^ value) * 16777619);
}
