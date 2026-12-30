using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.Json;

namespace EarthExpeditions;

/// <summary>The files of one place. Nothing is opened, read or allocated before its name, kind, size and place on disk are known to be right,
/// and nothing is used before its SHA-256 is. Every file is opened once, before any window or graphics memory, and read again only through that same opening.
/// This class is the only door to place data: another container format plugs in here.</summary>
internal sealed class Pack : IDisposable
{
    public const int Format = 1, ManifestLimit = 64 * 1024; public const long Budget = 1L << 30;
    /// <summary>SHA-256 of the manifest this version was tried with. Another manifest is refused unless the visitor asks for it by --unpinned-pack.</summary>
    public const string Pinned = "565aff745a1b5eeeba9a3a97932fbc79a51994a4909aa3938cd306f9c589fde0", PinnedStarter = "1ba8e274ae36a79e41939d272e2ee7d6126279281e9f9dc3b593cfafb21b0ca8";

    /// <summary>The one place this version shows, and the frame its numbers are in. Another place, or the same in another frame, would be drawn wrongly.</summary>
    public const string Place = "Cirque de Gavarnie", Frame = "Lambert-93, altitudes NGF-IGN69 en France, EGM2008 hors de France ; centre 452500, 6182500";

    public sealed record Item(string Name, long Bytes, string Sha256, string Origin, string[] Sources);
    /// <param name="Edition">Nothing for the whole place, "starter" for the light one: it holds fewer far leaves and no <see cref="Extra"/>, and the screen says so.</param>
    public sealed record Manifest(int Format, string Place, string Frame, Item[] Files, Dictionary<string, string> Sources, string? Edition = null);
    public const string StarterEdition = "starter";
    /// <summary>A starter place keeps every leaf spot this near to Bellevue, and this share of them beyond. The scene draws those larger, as it does far away.</summary>
    public const float StarterReach = 900, StarterShare = 0.25f; public static float Density(bool starter, float x, float y) => starter && new System.Numerics.Vector2(x - View.First.X, y - View.First.Y).Length() >= StarterReach ? StarterShare : 1;
    /// <summary>What a starter place leaves out. The map of photo grain has a channel that says where it can be trusted: without the file, nowhere.</summary>
    public const string Extra = "detail.rgba8";

    /// <summary>What a pack must hold, and nothing else. The checks use a small one.</summary>
    public sealed record Contract((string Name, int Side, int Bytes, bool Reduced, string Origin)[] Known, (string Name, int Bytes, long Most, string Origin)[] Lists);

    /// <summary>What the app knows how to read: name, side, bytes per point, whether its reductions follow, whether it is a survey or made from one.</summary>
    public static readonly (string Name, int Side, int Bytes, bool Reduced, string Origin)[] Known =
    [
        ("hauteur.r32f", 5001, 4, false, "survey"), ("loin.r32f", 2001, 4, false, "derived"), ("masque-a.rgba8", 5001, 4, false, "derived"), ("masque-b.rgba8", 5001, 4, false, "derived"),
        ("detail.rgba8", 5001, 4, false, "derived"), ("loin-masque.rgba8", 1001, 4, false, "derived"), ("ciel-vu.rgba16f", 1001, 8, false, "derived"), ("canopee.r8", 2501, 1, false, "derived"),
    ];

    /// <summary>Lists whose length the place decides: bytes per item and the most items accepted.</summary>
    public static readonly (string Name, int Bytes, long Most, string Origin)[] Lists = [("foret.bin", 12, 8_000_000, "derived"), ("foret-carres.bin", 16, 79 * 79, "derived"), ("arbres.f32", 16, 200_000, "derived"), ("eaux.f32", 16, 100_000, "derived")];

    private readonly Dictionary<string, Item> items; private readonly Dictionary<string, FileStream> open; public string ManifestSha { get; } public bool Starter { get; }
    private Pack(Dictionary<string, Item> items, Dictionary<string, FileStream> open, string sha, bool starter) { this.items = items; this.open = open; (ManifestSha, Starter) = (sha, starter); }
    public void Dispose() { foreach (var f in open.Values) f.Dispose(); }

    private static readonly JsonSerializerOptions Strict = new() { PropertyNameCaseInsensitive = true, AllowDuplicateProperties = false, MaxDepth = 8, UnmappedMemberHandling = System.Text.Json.Serialization.JsonUnmappedMemberHandling.Disallow };

