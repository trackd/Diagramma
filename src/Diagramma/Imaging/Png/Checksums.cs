using System.Runtime.InteropServices;
using System.Runtime.Intrinsics;
using System.Runtime.Intrinsics.X86;

namespace Diagramma.Imaging.Png;

/// <summary>PNG chunk CRC-32 (ISO 3309, reflected polynomial 0xEDB88320) and zlib Adler-32: carry-less multiplication and SSSE3 where the CPU has them, else slicing-by-8 tables and scalar code.</summary>
internal static class Checksums {
    // Eight 256-entry tables: table k advances a byte k positions further, so eight bytes fold per step.
    private static readonly uint[] CrcTable = CreateTable();

    private static uint[] CreateTable() {
        var table = new uint[256 * 8];
        for (uint n = 0; n < 256; n++) {
            uint c = n;
            for (int k = 0; k < 8; k++)
                c = (c & 1) != 0 ? 0xEDB88320u ^ (c >> 1) : c >> 1;
            table[n] = c;
        }
        for (int n = 0; n < 256; n++) {
            for (int k = 1; k < 8; k++) {
                uint previous = table[((k - 1) * 256) + n];
                table[(k * 256) + n] = table[previous & 0xff] ^ (previous >> 8);
            }
        }
        return table;
    }

    /// <summary>Continues a CRC; start from <c>0xFFFFFFFF</c> and finish with <c>~crc</c>.</summary>
    internal static uint UpdateCrc(uint crc, ReadOnlySpan<byte> data) {
        if (Pclmulqdq.IsSupported && Sse41.IsSupported && data.Length >= 64) {
            // Fold 64 bytes at a time by carry-less multiplication (Intel's "Fast CRC Computation Using PCLMULQDQ").
            ref byte source = ref MemoryMarshal.GetReference(data);
            Vector128<ulong> x1 = Vector128.LoadUnsafe(ref source, 0).AsUInt64() ^ Vector128.CreateScalar(crc).AsUInt64();
            Vector128<ulong> x2 = Vector128.LoadUnsafe(ref source, 16).AsUInt64(), x3 = Vector128.LoadUnsafe(ref source, 32).AsUInt64(), x4 = Vector128.LoadUnsafe(ref source, 48).AsUInt64();
            Vector128<ulong> k = Vector128.Create(0x0154442bd4UL, 0x01c6e41596UL);
            int at = 64;
            for (; at + 64 <= data.Length; at += 64) {
                x1 = Fold(x1, k) ^ Vector128.LoadUnsafe(ref source, (nuint)at).AsUInt64();
                x2 = Fold(x2, k) ^ Vector128.LoadUnsafe(ref source, (nuint)at + 16).AsUInt64();
                x3 = Fold(x3, k) ^ Vector128.LoadUnsafe(ref source, (nuint)at + 32).AsUInt64();
                x4 = Fold(x4, k) ^ Vector128.LoadUnsafe(ref source, (nuint)at + 48).AsUInt64();
            }
            k = Vector128.Create(0x01751997d0UL, 0x00ccaa009eUL);
            x1 = Fold(x1, k) ^ x2;
            x1 = Fold(x1, k) ^ x3;
            x1 = Fold(x1, k) ^ x4;
            for (; at + 16 <= data.Length; at += 16)
                x1 = Fold(x1, k) ^ Vector128.LoadUnsafe(ref source, (nuint)at).AsUInt64();
            // The 128 bits left are congruent to everything folded: the tables finish them as 16 bytes from a zero CRC.
            Span<byte> folded = stackalloc byte[16];
            x1.AsByte().CopyTo(folded);
            crc = Tables(0, folded);
            data = data[at..];
        }
        return Tables(crc, data);
    }

    private static Vector128<ulong> Fold(Vector128<ulong> x, Vector128<ulong> k) => Pclmulqdq.CarrylessMultiply(x, k, 0x00) ^ Pclmulqdq.CarrylessMultiply(x, k, 0x11);

    internal static uint Tables(uint crc, ReadOnlySpan<byte> data) {
        ReadOnlySpan<uint> t = CrcTable;
        while (data.Length >= 8) {
            uint low = System.Buffers.Binary.BinaryPrimitives.ReadUInt32LittleEndian(data) ^ crc;
            uint high = System.Buffers.Binary.BinaryPrimitives.ReadUInt32LittleEndian(data[4..]);
            crc = t[(7 * 256) + (int)(low & 0xff)] ^ t[(6 * 256) + (int)((low >> 8) & 0xff)]
                ^ t[(5 * 256) + (int)((low >> 16) & 0xff)] ^ t[(4 * 256) + (int)(low >> 24)]
                ^ t[(3 * 256) + (int)(high & 0xff)] ^ t[(2 * 256) + (int)((high >> 8) & 0xff)]
                ^ t[256 + (int)((high >> 16) & 0xff)] ^ t[(int)(high >> 24)];
            data = data[8..];
        }
        foreach (byte value in data)
            crc = t[(int)((crc ^ value) & 0xff)] ^ (crc >> 8);
        return crc;
    }

    internal static uint Crc32(ReadOnlySpan<byte> data) => ~UpdateCrc(0xFFFFFFFFu, data);

    /// <summary>Continues an Adler-32; start from 1.</summary>
    internal static uint UpdateAdler(uint adler, ReadOnlySpan<byte> data) {
        const uint Modulus = 65521;
        uint a = adler & 0xffff, b = adler >> 16;
        while (!data.IsEmpty) {
            // 5552 is the largest run before b can overflow 32 bits.
            int run = Math.Min(data.Length, 5552);
            int done = 0;
            if (Ssse3.IsSupported && run >= 16) {
                // 16 bytes per step: b gains 16a plus each byte weighted by how many steps it still counts for.
                Vector128<sbyte> weights = Vector128.Create(16, 15, 14, 13, 12, 11, 10, 9, 8, 7, 6, 5, 4, 3, 2, (sbyte)1);
                Vector128<uint> va = Vector128<uint>.Zero, vb = Vector128<uint>.Zero, prefix = Vector128<uint>.Zero;
                ref byte source = ref MemoryMarshal.GetReference(data);
                int steps = run / 16;
                for (int s = 0; s < steps; s++) {
                    Vector128<byte> bytes = Vector128.LoadUnsafe(ref source, (nuint)(s * 16));
                    prefix += va;
                    va += Sse2.SumAbsoluteDifferences(bytes, Vector128<byte>.Zero).AsUInt32();
                    vb += Sse2.MultiplyAddAdjacent(Ssse3.MultiplyAddAdjacent(bytes, weights), Vector128<short>.One).AsUInt32();
                }
                done = steps * 16;
                b += (a * (uint)done) + (Vector128.Sum(prefix) * 16) + Vector128.Sum(vb);
                a += Vector128.Sum(va);
            }
            foreach (byte value in data[done..run]) {
                a += value;
                b += a;
            }
            a %= Modulus;
            b %= Modulus;
            data = data[run..];
        }
        return (b << 16) | a;
    }
}
