using System.Diagnostics;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using AssetPacks;

/// <summary>
/// Everything that may go wrong, done on purpose, on files made up here: smooth numbers of two and four bytes, noise, odd lengths, small
/// and empty files. After each fault: what was there before is still there, nothing half made is ever seen, and the next try succeeds.
/// </summary>
internal static class Faults
{
    private const int MB = 1 << 20;
    private static int _good, _bad;
    private static string _root = "", _made = "", _packs = "", _key = "";
    private static ECDsa _signer = null!;

    public static int Run(string folder, string? fullDisk)
    {
        Directory.CreateDirectory(folder);
        if (Directory.EnumerateFileSystemEntries(folder).Any()) throw new IOException($"{folder} is not empty");
        (_root, _made, _packs) = (Path.GetFullPath(folder), Path.Combine(folder, "raw"), Path.Combine(folder, "packs"));
        _signer = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        _key = Public(_signer);
        MakeUp(_made, 0);
        PackWriter.Write(_made, _packs, "first", 3, _signer, []);

        Orders();
        Signatures();
        Manifests();
        DamagedPacks();
        Cuts();
        Kills();
        Away();
        FullDisk(fullDisk);
        Limits();
        OthersFiles();
        Repairs();
        NewRelease();
        ManyAtOnce();
        Console.WriteLine($"{(_bad == 0 ? "PASS" : "FAIL")} {_good} of {_good + _bad}");
        return _bad == 0 ? 0 : 1;
    }

    // home 5 MB, a 20 MB, b 41 MB, c 9 MB; a and b share a file; release 1 changes one file of b, takes one away and adds one
    private static void MakeUp(string to, int release)
    {
        Numbers("home/ground.f32", 5 * MB, 4, 1);
        Text("home/about.json", "{}");
        Numbers("a/near.half", (20 * MB) + 3, 2, 2);
        Numbers("a/shared.f32", 300_001, 4, 3);
        Numbers("b/deep/er/near.half", 40 * MB, 2, release == 0 ? 4 : 5);
        Numbers("b/shared.f32", 300_001, 4, 3);
        Text(release == 0 ? "b/old/gone.txt" : "b/new.txt", "x");
        Text("b/empty.txt", "");
        Numbers("c/noise.bin", 9 * MB, 0, 6);

        void Text(string path, string text) => Put(path, Encoding.ASCII.GetBytes(text));
        void Numbers(string path, int bytes, int width, int seed)
        {
            var (random, room) = (new Random(seed), new byte[bytes]);
            if (width == 0) random.NextBytes(room);
            for (var (i, value) = (0, 1f); width > 0 && i + width <= bytes; i += width)
            {
                value += (random.NextSingle() - .5f) * .01f;
                if (width == 4) BitConverter.TryWriteBytes(room.AsSpan(i), value);
                else BitConverter.TryWriteBytes(room.AsSpan(i), (Half)value);
            }

            Put(path, room);
        }

        void Put(string path, byte[] bytes)
        {
            var full = Path.Combine(to, path);
            Directory.CreateDirectory(Path.GetDirectoryName(full)!);
            File.WriteAllBytes(full, bytes);
        }
    }

    // ---- the bytes

    private static void Orders()
    {
        var random = new Random(7);
        var lengths = Enumerable.Range(0, 140).Concat([1023, 4097, PackBlock.Most - 1, PackBlock.Most]).ToArray();
        foreach (var stride in new[] { 1, 2, 4 })
        {
            Check($"stride {stride}: {lengths.Length} lengths, odd ones too, come back the same, and as a slow plain loop has them", lengths.All(length =>
            {
                var from = new byte[length];
                random.NextBytes(from);
                var (split, back, slow) = (new byte[length], new byte[length], new byte[length]);
                PackBlock.Split(from, split, stride);
                PackBlock.Join(split, back, stride);
                var count = length / stride;
                for (var i = 0; i < length; i++) slow[i] = i < count * stride ? split[(i % stride * count) + (i / stride)] : split[i];
                return back.AsSpan().SequenceEqual(from) && slow.AsSpan().SequenceEqual(from);
            }));
        }

        var again = Fresh("again");
        PackWriter.Write(_made, again, "first", 3, _signer, []);
        Check("packed twice, the packs and the manifest are the same to the byte", Directory.GetFiles(_packs).Select(Path.GetFileName).Where(n => n != SignedManifest.SignatureName).All(n => Bytes(_packs, n!).SequenceEqual(Bytes(again, n!))));
        var manifest = new PackFolder(_packs).Manifest().Open(_key);
        Check("the shared file is packed once, in the common pack", manifest.Contents.Length == manifest.Groups.Sum(g => g.Files.Length) - 1 && manifest.Packs.Any(p => p.File.StartsWith("common-", StringComparison.Ordinal)));
    }

