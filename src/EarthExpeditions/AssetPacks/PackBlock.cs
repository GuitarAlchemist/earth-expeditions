using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Runtime.Intrinsics;
using System.Security.Cryptography;

namespace AssetPacks;

/// <summary>
/// A block is one Zstandard frame of at most <see cref="Most"/> bytes once open, so its size is known before anything is set aside for it.
/// With a stride of 2 or 4 the first bytes of all numbers come first, then the second bytes, and so on: numbers near each other then
/// compress better. Nothing is rounded, the way back gives the same bytes.
/// </summary>
internal static class PackBlock
{
    public const int Most = 16 << 20;

    public static long MostPacked(int bytes) => ZstandardEncoder.GetMaxCompressedLength(bytes);

    /// <summary>Opens a block into exactly the room its description gives, and compares its fingerprint.</summary>
    /// <param name="spare">As long as <paramref name="into"/> at least, for a stride above 1.</param>
    /// <exception cref="InvalidDataException">Not the block that was described.</exception>
    public static void Open(ReadOnlySpan<byte> packed, Span<byte> into, int stride, string sha256, Span<byte> spare)
    {
        var plain = stride == 1 ? into : spare[..into.Length];
        if (!ZstandardDecoder.TryDecompress(packed, plain, out var written) || written != into.Length) throw new InvalidDataException("a packed block is damaged");
        if (stride > 1) Join(plain, into, stride);
        if (!Is(into, sha256)) throw new InvalidDataException("a packed block is not the one described");
    }

    public static bool Is(ReadOnlySpan<byte> bytes, string sha256)
    {
        Span<byte> sum = stackalloc byte[SHA256.HashSizeInBytes];
        SHA256.HashData(bytes, sum);
        return Convert.ToHexStringLower(sum) == sha256;
    }

    /// <summary>All first bytes, then all second bytes... Bytes left over at the end stay at the end.</summary>
    public static void Split(ReadOnlySpan<byte> from, Span<byte> into, int stride)
    {
        var count = from.Length / stride;
        for (var lane = 0; lane < stride; lane++)
        {
            var to = into.Slice(lane * count, count);
            for (var i = 0; i < to.Length; i++) to[i] = from[(i * stride) + lane];
        }

        from[(count * stride)..].CopyTo(into[(count * stride)..]);
    }

    /// <summary>The way back from <see cref="Split"/>.</summary>
    public static void Join(ReadOnlySpan<byte> from, Span<byte> into, int stride)
    {
        var count = from.Length / stride;
        var i = 0;
        if (BitConverter.IsLittleEndian && stride == 2)
        {
            var a = from[..count];
            var b = from.Slice(count, count);
            var to = MemoryMarshal.Cast<byte, ushort>(into[..(count * 2)]);
            for (; i <= count - Vector128<byte>.Count; i += Vector128<byte>.Count)
            {
                var (low, high) = Pair(Vector128.Create(a[i..]), Vector128.Create(b[i..]));
                low.CopyTo(to[i..]);
                high.CopyTo(to[(i + 8)..]);
            }
        }
        else if (BitConverter.IsLittleEndian && stride == 4)
        {
            var a = from[..count];
            var b = from.Slice(count, count);
            var c = from.Slice(2 * count, count);
            var d = from.Slice(3 * count, count);
            var to = MemoryMarshal.Cast<byte, uint>(into[..(count * 4)]);
            for (; i <= count - Vector128<byte>.Count; i += Vector128<byte>.Count)
            {
                var (low, high) = Pair(Vector128.Create(a[i..]), Vector128.Create(b[i..]));
                var (lowTop, highTop) = Pair(Vector128.Create(c[i..]), Vector128.Create(d[i..]));
                (Vector128.WidenLower(low) | (Vector128.WidenLower(lowTop) << 16)).CopyTo(to[i..]);
                (Vector128.WidenUpper(low) | (Vector128.WidenUpper(lowTop) << 16)).CopyTo(to[(i + 4)..]);
                (Vector128.WidenLower(high) | (Vector128.WidenLower(highTop) << 16)).CopyTo(to[(i + 8)..]);
                (Vector128.WidenUpper(high) | (Vector128.WidenUpper(highTop) << 16)).CopyTo(to[(i + 12)..]);
            }
        }

        for (; i < count; i++)
        {
            for (var lane = 0; lane < stride; lane++) into[(i * stride) + lane] = from[(lane * count) + i];
        }

        from[(count * stride)..].CopyTo(into[(count * stride)..]);

        static (Vector128<ushort> Low, Vector128<ushort> High) Pair(Vector128<byte> first, Vector128<byte> second) =>
            (Vector128.WidenLower(first) | (Vector128.WidenLower(second) << 8), Vector128.WidenUpper(first) | (Vector128.WidenUpper(second) << 8));
    }
}
