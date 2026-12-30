using System.Numerics;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.Json;

namespace EarthExpeditions;

/// <summary>What can be checked with no graphics card and no place data: calendar, sky, seasons, shaders, and the refusal of damaged packs, views and logos.
/// It says nothing of any graphics card.</summary>
internal static class Checks
{
    private static int bad, good;
    private static void Say(bool ok, string what) { Console.WriteLine($"{(ok ? "ok  " : "FAIL")} {what}"); if (ok) good++; else bad++; }
    private static void Refused(Action act, string what) { try { act(); Say(false, $"refused: {what}"); } catch (InvalidDataException e) { Say(true, $"refused: {what} ({(e.Message.Length > 90 ? e.Message[..90] + "…" : e.Message)})"); } }

    public static int Run()
    {
        bad = good = 0; Hours(); Whole(); Sky(); foreach (var name in Shaders.All) try { Say(Shaders.Compile(name).Length > 0, $"shader {name}"); } catch (InvalidDataException e) { Say(false, e.Message); }
        var room = Directory.CreateTempSubdirectory("earth-check-"); try { Packs(room); Views(room); Logo(room); } finally { room.Delete(true); }
        Console.WriteLine(bad == 0 ? $"All {good} checks pass" : $"{bad} of {bad + good} failed"); return bad == 0 ? 0 : 1;
    }

    private static void Hours()
    {
        Say(Moment.Parse("2026-07-05T13:45").Utc == new DateTime(2026, 7, 5, 11, 45, 0) && Moment.Parse("2026-01-28T09:45").Utc == new DateTime(2026, 1, 28, 8, 45, 0), "legal time to UTC, summer and winter");
        Say(Moment.Parse("2026-03-29T01:59").Offset == 1 && Moment.Parse("2026-03-29T03:00").Offset == 2 && Moment.Parse("2026-03-29T03:00").Utc == new DateTime(2026, 3, 29, 1, 0, 0), "29 March 2026, before and after the change");
        Refused(() => Moment.Parse("2026-03-29T02:00"), "2:00 on 29 March 2026"); Refused(() => Moment.Parse("2026-03-29T02:59"), "2:59 on 29 March 2026"); Refused(() => Moment.Parse("2026-10-25T02:30"), "2:30 on 25 October 2026, with no offset");
        Say(Moment.Parse("2026-10-25T02:30+02:00").Utc == new DateTime(2026, 10, 25, 0, 30, 0) && Moment.Parse("2026-10-25T02:30+01:00").Utc == new DateTime(2026, 10, 25, 1, 30, 0) && Moment.Parse("2026-10-25T00:30Z").Local == new DateTime(2026, 10, 25, 2, 30, 0), "both 2:30 of 25 October 2026, chosen");
        Refused(() => Moment.Parse("2026-07-05T13:45+01:00"), "winter offset in July"); Refused(() => Moment.Parse("1995-07-05T13:45"), "a year before the rule"); Refused(() => Moment.Parse("hier"), "a date that is not one");
        var step = Moment.Parse("2026-03-29T01:30").AddHours(1); Say(step.Local == new DateTime(2026, 3, 29, 3, 30, 0), "an hour later crosses the change"); Say(Moment.Parse("2026-02-28T02:30").AddMonths(1).Local.Month == 3 && Moment.Parse("2026-09-25T02:30").AddMonths(1).Offset == 2, "a month later never fails");
    }

    private static void Whole()
    {
        int alive = 0; int Make(int i) { if (i == 3) throw new InvalidOperationException("no room"); alive++; return i; } bool passed = false; try { Scene.AllOrNone<int>([() => Make(1), () => Make(2), () => Make(3), () => Make(4)], _ => alive--); } catch (InvalidOperationException) { passed = true; } Say(passed && alive == 0, "a failure halfway gives everything back and is told"); Say(Scene.AllOrNone<int>([() => Make(1), () => Make(2)], _ => alive--).Length == 2 && alive == 2, "with no failure everything stays");
    }