    // ---- who says so

    private static void Signatures()
    {
        using var other = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        using var longer = ECDsa.Create(ECCurve.NamedCurves.nistP384);
        Refused("another key is known", _packs, Public(other), "not signed");
        Refused("a key on another curve", _packs, Public(longer), "P-256");
        Refused("a key that is none", _packs, "AAAA", "cannot be read");
        Refused("no signature", Copy(p => File.Delete(Path.Combine(p, SignedManifest.SignatureName))), _key, "find");
        Refused("a signature with one bit changed", Copy(p => Flip(Path.Combine(p, SignedManifest.SignatureName), 20)), _key, "not signed");
        Refused("a manifest with one letter changed", Copy(p => Flip(Path.Combine(p, PackManifest.FileName), 40)), _key, "not signed");
        Refused("a right manifest signed by somebody else", Copy(p => PackWriter.Sign(p, File.ReadAllBytes(Path.Combine(p, PackManifest.FileName)), other)), _key, "not signed");
        var root = Fresh("signed");
        Reserve(root).Make("a", []);
        var kept = Path.Combine(root, PackReserve.OwnFolder, "manifest.signed");
        Flip(kept, 200);
        Throws("away from the packs, the manifest kept here was changed", () => new PackReserve(root, new Gone(), 90 * MB, ["home"], _key), "not signed");
    }

    private static void Refused(string what, string packs, string key, string why)
    {
        var root = Fresh("refused");
        Throws(what, () => new PackReserve(root, new PackFolder(packs), 90 * MB, [], key).Make("a", []), why);
        Check($"  and nothing was laid out: {what}", !Directory.Exists(Path.Combine(root, "a")));
    }

    // ---- what it says: signed as it should be, and still not taken

