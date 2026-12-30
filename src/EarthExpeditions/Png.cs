// Save is adapted from GuitarAlchemist/ga-brutal, HallSlice/LegoAdapter.cs (MIT). Load is new. See THIRD_PARTY.md.
using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;

namespace EarthExpeditions;

/// <summary>Writes captures and reads the app's own logo and credits, without an imaging package.</summary>
internal static class Png
{
    public static void Save(string path, ReadOnlySpan<byte> bgra, int width, int height)
    {
        int stride = width * 3 + 1; var raw = new byte[height * stride];
        for (int y = 0; y < height; y++) for (int x = 0; x < width; x++) { int from = (y * width + x) * 4, to = y * stride + 1 + x * 3; raw[to] = bgra[from + 2]; raw[to + 1] = bgra[from + 1]; raw[to + 2] = bgra[from]; }
        using var packed = new MemoryStream(); using (var zlib = new ZLibStream(packed, CompressionLevel.Fastest, leaveOpen: true)) zlib.Write(raw);
        var header = new byte[13]; BinaryPrimitives.WriteInt32BigEndian(header, width); BinaryPrimitives.WriteInt32BigEndian(header.AsSpan(4), height); header[8] = 8; header[9] = 2;
        using var file = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None); file.Write([137, 80, 78, 71, 13, 10, 26, 10]); Chunk(file, "IHDR", header); Chunk(file, "IDAT", packed.ToArray()); Chunk(file, "IEND", []);
    }

    private static void Chunk(Stream file, string type, ReadOnlySpan<byte> data)
    {
        Span<byte> word = stackalloc byte[4]; BinaryPrimitives.WriteInt32BigEndian(word, data.Length); file.Write(word);
        var body = new byte[4 + data.Length]; Encoding.ASCII.GetBytes(type, body); data.CopyTo(body.AsSpan(4)); file.Write(body);
        var crc = 0xFFFFFFFFu; foreach (var value in body) { crc ^= value; for (int bit = 0; bit < 8; bit++) crc = (crc & 1) != 0 ? 0xEDB88320u ^ (crc >> 1) : crc >> 1; }
        BinaryPrimitives.WriteUInt32BigEndian(word, ~crc); file.Write(word);
    }

    /// <summary>8-bit RGBA, what the official logo files are, or RGB, what Save writes; not interlaced. Anything else is refused.</summary>
    public static (byte[] Rgba, int Width, int Height) Load(byte[] file, string path)
    {
        int at = 8, width = 0, height = 0, n = 4; using var packed = new MemoryStream();
        while (at < file.Length)
        {
            int length = at + 12 <= file.Length ? BinaryPrimitives.ReadInt32BigEndian(file.AsSpan(at)) : -1; if (length < 0 || length > file.Length - at - 12) throw new InvalidDataException($"{path}: cut short"); var type = Encoding.ASCII.GetString(file, at + 4, 4); var data = file.AsSpan(at + 8, length);
            if (type == "IHDR") { width = BinaryPrimitives.ReadInt32BigEndian(data); height = BinaryPrimitives.ReadInt32BigEndian(data[4..]); if (data[8] != 8 || data[9] is not (2 or 6) || data[12] != 0) throw new InvalidDataException($"{path}: 8-bit RGB or RGBA expected"); n = data[9] == 2 ? 3 : 4; }
            if (type == "IDAT") packed.Write(data);
            at += 12 + length;
        }
        packed.Position = 0; int stride = width * n; var raw = new byte[(stride + 1) * height]; using (var zlib = new ZLibStream(packed, CompressionMode.Decompress)) zlib.ReadExactly(raw);
        var image = new byte[stride * height];
        for (int y = 0; y < height; y++)
        {
            int filter = raw[y * (stride + 1)];
            for (int i = 0; i < stride; i++)
            {
                int left = i >= n ? image[y * stride + i - n] : 0, up = y > 0 ? image[(y - 1) * stride + i] : 0, corner = i >= n && y > 0 ? image[(y - 1) * stride + i - n] : 0;
                int p = left + up - corner, a = Math.Abs(p - left), b = Math.Abs(p - up), c = Math.Abs(p - corner);
                int guess = filter switch { 0 => 0, 1 => left, 2 => up, 3 => (left + up) / 2, 4 => a <= b && a <= c ? left : b <= c ? up : corner, _ => throw new InvalidDataException(path) };
                image[y * stride + i] = (byte)(raw[y * (stride + 1) + 1 + i] + guess);
            }
        }
        if (n == 4) return (image, width, height); var whole = new byte[width * height * 4]; for (int i = 0, k = 0; k < whole.Length; i += 3, k += 4) { image.AsSpan(i, 3).CopyTo(whole.AsSpan(k)); whole[k + 3] = 255; } return (whole, width, height);
    }
}
