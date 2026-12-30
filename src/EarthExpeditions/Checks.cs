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
    private static void Refused(Action act, string what) { try { act(); Say(false, $"refused: {what}"); } catch (Exception e) when (e is InvalidDataException or JsonException) { Say(true, $"refused: {what} ({(e.Message.Length > 90 ? e.Message[..90] + "…" : e.Message)})"); } }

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
        Refused(() => Moment.Parse("2026-07-05T13:45+01:00"), "winter offset in July"); Refused(() => Moment.Parse("1995-07-05T13:45"), "a year before the rule"); Refused(() => Moment.Parse("hier"), "a date that is not one"); Refused(() => Moment.Parse(null), "no date");
        Say(Moment.Parse("1995-12-31T23:30Z").Local.Year == 1996 && Moment.Parse("2100-12-31T23:59").Local.Year == 2100, "the first and last hours, however written"); Refused(() => Moment.Parse("2100-12-31T23:30Z"), "UTC still in 2100 when France is in 2101"); Refused(() => Moment.Parse("2100-12-31T23:59").AddHours(1), "an hour past the last"); Refused(() => Moment.Parse("0001-01-01T00:00Z"), "the year 1"); Refused(() => Moment.Parse("9999-12-31T23:59Z"), "the year 9999");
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

    /// <summary>A small pack, whole and true, that each fault then spoils in one way.</summary>
    private static void Packs(DirectoryInfo room)
    {
        var small = new Pack.Contract([("hauteur.r32f", 9, 4, false, "survey"), ("masque-a.rgba8", 5, 4, false, "derived"), ("ciel-vu.rgba16f", 3, 8, false, "derived")], [("arbres.f32", 16, 10, "derived")]);
        string dir = room.CreateSubdirectory("pack").FullName, manifest = Path.Combine(dir, "pack.json"); string At(string n) => Path.Combine(dir, n); var heights = new float[81]; Array.Fill(heights, 1500f); byte[] Raw(float[] h) => MemoryMarshal.AsBytes(h.AsSpan()).ToArray(); string Sha(string n) => Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(At(n))));
        void Put() { File.WriteAllBytes(At("hauteur.r32f"), Raw(heights)); File.WriteAllBytes(At("masque-a.rgba8"), new byte[100]); File.WriteAllBytes(At("ciel-vu.rgba16f"), new byte[72]); File.WriteAllBytes(At("arbres.f32"), new byte[48]); }
        Pack.Manifest Good() => new(1, Pack.Place, Pack.Frame, [.. small.Known.Select(k => (k.Name, k.Origin)).Concat(small.Lists.Select(k => (k.Name, k.Origin))).Select(k => new Pack.Item(k.Name, new FileInfo(At(k.Name)).Length, Sha(k.Name), k.Origin, ["s"]))], new() { ["s"] = "a source" });
        void Write(object m) => File.WriteAllText(manifest, JsonSerializer.Serialize(m)); Pack.Manifest With(int i, Func<Pack.Item, Pack.Item> change) { var m = Good(); m.Files[i] = change(m.Files[i]); return m; }
        void Open(bool pinned = false, bool verify = false, string? read = null) { using var p = Pack.Open(dir, pinned, small); if (verify) p.Verify(); if (read is not null) p.Read(read); }
        Refused(() => Pack.Open(Path.Combine(dir, "none"), false), "a folder that is not there"); Refused(() => Pack.Open(dir, false), "a pack with no manifest"); Put(); Write(Good());
        Refused(() => Open(pinned: true), "a manifest that is not the pinned one"); try { Open(verify: true, read: "hauteur.r32f"); Say(true, "a sound pack opens, is verified and read"); } catch (InvalidDataException e) { Say(false, e.Message); }
        Refused(() => Pack.Open(dir, false), "a small pack where the whole place is expected");
        (object Bad, string What)[] wrong = [(Good() with { Format = 2 }, "another format"), (With(0, f => f with { Name = "../hauteur.r32f" }), "a name that leaves the folder"), (With(0, f => f with { Name = "/etc/passwd" }), "an absolute name"), (With(1, f => f with { Name = "hauteur.r32f" }), "a name listed twice"), (With(0, f => f with { Bytes = long.MaxValue }), "a huge size"), (With(0, f => f with { Bytes = -1 }), "a negative size"),
            (With(0, f => f with { Sha256 = "abc" }), "a short SHA-256"), (With(0, f => f with { Origin = "derived" }), "a survey listed as derived"), (With(1, f => f with { Origin = "survey" }), "a derived map listed as a survey"), (With(0, f => f with { Sources = ["x"] }), "an unknown source"), (With(0, f => f with { Sources = [] }), "no source"), (With(0, f => f with { Sources = [null!] }), "a source that is null"), (With(0, f => f with { Sources = ["s", "s"] }), "one source named twice"),
            (Good() with { Files = [.. Good().Files.Skip(1)] }, "a missing file in the list"), (new { Format = 1, Extra = 1 }, "an unknown field"), (Good() with { Place = "Cirque de Troumouse" }, "another place"), (Good() with { Place = null! }, "no place"), (Good() with { Frame = "WGS84" }, "another frame"), (Good() with { Frame = "" }, "no frame"),
            (Good() with { Sources = new() { ["s"] = "" } }, "an empty source"), (Good() with { Sources = new() { ["s"] = "  " } }, "a blank source"), (Good() with { Sources = new() { ["s"] = null! } }, "a source with no text"), (Good() with { Sources = new() { ["s"] = "a source", ["t"] = "another" } }, "a source no file comes from")];
        foreach (var (m, what) in wrong) { Write(m); Refused(() => Open(), what); }
        var sound = JsonSerializer.Serialize(Good()); File.WriteAllText(manifest, sound.Replace("{\"Format\":1,", "{\"Format\":2,\"Format\":1,")); Refused(() => Open(), "the format given twice"); File.WriteAllText(manifest, sound.Replace("{\"Format\":1,", "{\"format\":2,\"Format\":1,")); Refused(() => Open(), "the format given twice, once in small letters");
        File.WriteAllText(manifest, "{"); Refused(() => Open(), "a manifest cut short"); File.WriteAllText(manifest, new string(' ', Pack.ManifestLimit + 1)); Refused(() => Open(), "a manifest too long"); File.WriteAllText(manifest, "null"); Refused(() => Open(), "a manifest that says null");
        // the files themselves: each fault is found on opening, before any window
        foreach (var n in Good().Files.Select(f => f.Name)) { Put(); Write(Good()); File.Delete(At(n)); Refused(() => Open(), $"{n} missing"); } Put(); Write(Good());
        using (var s = File.OpenWrite(At("masque-a.rgba8"))) s.SetLength(96); Refused(() => Open(), "a file cut short"); using (var s = File.OpenWrite(At("masque-a.rgba8"))) s.SetLength(104); Refused(() => Open(), "a file too long");
        Put(); using (var s = File.OpenWrite(At("masque-a.rgba8"))) { s.Position = 5; s.WriteByte(1); } Refused(() => Open(verify: true), "one byte changed, before any window"); Refused(() => Open(read: "masque-a.rgba8"), "one byte changed, on reading");
        foreach (var h in new[] { float.NaN, float.PositiveInfinity, 1e9f }) { Put(); heights[7] = h; File.WriteAllBytes(At("hauteur.r32f"), Raw(heights)); Write(Good()); Refused(() => Open(read: "hauteur.r32f"), $"a height of {h}, even with its SHA-256"); heights[7] = 1500; }
        Put(); Write(Good()); File.WriteAllBytes(At("ciel-vu.rgba16f"), [.. new byte[70], 0, 0x7E]); Write(Good()); Refused(() => Open(read: "ciel-vu.rgba16f"), "a sky value that is no number"); Put(); Write(Good());
        try
        {
            var moved = At("moved"); File.Move(At("hauteur.r32f"), moved); File.CreateSymbolicLink(At("hauteur.r32f"), moved); Refused(() => Open(), "a link in place of a file"); File.Delete(At("hauteur.r32f")); File.Move(moved, At("hauteur.r32f"));
            var way = Path.Combine(room.FullName, "way"); Directory.CreateSymbolicLink(way, room.FullName); Refused(() => Pack.Open(Path.Combine(way, "pack"), false, small), "a link among the folders above"); Refused(() => View.CaptureFolder(Path.Combine(way, "shots"), ["a"]), "pictures sent through a link"); Directory.Delete(way);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Console.WriteLine("NOT_RUN links cannot be made here: three checks"); }
    }

    private static void Views(DirectoryInfo room)
    {
        foreach (var n in new[] { "../a", "a/b", @"a\b", "/a", "C:a", "", ".", "..", "nul", "COM1", "a.png", "été", "-a", new string('a', 65) }) Refused(() => View.CheckName(n), $"view name \"{(n.Length > 20 ? n[..20] + "…" : n)}\"");
        var file = Path.Combine(room.FullName, "views.json"); View[] Load(string json) { File.WriteAllText(file, json); return View.Load(file); }
        Say(Load("""[{"nom":"ete","date":"2026-07-05T13:45"}]""")[0].When.Utc.Hour == 11, "a view file is read"); Refused(() => Load("""[{"nom":"a"},{"nom":"A"}]"""), "two views with one name"); Refused(() => Load("""[{"nom":"a","fov":0}]"""), "a view with no width"); Refused(() => Load("""[{"nom":"a","date":"2026-03-29T02:30"}]"""), "a view at an hour that does not exist"); Refused(() => Load("[]"), "no view");
        foreach (var (bad, what) in new[] { ("\"z\":1e30", "a view at a height of 1e30"), ("\"briques\":[10]", "a brick at 10"), ("\"briques\":[-1]", "a brick below 0"), ("\"briques\":null", "bricks that are null"), ("\"date\":null", "a date that is null"), ("\"date\":\"\"", "an empty date"), ("\"el\":91", "a look past the zenith"), ("\"x\":5000", "a view off the map"), ("\"fov\":60,\"fov\":30", "a field given twice"), ("\"exposition\":1e9", "an exposure of 1e9") }) Refused(() => Load("[{\"nom\":\"a\"," + bad + "}]"), what);
        Refused(() => View.LocalPath(@"\\server\share"), "a network share"); Refused(() => View.LocalPath("//server/share"), "a network share, other slashes");
        var out1 = Path.Combine(room.FullName, "out"); View.CaptureFolder(out1, ["ete"]); var taken = Path.Combine(out1, "ete.png"); File.WriteAllText(taken, "mine"); Refused(() => View.CaptureFolder(out1, ["ete"]), "a picture already there");
        try { Png.Save(taken, new byte[4], 1, 1); Say(false, "refused: writing over a picture"); } catch (IOException) { Say(File.ReadAllText(taken) == "mine", "refused: writing over a picture, which stays as it was"); }
    }

    private static void Logo(DirectoryInfo room)
    {
        Say(Splash.CheckedLogo().Length > 0, "the official BRUTAL logo is the expected file"); var other = room.CreateSubdirectory("logo").FullName; Refused(() => Splash.CheckedLogo(other), "no logo"); var bytes = Splash.CheckedLogo(); bytes[^20] ^= 1; File.WriteAllBytes(Path.Combine(other, Splash.LogoFile), bytes); Refused(() => Splash.CheckedLogo(other), "a logo changed by one bit");
        var c = new Splash.Counter(); for (int i = 0; i < 500; i++) c.Frame(i, false); Say(c.Seconds == 0, "500 s with no frame shown count for nothing"); c.Frame(1000, true); c.Frame(1010, true); Say(c.Seconds is > 0 and <= 0.1, "a stalled window counts for a tenth of a second"); var d = new Splash.Counter(); for (int i = 0; i <= 180; i++) d.Frame(i / 60.0, true); Say(Math.Abs(d.Seconds - 3) < 0.01, "180 frames at 60 Hz count for 3 s");
    }
}