    private static void Manifests()
    {
        var text = File.ReadAllText(Path.Combine(_packs, PackManifest.FileName));
        var good = PackManifest.Read(Encoding.UTF8.GetBytes(text));
        Text("another version", text.Replace("\"version\": 1", "\"version\": 2"), "version 2");
        Text("another format", text.Replace("\"asset-packs\"", "\"zip\""), "format zip");
        Text("a field nobody knows", text.Replace("\"version\": 1", "\"version\": 1, \"run\": \"x\""), "cannot be read");
        Text("the same field twice", text.Replace("\"version\": 1", "\"version\": 1, \"version\": 1"), "cannot be read");
        Text("a missing field", text.Replace("\"release\": \"first\",", ""), "cannot be read");
        Text("cut in the middle", text[..(text.Length / 2)], "cannot be read");
        Text("a size past what a number holds", text.Replace($"\"bytes\": {good.Contents[0].Bytes}", "\"bytes\": 99999999999999999999"), "cannot be read");
        Text("too long to be read at all", text + new string(' ', PackManifest.MostManifestBytes), "too long");
        foreach (var path in new[] { "../out", "x/../../out", "/etc/x", "C:/x", "C:x", "x\\y", "a//b", "", ".", "x/.", ".hidden", "CON", "nul.txt", "x/COM1.json", "x.", "x ", "x/ y", "a:b", "é", "x\0y", new string('n', 101), "1/2/3/4/5/6/7" })
        {
            Changed($"a file called \"{(path.Length > 20 ? "nnn..." : path.Replace("\0", "\\0"))}\"", good with { Groups = [good.Groups[0] with { Files = [new(path, 0)] }] }, "path");
        }

        foreach (var name in new[] { "..", ".packs", "a/b", "CON", "" }) Changed($"a group called \"{name}\"", good with { Groups = [good.Groups[0] with { Name = name }] }, "name no folder");
        Changed("a pack called \"../x\"", good with { Packs = [.. good.Packs.Select(p => p with { File = "../x" })] }, "pack is not well");
        Changed("two files one path but for the letters' size", good with { Groups = [good.Groups[0] with { Files = [new("x/Y", 0), new("X/y", 0)] }] }, "one path");
        Changed("a path that is a file and a folder", good with { Groups = [good.Groups[0] with { Files = [new("x", 0), new("x/y", 0)] }] }, "both");
        Changed("two groups of one name", good with { Groups = [good.Groups[0], good.Groups[0]] }, "one name");
        Changed("a file without content", good with { Groups = [good.Groups[0] with { Files = [new("x", 9999)] }] }, "no content");
        One("a content of 2 GB", c => c with { Bytes = 1L << 31 }, "content is not");
        One("a content of less than nothing", c => c with { Bytes = -1 }, "content is not");
        One("a content in no pack", c => c with { Pack = 77 }, "no pack");
        One("a content past the end of its pack", c => c with { At = 1L << 40 }, "past the end");
        One("a content so far on that the sum turns over", c => c with { At = long.MaxValue }, "out of bounds");
        One("one block too few", c => c with { Blocks = c.Blocks[1..] }, "number of blocks");
        One("a stride of 3", c => c with { Blocks = [c.Blocks[0] with { Stride = 3 }, .. c.Blocks[1..]] }, "block is not");
        One("a block that says it takes 1 GB packed", c => c with { Blocks = [c.Blocks[0] with { Packed = 1 << 30 }, .. c.Blocks[1..]] }, "block is not");
        One("a fingerprint that is none", c => c with { Blocks = [c.Blocks[0] with { Sha256 = "zz" }, .. c.Blocks[1..]] }, "block is not");
        Changed("two contents over the same bytes", good with { Contents = [.. good.Contents.Select(c => c.Pack == good.Contents[^1].Pack ? c with { At = 0 } : c), good.Contents[^1] with { At = 1 }] }, "share bytes");

        void One(string what, Func<Content, Content> change, string why)
        {
            var at = Array.FindIndex(good.Contents, c => c.Blocks.Length > 1);
            Changed(what, good with { Contents = [.. good.Contents.Select((c, i) => i == at ? change(c) : c)] }, why);
        }

        void Changed(string what, PackManifest manifest, string why) => Text(what, Encoding.UTF8.GetString(manifest.Write()), why);

        void Text(string what, string changed, string why)
        {
            var (packs, before) = (Copy(p => PackWriter.Sign(p, Encoding.UTF8.GetBytes(changed), _signer)), GC.GetTotalAllocatedBytes(true));
            var root = Fresh("manifest");
            Throws($"manifest: {what}", () => new PackReserve(root, new PackFolder(packs), 90 * MB, [], _key), why);
            if (GC.GetTotalAllocatedBytes(true) - before > 20 * MB) Check($"  {what}: no memory was set aside on its word", false);
        }
    }

    // ---- what the packs hold

