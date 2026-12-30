using System.Numerics;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.Json;

namespace EarthExpeditions;

/// <summary>What can be checked with no graphics card, no place data and no BRUTAL package. The app's --check and tools/qa compile this same file.
/// It says nothing of any graphics card.</summary>
internal static class Checks
{
    public static void Run(Report r)
    {
        r.Part(2, "hours", () => Hours(r)); r.Part(2, "whole", () => AllOrNothing(r)); r.Part(1, "water", () => Water(r)); r.Part(2, "telescope", () => Glass(r)); r.Part(2, "words", () => Words(r)); r.Part(2, "sky", () => Sky(r)); r.Part(2, "camera", () => Camera(r)); r.Part(2, "seasons", () => Seasons(r)); r.Part(2, "light", () => Light(r));
        var room = Directory.CreateTempSubdirectory("earth-check-"); try { r.Part(1, "pack", () => Packs(r, room)); r.Part(2, "views", () => Views(r, room)); r.Part(3, "png", () => Pictures(r, room)); } finally { room.Delete(true); }
        r.Part(5, "logo-time", () => LogoTime(r));
    }

    private static void Hours(Report r)
    {
        r.Say(Moment.Parse("2026-07-05T13:45").Utc == new DateTime(2026, 7, 5, 11, 45, 0) && Moment.Parse("2026-01-28T09:45").Utc == new DateTime(2026, 1, 28, 8, 45, 0), "legal time to UTC, summer and winter");
        r.Say(Moment.Parse("2026-03-29T01:59").Offset == 1 && Moment.Parse("2026-03-29T03:00").Offset == 2 && Moment.Parse("2026-03-29T03:00").Utc == new DateTime(2026, 3, 29, 1, 0, 0), "29 March 2026, before and after the change");
        r.Refused(() => Moment.Parse("2026-03-29T02:00"), "2:00 on 29 March 2026"); r.Refused(() => Moment.Parse("2026-03-29T02:59"), "2:59 on 29 March 2026"); r.Refused(() => Moment.Parse("2026-10-25T02:30"), "2:30 on 25 October 2026, with no offset");
        r.Say(Moment.Parse("2026-10-25T02:30+02:00").Utc == new DateTime(2026, 10, 25, 0, 30, 0) && Moment.Parse("2026-10-25T02:30+01:00").Utc == new DateTime(2026, 10, 25, 1, 30, 0) && Moment.Parse("2026-10-25T00:30Z").Local == new DateTime(2026, 10, 25, 2, 30, 0), "both 2:30 of 25 October 2026, chosen");
        r.Refused(() => Moment.Parse("2026-07-05T13:45+01:00"), "winter offset in July"); r.Refused(() => Moment.Parse("1995-07-05T13:45"), "a year before the rule"); r.Refused(() => Moment.Parse("hier"), "a date that is not one"); r.Refused(() => Moment.Parse(null), "no date");
        r.Say(Moment.Parse("1995-12-31T23:30Z").Local.Year == 1996 && Moment.Parse("2100-12-31T23:59").Local.Year == 2100, "the first and last hours, however written"); r.Refused(() => Moment.Parse("2100-12-31T23:30Z"), "UTC still in 2100 when France is in 2101"); r.Refused(() => Moment.Parse("2100-12-31T23:59").AddHours(1), "an hour past the last"); r.Refused(() => Moment.Parse("0001-01-01T00:00Z"), "the year 1"); r.Refused(() => Moment.Parse("9999-12-31T23:59Z"), "the year 9999");
        var step = Moment.Parse("2026-03-29T01:30").AddHours(1); r.Say(step.Local == new DateTime(2026, 3, 29, 3, 30, 0), "an hour later crosses the change"); r.Say(Moment.Parse("2026-02-28T02:30").AddMonths(1).Local.Month == 3 && Moment.Parse("2026-09-25T02:30").AddMonths(1).Offset == 2, "a month later never fails");
    }

    private static void AllOrNothing(Report r)
    {
        int alive = 0; int Make(int i) { if (i == 3) throw new InvalidOperationException("no room"); alive++; return i; } bool passed = false; try { Whole.AllOrNone<int>([() => Make(1), () => Make(2), () => Make(3), () => Make(4)], _ => alive--); } catch (InvalidOperationException) { passed = true; } r.Say(passed && alive == 0, "a failure halfway gives everything back and is told"); r.Say(Whole.AllOrNone<int>([() => Make(1), () => Make(2)], _ => alive--).Length == 2 && alive == 2, "with no failure everything stays");
        var order = new List<int>(); using (var h = new Held()) { for (int i = 0; i < 3; i++) h.Keep(i, order.Add); } r.Say(order is [2, 1, 0], "what is held is given back, newest first"); using (var h = new Held()) { h.Keep(9, order.Add); h.Release(); } r.Say(order.Count == 3, "what is released stays");
        // light worked out aside: a jump throws away what was under way, and its failure
        static bool Settle(Latest<int, string> w, out int ask, out string? made, out Exception? failure) { w.Wait(); return w.Take(out ask, out made, out failure); }
        var work = new Latest<int, string>(); work.Ask(1, a => $"light {a}"); r.Say(Settle(work, out var ask, out var light, out _) && (ask, light) == (1, "light 1") && !work.Busy && !work.Take(out _, out _, out _), "a light still wanted is taken once, with the hour it was made for");
        work.Ask(2, a => $"light {a}"); work.Jump(); r.Say(!Settle(work, out _, out light, out _) && light is null && !work.Busy, "a light passed over by a newer demand is thrown away"); work.Ask(3, a => $"light {a}"); r.Say(Settle(work, out ask, out light, out _) && light == "light 3", "the light asked for after a jump is taken");
        work.Ask(4, _ => throw new InvalidOperationException("no room")); r.Say(Settle(work, out _, out light, out var failure) && light is null && failure is InvalidOperationException, "a light that fails is told, not hidden"); work.Ask(5, _ => throw new InvalidOperationException("no room")); work.Jump(); r.Say(!Settle(work, out _, out _, out failure) && failure is null, "a failure nobody waits for any more is not told");
    }

