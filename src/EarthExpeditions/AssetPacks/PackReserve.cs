using System.Diagnostics;
using System.Security.Cryptography;
using Microsoft.Win32.SafeHandles;

namespace AssetPacks;

/// <summary>What one call did. Times in milliseconds: getting and opening blocks are added up over all threads, the rest is by the clock.</summary>
internal sealed record PackWork(int FilesWritten, long BytesWritten, long BytesRead, double ReadMs, double OpenMs, double CheckMs, double TotalMs, string[] GivenBack);

/// <summary>
/// Groups of files laid out in one folder as if they had never been packed, within a limit of bytes on disk. A group appears whole or not
/// at all, and only with the bytes its manifest names. Cut at any moment, the next call goes on from what was already right.
/// Only folders this reserve made are ever changed or given back: files somebody else put there are used if they are right, else refused.
/// </summary>
/// <remarks>Everything of its own is under ".packs". One call at a time, also between processes.</remarks>
internal sealed class PackReserve
{
    public const string OwnFolder = ".packs";
    public const long SpareDisk = 64 << 20; // left free for everybody else
    private const string Making = "making";
    private static readonly TimeSpan MostWait = TimeSpan.FromSeconds(60);

    private readonly string _root, _own;
    private readonly IPackSource _source;
    private readonly long _limit;
    private readonly string[] _pinned;
    private readonly Func<string, long> _free;

    /// <param name="root">Where the groups appear, each in the folder of its name.</param>
    /// <param name="limit">Bytes on disk for all groups made here and for the work in hand.</param>
    /// <param name="pinned">Groups never given back.</param>
    /// <param name="key">The one public key whose signature is believed, whether the manifest comes from the source or was kept here.</param>
    /// <param name="free">For the checks: the free bytes of the disk a folder is on.</param>
    public PackReserve(string root, IPackSource source, long limit, IEnumerable<string> pinned, string key, Func<string, long>? free = null)
    {
        (_root, _source, _limit, _pinned, _free) = (Path.GetFullPath(root), source, limit, [.. pinned], free ?? (folder => new DriveInfo(folder).AvailableFreeSpace));
        _own = Path.Combine(_root, OwnFolder);
        foreach (var folder in new[] { _root, _own, Path.Combine(_own, "work"), Path.Combine(_own, "made"), Path.Combine(_own, "old") }) MakeFolder(folder);
        using (Lock(default)) Manifest = TakeManifest(key);
        if (_pinned.FirstOrDefault(p => Manifest.Find(p) is null) is { } unknown) throw new InvalidDataException($"no pack holds {unknown}");
    }

    public PackManifest Manifest { get; }

    /// <summary>Why the manifest kept from an earlier time is used, or null when the source gave it.</summary>
    public string? Offline { get; private set; }

    /// <summary>For the checks: called with the name of each step that a cut could follow.</summary>
    internal Action<string>? Step { get; set; }

    /// <summary>What the disk must hold when one goes from the largest group to the next largest, the pinned ones always there.</summary>
    public long WorstChange => _pinned.Sum(p => Manifest.BytesOf(Manifest.Find(p)!)) + Manifest.Groups.Where(g => !_pinned.Contains(g.Name)).Select(Manifest.BytesOf).OrderDescending().Take(2).Sum();

    /// <summary>Asked before one sets out at all, so that no change between two groups is refused halfway for want of room.</summary>
    public bool Enough => _limit >= WorstChange;

