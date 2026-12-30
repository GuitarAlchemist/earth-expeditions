using System.Buffers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace AssetPacks;

/// <summary>One file that travels. Its name holds the start of its fingerprint, so two releases never share a name.</summary>
internal sealed record Pack(string File, long Bytes, string Sha256);

/// <param name="Packed">Its bytes in the pack.</param>
/// <param name="Stride">1, 2 or 4: see <see cref="PackBlock"/>.</param>
/// <param name="Sha256">Of the open bytes.</param>
internal sealed record Block(int Packed, int Stride, string Sha256);

/// <summary>What a file holds, once however many files hold it. Its blocks follow each other in the pack from <paramref name="At"/>, all whole but the last.</summary>
internal sealed record Content(string Sha256, long Bytes, int Pack, long At, Block[] Blocks);

/// <param name="Path">With forward slashes, under the folder of its group.</param>
internal sealed record PackedFile(string Path, int Content);

/// <summary>Files that are wanted together, in one folder of the same name.</summary>
internal sealed record Group(string Name, PackedFile[] Files);

/// <summary>
/// What there is, where it lies in the packs and what it must be. Knows nothing of what the files are for.
/// Everything is checked before anything is set aside, written or opened on its word.
/// </summary>
internal sealed record PackManifest(string Format, int Version, string Release, Pack[] Packs, Content[] Contents, Group[] Groups)
{
    public const string FileName = "manifest.json";
    public const string KnownFormat = "asset-packs";
    public const int KnownVersion = 1;
    public const int MostManifestBytes = 8 << 20;
    public const int MostFiles = 20_000;
    public const long MostFileBytes = 1L << 30;

    private static readonly JsonSerializerOptions Strict = new(JsonSerializerDefaults.Web)
    {
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow, AllowDuplicateProperties = false, RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true, NumberHandling = JsonNumberHandling.Strict, PropertyNameCaseInsensitive = false, WriteIndented = true, IndentSize = 1, NewLine = "\n",
    };

    private static readonly SearchValues<char> Plain = SearchValues.Create("abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789-_.");

    public byte[] Write() => [.. JsonSerializer.SerializeToUtf8Bytes(this, Strict), (byte)'\n'];

    public Group? Find(string name) => Array.Find(Groups, g => g.Name == name);

    public long BytesOf(Group group) => group.Files.Sum(f => Contents[f.Content].Bytes);

    /// <summary>Of the names and fingerprints of a group's files: it changes when any of them does.</summary>
    public string SumOf(Group group) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(string.Concat(group.Files.Select(f => $"{Contents[f.Content].Sha256}  {f.Path}\n")))));

    /// <exception cref="InvalidDataException">It is not a manifest this reader knows, or it asks for something it may not.</exception>
    public static PackManifest Read(byte[] bytes)
    {
        if (bytes.Length > MostManifestBytes) throw Bad("it is too long");
        PackManifest manifest;
        try { manifest = JsonSerializer.Deserialize<PackManifest>(bytes, Strict) ?? throw Bad("it is empty"); }
        catch (JsonException e) { throw new InvalidDataException($"the manifest of the packs cannot be read: {e.Message}", e); }

        try { manifest.Check(); }
        catch (OverflowException) { throw Bad("a size is out of bounds"); }

        return manifest;
    }

    private void Check()
    {
        if (Format != KnownFormat || Version != KnownVersion) throw Bad($"format {Format}, version {Version}; this reader knows {KnownFormat}, version {KnownVersion}");
        if (Packs.Length > 1000 || Contents.Length > MostFiles || Groups.Length > 1000 || Groups.Sum(g => (long)g.Files.Length) > MostFiles) throw Bad("it names too many files");
        foreach (var pack in Packs)
        {
            if (!IsName(pack.File) || !IsSum(pack.Sha256) || pack.Bytes < 0) throw Bad("a pack is not well described");
        }

        if (Packs.Select(p => p.File.ToUpperInvariant()).Distinct().Count() != Packs.Length) throw Bad("two packs have one name");
        foreach (var content in Contents) CheckContent(content);
        foreach (var inPack in Contents.GroupBy(c => c.Pack))
        {
            var end = 0L;
            foreach (var content in inPack.OrderBy(c => c.At).ThenBy(c => c.Bytes))
            {
                if (content.At < end) throw Bad("two contents share bytes of a pack");
                end = checked(content.At + content.Blocks.Sum(b => (long)b.Packed));
            }

            if (end > Packs[inPack.Key].Bytes) throw Bad("a content goes past the end of its pack");
        }

        if (Groups.Select(g => g.Name.ToUpperInvariant()).Distinct().Count() != Groups.Length) throw Bad("two groups have one name");
        foreach (var group in Groups) CheckGroup(group);
    }

    private void CheckContent(Content content)
    {
        if (!IsSum(content.Sha256) || content.Bytes is < 0 or > MostFileBytes || content.At < 0) throw Bad("a content is not well described");
        if (content.Pack < 0 || content.Pack >= Packs.Length) throw Bad("a content is in no pack");
        if (content.Blocks.Length != (content.Bytes + PackBlock.Most - 1) / PackBlock.Most) throw Bad("a content has another number of blocks than its size asks");
        foreach (var (i, block) in content.Blocks.Index())
        {
            if (block.Stride is not (1 or 2 or 4) || !IsSum(block.Sha256) || block.Packed < 1 || block.Packed > PackBlock.MostPacked(BlockBytes(content, i))) throw Bad("a block is not well described");
        }
    }

    private void CheckGroup(Group group)
    {
        if (!IsName(group.Name)) throw Bad("a group has a name no folder may have");
        var (files, folders) = (new HashSet<string>(StringComparer.OrdinalIgnoreCase), new HashSet<string>(StringComparer.OrdinalIgnoreCase));
        foreach (var file in group.Files)
        {
            var parts = file.Path.Split('/');
            if (file.Path.Length > 160 || parts.Length is < 1 or > 6 || !parts.All(IsName)) throw Bad("a file has a path it may not have");
            if (file.Content < 0 || file.Content >= Contents.Length) throw Bad("a file has no content");
            if (!files.Add(file.Path)) throw Bad("two files have one path");
            for (var i = 1; i < parts.Length; i++) folders.Add(string.Join('/', parts[..i]));
        }

        if (folders.Overlaps(files)) throw Bad("a path is both a file and a folder");
    }

    public static int BlockBytes(Content content, int block) => (int)Math.Min(PackBlock.Most, content.Bytes - ((long)block * PackBlock.Most));

    /// <summary>One step of a path that means the same on every system: no way up, no drive, no device, no trailing dot.</summary>
    internal static bool IsName(string name) =>
        name.Length is > 0 and <= 100 && !name.AsSpan().ContainsAnyExcept(Plain) && name[0] != '.' && name[^1] != '.' && !IsDevice(name.Split('.')[0].ToUpperInvariant());

    private static bool IsDevice(string stem) => stem is "CON" or "PRN" or "AUX" or "NUL" || (stem.Length == 4 && (stem.StartsWith("COM", StringComparison.Ordinal) || stem.StartsWith("LPT", StringComparison.Ordinal)) && char.IsAsciiDigit(stem[3]));

    private static bool IsSum(string sum) => sum.Length == 64 && sum.All(char.IsAsciiHexDigitLower);

    private static InvalidDataException Bad(string why) => new($"the manifest of the packs is refused: {why}");
}