    private static void Sky()
    {
        double Highest(int m, int d) { double top = -90; var from = Moment.FromUtc(new(2026, m, d)); for (int i = 0; i < 24 * 12; i++) top = Math.Max(top, from.AddHours(i / 12.0).Sun().Height); return top; }
        // noon heights follow from latitude and the sun's 23.44 degrees alone
        Say(Math.Abs(Highest(6, 21) - 70.74) < 0.1, $"sun at its highest on 21 June: {Highest(6, 21):0.00}"); Say(Math.Abs(Highest(12, 21) - 23.90) < 0.1, $"sun at its highest on 21 December: {Highest(12, 21):0.00}");
        foreach (var (name, when) in Season.Ready) { var s = Season.Of(when); Say(s is { Leaves: >= 0 and <= 1, Grass: >= 0 and <= 1, Flow: > 0 and <= 1, Ice: >= 0 and <= 1 }, $"season in range: {name}"); }
        var day = new Air(1).Dome(1600, Moment.Towards(180, 50)); var up = day[(Air.SkyH - 1) * Air.SkyW]; Say(up.Z > up.X * 2 && up.Z < 1 && day.All(c => float.IsFinite(c.X) && c.X >= 0), $"clear sky is blue overhead: {up:0.000}");
    }

    private static void Packs(DirectoryInfo room)
    {
        string dir = room.CreateSubdirectory("pack").FullName, manifest = Path.Combine(dir, "pack.json"); const string any = "0000000000000000000000000000000000000000000000000000000000000000";
        Pack.Manifest Good() => new(1, "test", "test", [.. Pack.Known.Select(k => new Pack.Item(k.Name, Pack.Expected(k), any, k.Origin, ["s"])), .. Pack.Lists.Select(k => new Pack.Item(k.Name, k.Bytes, any, k.Origin, ["s"]))], new() { ["s"] = "a source" });
        void Write(object m) => File.WriteAllText(manifest, JsonSerializer.Serialize(m)); Pack.Manifest With(int i, Func<Pack.Item, Pack.Item> change) { var m = Good(); m.Files[i] = change(m.Files[i]); return m; }
        Refused(() => Pack.Open(Path.Combine(dir, "none"), false), "a folder that is not there"); Refused(() => Pack.Open(dir, false), "a pack with no manifest");
        Write(Good()); Refused(() => Pack.Open(dir, true), "a manifest that is not the pinned one"); var pack = Pack.Open(dir, false); Say(true, "a sound manifest opens"); Refused(() => pack.Read("loin.r32f"), "a listed file that is missing");
        (object Bad, string What)[] wrong = [(Good() with { Format = 2 }, "another format"), (With(0, f => f with { Name = "../hauteur.r32f" }), "a name that leaves the folder"), (With(0, f => f with { Name = "/etc/passwd" }), "an absolute name"), (With(1, f => f with { Name = "hauteur.r32f" }), "a name listed twice"), (With(0, f => f with { Bytes = long.MaxValue }), "a huge size"), (With(0, f => f with { Bytes = -1 }), "a negative size"),
            (With(0, f => f with { Sha256 = "abc" }), "a short SHA-256"), (With(0, f => f with { Origin = "derived" }), "a survey listed as derived"), (With(2, f => f with { Origin = "survey" }), "a derived map listed as a survey"), (With(0, f => f with { Sources = ["x"] }), "an unknown source"), (With(0, f => f with { Sources = [] }), "no source"), (Good() with { Files = [.. Good().Files.Skip(1)] }, "a missing file in the list"), (new { Format = 1, Extra = 1 }, "an unknown field")];
        foreach (var (m, what) in wrong) { Write(m); Refused(() => Pack.Open(dir, false), what); }
        File.WriteAllText(manifest, "{"); Refused(() => Pack.Open(dir, false), "a manifest cut short"); File.WriteAllText(manifest, new string(' ', Pack.ManifestLimit + 1)); Refused(() => Pack.Open(dir, false), "a manifest too long");
        // one real small file: the 15 m relief, flat
        const int at = 1; var name = Pack.Known[at].Name; var file = Path.Combine(dir, name); var heights = new float[2001 * 2001]; Array.Fill(heights, 1500f); void Put() => File.WriteAllBytes(file, MemoryMarshal.AsBytes(heights.AsSpan()).ToArray()); string Sha() => Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(file)));
        Put(); Write(With(at, f => f with { Sha256 = Sha() })); Say(Pack.Open(dir, false).Read(name).Length == heights.Length * 4, "a file with the right SHA-256 is read");
        using (var s = File.OpenWrite(file)) { s.Position = 5; s.WriteByte(1); } Refused(() => Pack.Open(dir, false).Read(name), "one byte changed");
        using (var s = File.OpenWrite(file)) s.SetLength(s.Length - 4); Refused(() => Pack.Open(dir, false).Read(name), "a file cut short"); using (var s = File.OpenWrite(file)) s.SetLength(s.Length + 8); Refused(() => Pack.Open(dir, false).Read(name), "a file too long");
        foreach (var h in new[] { float.NaN, float.PositiveInfinity, 1e9f }) { heights[7] = h; Put(); Write(With(at, f => f with { Sha256 = Sha() })); Refused(() => Pack.Open(dir, false).Read(name), $"a height of {h}, even with its SHA-256"); }
        heights[7] = 1500; Put(); Write(With(at, f => f with { Sha256 = Sha() })); var moved = file + ".real"; File.Move(file, moved);
        try { File.CreateSymbolicLink(file, moved); Refused(() => Pack.Open(dir, false).Read(name), "a link in place of a file"); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Console.WriteLine("--   links cannot be made here: not checked"); }
    }

    private static void Views(DirectoryInfo room)
    {
        foreach (var n in new[] { "../a", "a/b", @"a\b", "/a", "C:a", "", ".", "..", "nul", "COM1", "a.png", "été", "-a", new string('a', 65) }) Refused(() => View.CheckName(n), $"view name \"{(n.Length > 20 ? n[..20] + "…" : n)}\"");
        var file = Path.Combine(room.FullName, "views.json"); View[] Load(string json) { File.WriteAllText(file, json); return View.Load(file); }
        Say(Load("""[{"nom":"ete","date":"2026-07-05T13:45"}]""")[0].When.Utc.Hour == 11, "a view file is read"); Refused(() => Load("""[{"nom":"a"},{"nom":"A"}]"""), "two views with one name"); Refused(() => Load("""[{"nom":"a","fov":0}]"""), "a view with no width"); Refused(() => Load("""[{"nom":"a","date":"2026-03-29T02:30"}]"""), "a view at an hour that does not exist"); Refused(() => Load("[]"), "no view");
        Refused(() => View.LocalPath(@"\\server\share"), "a network share"); Refused(() => View.LocalPath("//server/share"), "a network share, other slashes");
        var out1 = Path.Combine(room.FullName, "out"); View.CaptureFolder(out1, ["ete"]); var taken = Path.Combine(out1, "ete.png"); File.WriteAllText(taken, "mine"); Refused(() => View.CaptureFolder(out1, ["ete"]), "a picture already there");
        try { Png.Save(taken, new byte[4], 1, 1); Say(false, "refused: writing over a picture"); } catch (IOException) { Say(File.ReadAllText(taken) == "mine", "refused: writing over a picture, which stays as it was"); }
    }

    private static void Logo(DirectoryInfo room)
    {
        Say(File.Exists(Splash.CheckedLogo()), "the official BRUTAL logo is the expected file"); var other = room.CreateSubdirectory("logo").FullName; Refused(() => Splash.CheckedLogo(other), "no logo"); var bytes = File.ReadAllBytes(Splash.CheckedLogo()); bytes[^20] ^= 1; File.WriteAllBytes(Path.Combine(other, Splash.LogoFile), bytes); Refused(() => Splash.CheckedLogo(other), "a logo changed by one bit");
        var c = new Splash.Counter(); for (int i = 0; i < 500; i++) c.Frame(i, false); Say(c.Seconds == 0, "500 s with no frame shown count for nothing"); c.Frame(1000, true); c.Frame(1010, true); Say(c.Seconds is > 0 and <= 0.1, "a stalled window counts for a tenth of a second"); var d = new Splash.Counter(); for (int i = 0; i <= 180; i++) d.Frame(i / 60.0, true); Say(Math.Abs(d.Seconds - 3) < 0.01, "180 frames at 60 Hz count for 3 s");
    }
}
