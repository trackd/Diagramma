namespace Diagramma.Rendering;

// Fixed-size scratch as ordinary locals, in place of stackalloc in methods that loop. Such a method cannot be quick-jitted
// with on-stack replacement while it has a stackalloc, so the runtime compiles it fully optimised on its first call; for a
// large lowering that is milliseconds of a cold start. A buffer here is zeroed as a stackalloc is, and sliced to the
// length the stackalloc had.

[InlineArray(16)]
internal struct Buffer16<T> {
    private T _first;
}

[InlineArray(32)]
internal struct Buffer32<T> {
    private T _first;
}

[InlineArray(128)]
internal struct Buffer128<T> {
    private T _first;
}

[InlineArray(256)]
internal struct Buffer256<T> {
    private T _first;
}

[InlineArray(4)]
internal struct Buffer4<T> {
    private T _first;
}

[InlineArray(64)]
internal struct Buffer64<T> {
    private T _first;
}
