using System.IO.Compression;
using System.Security.Cryptography;

namespace AssetPacks;

/// <summary>
/// Makes packs from a folder whose own folders are the groups. It is told nothing of the files: for each block it tries the ways to order
/// the bytes and keeps the smallest. The same files give the same packs, byte for byte, with the same .NET.
/// </summary>
internal static class PackWriter
{
    private const int Trial = 3; // the quality at which the ways to order the bytes are compared

    private sealed record Found(string Sha256, long Bytes, string Path, SortedSet<string> Groups);

    public static PackManifest Write(string from, string to, string release, int quality, ECDsa key, IReadOnlyCollection<string> only, bool plain = false)
    {
        Directory.CreateDirectory(to);
        if (Directory.EnumerateFileSystemEntries(to).Any()) throw new IOException($"{to} is not empty");
        var root = Path.GetFullPath(from);
        var groups = Directory.GetDirectories(root).Select(d => Path.GetFileName(d)).Where(n => n[0] != '.' && (only.Count == 0 || only.Contains(n))).Order(StringComparer.Ordinal).ToArray();
        if (groups.Length == 0 || only.Except(groups).Any()) throw new IOException($"no such folder in {root}: {string.Join(", ", only.Except(groups))}");

        var found = new Dictionary<string, Found>();
        var files = new List<(string Group, string Path, string Sha256)>();
        foreach (var group in groups)
        {
            var folder = Path.Combine(root, group);
            foreach (var path in Directory.GetFiles(folder, "*", SearchOption.AllDirectories).Select(p => Path.GetRelativePath(folder, p).Replace('\\', '/')).Order(StringComparer.Ordinal))
            {
                var full = Path.Combine(folder, path);
                using var file = File.OpenRead(full);
                var sum = Convert.ToHexStringLower(SHA256.HashData(file));
                if (!found.TryGetValue(sum, out var one)) found.Add(sum, one = new(sum, file.Length, full, new(StringComparer.Ordinal)));
                one.Groups.Add(group);
                files.Add((group, path, sum));
            }
        }

        // What several groups hold goes once into a pack of its own.
        var (packs, contents) = (new List<Pack>(), new List<Content>());
        foreach (var pack in found.Values.GroupBy(f => f.Groups.Count > 1 ? "common" : f.Groups.Min!).OrderBy(p => p.Key, StringComparer.Ordinal))
        {
            if (pack.Key == "common" && groups.Contains("common")) throw new IOException("a group may not be called common");
            var open = Path.Combine(to, $"{pack.Key}.part");
            using (var stream = new FileStream(open, FileMode.CreateNew, FileAccess.ReadWrite))
            {
                foreach (var one in pack)
                {
                    var at = stream.Position;
                    contents.Add(new(one.Sha256, one.Bytes, packs.Count, at, Blocks(one, stream, quality, plain ? [1] : [1, 2, 4])));
                }

                stream.Position = 0;
                var sum = Convert.ToHexStringLower(SHA256.HashData(stream));
                packs.Add(new($"{pack.Key}-{sum[..16]}.pack", stream.Length, sum));
            }

            File.Move(open, Path.Combine(to, packs[^1].File));
        }

        var index = contents.Select((c, i) => (c.Sha256, i)).ToDictionary(c => c.Sha256, c => c.i);
        var manifest = new PackManifest(PackManifest.KnownFormat, PackManifest.KnownVersion, release, [.. packs], [.. contents],
            [.. files.GroupBy(f => f.Group).Select(g => new Group(g.Key, [.. g.Select(f => new PackedFile(f.Path, index[f.Sha256]))]))]);
        var bytes = manifest.Write();
        var read = PackManifest.Read(bytes); // refused here rather than at somebody else's
        Sign(to, bytes, key);
        return read;
    }

    public static void Sign(string packs, byte[] manifest, ECDsa key)
    {
        File.WriteAllBytes(Path.Combine(packs, PackManifest.FileName), manifest);
        File.WriteAllBytes(Path.Combine(packs, SignedManifest.SignatureName), key.SignData(manifest, HashAlgorithmName.SHA256));
    }

    private static Block[] Blocks(Found one, Stream into, int quality, int[] strides)
    {
        var bytes = File.ReadAllBytes(one.Path);
        var blocks = new (Block Block, byte[] Packed)[(bytes.Length + PackBlock.Most - 1) / PackBlock.Most];
        Parallel.For(0, blocks.Length, i =>
        {
            var open = bytes.AsSpan(i * PackBlock.Most, Math.Min(PackBlock.Most, bytes.Length - (i * PackBlock.Most)));
            var best = (Stride: 1, Size: int.MaxValue, Bytes: Array.Empty<byte>());
            foreach (var stride in strides)
            {
                var ordered = new byte[open.Length];
                PackBlock.Split(open, ordered, stride);
                var size = Pack(ordered, Trial).Length;
                if (size < best.Size) best = (stride, size, ordered);
            }

            blocks[i] = (new(0, best.Stride, Convert.ToHexStringLower(SHA256.HashData(open))), Pack(best.Bytes, quality));
        });
        foreach (var (_, packed) in blocks) into.Write(packed);
        return [.. blocks.Select(b => b.Block with { Packed = b.Packed.Length })];
    }

    private static byte[] Pack(ReadOnlySpan<byte> bytes, int quality)
    {
        var room = new byte[PackBlock.MostPacked(bytes.Length)];
        using var encoder = new ZstandardEncoder(new ZstandardCompressionOptions { Quality = quality });
        encoder.SetSourceLength(bytes.Length);
        if (encoder.Compress(bytes, room, out var read, out var written, isFinalBlock: true) != System.Buffers.OperationStatus.Done || read != bytes.Length) throw new InvalidOperationException("a block could not be packed");
        return room[..written];
    }
}
