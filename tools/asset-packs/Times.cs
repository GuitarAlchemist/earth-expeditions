using System.Runtime.InteropServices;
using AssetPacks;

/// <summary>Each group laid out in an empty folder, then asked for again: with the packs out of the system's memory, and in it.</summary>
internal static class Times
{
    public static int Run(string packs, string folder, string key)
    {
        var source = new PackFolder(packs);
        var manifest = source.Manifest().Open(key);
        Console.WriteLine($"{Environment.ProcessorCount} processors, .NET {Environment.Version}. Reading and opening are added up over at most four threads.");
        Console.WriteLine($"{"group",-24}{"state",-22}{"MB",8}{"read",8}{"open",8}{"compare",9}{"all ms",9}");
        foreach (var group in manifest.Groups)
        {
            foreach (var cold in new[] { true, false })
            {
                var root = Path.Combine(folder, Guid.NewGuid().ToString("N"));
                var reserve = new PackReserve(root, source, long.MaxValue, [], key);
                if (cold) foreach (var pack in Directory.GetFiles(packs)) Forget(pack);
                Say(group.Name, cold ? "from the pack, cold" : "from the pack, warm", reserve.Make(group.Name, []));
                if (!cold)
                {
                    Say(group.Name, "already there", reserve.Make(group.Name, []));
                    Say(group.Name, "there, every byte", reserve.Make(group.Name, [], everyByte: true));
                }

                if (cold)
                {
                    foreach (var file in Directory.GetFiles(Path.Combine(root, group.Name), "*", SearchOption.AllDirectories)) Forget(file);
                    Say(group.Name, "there, bytes, cold", reserve.Make(group.Name, [], everyByte: true));
                }

                Directory.Delete(root, recursive: true);
            }
        }

        return 0;

        static void Say(string name, string state, PackWork w) => Console.WriteLine($"{name,-24}{state,-22}{w.BytesWritten / 1e6,8:F1}{w.ReadMs,8:F0}{w.OpenMs,8:F0}{w.CheckMs,9:F0}{w.TotalMs,9:F0}");
    }

    // Only Linux says how to: elsewhere the first figures are of whatever state the system is in.
    private static void Forget(string path)
    {
        if (!OperatingSystem.IsLinux()) return;
        using var file = File.OpenHandle(path);
        _ = posix_fadvise((int)file.DangerousGetHandle(), 0, 0, 4);
    }

    [DllImport("libc")]
    private static extern int posix_fadvise(int file, long offset, long length, int advice);
}