    private static void DamagedPacks()
    {
        Damage("one bit changed in the middle", p => Flip(p, new FileInfo(p).Length / 2), "a packed block");
        Damage("its last byte missing", p => Shorten(p, new FileInfo(p).Length - 1), "bytes instead of");
        Damage("half of it missing", p => Shorten(p, new FileInfo(p).Length / 2), "bytes instead of");
        Damage("empty", p => Shorten(p, 0), "bytes instead of");
        Damage("the right length, all zeros", p => File.WriteAllBytes(p, new byte[new FileInfo(p).Length]), "damaged");
        Damage("one byte too many", p => File.AppendAllText(p, "x"), "bytes instead of");
        Damage("not there", File.Delete, "find");

        // A frame that opens to far more than it says: the room is what the manifest gave, and it stops there.
        var good = new PackFolder(_packs).Manifest().Open(_key);
        using var encoder = new ZstandardEncoder(3);
        var bomb = new byte[64 * 1024];
        encoder.Compress(new byte[256 * MB], bomb, out _, out var size, isFinalBlock: true);
        var packs = Copy(p =>
        {
            File.WriteAllBytes(Path.Combine(p, "bomb.pack"), bomb[..size]);
            var sum = Convert.ToHexStringLower(SHA256.HashData(new byte[100]));
            PackWriter.Sign(p, new PackManifest(good.Format, good.Version, "bomb", [new("bomb.pack", size, sum)], [new(sum, 100, 0, 0, [new(size, 1, sum)])], [new("a", [new("x", 0)])]).Write(), _signer);
        });
        if (size > PackBlock.MostPacked(100)) Throws($"a frame of {size} bytes that opens to 256 MB where 100 bytes were said", () => new PackReserve(Fresh("bomb"), new PackFolder(packs), 90 * MB, [], _key), "block is not");
        else Throws("a frame that opens to 256 MB where 100 bytes were said", () => new PackReserve(Fresh("bomb"), new PackFolder(packs), 90 * MB, [], _key).Make("a", []), "damaged");
        Throws("the opener itself, given that frame and room for 100 bytes", () => PackBlock.Open(bomb.AsSpan(0, size), new byte[100], 1, "", []), "damaged");

        var other = Copy(p => PackWriter.Sign(p, (good with { Contents = [.. good.Contents.Select(c => c.Blocks.Length > 1 ? c with { Sha256 = new string('0', 64) } : c)] }).Write(), _signer));
        var made = Fresh("other");
        Throws("every block right, and the whole file not the one named", () => new PackReserve(made, new PackFolder(other), 90 * MB, [], _key).Make("b", []), "not the file described");
        Check("  and b is not seen", !Directory.Exists(Path.Combine(made, "b")));

        void Damage(string what, Action<string> how, params string[] why)
        {
            var root = Fresh("damage");
            Reserve(root).Make("home", []);
            var packs = Copy(p => how(Directory.GetFiles(p, "b-*.pack").Single()));
            Throws($"a pack: {what}", () => new PackReserve(root, new PackFolder(packs), 90 * MB, ["home"], _key).Make("b", []), why);
            Check($"  b is not seen, home is untouched, and with a good pack b is made: {what}", !Directory.Exists(Path.Combine(root, "b")) && Right(root, "home") && Make(Reserve(root), "b") && Right(root, "b"));
        }
    }

    // ---- cut

    private static void Cuts()
    {
        // First count the steps of a whole change that also gives something back, then stop at each one of them.
        var steps = new List<string>();
        var counted = Begin(out var first);
        first.Step = s => { lock (steps) steps.Add(s); };
        first.Make("b", ["home"]);
        Check($"a change has {steps.Count} steps: {string.Join(", ", steps.Distinct())}", steps.Distinct().Count() >= 6 && !Directory.Exists(Path.Combine(counted, "a")));
        var halves = 0;
        for (var cut = 0; cut < steps.Count; cut++)
        {
            var root = Begin(out var reserve);
            var left = cut;
            reserve.Step = _ => { if (Interlocked.Decrement(ref left) < 0) throw new IOException("cut for the check"); };
            try { reserve.Make("b", ["home"]); halves++; }
            catch (IOException e) when (e.Message == "cut for the check") { }
            if (!Whole(root, "b") || !Right(root, "home")) halves++;
            var next = Reserve(root);
            next.Make("b", ["home"]);
            if (!Right(root, "b") || !Right(root, "home") || next.Used() > 60 * MB || next.Used() < 45 * MB || Left(root)) halves++; // home and b, both known as made here
        }

        Check($"cut at each of the {steps.Count} steps: b absent or whole, home untouched, and the next try ends right, within its limit, with nothing left over", halves == 0);

        // A repair in place, cut between two files.
        steps.Clear();
        var broken = 0;
        for (var cut = 0; cut < 12; cut++)
        {
            var root = Fresh("repair");
            var reserve = Reserve(root);
            reserve.Make("b", []);
            Flip(Path.Combine(root, "b/shared.f32"), 5);
            Flip(Path.Combine(root, "b/deep/er/near.half"), 5);
            var left = cut;
            reserve.Step = _ => { if (Interlocked.Decrement(ref left) < 0) throw new IOException("cut for the check"); };
            try { reserve.Make("b", [], everyByte: true); }
            catch (IOException) { }
            Reserve(root).Make("b", [], everyByte: true);
            if (!Right(root, "b")) broken++;
        }

        Check("a repair cut at any step ends right the next time", broken == 0);

        // The line goes dead in the middle of a file: what came before it is not asked for again.
        var cutRoot = Fresh("line");
        var line = new Line(new PackFolder(_packs)) { Most = 3 };
        Throws("the line goes dead after three blocks", () => new PackReserve(cutRoot, line, 90 * MB, [], _key).Make("b", []), "line went dead");
        var whole = Reserve(Fresh("whole")).Make("b", []).BytesRead;
        var rest = Reserve(cutRoot).Make("b", []).BytesRead;
        Check($"  then only the rest is read: {rest / 1e6:F1} of {whole / 1e6:F1} MB", rest < whole && Right(cutRoot, "b"));

        using var stop = new CancellationTokenSource();
        var given = Fresh("given-up");
        var slow = new Line(new PackFolder(_packs)) { Wait = 200 };
        stop.CancelAfter(100);
        var clock = Stopwatch.StartNew();
        try { new PackReserve(given, slow, 90 * MB, [], _key).Make("b", [], stop: stop.Token); Check("given up on the way", false); }
        catch (OperationCanceledException) { Check($"given up on the way: over after {clock.ElapsedMilliseconds} ms, b is not seen", !Directory.Exists(Path.Combine(given, "b"))); }

        static string Begin(out PackReserve reserve)
        {
            var root = Fresh("cut");
            reserve = Reserve(root, 60);
            reserve.Make("home", []);
            reserve.Make("a", []);
            return root;
        }
    }

