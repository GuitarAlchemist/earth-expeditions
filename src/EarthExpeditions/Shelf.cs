using System.Security.Cryptography;
using System.Text.Json;
using AssetPacks;

namespace EarthExpeditions;

/// <summary>Packs spread over several folders, looked for in order: what is asked for from outside first, then what came with the app. The first folder says what there is.</summary>
internal sealed class PackFolders(params string[] folders) : IPackSource
{
    private readonly (string At, PackFolder Of)[] all = [.. folders.Select(f => (f, new PackFolder(f)))];
    public SignedManifest Manifest() { try { return all[0].Of.Manifest(); } catch (Exception e) when (e is FileNotFoundException or DirectoryNotFoundException) { throw new FileNotFoundException(Texts.Of($"pas de paquets de lieu dans {all[0].At}", $"no place packs in {all[0].At}"), e); } }
    private PackFolder? Holding(AssetPacks.Pack pack) { foreach (var (at, of) in all) if (new FileInfo(Path.Combine(at, pack.File)) is { Exists: true } f && f.Length == pack.Bytes) return of; return null; }
    public bool Has(AssetPacks.Pack pack) => Holding(pack) is not null;
    public void Read(AssetPacks.Pack pack, long at, Memory<byte> into, CancellationToken stop) => (Holding(pack) ?? throw new FileNotFoundException($"{pack.File} is in none of the folders given")).Read(pack, at, into, stop);
}

/// <summary>The places kept on this computer. Each release has a folder of its own; one small file says which is shown, and changes in one stroke,
/// only after every byte of the new one is right. Cut at any moment, the place shown before is still whole. The one before is kept, to go back to.</summary>
internal sealed class Shelf
{
    public const string Whole = "gavarnie", Light = "gavarnie-depart"; private const long Room = 2L << 30; private const string File = "shown.json";
    public sealed record Kept(string Release, string Group) { public override string ToString() => $"{Group} ({Release})"; }
    public sealed record Shown(int Format, Kept Now, Kept? Before);
    /// <param name="Download">Bytes of the packs to bring, those that came with the app left out.</param>
    /// <param name="Installed">Bytes the place takes once laid out.</param>
    /// <param name="Peak">The most the shelf holds during the change.</param>
    /// <param name="After">What it holds afterwards, the place before included.</param>
    public sealed record Price(long Download, long Installed, long Peak, long After);

    private readonly string root; private readonly Action<string> check; public Action<string>? Step { get; init; }
    private static readonly JsonSerializerOptions Strict = new() { AllowDuplicateProperties = false, MaxDepth = 4, UnmappedMemberHandling = System.Text.Json.Serialization.JsonUnmappedMemberHandling.Disallow };

    /// <param name="check">Opens a laid-out place as the app would, and refuses it by InvalidDataException.</param>
    public Shelf(string root, Action<string> check) { (this.root, this.check) = (View.PlainPath(root), check); }

    private string Release(string id) => Path.Combine(root, "releases", id);
    public string Folder(Kept k) => Path.Combine(Release(k.Release), k.Group);
    private static bool Named(Kept? k) => k is { Release: { Length: 16 } r, Group: Whole or Light } && r.All(char.IsAsciiHexDigitLower);

    /// <summary>Nothing when no place was ever kept here, or when the file that says so is not one of ours.</summary>
    public Shown? Read()
    {
        var file = new FileInfo(Path.Combine(root, File)); if (!file.Exists || file.LinkTarget is not null || file.Length > 4096) return null;
        try { return JsonSerializer.Deserialize<Shown>(System.IO.File.ReadAllBytes(file.FullName), Strict) is { Format: 1 } s && Named(s.Now) && (s.Before is null || Named(s.Before)) ? s : null; } catch (JsonException) { return null; }
    }

    private void Write(Shown s)
    {
        string to = Path.Combine(root, File), part = to + ".part"; Directory.CreateDirectory(root); using (var f = new FileStream(part, FileMode.Create, FileAccess.Write, FileShare.None)) { f.Write(JsonSerializer.SerializeToUtf8Bytes(s)); f.Flush(flushToDisk: true); }
        Step?.Invoke("ready to show"); System.IO.File.Move(part, to, overwrite: true); Step?.Invoke("shown");
    }