    /// <summary>
    /// Sees to it that a group is there. Ordinarily a group made earlier is taken at its lengths, since whoever reads it compares the bytes;
    /// with <paramref name="everyByte"/> its fingerprints are compared here and what is wrong is made again.
    /// </summary>
    /// <param name="inUse">Groups that must stay, besides the pinned ones.</param>
    /// <exception cref="IOException">The source or the disk fails, or there is no room. What was there before still is.</exception>
    /// <exception cref="InvalidDataException">The packs do not hold what the manifest says, or somebody else's files are wrong.</exception>
    public PackWork Make(string name, IReadOnlyCollection<string> inUse, bool everyByte = false, CancellationToken stop = default)
    {
        var clock = Stopwatch.StartNew();
        var group = Manifest.Find(name) ?? throw new InvalidDataException($"no pack holds {name}");
        using var held = Lock(stop);
        Straight(_root);
        Tidy(group.Name);
        var (folder, mark) = (Path.Combine(_root, name), Marked(name));
        var known = Manifest.SumOf(group);
        var meter = new Meter();
        if (mark == known && !everyByte && group.Files.All(f => Length(folder, f.Path) == Manifest.Contents[f.Content].Bytes))
        {
            File.SetLastWriteTimeUtc(MarkOf(name), DateTime.UtcNow);
            return meter.Done(clock, []);
        }

        var wrong = meter.Checking(() => Wrong(folder, group.Files, stop));
        if (mark is null && Directory.Exists(folder))
        {
            return wrong.Count == 0 ? meter.Done(clock, []) : throw new InvalidDataException($"{name} holds files that did not come from a pack and are not right ({wrong[0].Path}); they are left alone");
        }

        var work = Path.Combine(_own, "work", name);
        var todo = meter.Checking(() => Wrong(work, wrong, stop));
        var given = Room(group, [.. inUse, .. _pinned], Remaining(work, todo), todo, stop);
        try { foreach (var file in todo) Fetch(work, file, meter, stop); }
        catch (IOException) when (_free(_root) < SpareDisk)
        {
            Directory.Delete(work, recursive: true); // a full disk is not the place to keep half a group for later
            throw;
        }

        Commit(group, folder, work, wrong, known);
        return meter.Done(clock, given);
    }

    /// <summary>Bytes on disk of all that was made here, work in hand included.</summary>
    public long Used() => Made().Sum(n => SizeOf(Path.Combine(_root, n))) + SizeOf(Path.Combine(_own, "work")) + SizeOf(Path.Combine(_own, "old"));

    // ---- one file

    // Blocks go straight to their place in a ".part" that has its full length from the start, so that a full disk says so before the work.
    private void Fetch(string work, PackedFile file, Meter meter, CancellationToken stop)
    {
        var content = Manifest.Contents[file.Content];
        var pack = Manifest.Packs[content.Pack];
        var path = Inside(work, file.Path);
        MakeFolder(Path.GetDirectoryName(path)!);
        var part = path + ".part";
        NoLink(part);
        var resumed = File.Exists(part) && new FileInfo(part).Length == content.Bytes;
        using (var handle = File.OpenHandle(part, resumed ? FileMode.Open : FileMode.Create, FileAccess.ReadWrite, FileShare.None, FileOptions.None, resumed ? 0 : content.Bytes))
        {
            if (!resumed) RandomAccess.SetLength(handle, content.Bytes);
            var starts = new long[content.Blocks.Length];
            for (var i = 1; i < starts.Length; i++) starts[i] = starts[i - 1] + content.Blocks[i - 1].Packed;
            Each(content.Blocks.Length, stop, i => FetchBlock(handle, content, i, pack, content.At + starts[i], resumed, meter, stop));
            RandomAccess.FlushToDisk(handle);
        }

        // Read again from the disk: what counts is what lies there.
        meter.Checking(() => Same(part, content, stop) ? true : throw new InvalidDataException($"{file.Path} is not the file described"));
        Step?.Invoke("file checked");
        Moving(() => File.Move(part, path, overwrite: true));
        meter.Wrote(content.Bytes);
        Step?.Invoke("file ready");
    }