    // The same with a process that is killed: no last word, no cleaning up.
    private static void Kills()
    {
        var (root, random, wrong, midway) = (Fresh("kill"), new Random(11), 0, 0);
        for (var i = 0; i < 24; i++)
        {
            string[] self = Path.GetFileNameWithoutExtension(Environment.ProcessPath) == "dotnet" ? ["exec", typeof(Faults).Assembly.Location] : [];
            using var child = Process.Start(new ProcessStartInfo(Environment.ProcessPath!, [.. self, "faults-child", _packs, root, _key]) { RedirectStandardOutput = true })!;
            child.StandardOutput.ReadLine();
            Thread.Sleep(random.Next(0, 160));
            child.Kill(entireProcessTree: true);
            child.WaitForExit();
            if (Directory.EnumerateFiles(Path.Combine(root, PackReserve.OwnFolder, "work"), "*", SearchOption.AllDirectories).Any()) midway++;
            if (new[] { "home", "a", "b", "c" }.Any(g => !Whole(root, g))) wrong++;
        }

        var last = Reserve(root, 60);
        foreach (var group in new[] { "home", "a", "b" }) last.Make(group, [], everyByte: true);
        Check($"killed 24 times, {midway} of them with work in hand: every group absent or whole each time, and right in the end", wrong == 0 && midway > 0 && Right(root, "home") && Right(root, "b"));
    }

    /// <summary>Goes round between the groups until it is killed.</summary>
    public static int Child(string packs, string root, string key)
    {
        var reserve = new PackReserve(root, new PackFolder(packs), 60 * MB, ["home"], key);
        Console.WriteLine("begun");
        while (true) foreach (var group in new[] { "home", "a", "b", "c" }) reserve.Make(group, []);
    }

    // ---- no network

    private static void Away()
    {
        Throws("no network the very first time", () => new PackReserve(Fresh("never"), new Gone(), 90 * MB, ["home"], _key), "no network");
        var root = Fresh("away");
        var before = Reserve(root, 60);
        before.Make("home", []);
        before.Make("a", []);
        var away = new PackReserve(root, new Gone(), 60 * MB, ["home"], _key);
        Check("no network later: it says so, home and a open, every byte compared", away.Offline is not null && Make(away, "home", true) && Make(away, "a", true));
        Throws("  b is refused", () => away.Make("b", ["home"]), "no network");
        Check("  and a was not given back for it", Right(root, "a") && Right(root, "home"));
    }

    // ---- no room

