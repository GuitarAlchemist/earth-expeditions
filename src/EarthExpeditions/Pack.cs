using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.Json;

namespace EarthExpeditions;

/// <summary>The files of one place. Nothing is opened, read or allocated before its name, kind, size and place on disk are known to be right,
/// and nothing is used before its SHA-256 is. This class is the only door to place data: another container format plugs in here.</summary>
internal sealed class Pack
{
    public const int Format = 1, ManifestLimit = 64 * 1024; public const long Budget = 1L << 30;
    /// <summary>SHA-256 of the manifest this version was tried with. Another manifest is refused unless the visitor asks for it by --unpinned-pack.</summary>
    public const string Pinned = "9ea21d42bb1a68cdf8fbb914116c4780f634cdc1a8ca071de6b83088acb1307e";

    public sealed record Item(string Name, long Bytes, string Sha256, string Origin, string[] Sources);
    public sealed record Manifest(int Format, string Place, string Frame, Item[] Files, Dictionary<string, string> Sources);

    /// <summary>What the app knows how to read: name, side, bytes per point, whether its reductions follow, whether it is a survey or made from one.</summary>
    public static readonly (string Name, int Side, int Bytes, bool Reduced, string Origin)[] Known =
    [
        ("hauteur.r32f", 5001, 4, false, "survey"), ("loin.r32f", 2001, 4, false, "survey"), ("masque-a.rgba8", 5001, 4, false, "derived"), ("masque-b.rgba8", 5001, 4, false, "derived"),
        ("detail.rgba8", 5001, 4, false, "derived"), ("loin-masque.rgba8", 1001, 4, false, "derived"), ("ciel-vu.rgba16f", 1001, 8, false, "derived"), ("canopee.r8", 2501, 1, false, "derived"),
    ];

    /// <summary>Lists whose length the place decides: bytes per item and the most items accepted.</summary>
    public static readonly (string Name, int Bytes, long Most, string Origin)[] Lists = [("foret.bin", 12, 8_000_000, "derived"), ("foret-carres.bin", 16, 79 * 79, "derived"), ("arbres.f32", 16, 200_000, "derived")];

    private readonly string folder; private readonly Dictionary<string, Item> items; public string ManifestSha { get; }
    private Pack(string folder, Dictionary<string, Item> items, string sha) { this.folder = folder; this.items = items; ManifestSha = sha; }

    public static long Expected((string Name, int Side, int Bytes, bool Reduced, string Origin) k) { long n = 0; for (int s = k.Side; ; s = Math.Max(1, s >> 1)) { n += (long)s * s * k.Bytes; if (!k.Reduced || s == 1) return n; } }

