namespace EarthExpeditions;

/// <summary>--check: everything in Checks, and what only the app itself can play, with the BRUTAL packages and the official logo beside it.</summary>
internal static class EngineChecks
{
    public static int Run()
    {
        var r = new Report(); Checks.Run(r); r.Part(3, "shaders", () => { foreach (var name in Shaders.All) try { r.Say(Shaders.Compile(name).Length > 0, $"shader {name}"); } catch (InvalidDataException e) { r.Say(false, $"shader {name}", e.Message); } }); r.Part(3, "Slang", () => Slang(r));
        var room = Directory.CreateTempSubdirectory("earth-check-"); try { r.Part(5, "logo", () => Logo(r, room)); } finally { room.Delete(true); }
        foreach (var c in r.All) Console.WriteLine(Report.Line(c)); Console.WriteLine($"{r.Counts()}. No graphics card was tested."); return r.Count(Outcome.RED) == 0 ? 0 : 1;
    }

    /// <summary>The same shaders in Slang, when they are built: each must fit where the GLSL one stands. The comparison is first tried on faults made on purpose.</summary>
    private static void Slang(Report r)
    {
        var glsl = Shaders.All.ToDictionary(n => n, n => new SpirvShape(Shaders.Glsl(n))); foreach (var (n, at, to, what) in new[] { ("relief.frag", (71u, 33u), 60u, "a map read at another place"), ("relief.vert", (72u, 35u), 8u, "a number moved in the push constants"), ("tache.frag", (71u, 30u), 5u, "a value passed at another place") })
        {
            var words = System.Runtime.InteropServices.MemoryMarshal.Cast<byte, uint>(Shaders.Glsl(n)).ToArray(); for (int i = 5; i < words.Length; i += (int)(words[i] >> 16)) if ((words[i] & 0xffff) == at.Item1 && words[i + (at.Item1 == 71 ? 2 : 3)] == at.Item2 && words[i + (int)(words[i] >> 16) - 1] != 0) { words[i + (int)(words[i] >> 16) - 1] += to; break; }
            r.Say(SpirvShape.Gaps(glsl[n], new(System.Runtime.InteropServices.MemoryMarshal.AsBytes(words.AsSpan()).ToArray())).Any(), $"seen: {what}");
        }
        r.Say(SpirvShape.Gaps(glsl["relief.vert"], glsl["panneau.vert"]).Any() && SpirvShape.Gaps(glsl["relief.vert"], glsl["relief.frag"]).Any(), "seen: one shader in place of another");
        if (!File.Exists(Path.Combine(Shaders.SlangFolder, SlangSet.Output, SlangSet.Receipt))) { r.NotRun("each Slang shader fits where the GLSL one stands", "they are not built: tools/slang"); return; }
        var built = SlangSet.Check(Shaders.SlangFolder, Shaders.All); r.Say(true, "the Slang shaders come from these very sources", $"slangc {built.Compiler}");
        foreach (var n in Shaders.All) { var gaps = SpirvShape.Gaps(glsl[n], new(SlangSet.Read(Shaders.SlangFolder, built, n))).ToArray(); r.Say(gaps.Length == 0, $"{n} fits where the GLSL one stands", gaps.Length == 0 ? null : string.Join("; ", gaps)); }
    }

    private static void Logo(Report r, DirectoryInfo room)
    {
        r.Say(Splash.CheckedLogo().Length > 0, "the official BRUTAL logo is the expected file"); var other = room.CreateSubdirectory("logo").FullName; r.Refused(() => Splash.CheckedLogo(other), "no logo"); var bytes = Splash.CheckedLogo(); bytes[^20] ^= 1; File.WriteAllBytes(Path.Combine(other, Splash.LogoFile), bytes); r.Refused(() => Splash.CheckedLogo(other), "a logo changed by one bit");
    }
}