    private static void FullDisk(string? full)
    {
        var root = Fresh("little");
        Reserve(root).Make("home", []);
        var little = new PackReserve(root, new PackFolder(_packs), 90 * MB, ["home"], _key, _ => 70 * MB);
        Throws("a disk with too little room, seen before the work", () => little.Make("b", []), "nothing was changed");
        Check("  and nothing was written", !Left(root) && Right(root, "home"));
        if (full is null)
        {
            Console.WriteLine("----  a disk that is really full: NOT RUN, no small disk was named");
            return;
        }

        // A real small disk, and a reserve that is told it is large.
        var on = Path.Combine(full, "reserve");
        var told = new PackReserve(on, new PackFolder(_packs), 900 * MB, ["home"], _key, _ => told_free);
        told.Make("home", []);
        told.Make("a", []);
        told_free = 0;
        var stuffing = Path.Combine(full, "stuffing");
        using (var stuff = File.Create(stuffing)) stuff.Write(new byte[(int)Math.Max(0, new DriveInfo(full).AvailableFreeSpace - (10 * MB))]);
        told_free = long.MaxValue / 4;
        var other = new PackReserve(on, new PackFolder(_packs), 900 * MB, ["home"], _key, _ => told_free);
        other.Step = _ => told_free = 0; // from then on it is seen for what it is
        try { told_free = long.MaxValue / 4; other.Make("b", []); Check("a disk that is really full", false); }
        catch (IOException e) { Check($"a disk that is really full: {e.Message}", !Directory.Exists(Path.Combine(on, "b")) && Right(on, "home") && Right(on, "a")); }
        File.Delete(stuffing);
        told_free = long.MaxValue / 4;
        Check("  and once there is room again it goes on", Make(new PackReserve(on, new PackFolder(_packs), 900 * MB, ["home"], _key, _ => told_free), "b") && Right(on, "b"));
    }

    private static long told_free = long.MaxValue / 4;

    private static void Limits()
    {
        var root = Fresh("limit");
        var reserve = Reserve(root, 60);
        Check($"the worst change is known beforehand: {reserve.WorstChange / MB} MB, more than 60", !reserve.Enough && Reserve(Fresh("limit"), 90).Enough);
        reserve.Make("home", []);
        reserve.Make("c", []);
        Thread.Sleep(20);
        reserve.Make("a", []);
        Thread.Sleep(20);
        reserve.Make("c", []); // asked for again: a is now the one longest unused
        Throws("no room without what is in use", () => reserve.Make("b", ["a", "c"]), "nothing was changed");
        Check("  and all three are still there", Right(root, "home") && Right(root, "a") && Right(root, "c"));
        var peak = 0L;
        reserve.Step = _ => { var now = OnDisk(root); lock (reserve) peak = Math.Max(peak, now); };
        var gone = reserve.Make("b", []).GivenBack;
        Check($"the one longest unused is given back first, and only it: {string.Join(", ", gone)}", gone is ["a"] && Right(root, "c") && Right(root, "home"));
        Check($"at its highest the folder takes {peak / 1e6:F1} MB on the disk, limit {60 * MB / 1e6:F1}, own files included", peak <= 60 * MB);
        Throws("a limit under one group", () => Reserve(Fresh("limit"), 30).Make("b", []), "nothing was changed");
        Throws("a group nobody packed", () => reserve.Make("z", []), "no pack holds");
    }

    // ---- what is not ours