    public static Pack Open(string folder, bool pinned)
    {
        var root = new DirectoryInfo(Path.GetFullPath(folder)); if (!root.Exists) throw new InvalidDataException($"No place pack in {folder}. See packs/gavarnie/README.md."); Plain(root);
        var raw = ReadExactly(root.FullName, "pack.json", null, ManifestLimit); var sha = Convert.ToHexStringLower(SHA256.HashData(raw));
        if (pinned && sha != Pinned) throw new InvalidDataException($"pack.json is not the one this version was made for ({sha[..12]}, {Pinned[..Math.Min(12, Pinned.Length)]} expected). Add --unpinned-pack to use a pack you made yourself.");
        Manifest m; try { m = JsonSerializer.Deserialize<Manifest>(raw, new JsonSerializerOptions { PropertyNameCaseInsensitive = true, MaxDepth = 8, UnmappedMemberHandling = System.Text.Json.Serialization.JsonUnmappedMemberHandling.Disallow }) ?? throw new InvalidDataException("pack.json is empty"); } catch (JsonException e) { throw new InvalidDataException($"pack.json: {e.Message}", e); }
        if (m.Format != Format || m.Files is null || m.Sources is null || m.Files.Any(f => f is null)) throw new InvalidDataException($"pack.json: format {Format} expected");
        var items = new Dictionary<string, Item>(StringComparer.Ordinal); long total = 0;
        foreach (var f in m.Files)
        {
            var known = Known.FirstOrDefault(k => k.Name == f.Name); var list = Lists.FirstOrDefault(k => k.Name == f.Name); if (known.Name is null && list.Name is null) throw new InvalidDataException($"pack.json: {f.Name} is not a file this app reads");
            if (!items.TryAdd(f.Name, f)) throw new InvalidDataException($"pack.json: {f.Name} is listed twice"); if (list.Name is not null ? f.Bytes <= 0 || f.Bytes % list.Bytes != 0 || f.Bytes / list.Bytes > list.Most : f.Bytes != Expected(known)) throw new InvalidDataException($"{f.Name}: {f.Bytes} bytes listed, which cannot be right");
            if (f.Sha256 is not { Length: 64 } || !f.Sha256.All(char.IsAsciiHexDigitLower)) throw new InvalidDataException($"{f.Name}: no SHA-256"); var origin = list.Origin ?? known.Origin; if (f.Origin != origin) throw new InvalidDataException($"{f.Name}: must be listed as {origin}");
            if (f.Sources is not { Length: > 0 } || f.Sources.Any(s => !m.Sources.ContainsKey(s))) throw new InvalidDataException($"{f.Name}: its sources are not named"); total += f.Bytes;
        }
        if (total > Budget) throw new InvalidDataException($"The pack holds {total} bytes, {Budget} at most"); foreach (var k in Known.Select(k => k.Name).Concat(Lists.Select(k => k.Name))) if (!items.ContainsKey(k)) throw new InvalidDataException($"pack.json: {k} is missing");
        return new(root.FullName, items, sha);
    }

    /// <summary>One file, whole, checked against the manifest. Heights must also be numbers a mountain can have.</summary>
    public byte[] Read(string name)
    {
        var item = items[name]; var data = ReadExactly(folder, name, item.Bytes, item.Bytes); if (Convert.ToHexStringLower(SHA256.HashData(data)) != item.Sha256) throw new InvalidDataException($"{name}: its SHA-256 is not the one listed");
        if (name.EndsWith(".r32f", StringComparison.Ordinal)) { foreach (var h in MemoryMarshal.Cast<byte, float>(data)) if (!(h is > -500 and < 9000)) throw new InvalidDataException($"{name}: a height is not a number of metres"); }
        if (name == "foret-carres.bin") { var cells = MemoryMarshal.Cast<byte, float>(data); long most = items["foret.bin"].Bytes / 12, at = 0; if (cells.Length != 79 * 79 * 4) throw new InvalidDataException($"{name}: 79 by 79 squares expected"); for (int i = 0; i < cells.Length; i += 4) { if (cells[i] != at || !(cells[i + 1] >= 0) || cells[i + 1] > most || !float.IsFinite(cells[i + 2]) || !float.IsFinite(cells[i + 3])) throw new InvalidDataException($"{name}: a square points outside the forest"); at += (long)cells[i + 1]; } if (at != most) throw new InvalidDataException($"{name}: it does not match the forest"); }
        if (name.EndsWith("16f", StringComparison.Ordinal)) { foreach (var h in MemoryMarshal.Cast<byte, Half>(data)) if (!Half.IsFinite(h)) throw new InvalidDataException($"{name}: a value is not finite"); }
        return data;
    }

    private static void Plain(FileSystemInfo f) { if ((f.Attributes & FileAttributes.ReparsePoint) != 0 || f.LinkTarget is not null) throw new InvalidDataException($"{f.Name} is a link: place files must be plain files"); }
    private static byte[] ReadExactly(string folder, string name, long? bytes, long most)
    {
        var file = new FileInfo(Path.Combine(folder, name)); if (!file.Exists) throw new InvalidDataException($"{name} is missing"); Plain(file);
        using var stream = new FileStream(file.FullName, FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 20, FileOptions.SequentialScan); long length = stream.Length;
        if (length > most || (bytes is { } b && length != b)) throw new InvalidDataException($"{name}: {length} bytes on disk, {(bytes ?? most)} {(bytes is null ? "at most" : "expected")}");
        var data = new byte[length]; stream.ReadExactly(data); if (stream.ReadByte() != -1) throw new InvalidDataException($"{name}: it grew while being read"); return data;
    }
}