    public static long Expected((string Name, int Side, int Bytes, bool Reduced, string Origin) k) { long n = 0; for (int s = k.Side; ; s = Math.Max(1, s >> 1)) { n += (long)s * s * k.Bytes; if (!k.Reduced || s == 1) return n; } }

    public static Pack Open(string folder, bool pinned, Contract? contract = null)
    {
        var (Known, Lists) = contract ?? new(Pack.Known, Pack.Lists); var root = new DirectoryInfo(Path.GetFullPath(folder)); if (!root.Exists) throw new InvalidDataException($"No place pack in {folder}. See packs/gavarnie/README.md."); PlainPath(root);
        byte[] raw; using (var file = OpenPlain(root.FullName, "pack.json", null, ManifestLimit)) raw = Whole(file, "pack.json"); var sha = Convert.ToHexStringLower(SHA256.HashData(raw));
        if (pinned && sha != Pinned && sha != PinnedStarter) throw new InvalidDataException($"pack.json is not the one this version was made for ({sha[..12]}, {Pinned[..Math.Min(12, Pinned.Length)]} expected). Add --unpinned-pack to use a pack you made yourself.");
        Manifest m; try { m = JsonSerializer.Deserialize<Manifest>(raw, Strict) ?? throw new InvalidDataException("pack.json is empty"); } catch (JsonException e) { throw new InvalidDataException($"pack.json: {e.Message}", e); }
        if (m.Format != Format || m.Files is null || m.Sources is null || m.Files.Any(f => f is null)) throw new InvalidDataException($"pack.json: format {Format} expected");
        if (m.Place != Place) throw new InvalidDataException($"pack.json: this version shows {Place}, not {m.Place ?? "a place with no name"}"); if (m.Frame != Frame) throw new InvalidDataException("pack.json: its frame is not the one this place is drawn in");
        foreach (var (key, text) in m.Sources) if (string.IsNullOrWhiteSpace(key) || string.IsNullOrWhiteSpace(text)) throw new InvalidDataException($"pack.json: source {key} says nothing of where the data comes from");
        if (m.Sources.Keys.FirstOrDefault(s => !m.Files.Any(f => f.Sources?.Contains(s) == true)) is { } unused) throw new InvalidDataException($"pack.json: no file comes from {unused}");
        if (m.Edition is not (null or StarterEdition)) throw new InvalidDataException($"pack.json: no edition is called {m.Edition}"); bool starter = m.Edition is not null; if (starter) Known = [.. Known.Where(k => k.Name != Extra)];
        var items = new Dictionary<string, Item>(StringComparer.Ordinal); long total = 0;
        foreach (var f in m.Files)
        {
            var known = Known.FirstOrDefault(k => k.Name == f.Name); var list = Lists.FirstOrDefault(k => k.Name == f.Name); if (known.Name is null && list.Name is null) throw new InvalidDataException($"pack.json: {f.Name} is not a file this app reads");
            if (!items.TryAdd(f.Name, f)) throw new InvalidDataException($"pack.json: {f.Name} is listed twice"); if (list.Name is not null ? f.Bytes <= 0 || f.Bytes % list.Bytes != 0 || f.Bytes / list.Bytes > list.Most : f.Bytes != Expected(known)) throw new InvalidDataException($"{f.Name}: {f.Bytes} bytes listed, which cannot be right");
            if (f.Sha256 is not { Length: 64 } || !f.Sha256.All(char.IsAsciiHexDigitLower)) throw new InvalidDataException($"{f.Name}: no SHA-256"); var origin = list.Origin ?? known.Origin; if (f.Origin != origin) throw new InvalidDataException($"{f.Name}: must be listed as {origin}");
            if (f.Sources is not { Length: > 0 } || f.Sources.Any(s => s is null || !m.Sources.ContainsKey(s)) || f.Sources.Distinct().Count() != f.Sources.Length) throw new InvalidDataException($"{f.Name}: its sources are not named"); total += f.Bytes;
        }
        if (total > Budget) throw new InvalidDataException($"The pack holds {total} bytes, {Budget} at most"); foreach (var k in Known.Select(k => k.Name).Concat(Lists.Select(k => k.Name))) if (!items.ContainsKey(k)) throw new InvalidDataException($"pack.json: {k} is missing");
        // all of them there, plain and of the right size, or none is kept open
        var open = new Dictionary<string, FileStream>(StringComparer.Ordinal); try { foreach (var f in items.Values) open.Add(f.Name, OpenPlain(root.FullName, f.Name, f.Bytes, f.Bytes)); } catch { foreach (var f in open.Values) f.Dispose(); throw; }
        return new(items, open, sha, starter);
    }

