using System.Security.Cryptography;

namespace AssetPacks;

/// <summary>
/// A manifest and who vouches for it. Fingerprints say that a file is the one named; only the signature says who named it. ECDSA on
/// P-256 with SHA-256, over the bytes of the manifest as they are: nothing of it is read before the signature is right.
/// </summary>
internal sealed record SignedManifest(byte[] Manifest, byte[] Signature)
{
    public const string SignatureName = PackManifest.FileName + ".signature";
    private const int SignatureBytes = 64; // two numbers of 32 bytes

    /// <param name="key">SubjectPublicKeyInfo, in base 64.</param>
    /// <exception cref="InvalidDataException">Signed by nobody or by somebody else, changed since, or not a manifest this reader takes.</exception>
    public PackManifest Open(string key)
    {
        using var known = ECDsa.Create();
        try
        {
            known.ImportSubjectPublicKeyInfo(Convert.FromBase64String(key), out _);
            if (known.KeySize != 256) throw new InvalidDataException("the key for the packs is not on P-256");
        }
        catch (Exception e) when (e is CryptographicException or FormatException) { throw new InvalidDataException("the key for the packs cannot be read", e); }

        if (Signature.Length != SignatureBytes || !known.VerifyData(Manifest, Signature, HashAlgorithmName.SHA256)) throw new InvalidDataException("the manifest of the packs is not signed by the key the app knows");
        return PackManifest.Read(Manifest);
    }

    public static SignedManifest From(string folder) => new(ReadUpTo(Path.Combine(folder, PackManifest.FileName), PackManifest.MostManifestBytes), ReadUpTo(Path.Combine(folder, SignatureName), SignatureBytes));

    public byte[] Together() => [.. Signature, .. Manifest];

    public static SignedManifest Apart(byte[] together) => together.Length > SignatureBytes ? new(together[SignatureBytes..], together[..SignatureBytes]) : throw new InvalidDataException("the manifest kept from an earlier time is damaged");

    private static byte[] ReadUpTo(string path, int most)
    {
        using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, bufferSize: 0);
        if (file.Length > most) throw new InvalidDataException($"{Path.GetFileName(path)} is too long");
        var bytes = new byte[(int)file.Length];
        file.ReadExactly(bytes);
        return bytes;
    }
}
