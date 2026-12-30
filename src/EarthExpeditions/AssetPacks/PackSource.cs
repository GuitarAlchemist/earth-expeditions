namespace AssetPacks;

/// <summary>Where the packs come from. Only two questions, so that a folder, a disc or plain files behind a web address answer them alike.</summary>
internal interface IPackSource
{
    /// <summary>The manifest and its signature, neither believed yet.</summary>
    /// <exception cref="IOException">It cannot be reached.</exception>
    SignedManifest Manifest();

    /// <summary>Fills <paramref name="into"/> with the bytes of a pack from <paramref name="at"/> on.</summary>
    /// <exception cref="IOException">It cannot be reached, or ends too soon.</exception>
    void Read(Pack pack, long at, Memory<byte> into, CancellationToken stop);
}

/// <summary>Packs in a folder of this computer.</summary>
internal sealed class PackFolder(string folder) : IPackSource
{
    public SignedManifest Manifest() => SignedManifest.From(folder);

    public void Read(Pack pack, long at, Memory<byte> into, CancellationToken stop)
    {
        stop.ThrowIfCancellationRequested();
        using var file = Open(pack.File);
        if (file.Length != pack.Bytes) throw new InvalidDataException($"{pack.File} has {file.Length} bytes instead of {pack.Bytes}");
        file.Position = at;
        file.ReadExactly(into.Span);
    }

    private FileStream Open(string name) => new(Path.Combine(folder, name), FileMode.Open, FileAccess.Read, FileShare.Read, bufferSize: 0);
}