    private static void OthersFiles()
    {
        var root = Fresh("others");
        CopyFolder(Path.Combine(_made, "a"), Path.Combine(root, "a"));
        CopyFolder(Path.Combine(_made, "c"), Path.Combine(root, "c"));
        Directory.CreateDirectory(Path.Combine(root, "proofs"));
        File.WriteAllText(Path.Combine(root, "proofs/receipt.txt"), "kept");
        Flip(Path.Combine(root, "c/noise.bin"), 9);
        var wrong = Bytes(root, "c/noise.bin");
        var packs = Directory.GetFiles(_packs).ToDictionary(f => f, f => Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(f))));
        var reserve = Reserve(root, 60);
        Check("a group somebody put there is used as it is", reserve.Make("a", []).FilesWritten == 0);
        Throws("a wrong one is refused, not mended", () => reserve.Make("c", []), "left alone");
        reserve.Make("home", []);
        reserve.Make("b", []);
        Check("  neither is ever given back, nor is a folder of proofs, nor a pack", Right(root, "a") && Bytes(root, "c/noise.bin").SequenceEqual(wrong) && File.ReadAllText(Path.Combine(root, "proofs/receipt.txt")) == "kept" && packs.All(p => Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(p.Key))) == p.Value));

        try { Links(); }
        catch (Exception e) when (e is UnauthorizedAccessException or IOException && OperatingSystem.IsWindows()) { Console.WriteLine($"----  links: NOT RUN, {e.Message}"); }
    }

    private static void Links()
    {
        var outside = Fresh("outside");
        Directory.CreateDirectory(outside);
        var root = Fresh("links");
        Directory.CreateDirectory(root);
        Directory.CreateSymbolicLink(Path.Combine(root, "a"), outside);
        Throws("a group's folder is a link", () => Reserve(root).Make("a", []), "link", "left alone");
        Directory.CreateDirectory(Path.Combine(root, PackReserve.OwnFolder, "work", "b"));
        Directory.CreateSymbolicLink(Path.Combine(root, PackReserve.OwnFolder, "work", "b", "deep"), outside);
        Throws("a link waits where work is done", () => Reserve(root).Make("b", []), "link");
        var linked = Fresh("linked");
        Directory.CreateSymbolicLink(linked, outside);
        Throws("the whole reserve is a link", () => Reserve(linked), "link");
        Check("  and nothing was written through any of them", !Directory.EnumerateFileSystemEntries(outside).Any());
    }

    // ---- mending, and a new release

    private static void Repairs()
    {
        var root = Fresh("mend");
        var reserve = Reserve(root);
        reserve.Make("b", []);
        Check("asked for again: nothing is read or written", reserve.Make("b", []) is { FilesWritten: 0, BytesRead: 0 });
        Flip(Path.Combine(root, "b/shared.f32"), 1000);
        Check("one byte wrong at the same length: only that file is made again", reserve.Make("b", [], everyByte: true) is { FilesWritten: 1 } && Right(root, "b"));
        File.Delete(Path.Combine(root, "b/empty.txt"));
        Shorten(Path.Combine(root, "b/shared.f32"), 10);
        Check("a file gone and one cut short: seen at once, only those are made again", reserve.Make("b", []) is { FilesWritten: 2 } && Right(root, "b"));
    }

    private static void NewRelease()
    {
        var (made, packs, root) = (Fresh("raw2"), Fresh("packs2"), Fresh("release"));
        MakeUp(made, 1);
        PackWriter.Write(made, packs, "second", 3, _signer, []);
        var old = Reserve(root);
        old.Make("a", []);
        var whole = old.Make("b", []).BytesRead;
        var next = new PackReserve(root, new PackFolder(packs), 200 * MB, ["home"], _key);
        Check("a new release: what did not change is not read again", next.Make("a", []).BytesRead == 0);
        var work = next.Make("b", []);
        Check($"  of b only the two files that did: {work.FilesWritten} files, {work.BytesRead / 1e6:F1} of {whole / 1e6:F1} MB; a folder it no longer has is gone", work.FilesWritten == 2 && Right(root, "b", made) && !Directory.Exists(Path.Combine(root, "b/old")));
        Reserve(root).Make("b", []);
        Check("  and back to the first release", Right(root, "b"));
    }

    // ---- several at once

    private static void ManyAtOnce()
    {
        var (root, failures, over) = (Fresh("many"), 0, 0);
        Reserve(root, 60).Make("home", []);
        Parallel.For(0, 24, new ParallelOptions { MaxDegreeOfParallelism = 8 }, i =>
        {
            try
            {
                var mine = Reserve(root, 60);
                var group = new[] { "a", "b", "c", "home" }[i % 4];
                mine.Make(group, []);
                if (OnDisk(root) > 60 * MB) Interlocked.Increment(ref over);
                if (!Right(root, "home")) Interlocked.Increment(ref failures);
            }
            catch (IOException) { Interlocked.Increment(ref failures); }
        });
        Check("24 askers, eight at a time, for four groups: one after the other, all served, never over the limit, home always whole", failures == 0 && over == 0 && new[] { "a", "b", "c" }.All(g => Whole(root, g)) && !Left(root));
    }

    // ---- tools

    private static PackReserve Reserve(string root, int megabytes = 90) => new(root, new PackFolder(_packs), (long)megabytes * MB, ["home"], _key);

    private static bool Make(PackReserve reserve, string group, bool everyByte = false)
    {
        reserve.Make(group, [], everyByte);
        return true;
    }

    /// <summary>Exactly the files that were packed, byte for byte, and no other.</summary>
    private static bool Right(string root, string group, string? made = null)
    {
        var from = Path.Combine(made ?? _made, group);
        var to = Path.Combine(root, group);
        var files = Directory.GetFiles(from, "*", SearchOption.AllDirectories).Select(f => Path.GetRelativePath(from, f)).ToHashSet();
        return Directory.Exists(to) && files.SetEquals(Directory.GetFiles(to, "*", SearchOption.AllDirectories).Select(f => Path.GetRelativePath(to, f))) && files.All(f => Bytes(from, f).SequenceEqual(Bytes(to, f)));
    }

    private static bool Whole(string root, string group) => !Directory.Exists(Path.Combine(root, group)) || Right(root, group);

    private static bool Left(string root) => new[] { "work", "old" }.Any(f => Directory.EnumerateFileSystemEntries(Path.Combine(root, PackReserve.OwnFolder, f)).Any());

    private static long OnDisk(string root)
    {
        while (true)
        {
            try { return new DirectoryInfo(root).EnumerateFiles("*", SearchOption.AllDirectories).Sum(f => f.Length); }
            catch (IOException) { } // a file moved while it was being counted
        }
    }

    private static byte[] Bytes(string folder, string path) => File.ReadAllBytes(Path.Combine(folder, path));

    private static string Fresh(string name) => Path.Combine(_root, $"{name}-{Guid.NewGuid():N}");

    private static string Copy(Action<string> change)
    {
        var to = Fresh("copy");
        CopyFolder(_packs, to);
        change(to);
        return to;
    }

    private static void CopyFolder(string from, string to)
    {
        foreach (var file in Directory.GetFiles(from, "*", SearchOption.AllDirectories))
        {
            var path = Path.Combine(to, Path.GetRelativePath(from, file));
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.Copy(file, path);
        }
    }

    private static void Flip(string path, long at)
    {
        using var file = File.Open(path, FileMode.Open);
        file.Position = at;
        var value = file.ReadByte();
        file.Position = at;
        file.WriteByte((byte)(value ^ 1));
    }

    private static void Shorten(string path, long to)
    {
        using var file = File.OpenWrite(path);
        file.SetLength(to);
    }

    private static string Public(ECDsa key) => Convert.ToBase64String(key.ExportSubjectPublicKeyInfo());

    private static void Throws(string what, Action act, params string[] why)
    {
        try { act(); }
        catch (Exception e) when (e is IOException or InvalidDataException)
        {
            Check($"{what}: {e.Message.ReplaceLineEndings(" ")}", why.Any(w => e.Message.Contains(w, StringComparison.Ordinal)));
            return;
        }

        Check($"{what}: was taken", false);
    }

    private static void Check(string what, bool good)
    {
        Console.WriteLine($"{(good ? "pass" : "FAIL")}  {what}");
        if (good) _good++; else _bad++;
    }

    private sealed class Gone : IPackSource
    {
        public SignedManifest Manifest() => throw new IOException("no network");
        public void Read(Pack pack, long at, Memory<byte> into, CancellationToken stop) => throw new IOException("no network");
    }

    /// <summary>A line that goes dead after some blocks, or is slow.</summary>
    private sealed class Line(IPackSource behind) : IPackSource
    {
        private int _blocks;
        public int Most { get; init; } = int.MaxValue;
        public int Wait { get; init; }

        public SignedManifest Manifest() => behind.Manifest();

        public void Read(Pack pack, long at, Memory<byte> into, CancellationToken stop)
        {
            if (stop.WaitHandle.WaitOne(Wait)) stop.ThrowIfCancellationRequested();
            if (Interlocked.Increment(ref _blocks) > Most) throw new IOException("the line went dead");
            behind.Read(pack, at, into, stop);
        }
    }
}
