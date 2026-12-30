using System.Diagnostics;
using System.Globalization;
using System.Security.Cryptography;
using AssetPacks;

// Packs of files, for any app: see README.md.
CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
const string usage = """
    asset-packs key FILE                                                           a new private key in FILE, its public key on screen
    asset-packs pack FOLDER PACKS --release NAME --sign FILE [--quality 1..22] [--only GROUP,GROUP] [--plain]
    asset-packs check PACKS --key PUBLIC [--against FOLDER] [--reserve MB] [--pinned GROUP]     every pack and block, and with a folder every byte against it
    asset-packs lay PACKS FOLDER GROUP --key PUBLIC [--reserve MB] [--pinned GROUP] [--every-byte]
    asset-packs time PACKS EMPTY-FOLDER --key PUBLIC                                         reading, opening and comparing, apart
    asset-packs faults EMPTY-FOLDER [FULL-DISK]                                    every fault, on files made up here
    """;

try
{
    switch (args)
    {
        case ["key", var file]:
            using (var fresh = ECDsa.Create(ECCurve.NamedCurves.nistP256))
            {
                var how = new FileStreamOptions { Mode = FileMode.CreateNew, Access = FileAccess.Write };
                if (!OperatingSystem.IsWindows()) how.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
                using (var written = new StreamWriter(file, how)) written.Write(fresh.ExportPkcs8PrivateKeyPem());
                Console.WriteLine(Convert.ToBase64String(fresh.ExportSubjectPublicKeyInfo()));
            }

            return 0;
        case ["pack", var from, var to, ..]:
            var clock = Stopwatch.StartNew();
            using (var signer = ECDsa.Create())
            {
                signer.ImportFromPem(File.ReadAllText(Option("--sign") ?? throw new ArgumentException("--sign is missing")));
                var made = PackWriter.Write(from, to, Option("--release") ?? throw new ArgumentException("--release is missing"), int.Parse(Option("--quality") ?? "19"), signer, Option("--only")?.Split(',') ?? [], args.Contains("--plain"));
                Describe(made);
                Console.WriteLine($"made in {clock.Elapsed.TotalSeconds:F0} s");
            }

            return 0;
        case ["check", var packs, ..]: return Check(packs, Option("--against"));
        case ["lay", var packs, var folder, var group, ..]:
            var reserve = Reserve(packs, folder);
            Console.WriteLine(Said(group, reserve.Make(group, [], args.Contains("--every-byte"))));
            return 0;
        case ["time", var packs, var folder, ..]: return Times.Run(packs, folder, Key());
        case ["faults-child", var packs, var root, var key]: return Faults.Child(packs, root, key);
        case ["faults", var folder]: return Faults.Run(folder, null);
        case ["faults", var folder, var full]: return Faults.Run(folder, full);
        default: Console.Error.WriteLine(usage); return 2;
    }
}
catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException or FormatException)
{
    Console.Error.WriteLine($"FAIL {e.Message}");
    return 1;
}

string? Option(string name) => Array.IndexOf(args, name) is >= 0 and var i && i + 1 < args.Length ? args[i + 1] : null;

PackReserve Reserve(string packs, string folder) => new(folder, new PackFolder(packs), long.Parse(Option("--reserve") ?? "600") * 1_000_000, Option("--pinned")?.Split(',') ?? [], Key());

string Key() => Option("--key") ?? throw new ArgumentException("--key is missing");

static string Said(string group, PackWork w) => $"{group}: {w.FilesWritten} files, {w.BytesWritten / 1e6:F1} MB from {w.BytesRead / 1e6:F1} MB; reading {w.ReadMs:F0} ms, opening {w.OpenMs:F0} ms, comparing {w.CheckMs:F0} ms, in all {w.TotalMs:F0} ms; given back: {string.Join(", ", w.GivenBack)}";

static void Describe(PackManifest manifest)
{
    foreach (var (i, pack) in manifest.Packs.Index())
    {
        var open = manifest.Contents.Where(c => c.Pack == i).Sum(c => c.Bytes);
        Console.WriteLine($"{pack.File,-46}{open,14:N0}{pack.Bytes,14:N0}{(100.0 * pack.Bytes / open) - 100,8:F1} %");
    }

    var (all, packed) = (manifest.Groups.Sum(manifest.BytesOf), manifest.Packs.Sum(p => p.Bytes));
    Console.WriteLine($"{manifest.Groups.Length} groups, {manifest.Groups.Sum(g => g.Files.Length)} files, {manifest.Contents.Length} contents: {all:N0} bytes, packed {packed:N0}, {(100.0 * packed / all) - 100:F2} %");
}

int Check(string packs, string? against)
{
    var manifest = new PackFolder(packs).Manifest().Open(Key());
    Describe(manifest);
    foreach (var pack in manifest.Packs)
    {
        using var file = File.OpenRead(Path.Combine(packs, pack.File));
        if (file.Length != pack.Bytes || Convert.ToHexStringLower(SHA256.HashData(file)) != pack.Sha256) throw new InvalidDataException($"{pack.File} is not the one described");
    }

    var sums = new string[manifest.Contents.Length];
    Parallel.For(0, sums.Length, i =>
    {
        var content = manifest.Contents[i];
        using var sum = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        var at = content.At;
        foreach (var (b, block) in content.Blocks.Index())
        {
            var (packed, open) = (new byte[block.Packed], new byte[PackManifest.BlockBytes(content, b)]);
            new PackFolder(packs).Read(manifest.Packs[content.Pack], at, packed, default);
            PackBlock.Open(packed, open, block.Stride, block.Sha256, new byte[open.Length]);
            sum.AppendData(open);
            at += block.Packed;
        }

        sums[i] = Convert.ToHexStringLower(sum.GetHashAndReset());
        if (sums[i] != content.Sha256) throw new InvalidDataException($"content {i} opens to something else");
    });
    Console.WriteLine($"OK    {manifest.Packs.Length} packs, {sums.Length} contents open to what the manifest names");
    if (against is not null)
    {
        var same = 0;
        foreach (var group in manifest.Groups)
        {
            var folder = Path.Combine(against, group.Name);
            foreach (var file in group.Files)
            {
                using var stream = File.OpenRead(Path.Combine(folder, file.Path));
                if (Convert.ToHexStringLower(SHA256.HashData(stream)) != sums[file.Content]) throw new InvalidDataException($"{group.Name}/{file.Path} is another file in {against}");
                same++;
            }

            if (Directory.GetFiles(folder, "*", SearchOption.AllDirectories).Length != group.Files.Length) throw new InvalidDataException($"{group.Name} has files in {against} that are in no pack");
        }

        Console.WriteLine($"OK    {same} files, byte for byte those of {against}");
    }

    var pinned = Option("--pinned")?.Split(',') ?? [];
    var limit = long.Parse(Option("--reserve") ?? "600") * 1_000_000;
    var worst = pinned.Sum(p => manifest.BytesOf(manifest.Find(p) ?? throw new InvalidDataException($"no group {p}"))) + manifest.Groups.Where(g => !pinned.Contains(g.Name)).Select(manifest.BytesOf).OrderDescending().Take(2).Sum();
    Console.WriteLine($"{(worst <= limit ? "OK   " : "FAIL ")} the worst change asks for {worst / 1e6:F1} MB, the reserve has {limit / 1e6:F0}");
    return worst <= limit ? 0 : 1;
}