    private void FetchBlock(SafeFileHandle handle, Content content, int index, Pack pack, long at, bool resumed, Meter meter, CancellationToken stop)
    {
        var (block, length, offset) = (content.Blocks[index], PackManifest.BlockBytes(content, index), (long)index * PackBlock.Most);
        var open = Buffers.Rent(length);
        var spare = Buffers.Rent(length);
        var packed = Buffers.Rent(block.Packed);
        try
        {
            var bytes = open.AsMemory(0, length);
            if (resumed && RandomAccess.Read(handle, bytes.Span, offset) == length && PackBlock.Is(bytes.Span, block.Sha256)) return;
            var from = Stopwatch.GetTimestamp();
            _source.Read(pack, at, packed.AsMemory(0, block.Packed), stop);
            var got = Stopwatch.GetTimestamp();
            PackBlock.Open(packed.AsSpan(0, block.Packed), bytes.Span, block.Stride, block.Sha256, spare);
            meter.Block(block.Packed, got - from, Stopwatch.GetTimestamp() - got);
            RandomAccess.Write(handle, bytes.Span, offset);
            Step?.Invoke("block written");
        }
        finally
        {
            Buffers.Return(open);
            Buffers.Return(spare);
            Buffers.Return(packed);
        }
    }

    // ---- a whole group

    // The mark says "making" first: whatever is cut after it is known to be ours, and is compared byte by byte the next time.
    private void Commit(Group group, string folder, string work, List<PackedFile> made, string known)
    {
        Mark(group.Name, Making);
        Step?.Invoke("marked");
        if (!Directory.Exists(folder))
        {
            RemoveOthers(group, work);
            Moving(() => Directory.Move(work, folder));
        }
        else
        {
            foreach (var file in made)
            {
                var to = Inside(folder, file.Path);
                MakeFolder(Path.GetDirectoryName(to)!);
                Moving(() => File.Move(Inside(work, file.Path), to, overwrite: true));
                Step?.Invoke("file replaced");
            }

            RemoveOthers(group, folder);
        }

        Step?.Invoke("moved");
        Mark(group.Name, known);
        if (Directory.Exists(work)) Directory.Delete(work, recursive: true);
    }