    private static void Sky(Report r)
    {
        double Highest(int m, int d) { double top = -90; var from = Moment.FromUtc(new(2026, m, d)); for (int i = 0; i < 24 * 12; i++) top = Math.Max(top, from.AddHours(i / 12.0).Sun().Height); return top; }
        // noon heights follow from latitude and the sun's 23.44 degrees alone
        r.Say(Math.Abs(Highest(6, 21) - 70.74) < 0.1, "sun at its highest on 21 June", $"{Highest(6, 21):0.00} degrees"); r.Say(Math.Abs(Highest(12, 21) - 23.90) < 0.1, "sun at its highest on 21 December", $"{Highest(12, 21):0.00} degrees");
        for (int i = 0; i < 4; i++) { var s = Season.Of(Season.Ready[i]); var name = Texts.Season(i); r.Say(s is { Leaves: >= 0 and <= 1, Grass: >= 0 and <= 1, Flow: > 0 and <= 1, Ice: >= 0 and <= 1 }, $"season in range: {name}"); }
        var day = new Air(1).Dome(1600, Moment.Towards(180, 50)); var up = day[(Air.SkyH - 1) * Air.SkyW]; r.Say(up.Z > up.X * 2 && up.Z < 1 && day.All(c => float.IsFinite(c.X) && c.X >= 0), "clear sky is blue overhead", $"{up:0.000}");
    }

    private static void Camera(Report r)
    {
        static bool Near(Vector3 a, Vector3 b) => (a - b).Length() < 1e-4f; bool square = true;
        foreach (var (az, what, to) in new[] { (0f, "north", Vector3.UnitY), (90f, "east", Vector3.UnitX), (180f, "south", -Vector3.UnitY), (270f, "west", -Vector3.UnitX) }) { var (_, up, ahead) = new View { Az = az }.Axes(); r.Say(Near(ahead, to) && Near(up, Vector3.UnitZ), $"azimuth {az:0} looks {what}, upright"); }
        for (float az = -720; az <= 720; az += 37) for (float el = -89; el <= 89; el += 8.9f) for (float t = -180; t <= 180; t += 45) { var (right, up, ahead) = new View { Az = az, El = el, Roulis = t }.Axes(); square &= Near(Vector3.Cross(right, ahead), up) && MathF.Abs(right.Length() - 1) < 1e-4f && MathF.Abs(ahead.Length() - 1) < 1e-4f && MathF.Abs(ahead.Z - MathF.Sin(el * MathF.PI / 180)) < 1e-4f; } r.Say(square, "the three axes stay square and unmirrored, whatever the look");
        Vector3 Right(float el) => new View { Az = 30, El = el }.Axes().Right; const string zenith = "a look straight up keeps the side it had just below"; if (Vector3.Dot(Right(90), Right(89.9f)) > 0.99f) r.Say(true, zenith); else r.Hold(zenith, "at exactly 90 degrees, which a view file may ask for, the picture turns by half a turn; the live keys stop at 85");
        bool edge = true, even = true; foreach (float fov in new[] { 1, 26.17f, 60, 62, 150 }) { var (x, y) = new View { Fov = fov }.Focal(1400, 933); edge &= MathF.Abs(MathF.Tan(fov * MathF.PI / 360) * x - 1) < 1e-4f; even &= MathF.Abs(y * 933 / (x * 1400) - 1) < 1e-4f; } r.Say(edge, "half the field of view lands on the picture's edge, from 1 to 150 degrees"); r.Say(even, "a pixel is as high as it is wide");
        float Wide(float f) => new View { Fov = f }.Focal(1600, 900).X; r.Say(MathF.Abs(Wide(1) / Wide(60) - 66.16f) < 0.05f, "from 60 degrees to 1 is a zoom of 66, by the lens alone", $"{Wide(1) / Wide(60):0.00}");
        var relief = Plain(); relief.Near[2500 * Ground.Side + 2510] = 1700; r.Say(new View().On(relief).Z == 1501.7f && new View { X = 10 }.On(relief).Z == 1701.7f, "the eye stands 1.7 m above the ground under it"); const string under = "a view that gives its own height is never left under the ground"; if (new View { Z = 900 }.On(relief).Z >= 1500) r.Say(true, under); else r.Hold(under, "a view file may ask for a height under the relief, and is not refused");
    }