    /// <summary>The place to show, already checked. When the newest is damaged, the one before is shown and the reason told.</summary>
    public (string Folder, string? Told)? Open()
    {
        if (Read() is not { } s) return null; try { check(Folder(s.Now)); return (Folder(s.Now), null); }
        catch (Exception e) when (e is InvalidDataException or IOException && s.Before is not null) { try { check(Folder(s.Before)); } catch (Exception second) when (second is InvalidDataException or IOException) { throw new InvalidDataException(e.Message, e); } return (Folder(s.Before), e.Message); }
    }

    public static string Id(SignedManifest signed) => Convert.ToHexStringLower(SHA256.HashData(signed.Manifest))[..16];

    /// <summary>The whole place when every pack it needs is within reach, else the light one.</summary>
    public static Group Best(PackManifest m, PackFolders from) { foreach (var name in new[] { Whole, Light }) if (m.Find(name) is { } g && Packs(m, g).All(from.Has)) return g; throw new InvalidDataException(Texts.Of("aucun lieu complet dans ce dossier : des paquets manquent", "no complete place in this folder: packs are missing")); }
    private static IEnumerable<AssetPacks.Pack> Packs(PackManifest m, Group g) => g.Files.Select(f => m.Contents[f.Content].Pack).Distinct().Select(i => m.Packs[i]);

    public Price Cost(PackManifest m, string id, Group g, PackFolders? along = null)
    {
        long there = Used(), kept = Read() is { } s ? Size(Folder(s.Now)) : 0, whole = m.BytesOf(g), already = Directory.Exists(Folder(new(id, g.Name))) ? Size(Folder(new(id, g.Name))) : 0;
        return new(already >= whole ? 0 : Packs(m, g).Where(p => along?.Has(p) != true).Sum(p => p.Bytes), whole, there + whole - already, (Read()?.Now == new Kept(id, g.Name) ? 0 : kept) + whole);
    }

    /// <summary>Lays a place out beside the one shown, checks it, then shows it. True when something changed.</summary>
    public bool Import(PackFolders from, string key, CancellationToken stop = default)
    {
        var signed = from.Manifest(); var manifest = signed.Open(key); var group = Best(manifest, from); var fresh = new Kept(Id(signed), group.Name); var was = Read();
        var keep = new[] { was?.Now, was?.Before }.OfType<Kept>().Where(k => k.Release == fresh.Release && manifest.Find(k.Group) is not null).Select(k => k.Group).Append(group.Name).Distinct().ToArray();
        new PackReserve(Release(fresh.Release), from, Room, [], key) { Step = Step }.Make(group.Name, keep, stop: stop); Step?.Invoke("laid out"); check(Folder(fresh)); Step?.Invoke("checked");
        if (was?.Now == fresh) return false; Write(new(1, fresh, was?.Now)); Tidy(); return true;
    }

    /// <summary>Back to the place before, which must still be whole. The other stays, to come back to.</summary>
    public Kept Back() { if (Read() is not { Before: { } before } s) throw new InvalidDataException(Texts.Of("aucun lieu précédent n'est gardé", "no earlier place is kept")); check(Folder(before)); Write(new(1, before, s.Now)); return before; }

    /// <summary>Gives back the room of the place before. There is then nothing to go back to.</summary>
    public void Forget()
    {
        if (Read() is not { Before: { } before } s) return; check(Folder(s.Now)); Write(s with { Before = null }); if (before.Release != s.Now.Release) Tidy(); else if (new DirectoryInfo(Folder(before)) is { Exists: true, LinkTarget: null } d) { var own = Path.Combine(Release(before.Release), PackReserve.OwnFolder, "made", before.Group); if (System.IO.File.Exists(own)) System.IO.File.Delete(own); d.Delete(true); }
    }

    /// <summary>Gives back the releases no longer shown nor kept. Only folders this shelf named itself.</summary>
    private void Tidy()
    {
        var s = Read()!; var all = Path.Combine(root, "releases"); foreach (var folder in Directory.GetDirectories(all)) { var id = Path.GetFileName(folder); if (!Named(new(id, Whole)) || new DirectoryInfo(folder).LinkTarget is not null || id == s.Now.Release || id == s.Before?.Release) continue; Directory.Delete(folder, true); Step?.Invoke("given back"); }
    }

    public long Used() => Size(Path.Combine(root, "releases")); private static long Size(string folder) => Directory.Exists(folder) ? new DirectoryInfo(folder).EnumerateFiles("*", SearchOption.AllDirectories).Sum(f => f.Length) : 0;
}