    // An older release may have had files this one has not. A folder left behind can mean something to who reads it, so it goes too.
    private static void RemoveOthers(Group group, string folder)
    {
        var known = group.Files.Select(f => Path.GetFullPath(Path.Combine(folder, f.Path))).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var file in Directory.GetFiles(folder, "*", SearchOption.AllDirectories)) if (!known.Contains(file)) File.Delete(file);
        foreach (var under in Directory.GetDirectories(folder, "*", SearchOption.AllDirectories).OrderByDescending(d => d.Length)) if (!Directory.EnumerateFileSystemEntries(under).Any()) Directory.Delete(under);
    }

    // ---- room

    private string[] Room(Group group, IReadOnlyCollection<string> keep, long need, List<PackedFile> todo, CancellationToken stop)
    {
        if (need == 0) return [];
        var free = Made().Where(n => n != group.Name && !keep.Contains(n)).OrderBy(n => File.GetLastWriteTimeUtc(MarkOf(n))).ToList();
        var sizes = free.ToDictionary(n => n, n => SizeOf(Path.Combine(_root, n)));
        var over = Math.Max(Used() + need - _limit, need + SpareDisk - _free(_root));
        var give = new List<string>();
        foreach (var name in free)
        {
            if (over <= 0) break;
            give.Add(name);
            over -= sizes[name];
        }

        if (over > 0) throw new IOException($"{group.Name} needs {need / 1e6:F0} MB more, and {over / 1e6:F0} MB are missing on the disk or in the reserve; nothing was changed");
        // Nothing is given back for a source that is not there.
        var first = Manifest.Contents[todo[0].Content];
        if (give.Count > 0 && first.Blocks.Length > 0) _source.Read(Manifest.Packs[first.Pack], first.At, new byte[1], stop);
        foreach (var name in give) GiveBack(name);
        return [.. give];
    }

    private void GiveBack(string name)
    {
        var old = Path.Combine(_own, "old", Guid.NewGuid().ToString("N"));
        Moving(() => Directory.Move(Path.Combine(_root, name), old)); // all at once: no half of it is ever seen
        Step?.Invoke("given back");
        File.Delete(MarkOf(name));
        Directory.Delete(old, recursive: true);
    }

    private long Remaining(string work, List<PackedFile> todo) => todo.Sum(f => Math.Max(0, Manifest.Contents[f.Content].Bytes - Math.Max(0, Length(work, f.Path + ".part")) - Math.Max(0, Length(work, f.Path))));

    // Work for another group that was cut is given up, and so is what was being deleted.
    private void Tidy(string name)
    {
        foreach (var old in Directory.GetDirectories(Path.Combine(_own, "old"))) Directory.Delete(old, recursive: true);
        foreach (var work in Directory.GetDirectories(Path.Combine(_own, "work"))) if (Path.GetFileName(work) != name) Directory.Delete(work, recursive: true);
        foreach (var mark in Directory.GetFiles(Path.Combine(_own, "made"))) if (!Directory.Exists(Path.Combine(_root, Path.GetFileName(mark)))) File.Delete(mark);
    }

    // ---- marks: what was made here, whole, and when it was last asked for

    private string MarkOf(string name) => Path.Combine(_own, "made", name);

    private string? Marked(string name) => File.Exists(MarkOf(name)) ? File.ReadAllText(MarkOf(name)) : null;

    private IEnumerable<string> Made() => Directory.GetFiles(Path.Combine(_own, "made")).Select(f => Path.GetFileName(f)!).Where(n => Directory.Exists(Path.Combine(_root, n)));

    private void Mark(string name, string text) => WriteWhole(MarkOf(name), System.Text.Encoding.ASCII.GetBytes(text));

    private void WriteWhole(string path, byte[] bytes)
    {
        var part = Path.Combine(_own, Path.GetFileName(path) + ".part"); // beside "made", so that a half mark is never read as one
        using (var file = new FileStream(part, FileMode.Create, FileAccess.Write, FileShare.None))
        {
            file.Write(bytes);
            file.Flush(flushToDisk: true);
        }

        Moving(() => File.Move(part, path, overwrite: true));
    }

    // ---- the manifest

    // Kept as one file, signature first, so that a cut never leaves one beside the other's.
    private PackManifest TakeManifest(string key)
    {
        var kept = Path.Combine(_own, "manifest.signed");
        try
        {
            var signed = _source.Manifest();
            var manifest = signed.Open(key);
            WriteWhole(kept, signed.Together());
            return manifest;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidDataException && File.Exists(kept))
        {
            Offline = e.Message;
            return SignedManifest.Apart(File.ReadAllBytes(kept)).Open(key);
        }
    }

    // ---- files

    private List<PackedFile> Wrong(string folder, IReadOnlyList<PackedFile> files, CancellationToken stop)
    {
        var right = new bool[files.Count];
        if (Directory.Exists(folder)) Each(files.Count, stop, i => right[i] = Same(Inside(folder, files[i].Path), Manifest.Contents[files[i].Content], stop));
        return [.. files.Where((_, i) => !right[i])];
    }

    private static bool Same(string path, Content content, CancellationToken stop)
    {
        if (!File.Exists(path) || File.GetAttributes(path).HasFlag(FileAttributes.ReparsePoint)) return false;
        using var handle = File.OpenHandle(path, options: FileOptions.SequentialScan);
        if (RandomAccess.GetLength(handle) != content.Bytes) return false;
        using var sum = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        var buffer = Buffers.Rent(1 << 20);
        try
        {
            for (var at = 0L; at < content.Bytes;)
            {
                stop.ThrowIfCancellationRequested();
                var read = RandomAccess.Read(handle, buffer, at);
                if (read == 0) return false;
                sum.AppendData(buffer, 0, read);
                at += read;
            }
        }
        finally { Buffers.Return(buffer); }

        return Convert.ToHexStringLower(sum.GetHashAndReset()) == content.Sha256;
    }

    private static long Length(string folder, string path) => new FileInfo(Path.Combine(folder, path)) is { Exists: true } file && !file.Attributes.HasFlag(FileAttributes.ReparsePoint) ? file.Length : -1;

    private static long SizeOf(string folder) => Directory.Exists(folder) ? new DirectoryInfo(folder).EnumerateFiles("*", SearchOption.AllDirectories).Sum(f => f.Length) : 0;

    // The manifest was checked already; this looks at the disk, and does not take the first check's word for it.
    private static string Inside(string folder, string path)
    {
        var full = Path.GetFullPath(Path.Combine(folder, path));
        if (!full.StartsWith(folder + Path.DirectorySeparatorChar, StringComparison.Ordinal)) throw new InvalidDataException("a path leads out of its folder");
        for (var at = Path.GetDirectoryName(full)!; at.Length >= folder.Length; at = Path.GetDirectoryName(at)!) NoLink(at);
        return full;
    }

    private static void NoLink(string path)
    {
        if (new FileInfo(path) is { LinkTarget: not null } || (Directory.Exists(path) && File.GetAttributes(path).HasFlag(FileAttributes.ReparsePoint))) throw new InvalidDataException($"{Path.GetFileName(path)} is a link or a junction");
    }

    // On Windows a file that was just closed may be held a moment longer by what looks for viruses.
    private static void Moving(Action move)
    {
        for (var left = OperatingSystem.IsWindows() ? 20 : 0; ; left--)
        {
            try
            {
                move();
                return;
            }
            catch (Exception e) when (left > 0 && e is IOException or UnauthorizedAccessException) { Thread.Sleep(50); }
        }
    }

    private static void Straight(string path)
    {
        for (var at = path; at is not null; at = Path.GetDirectoryName(at)) NoLink(at);
    }

    private static void MakeFolder(string path)
    {
        NoLink(path);
        Directory.CreateDirectory(path);
    }

    // The system lets go of it when a process ends, however it ends.
    private FileStream Lock(CancellationToken stop)
    {
        for (var clock = Stopwatch.StartNew(); ;)
        {
            stop.ThrowIfCancellationRequested();
            try { return new FileStream(Path.Combine(_own, "lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None); }
            catch (IOException e) when (clock.Elapsed > MostWait) { throw new IOException("another copy of the app is at work in this reserve", e); }
            catch (IOException) { Thread.Sleep(20); }
        }
    }

    // At most four at once: three buffers of a block each, so 192 MB at the very most.
    private static readonly System.Buffers.ArrayPool<byte> Buffers = System.Buffers.ArrayPool<byte>.Create(PackBlock.Most + (PackBlock.Most / 64), 12);

    private static void Each(int count, CancellationToken stop, Action<int> what)
    {
        try { Parallel.For(0, count, new ParallelOptions { MaxDegreeOfParallelism = Math.Clamp(Environment.ProcessorCount, 1, 4), CancellationToken = stop }, what); }
        catch (AggregateException e) { System.Runtime.ExceptionServices.ExceptionDispatchInfo.Throw(e.InnerExceptions[0]); }
    }

    private sealed class Meter
    {
        private int _files;
        private long _written, _read, _reading, _opening;
        private double _checking;

        public void Block(long bytes, long reading, long opening) => _ = (Interlocked.Add(ref _read, bytes), Interlocked.Add(ref _reading, reading), Interlocked.Add(ref _opening, opening));

        public void Wrote(long bytes) => (_files, _written) = (_files + 1, _written + bytes);

        public T Checking<T>(Func<T> what)
        {
            var clock = Stopwatch.StartNew();
            try { return what(); }
            finally { _checking += clock.Elapsed.TotalMilliseconds; }
        }

        public PackWork Done(Stopwatch clock, string[] given) =>
            new(_files, _written, _read, Stopwatch.GetElapsedTime(0, _reading).TotalMilliseconds, Stopwatch.GetElapsedTime(0, _opening).TotalMilliseconds, _checking, clock.Elapsed.TotalMilliseconds, given);
    }
}