    private static void Seasons(Report r)
    {
        var (winter, spring, summer, autumn) = (Season.Ready[0], Season.Ready[1], Season.Ready[2], Season.Ready[3]); string Sun(Moment m) => $"{m.Sun().Height:0.0} degrees high, azimuth {m.Sun().Azimuth:0}"; Season w = Season.Of(winter), p = Season.Of(spring), s = Season.Of(summer), a = Season.Of(autumn);
        // before the mountains are counted: the horizon of a flat country
        r.Say(winter.Sun() is { Height: > 0 and < 20, Azimuth: > 90 and < 180 }, "winter morning: a low sun in the south-east", Sun(winter)); r.Say(spring.Sun() is { Height: > 0 and < 10, Azimuth: > 45 and < 90 }, "spring dawn: the sun just up, north of east", Sun(spring)); r.Say(summer.Sun() is { Height: > 60, Azimuth: > 150 and < 210 }, "summer noon: a high sun in the south", Sun(summer)); r.Say(autumn.Sun() is { Height: > 10 and < 40, Azimuth: > 180 and < 270 }, "autumn afternoon: a sinking sun in the south-west", Sun(autumn));
        r.Say(w.Leaves == 0 && p.Leaves < s.Leaves && s.Leaves == 1, "leaves: none in winter, some in spring, all in summer"); r.Say(a.Autumn > 0.9f && w.Autumn == 0 && p.Autumn == 0 && s.Autumn == 0, "autumn colour in autumn only"); r.Say(s.Grass > a.Grass && a.Grass > w.Grass, "grass: green in summer, dull in autumn, least in winter"); r.Say(w.Ice > 0.5f && p.Ice == 0 && s.Ice == 0 && a.Ice == 0, "ice in winter only"); float melt = Season.Of(Moment.Parse("2026-06-09T12:00")).Flow; r.Say(melt > 0.99f && melt > p.Flow && melt > s.Flow && w.Flow < MathF.Min(MathF.Min(p.Flow, s.Flow), a.Flow), "water: most in June, as the snow melts, and least in winter");
        r.Say(Season.Of(Moment.Parse("2026-12-31T23:59")) is var last && Season.Of(Moment.Parse("2027-01-01T00:00")) is var first && MathF.Abs(last.Flow - first.Flow) < 0.01f && MathF.Abs(last.Ice - first.Ice) < 0.05f && MathF.Abs(last.SnowDay - first.SnowDay) < 1.5f, "new year is a day like any other");
    }

    /// <summary>A flat country at 1500 m, for sums that can be done by hand.</summary>
    private static Ground Plain() { var near = new float[Ground.Side * Ground.Side]; var far = new float[Ground.FarSide * Ground.FarSide]; Array.Fill(near, 1500f); Array.Fill(far, 1500f); return new(near, far, new byte[Ground.CanopySide * Ground.CanopySide]); }

    private static void Light(Report r)
    {
        const int step = 5; var relief = Plain(); for (int y = 0; y < Ground.Side; y++) for (int x = 2500; x <= 2510; x++) relief.Near[y * Ground.Side + x] = 1600; // a wall 100 m high, north to south
        Lighting At(string when) => Lighting.Make(relief, Moment.Parse(when), 1, step); Lighting l = At("2026-10-18T16:45"), again = At("2026-10-18T16:45"); float Over(Lighting of, float x) => (float)of.Shade[(500 * of.ShadeSide + (int)(x + 2500) / step) * 2];
        // the sun is in the south-west: the wall's shade falls to the east, and its top comes down by the sun's own slope
        float fall = l.Towards.Z / MathF.Abs(l.Towards.X), told = 100 - (60 - 10) * fall; r.Say(MathF.Abs(Over(l, 60) - told) < 4, "a wall's shade is as high as the sun's slope says", $"{Over(l, 60):0.0} m over the ground 50 m behind it, {told:0.0} by hand"); r.Say(Over(l, 10 + 100 / fall + 30) < 0 && Over(l, -60) < 0, "beyond the shade, and before the wall, the ground is lit");
        r.Say(l.Shade.AsSpan().SequenceEqual(again.Shade) && l.ShadeFar.AsSpan().SequenceEqual(again.ShadeFar) && l.Bounce.AsSpan().SequenceEqual(again.Bounce) && l.Sky.AsSpan().SequenceEqual(again.Sky) && l.White == again.White && l.Lit == again.Lit, "the same hour gives the same light, to the last bit"); r.Say(l.Shade.All(Half.IsFinite) && l.Bounce.All(Half.IsFinite) && l.Sky.All(Half.IsFinite), "no light value is lost");
        var dark = At("2026-08-12T02:00"); r.Say(dark.Direct == Vector3.Zero && !dark.Moonlit, "no direct light on a night of new moon", $"moon lit at {dark.MoonLit * 100:0} %"); var full = At("2026-08-28T02:00"); r.Say(full.Moonlit && full.MoonLit > 0.97f && full.Direct.Y > 0 && full.Direct.Y / full.Lift < l.Direct.Y * 1e-4f && l.Lift == 1 && full.Lift > 1, "a full moon lights the night, far less than the sun", $"moon lit at {full.MoonLit * 100:0} %");
    }

