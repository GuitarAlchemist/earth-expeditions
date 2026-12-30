namespace EarthExpeditions;

/// <summary>--check: everything in Checks, and what only the app itself can play, with the BRUTAL packages and the official logo beside it.</summary>
internal static class EngineChecks
{
    public static int Run()
    {
        var r = new Report(); Checks.Run(r); r.Part(3, "shaders", () => { foreach (var name in Shaders.All) try { r.Say(Shaders.Compile(name).Length > 0, $"shader {name}"); } catch (InvalidDataException e) { r.Say(false, $"shader {name}", e.Message); } });
        var room = Directory.CreateTempSubdirectory("earth-check-"); try { r.Part(5, "logo", () => Logo(r, room)); } finally { room.Delete(true); }
        foreach (var c in r.All) Console.WriteLine(Report.Line(c)); Console.WriteLine($"{r.Counts()}. No graphics card was tested."); return r.Count(Outcome.RED) == 0 ? 0 : 1;
    }

    private static void Logo(Report r, DirectoryInfo room)
    {
        r.Say(Splash.CheckedLogo().Length > 0, "the official BRUTAL logo is the expected file"); var other = room.CreateSubdirectory("logo").FullName; r.Refused(() => Splash.CheckedLogo(other), "no logo"); var bytes = Splash.CheckedLogo(); bytes[^20] ^= 1; File.WriteAllBytes(Path.Combine(other, Splash.LogoFile), bytes); r.Refused(() => Splash.CheckedLogo(other), "a logo changed by one bit");
    }
}