    /// <summary>Every file read, hashed and looked through, before any window or graphics memory: whatever Read would refuse is refused here.</summary>
    public void Verify() { try { Parallel.ForEach(items.Keys, new ParallelOptions { MaxDegreeOfParallelism = 3 }, n => Read(n)); } catch (AggregateException e) { throw e.InnerExceptions[0]; } }

    /// <summary>One file, whole, checked against the manifest. Heights must also be numbers a mountain can have.</summary>
    public byte[] Read(string name)
    {
        if (Starter && name == Extra) return new byte[Expected(Known.First(k => k.Name == Extra))]; var item = items[name]; var data = Whole(open[name], name); if (Convert.ToHexStringLower(SHA256.HashData(data)) != item.Sha256) throw new InvalidDataException($"{name}: its SHA-256 is not the one listed");
        if (name.EndsWith(".r32f", StringComparison.Ordinal)) { foreach (var h in MemoryMarshal.Cast<byte, float>(data)) if (!(h is > -500 and < 9000)) throw new InvalidDataException($"{name}: a height is not a number of metres"); }
        if (name.EndsWith(".f32", StringComparison.Ordinal)) { foreach (var v in MemoryMarshal.Cast<byte, float>(data)) if (!float.IsFinite(v)) throw new InvalidDataException($"{name}: a value is not finite"); }
        if (name == "foret-carres.bin") { var cells = MemoryMarshal.Cast<byte, float>(data); long most = items["foret.bin"].Bytes / 12, at = 0; if (cells.Length != 79 * 79 * 4) throw new InvalidDataException($"{name}: 79 by 79 squares expected"); for (int i = 0; i < cells.Length; i += 4) { if (cells[i] != at || !(cells[i + 1] >= 0) || cells[i + 1] > most || !float.IsFinite(cells[i + 2]) || !float.IsFinite(cells[i + 3])) throw new InvalidDataException($"{name}: a square points outside the forest"); at += (long)cells[i + 1]; } if (at != most) throw new InvalidDataException($"{name}: it does not match the forest"); }
        if (name == "eaux.f32" && !Falls.Sound(MemoryMarshal.Cast<byte, System.Numerics.Vector4>(data))) throw new InvalidDataException($"{name}: a waterfall points outside the list");
        if (name.EndsWith("16f", StringComparison.Ordinal)) { foreach (var h in MemoryMarshal.Cast<byte, Half>(data)) if (!Half.IsFinite(h)) throw new InvalidDataException($"{name}: a value is not finite"); }
        return data;
    }

    private static void Plain(FileSystemInfo f) { if ((f.Attributes & FileAttributes.ReparsePoint) != 0 || f.LinkTarget is not null) throw new InvalidDataException($"{f.FullName} is a link: place files must be plain files in plain folders"); }

    /// <summary>The folder and every folder above it, those that are there.</summary>
    public static void PlainPath(DirectoryInfo folder) { for (var d = folder; d is not null; d = d.Parent) if (d.Parent is not null && d.Exists) Plain(d); }

    private static FileStream OpenPlain(string folder, string name, long? bytes, long most)
    {
        var file = new FileInfo(Path.Combine(folder, name)); if (!file.Exists) throw new InvalidDataException($"{name} is missing"); Plain(file);
        var stream = new FileStream(file.FullName, FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 20, FileOptions.SequentialScan); long length = stream.Length;
        if (length <= most && (bytes is not { } b || length == b)) return stream; stream.Dispose(); throw new InvalidDataException($"{name}: {length} bytes on disk, {(bytes ?? most)} {(bytes is null ? "at most" : "expected")}");
    }

    private static byte[] Whole(FileStream file, string name) { var data = new byte[file.Length]; file.Position = 0; file.ReadExactly(data); if (file.ReadByte() != -1) throw new InvalidDataException($"{name}: it grew while being read"); return data; }
}