    /// <summary>A small pack, whole and true, that each fault then spoils in one way.</summary>
    private static void Packs(Report r, DirectoryInfo room)
    {
        var small = new Pack.Contract([("hauteur.r32f", 9, 4, false, "survey"), ("masque-a.rgba8", 5, 4, false, "derived"), ("ciel-vu.rgba16f", 3, 8, false, "derived")], [("arbres.f32", 16, 10, "derived")]);
        string dir = room.CreateSubdirectory("pack").FullName, manifest = Path.Combine(dir, "pack.json"); string At(string n) => Path.Combine(dir, n); var heights = new float[81]; Array.Fill(heights, 1500f); byte[] Raw(float[] h) => MemoryMarshal.AsBytes(h.AsSpan()).ToArray(); string Sha(string n) => Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(At(n))));
        void Put() { File.WriteAllBytes(At("hauteur.r32f"), Raw(heights)); File.WriteAllBytes(At("masque-a.rgba8"), new byte[100]); File.WriteAllBytes(At("ciel-vu.rgba16f"), new byte[72]); File.WriteAllBytes(At("arbres.f32"), new byte[48]); }
        Pack.Manifest Good() => new(1, Pack.Place, Pack.Frame, [.. small.Known.Select(k => (k.Name, k.Origin)).Concat(small.Lists.Select(k => (k.Name, k.Origin))).Select(k => new Pack.Item(k.Name, new FileInfo(At(k.Name)).Length, Sha(k.Name), k.Origin, ["s"]))], new() { ["s"] = "a source" });
        void Write(object m) => File.WriteAllText(manifest, JsonSerializer.Serialize(m)); Pack.Manifest With(int i, Func<Pack.Item, Pack.Item> change) { var m = Good(); m.Files[i] = change(m.Files[i]); return m; }
        void Open(bool pinned = false, bool verify = false, string? read = null) { using var p = Pack.Open(dir, pinned, small); if (verify) p.Verify(); if (read is not null) p.Read(read); }
        r.Refused(() => Pack.Open(Path.Combine(dir, "none"), false), "a folder that is not there"); r.Refused(() => Pack.Open(dir, false), "a pack with no manifest"); Put(); Write(Good());
        r.Refused(() => Open(pinned: true), "a manifest that is not the pinned one"); try { Open(verify: true, read: "hauteur.r32f"); r.Say(true, "a sound pack opens, is verified and read"); } catch (InvalidDataException e) { r.Say(false, "a sound pack opens, is verified and read", e.Message); }
        r.Refused(() => Pack.Open(dir, false), "a small pack where the whole place is expected");
        (object Bad, string What)[] wrong = [(Good() with { Format = 2 }, "another format"), (With(0, f => f with { Name = "../hauteur.r32f" }), "a name that leaves the folder"), (With(0, f => f with { Name = "/etc/passwd" }), "an absolute name"), (With(1, f => f with { Name = "hauteur.r32f" }), "a name listed twice"), (With(0, f => f with { Bytes = long.MaxValue }), "a huge size"), (With(0, f => f with { Bytes = -1 }), "a negative size"),
            (With(0, f => f with { Sha256 = "abc" }), "a short SHA-256"), (With(0, f => f with { Origin = "derived" }), "a survey listed as derived"), (With(1, f => f with { Origin = "survey" }), "a derived map listed as a survey"), (With(0, f => f with { Sources = ["x"] }), "an unknown source"), (With(0, f => f with { Sources = [] }), "no source"), (With(0, f => f with { Sources = [null!] }), "a source that is null"), (With(0, f => f with { Sources = ["s", "s"] }), "one source named twice"),
            (Good() with { Files = [.. Good().Files.Skip(1)] }, "a missing file in the list"), (new { Format = 1, Extra = 1 }, "an unknown field"), (Good() with { Place = "Cirque de Troumouse" }, "another place"), (Good() with { Place = null! }, "no place"), (Good() with { Frame = "WGS84" }, "another frame"), (Good() with { Frame = "" }, "no frame"),
            (Good() with { Sources = new() { ["s"] = "" } }, "an empty source"), (Good() with { Sources = new() { ["s"] = "  " } }, "a blank source"), (Good() with { Sources = new() { ["s"] = null! } }, "a source with no text"), (Good() with { Sources = new() { ["s"] = "a source", ["t"] = "another" } }, "a source no file comes from")];
        foreach (var (m, what) in wrong) { Write(m); r.Refused(() => Open(), what); }
        var sound = JsonSerializer.Serialize(Good()); File.WriteAllText(manifest, sound.Replace("{\"Format\":1,", "{\"Format\":2,\"Format\":1,")); r.Refused(() => Open(), "the format given twice"); File.WriteAllText(manifest, sound.Replace("{\"Format\":1,", "{\"format\":2,\"Format\":1,")); r.Refused(() => Open(), "the format given twice, once in small letters");
        File.WriteAllText(manifest, "{"); r.Refused(() => Open(), "a manifest cut short"); File.WriteAllText(manifest, new string(' ', Pack.ManifestLimit + 1)); r.Refused(() => Open(), "a manifest too long"); File.WriteAllText(manifest, "null"); r.Refused(() => Open(), "a manifest that says null");
        // the files themselves: each fault is found on opening, before any window
        foreach (var n in Good().Files.Select(f => f.Name)) { Put(); Write(Good()); File.Delete(At(n)); r.Refused(() => Open(), $"{n} missing"); } Put(); Write(Good());
        using (var s = File.OpenWrite(At("masque-a.rgba8"))) s.SetLength(96); r.Refused(() => Open(), "a file cut short"); using (var s = File.OpenWrite(At("masque-a.rgba8"))) s.SetLength(104); r.Refused(() => Open(), "a file too long");
        Put(); using (var s = File.OpenWrite(At("masque-a.rgba8"))) { s.Position = 5; s.WriteByte(1); } r.Refused(() => Open(verify: true), "one byte changed, before any window"); r.Refused(() => Open(read: "masque-a.rgba8"), "one byte changed, on reading");
        foreach (var h in new[] { float.NaN, float.PositiveInfinity, 1e9f }) { Put(); heights[7] = h; File.WriteAllBytes(At("hauteur.r32f"), Raw(heights)); Write(Good()); r.Refused(() => Open(read: "hauteur.r32f"), $"a height of {h}, even with its SHA-256"); r.Refused(() => Open(verify: true), $"a height of {h}, before any window"); heights[7] = 1500; }
        Put(); File.WriteAllBytes(At("arbres.f32"), [.. new byte[44], 0, 0, 0xC0, 0x7F]); Write(Good()); r.Refused(() => Open(verify: true), "a tree with no place, before any window");
        Put(); Write(Good()); File.WriteAllBytes(At("ciel-vu.rgba16f"), [.. new byte[70], 0, 0x7E]); Write(Good()); r.Refused(() => Open(read: "ciel-vu.rgba16f"), "a sky value that is no number"); Put(); Write(Good());
        var way = Path.Combine(room.FullName, "way"); string[] links = ["a link in place of a file", "a link among the folders above", "pictures sent through a link", "packs laid out through a link"]; const string untouched = "nothing was written through the refused link";
        try { Directory.CreateSymbolicLink(way, room.FullName); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { foreach (var l in links) r.NotRun($"refused: {l}", "links cannot be made here"); r.NotRun(untouched, "links cannot be made here"); return; }
        r.Refused(() => Pack.Open(Path.Combine(way, "pack"), false, small), links[1]); r.Refused(() => View.CaptureFolder(Path.Combine(way, "shots"), ["a"]), links[2]); r.Refused(() => View.PlainPath(Path.Combine(way, "reserve")), links[3]); r.Say(!Directory.Exists(Path.Combine(room.FullName, "shots")) && !Directory.Exists(Path.Combine(room.FullName, "reserve")), untouched); Directory.Delete(way);
        var moved = At("moved"); File.Move(At("hauteur.r32f"), moved); File.CreateSymbolicLink(At("hauteur.r32f"), moved); r.Refused(() => Open(), links[0]); File.Delete(At("hauteur.r32f")); File.Move(moved, At("hauteur.r32f"));
    }

    private static void Glass(Report r)
    {
        var relief = Plain(); for (int y = 0; y < Ground.Side; y++) for (int x = 3500; x < Ground.Side; x++) relief.Near[y * Ground.Side + x] = 2500; // a wall 1 km to the east of the middle
        var start = new View { Az = 90, El = 3, Fov = 62, Roulis = 1.5f, X = 0.1f, Y = -7.3f }.On(relief); const float wide = 16f / 9; var s = new Scope(); View Settle(View v, int frames = 200) { for (int i = 0; i < frames; i++) v = s.Look(v, 1 / 60f, relief, wide); return v; }
        r.Say(Math.Abs(Scope.Field(62, 10) - 6.876) < 0.01 && Scope.Field(62, 1) is > 61.999f and < 62.001f, "a power of 10 divides the tangent of the half field by 10", $"{Scope.Field(62, 10):0.000} degrees"); r.Say(MathF.Abs((start with { Lunette = 8 }).Focal(1600, 900).X / start.Focal(1600, 900).X - 8) < 1e-4f, "the picture is enlarged by exactly the power");
        var seen = Scope.Range(relief, start with { El = 0 }); r.Say(seen.Hit && Math.Abs(seen.Metres - 999.4) < 1.5 && seen.Pitch == 1, "the distance to a wall 1 km away", $"{seen.Metres:0.0} m"); r.Say(!Scope.Range(relief, start with { El = 80 }).Hit, "no distance is given in the sky");
        s.Open(start); var first = s.Look(start, 0, relief, wide); r.Say(first == start with { Lunette = 1 }, "opening the telescope changes nothing at first"); var mid = s.Look(first, 1 / 60f, relief, wide); var there = Settle(first); r.Say(mid.Lunette > 1 && mid.Lunette < there.Lunette && there.Eye == start.Eye, "the power grows little by little and the eye does not move");
        float limit = Scope.Useful(62, wide, Scope.Range(relief, start)); r.Say(MathF.Abs(there.Lunette - MathF.Min(limit, Scope.First)) < 0.01f && limit is > 6 and < 7.5f, "the telescope stops where the picture is a hundred measured points tall", $"x {there.Lunette:0.00} at 1 km"); for (int i = 0; i < 50; i++) s.Turn(5); there = Settle(there); r.Say(MathF.Abs(there.Lunette - limit) < 0.01f, "the wheel does not go past the useful limit");
        s.Past(); s.Turn(64); there = Settle(there, 600); r.Say(there.Lunette == Scope.Most, "past the limit, on purpose, the power stops at 1000"); var a = s.Aim(there, 100, 0); r.Say(MathF.Abs(a.Az - there.Az) is > 0.0005f and < 0.1f, "at 1000 the aim moves a thousand times finer", $"{MathF.Abs(a.Az - there.Az):0.0000} degree for 100 pixels"); r.Say(s.Aim(there, float.NaN, 0) == there && s.Aim(there, 0, 1e9f).El == 89, "an aim that is no number is ignored, and the zenith is a stop");
        s.Turn(-64); r.Say(s.Wanted == Scope.Least && s.AtLeast, "the wheel stops at the lowest power, 2"); var later = a with { When = Season.Ready[0], Clarte = 1 }; var back = s.Close(later); r.Say(back == start with { When = later.When, Clarte = 1 } && !s.Active, "closing gives back the same place, aim and field, to the last bit, and keeps the hour"); var narrow = new Scope(); narrow.Open(start); var close = narrow.Look(start with { El = -80 }, 0, relief, wide); r.Say(narrow.Limit == Scope.Least && narrow.AtLeast, "where the useful limit is the least power, one notch back is enough to close"); bool same = true; var first0 = Scope.Range(relief, start); foreach (float power in new[] { 1, 2, 2.5f, 7, 60, 1000 }) { var at = start with { Lunette = power }; same &= Scope.Range(relief, at) == first0 && Scope.North(at) == Scope.North(start) && at.El == start.El; } r.Say(same && first0.Hit, "azimuth, elevation and distance come from one ray, the same to the last bit at every power", $"{Scope.North(start):0.00} degrees, {first0.Metres:0.00} m"); r.Say(!Scope.Range(relief, start with { El = 80, Lunette = 1000 }).Hit && Texts.Glass(1000, 0, 80, 0, 0, 1000, false).Length == 3, "in the sky no distance and no limit are told");
        var aimed = Scope.Towards(start, start.Eye + new Vector3(-300, 400, 120)); var (_, _, ahead) = aimed.Axes(); r.Say((ahead - Vector3.Normalize(new(-300, 400, 120))).Length() < 1e-5f && Scope.Sees(relief, start, new(900, 0, 1600)) && !Scope.Sees(relief, start, new(1500, 0, 1600)), "the telescope aims at a point, and knows when a wall hides it");
        r.Say(s.Look(back, 1, relief, wide) == back && s.Aim(back, 50, 50) == back, "a closed telescope does nothing"); s.Open(back); r.Say(!s.Beyond && s.Wanted == Scope.First, "opened again, it starts afresh, within the limit");
    }

    /// <summary>Both languages, whole: the same lines in each, and a letter in the atlas for every character. A missing one would show as a question mark.</summary>
    private static void Words(Report r)
    {
        bool was = Texts.French; try
        {
            string[][] All(bool french) { Texts.French = french; return [Texts.Credits, Texts.Keys, [Texts.PlaceName, Texts.Hidden, .. Enumerable.Range(0, 4).Select(Texts.Season), .. Enumerable.Range(0, 8).Select(i => Texts.Wind(i * 45))], .. from m in Enumerable.Range(1, 12) from starter in new[] { false, true } select Texts.Status(Moment.Parse($"2026-{m:00}-12T06:05"), true, m - 6.5, m % 2 == 0, 0.5, starter), .. from metres in new[] { 0f, 12, 1234 } from power in new[] { 2f, 900 } select Texts.Glass(power, 271.26, -3.24, metres, 1, 19, true)]; }
            var (fr, en) = (All(true), All(false)); r.Say(fr.Length == en.Length && fr.Zip(en).All(p => p.First.Length == p.Second.Length && p.First.Zip(p.Second).All(l => l.First == "" == (l.Second == ""))), "French and English say the same number of things, line by line", $"{fr.Sum(p => p.Length)} lines in each");
            var file = new[] { Path.Combine(AppContext.BaseDirectory, "ui", "letters.json"), Path.Combine(AppContext.BaseDirectory, "letters.json") }.First(File.Exists); using var atlas = JsonDocument.Parse(File.ReadAllBytes(file)); var known = atlas.RootElement.GetProperty("glyphs").EnumerateObject().Select(g => g.Name).ToHashSet(); var lost = fr.Concat(en).SelectMany(p => p).SelectMany(l => l).Select(c => c.ToString()).Where(c => !known.Contains(c)).Distinct().ToArray(); r.Say(lost.Length == 0, "every letter of both languages can be drawn", lost.Length == 0 ? $"{known.Count} in the atlas" : string.Join(" ", lost));
            string Wind(bool french, double at) { Texts.French = french; return Texts.Wind(at); } r.Say((Wind(true, 270), Wind(false, 270), Wind(true, 225), Wind(false, 315), Wind(true, 359.9), Wind(false, -90)) == ("O", "W", "SO", "NW", "N", "W"), "west is O in French and W in English"); Texts.French = true; r.Say(Texts.Date(Season.Ready[2]) == "5 juillet 2026, 13 h 45 (heure d'été)" && Texts.Glass(12, 180, 1.5, 1234, 1, 19, false) is [_, "Azimut 180,0° S   hauteur +1,5°", "Sol à 1,23 km, mesuré tous les 1 m", _], "French dates and numbers"); Texts.French = false; r.Say(Texts.Date(Season.Ready[2]) == "5 July 2026, 13:45 (summer time)" && Texts.Glass(12, 180, 1.5, 1234, 1, 19, false) is [_, "Azimuth 180.0° S   elevation +1.5°", "Ground at 1.23 km, measured every 1 m", _], "English dates and numbers");
            r.Say(Texts.Chosen("fr", "en", "en-CA") && !Texts.Chosen("en", "fr", "fr-CA") && !Texts.Chosen(null, "en", "fr-CA") && Texts.Chosen(null, null, "fr-CA") && !Texts.Chosen(null, null, "de-DE") && Texts.Chosen(null, null, null) && Texts.Chosen(null, null, "C"), "the language: what is asked for, then what was kept, then the computer's");
        }
        finally { Texts.French = was; }
    }

    private static void Water(Report r)
    {
        System.Numerics.Vector4[] Good() => [new(1, 2, 1, .25f), new(-9, -9, 9, 9), new(7, 1, 3, 1), new(4, 2, 1, .5f), new(0, 0, 50, 1), new(1, 0, 0, 1), new(1, 0, 0, 1), new(0, 0, 50, 0), new(0, 0, 40, 0), new(0, 0, 0, 1)]; bool With(int k, System.Numerics.Vector4 v) { var e = Good(); e[k] = v; return Falls.Sound(e); }
        r.Say(Falls.Sound(Good()), "a sound list of waterfalls is accepted"); r.Say(!With(2, new(8, 1, 3, 1)) && !With(2, new(7, 9e8f, 9e8f, 1)) && !With(3, new(6, 2, 1, .5f)) && !With(0, new(1e9f, 2, 1, .25f)) && !With(0, new(float.NaN, 2, 1, .25f)) && !With(2, new(7.5f, 1, 3, 1)) && !Falls.Sound(Good().AsSpan(0, 9)) && !Falls.Sound([]), "a waterfall that points outside its list is refused");
    }

    private static void Views(Report r, DirectoryInfo room)
    {
        foreach (var n in new[] { "../a", "a/b", @"a\b", "/a", "C:a", "", ".", "..", "nul", "COM1", "a.png", "été", "-a", new string('a', 65) }) r.Refused(() => View.CheckName(n), $"view name \"{(n.Length > 20 ? n[..20] + "…" : n)}\"");
        var file = Path.Combine(room.FullName, "views.json"); View[] Load(string json) { File.WriteAllText(file, json); return View.Load(file); }
        r.Say(Load("""[{"nom":"ete","date":"2026-07-05T13:45"}]""")[0].When.Utc.Hour == 11, "a view file is read"); r.Refused(() => Load("""[{"nom":"a"},{"nom":"A"}]"""), "two views with one name"); r.Refused(() => Load("""[{"nom":"a","fov":0}]"""), "a view with no width"); r.Refused(() => Load("""[{"nom":"a","date":"2026-03-29T02:30"}]"""), "a view at an hour that does not exist"); r.Refused(() => Load("[]"), "no view");
        foreach (var (bad, what) in new[] { ("\"z\":1e30", "a view at a height of 1e30"), ("\"briques\":[10]", "a brick at 10"), ("\"briques\":[-1]", "a brick below 0"), ("\"briques\":null", "bricks that are null"), ("\"date\":null", "a date that is null"), ("\"date\":\"\"", "an empty date"), ("\"el\":91", "a look past the zenith"), ("\"x\":5000", "a view off the map"), ("\"fov\":60,\"fov\":30", "a field given twice"), ("\"exposition\":1e9", "an exposure of 1e9"), ("\"lunette\":1001", "a telescope past 1000"), ("\"lunette\":0.5", "a telescope below 1") }) r.Refused(() => Load("[{\"nom\":\"a\"," + bad + "}]"), what);
        var legacy = new View { Briques = [0, .5f] };
        var wet = legacy.WithWeather();
        r.Say(legacy.Brick(12)==0 && wet.Brick(12)==1 && wet.Briques.Length==13 &&
            wet.Briques[..12].SequenceEqual(Enumerable.Range(0,12).Select(legacy.Brick)) &&
            legacy.Briques.Length==2, "weather is explicit and preserves every legacy brick");
        // This is the exact method called by the live B key, not a duplicated mirror.
        float[]? savedWeather = null;
        var custom = wet with { X = 50, Y = 80, Az = 71, Temps = 31, Lunette = 19 };
        var disabled = custom.ToggleBricks(ref savedWeather);
        var restored = disabled.ToggleBricks(ref savedWeather);
        r.Say(Enumerable.Range(0,13).All(i=>disabled.Brick(i)==0)&&
            restored.Briques.SequenceEqual(custom.Briques)&&savedWeather is null&&
            (restored with { Briques = custom.Briques }) == custom,
            "weather B toggle switches all off and restores exact camera, clock and custom flags");
        var oldOff = new View().ToggleBricks(ref savedWeather);
        var oldOn = oldOff.ToggleBricks(ref savedWeather);
        r.Say(oldOff.Briques.Length==16&&oldOff.Briques.All(v=>v==0)&&
            Enumerable.Range(0,12).All(i=>oldOn.Brick(i)==1)&&oldOn.Brick(12)==0&&savedWeather is null,
            "legacy B toggle never enables experimental weather");
        wet.GuardWeatherBackend(true); legacy.GuardWeatherBackend(false);
        r.Say(true,"Slang weather and old GLSL profiles admitted");
        r.Refused(()=>wet.GuardWeatherBackend(false),"weather cannot silently use GLSL");
        string b13 = string.Join(",", Enumerable.Repeat("1",13));
        r.Say(Load("[{\"nom\":\"weather\",\"briques\":["+b13+"]}]")[0].Brick(12)==1, "explicit weather view is retained");
        r.Refused(() => Load("[{\"nom\":\"a\",\"briques\":["+b13+",1]}]"), "unknown extra weather brick");
        foreach (string badWeather in new[] {"-0.1","1.01","1e30","null","\"on\""})
            r.Refused(()=>Load("[{\"nom\":\"badweather\",\"briques\":["+string.Join(",",Enumerable.Repeat("1",12))+","+badWeather+"]}]"),
                "invalid weather value "+badWeather);
        r.Refused(() => View.LocalPath(@"\\server\share"), "a network share"); r.Refused(() => View.LocalPath("//server/share"), "a network share, other slashes");
        var out1 = Path.Combine(room.FullName, "out"); View.CaptureFolder(out1, ["ete"]); File.WriteAllText(Path.Combine(out1, "ete.png"), "mine"); r.Refused(() => View.CaptureFolder(out1, ["ete"]), "a picture already there");
    }

    private static void Pictures(Report r, DirectoryInfo room)
    {
        var taken = Path.Combine(room.FullName, "taken.png"); File.WriteAllText(taken, "mine"); bool stopped = false; try { Png.Save(taken, new byte[4], 1, 1); } catch (IOException) { stopped = true; } r.Say(stopped && File.ReadAllText(taken) == "mine", "refused: writing over a picture, which stays as it was");
        const int w = 37, h = 11; var bgra = new byte[w * h * 4]; for (int i = 0; i < bgra.Length; i++) bgra[i] = i % 4 == 3 ? (byte)255 : (byte)(i * 7); var file = Path.Combine(room.FullName, "back.png"); Png.Save(file, bgra, w, h); var (rgba, rw, rh) = Png.Load(File.ReadAllBytes(file), "back.png"); for (int i = 0; i < rgba.Length; i += 4) (rgba[i], rgba[i + 2]) = (rgba[i + 2], rgba[i]);
        r.Say((rw, rh) == (w, h) && rgba.AsSpan().SequenceEqual(bgra), "a capture is read back as it was written"); r.Refused(() => Png.Load(File.ReadAllBytes(file)[..^30], "cut.png"), "a picture cut short");
    }

    /// <summary>Three seconds of logo that reached the screen, as the BRUTAL licence asks.</summary>
    private static void LogoTime(Report r)
    {
        var c = new ShownTime(); for (int i = 0; i < 500; i++) c.Frame(i, false); r.Say(c.Seconds == 0, "500 s with no frame shown count for nothing"); c.Frame(1000, true); c.Frame(1010, true); r.Say(c.Seconds is > 0 and <= 0.1, "a stalled window counts for a tenth of a second"); var d = new ShownTime(); for (int i = 0; i <= 180; i++) d.Frame(i / 60.0, true); r.Say(Math.Abs(d.Seconds - 3) < 0.01, "180 frames at 60 Hz count for 3 s");
    }
}
